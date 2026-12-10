using ZeroAlloc.Resilience;
using ZeroAlloc.Results;

namespace Ariadne.NET.Tests.Sync;

/// <summary>
/// Scripted git: <c>ls-remote</c> runs <see cref="LsRemote"/>; a clone writes a pack file into its destination unless
/// <see cref="CloneFails"/>. Every call is recorded in <see cref="Invocations"/>.
/// </summary>
internal sealed class FakeGitScript
{
    public const string Tags = "abc123\trefs/tags/v1.0.0\n";

    /// <summary>Called with the 1-based attempt number; throws to fail the attempt, or returns the output.</summary>
    public Func<int, CancellationToken, string> LsRemote { get; set; } = (_, _) => Tags;

    public bool CloneFails { get; set; }

    /// <summary>Called with the 1-based clone attempt number before the clone; throws to fail the attempt.</summary>
    public Action<int, CancellationToken>? BeforeClone { get; set; }

    /// <summary>Runs after a successful clone with the clone target, to add files such as links.</summary>
    public Action<string>? OnClone { get; set; }

    public List<IReadOnlyList<string>> Invocations { get; } = [];

    public int LsRemoteCalls { get; private set; }

    public int CloneCalls { get; private set; }

    public ValueTask<Result<string, ResilienceError>> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        Invocations.Add([.. arguments]);
        if (!string.Equals(arguments[0], "ls-remote", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The fake scripts only ls-remote through RunAsync, not '{arguments[0]}'.");
        }

        LsRemoteCalls++;
        return ValueTask.FromResult(Result<string, ResilienceError>.Success(LsRemote(LsRemoteCalls, ct)));
    }

    /// <summary>Records the call as <c>clone url tag destination</c> and writes a pack into the destination.</summary>
    public ValueTask<Result<string, ResilienceError>> CloneAsync(string url, string tag, string destination, CancellationToken ct)
    {
        Invocations.Add(["clone", url, tag, destination]);
        CloneCalls++;
        BeforeClone?.Invoke(CloneCalls, ct);
        if (CloneFails)
        {
            return ValueTask.FromResult(Result<string, ResilienceError>.Failure(
                new ResilienceError("Retry", "fatal: clone failed", null)));
        }

        Directory.CreateDirectory(Path.Combine(destination, "packs"));
        File.WriteAllText(Path.Combine(destination, "pack.yaml"), "name: pack\n");
        File.WriteAllText(Path.Combine(destination, "packs", "core.yaml"), "name: core\n");
        OnClone?.Invoke(destination);
        return ValueTask.FromResult(Result<string, ResilienceError>.Success(string.Empty));
    }
}
