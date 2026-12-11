using System.Diagnostics;
using System.Runtime.Versioning;
using Ariadne.NET.Abstractions;
using Ariadne.NET.Sync;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using ZeroAlloc.Resilience;

namespace Ariadne.NET.Tests.Sync;

/// <summary>Runs the real git CLI against local repositories, through the container's proxy around <see cref="GitCliClient"/>.</summary>
public sealed class GitCliClientTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"ariadne-git-{Guid.NewGuid():N}");
    private readonly ServiceProvider _provider;

    public GitCliClientTests()
    {
        Directory.CreateDirectory(_root);
        var services = new ServiceCollection();

        // Production attempts and per-attempt timeout with a 1 ms backoff, so the failing case stays fast and a git
        // process that stalls on a loaded runner is retried as it would be in production.
        var production = new GitClientResiliencePolicies();
        services.AddSingleton(new GitClientResiliencePolicies
        {
            Retry = new RetryPolicy(production.Retry.MaxAttempts, 1, false, production.Retry.PerAttemptTimeoutMs),
            CloneAsyncRetry = new RetryPolicy(production.CloneAsyncRetry.MaxAttempts, 1, false, production.CloneAsyncRetry.PerAttemptTimeoutMs),
        });
        services.AddAriadneNETServices();
        _provider = services.BuildServiceProvider();
    }

    public void Dispose()
    {
        _provider.Dispose();
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            // git writes its objects read-only, which Directory.Delete refuses on Windows.
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task RepositoryPathWithSpacesAndQuotes_IsOneArgument_AndSyncs()
    {
        var name = OperatingSystem.IsWindows() ? "rules repo --template x" : "rules \"repo\" --template x";
        var repo = CreateTaggedRepository(name);

        var outcome = await SyncAsync(repo);

        outcome.Result.IsSuccess.Should().BeTrue(outcome.Result.IsFailure ? outcome.Result.Error.Detail : null);
        outcome.Result.Value.ResolvedVersion.Should().Be("v1.0.0");
        File.Exists(Path.Combine(_root, "cache", "pack", "pack.yaml")).Should().BeTrue();
    }

    /// <summary>
    /// Proves the whole url, option text included, went to git as one argument right after "--": the argv echo in
    /// the error quotes each argument that holds spaces, so a split url would show up as separate words. The check
    /// does not depend on git's own, possibly translated, messages. The absent hook marker shows the template
    /// option never took effect.
    /// </summary>
    [Fact]
    public async Task UrlCarryingATemplateOption_ReachesGitAsOneRepositoryArgument_AndRunsNoHook()
    {
        var repo = CreateTaggedRepository("src");
        var marker = Path.Combine(_root, "hook-ran");
        var template = Path.Combine(_root, "evil-template");
        Directory.CreateDirectory(Path.Combine(template, "hooks"));
        var hook = Path.Combine(template, "hooks", "post-checkout");
        File.WriteAllText(hook, $"#!/bin/sh\ntouch '{marker}'\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var url = $"{repo} --template {template}";
        var outcome = await SyncAsync(url);

        outcome.Result.Error.Code.Should().Be(AriadneErrorCode.Unavailable);
        outcome.Result.Error.Detail.Should().StartWith($"git ls-remote --tags -- \"{url}\" failed with exit code ");
        File.Exists(marker).Should().BeFalse("the template option must never reach git as an option");
    }

    /// <summary>
    /// A clone attempt that was killed leaves a partial clone, which git refuses to clone into; the next attempt must
    /// start from an empty destination. git's read-only object files are part of what is left.
    /// </summary>
    [Fact]
    public async Task Clone_IntoWhatAKilledAttemptLeft_StartsAfresh_AndSucceeds()
    {
        var repo = CreateTaggedRepository("src");
        var destination = Path.Combine(_root, "clone");
        var leftover = Path.Combine(destination, ".git", "objects", "pack", "leftover.pack");
        Directory.CreateDirectory(Path.GetDirectoryName(leftover)!);
        File.WriteAllText(leftover, "partial");
        File.SetAttributes(leftover, FileAttributes.ReadOnly);

        var cloned = await _provider.GetRequiredService<IGitClient>().CloneAsync(repo, "v1.0.0", destination, CancellationToken.None);

        cloned.IsSuccess.Should().BeTrue(cloned.IsFailure ? cloned.Error.Reason : null);
        File.Exists(Path.Combine(destination, "pack.yaml")).Should().BeTrue();
        File.Exists(leftover).Should().BeFalse();
    }

    /// <summary>
    /// A clone from a local path must not share object files with the source: clearing a leftover clone resets the
    /// read-only flag on its objects, which on a hardlinked object would change the source repository as well.
    /// </summary>
    [UnixFact]
    [UnsupportedOSPlatform("windows")]
    public async Task CloneFromALocalPath_SharesNoObjects_SoClearingItLeavesTheSourceAlone()
    {
        var repo = CreateTaggedRepository("src");
        var sourceObjects = Directory.EnumerateFiles(Path.Combine(repo, ".git", "objects"), "*", SearchOption.AllDirectories)
            .Where(f => !f.Contains("info", StringComparison.Ordinal) && !f.Contains("pack", StringComparison.Ordinal))
            .ToList();
        sourceObjects.Should().NotBeEmpty();
        var modes = sourceObjects.ToDictionary(f => f, File.GetUnixFileMode, StringComparer.Ordinal);
        var destination = Path.Combine(_root, "clone");
        var git = _provider.GetRequiredService<IGitClient>();

        // The first clone stands in for an attempt that left its destination behind; the second clears it.
        (await git.CloneAsync(repo, "v1.0.0", destination, CancellationToken.None)).IsSuccess.Should().BeTrue();
        var cloned = await git.CloneAsync(repo, "v1.0.0", destination, CancellationToken.None);

        cloned.IsSuccess.Should().BeTrue(cloned.IsFailure ? cloned.Error.Reason : null);
        sourceObjects.Select(File.GetUnixFileMode).Should().Equal(sourceObjects.Select(f => modes[f]));
    }

    /// <summary>
    /// A killed attempt can leave a link to a directory outside the clone. Clearing the next attempt's destination
    /// removes the link without following it, so read-only files behind it keep their mode and their content.
    /// </summary>
    [UnixFact]
    [UnsupportedOSPlatform("windows")]
    public async Task Clone_IntoALeftoverLinkToOutside_RemovesTheLink_AndLeavesTheTargetAlone()
    {
        var repo = CreateTaggedRepository("src");
        var outside = Path.Combine(_root, "outside");
        Directory.CreateDirectory(outside);
        var protectedFile = Path.Combine(outside, "keep.txt");
        File.WriteAllText(protectedFile, "keep");
        File.SetUnixFileMode(protectedFile, UnixFileMode.UserRead);
        var destination = Path.Combine(_root, "clone");
        Directory.CreateDirectory(Path.Combine(destination, ".git"));
        Directory.CreateSymbolicLink(Path.Combine(destination, ".git", "linked"), outside);

        var cloned = await _provider.GetRequiredService<IGitClient>().CloneAsync(repo, "v1.0.0", destination, CancellationToken.None);

        cloned.IsSuccess.Should().BeTrue(cloned.IsFailure ? cloned.Error.Reason : null);
        Directory.Exists(Path.Combine(destination, ".git", "linked")).Should().BeFalse();
        File.ReadAllText(protectedFile).Should().Be("keep");
        File.GetUnixFileMode(protectedFile).Should().Be(UnixFileMode.UserRead);
        File.SetUnixFileMode(protectedFile, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    /// <summary>
    /// A git that is cancelled is killed with everything it started. The alias starts a shell that marks itself
    /// started, sleeps, then writes a finished marker. Cancellation waits for the started marker, so the shell is
    /// running when git is killed; the finished marker staying absent past the sleep shows the shell died with git.
    /// A process id would not do: under Git for Windows the shell reports an MSYS id, not a Windows one.
    /// </summary>
    [Fact]
    public async Task CancelledGit_IsKilledWithTheShellItStarted()
    {
        var started = Path.Combine(_root, "stall-started");
        var finished = Path.Combine(_root, "stall-finished");
        var alias = $"alias.stall=!touch '{ShellPath(started)}' && sleep 3 && touch '{ShellPath(finished)}'";
        using var cts = new CancellationTokenSource();

        var run = _provider.GetRequiredService<IGitClient>().RunAsync(["-c", alias, "stall"], cts.Token).AsTask();
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!File.Exists(started) && !run.IsCompleted && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        File.Exists(started).Should().BeTrue("the shell must be running before git is cancelled");
        await cts.CancelAsync();
        var act = () => run;
        await act.Should().ThrowAsync<OperationCanceledException>();

        await Task.Delay(TimeSpan.FromSeconds(5));
        File.Exists(finished).Should().BeFalse("the shell git started must be killed with it");

        static string ShellPath(string path) => path.Replace('\\', '/');
    }

    private async Task<ImportSyncOutcome> SyncAsync(string url)
    {
        var manifest = new ImportsManifest
        {
            Imports = [new ImportDefinition { Name = "pack", Type = "git", Url = url, Version = "^1.0" }],
        };

        var outcomes = await _provider.GetRequiredService<ISyncOrchestrator>()
            .SyncAllAsync(manifest, Path.Combine(_root, "cache"), noCache: true).ConfigureAwait(false);
        return outcomes.Single();
    }

    private string CreateTaggedRepository(string name)
    {
        var repo = Path.Combine(_root, name);
        Directory.CreateDirectory(repo);
        File.WriteAllText(Path.Combine(repo, "pack.yaml"), "name: pack\n");
        Git(repo, "init", "-q");
        Git(repo, "add", "pack.yaml");
        Git(repo, "-c", "user.name=test", "-c", "user.email=test@example.com", "commit", "-q", "-m", "init");
        Git(repo, "tag", "v1.0.0");
        return repo;
    }

    private static void Git(string workingDirectory, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var stderr = process.StandardError.ReadToEnd();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        process.ExitCode.Should().Be(0, stderr);
    }
}
