using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

using ZeroAlloc.Resilience;
using ZeroAlloc.Results;

namespace Ariadne.NET.Sync;

/// <summary>
/// Runs git as a child process. A non-zero exit throws, so the generated resilience proxy retries it
/// and reports the last failure as a <see cref="ResilienceError"/>.
/// </summary>
internal sealed class GitCliClient : IGitClient
{
    public ValueTask<Result<string, ResilienceError>> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return RunGitAsync(arguments, ct);
    }

    public ValueTask<Result<string, ResilienceError>> CloneAsync(string url, string tag, string destination, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentException.ThrowIfNullOrEmpty(destination);

        // An earlier attempt that was killed can leave a partial clone, which git refuses to clone into.
        // The proxy starts the next attempt only after that attempt's process tree was killed.
        DeleteDirectory(destination);

        // "--no-hardlinks": a clone from a local path would otherwise share object files with the source, and clearing
        // their read-only flag above would change the source repository too.
        // "--" ends git's options, so the url is read as the repository even if it looks like an option.
        return RunGitAsync(
            ["clone", "--depth", "1", "--branch", tag, "--single-branch", "--no-hardlinks", "--", url, destination], ct);
    }

    private static async ValueTask<Result<string, ResilienceError>> RunGitAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        // On Windows git runs inside a job object, the only way to reach every process it starts; see WindowsJobGitProcess.
        var result = OperatingSystem.IsWindows()
            ? await WindowsJobGitProcess.RunAsync(arguments, ct).ConfigureAwait(false)
            : await RunWithProcessAsync(arguments, ct).ConfigureAwait(false);

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(UrlRedaction.Redact(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "git {0} failed with exit code {1}: {2}",
                    string.Join(' ', arguments.Select(Quote)),
                    result.ExitCode,
                    result.Stderr.Trim())));
        }

        return Result<string, ResilienceError>.Success(result.Stdout);
    }

    /// <summary>Runs git as a child process; a cancelled git is killed with its process tree.</summary>
    private static async Task<GitProcessResult> RunWithProcessAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "git",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        // ArgumentList passes each element as one argument, with no splitting or quote parsing.
        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        // A missing git binary throws Win32Exception here; the proxy reports it like any other failure.
        process.Start();

        try
        {
            // Read both streams at once: git blocks when the pipe it is not being read from fills up.
            var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
            var stdout = await stdoutTask.ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);
            return new GitProcessResult(process.ExitCode, stdout, stderr);
        }
        catch (OperationCanceledException)
        {
            // Cancellation or the policy timeout: do not leave git running behind us.
            TryKill(process);
            throw;
        }
    }

    /// <summary>Kills git and its children; a failure to kill must not hide the cancellation that asked for it.</summary>
    private static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);

            // Kill only signals; wait so that the next attempt does not race a git that is still writing.
            process.WaitForExit(TimeSpan.FromSeconds(10));
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException or NotSupportedException)
        {
            // The process exited on its own, or could not be killed; either way the cancellation still stands.
        }
    }

    /// <summary>
    /// Removes <paramref name="path"/> if it exists, clearing the read-only flag git sets on its objects. Links are
    /// neither followed nor changed: Directory.Delete removes a link itself, never what it points at.
    /// </summary>
    private static void DeleteDirectory(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        var ownFilesOnly = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false,
        };
        foreach (var file in Directory.EnumerateFiles(path, "*", ownFilesOnly))
        {
            // Directory.Delete refuses read-only files on Windows.
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(path, recursive: true);
    }

    /// <summary>Quotes an argument that holds whitespace or quotes, so the echoed command shows where each argument ends.</summary>
    private static string Quote(string argument) =>
        argument.Length > 0 && !argument.Any(c => char.IsWhiteSpace(c) || c is '"' or '\'')
            ? argument
            : $"\"{argument.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
}
