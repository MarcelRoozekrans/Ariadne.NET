using ZeroAlloc.Resilience;
using ZeroAlloc.Results;

namespace Ariadne.NET.Sync;

/// <summary>Runs git commands as child processes.</summary>
/// <remarks>
/// Every attempt has its own time bound inside the total, so a git process that stalls is killed and retried instead
/// of using up the whole budget. Three attempts and their backoff fit inside the total.
/// </remarks>
[Retry(MaxAttempts = 3, BackoffMs = 500, PerAttemptTimeoutMs = 15_000)]
[Timeout(Ms = 60_000)]
internal interface IGitClient
{
    /// <summary>
    /// Runs git with <paramref name="arguments"/> as its argv, one element per argument, so a value such as a url
    /// stays one argument whatever spaces or quotes it holds. Meant for quick commands such as <c>ls-remote</c>;
    /// each attempt gets 15 seconds.
    /// </summary>
    ValueTask<Result<string, ResilienceError>> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct);

    /// <summary>
    /// Shallow-clones <paramref name="tag"/> of <paramref name="url"/> into <paramref name="destination"/>. Each attempt
    /// first removes what an earlier, killed attempt left there, so a retry never meets a half-written clone. An attempt
    /// gets a full minute, the time a whole clone had before attempts were bounded.
    /// </summary>
    [Retry(MaxAttempts = 3, BackoffMs = 500, PerAttemptTimeoutMs = 60_000)]
    [Timeout(Ms = 185_000)]
    ValueTask<Result<string, ResilienceError>> CloneAsync(string url, string tag, string destination, CancellationToken ct);
}
