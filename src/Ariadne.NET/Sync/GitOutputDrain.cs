using System.Text;

namespace Ariadne.NET.Sync;

/// <summary>
/// Collects a child process's two output streams while waiting for it to exit, for <see cref="WindowsJobGitProcess"/>.
/// </summary>
/// <remarks>
/// A stream ends only when every writer has closed it, and a process outside the job can hold a write end after git is
/// gone. So once git has exited the streams are read for a bounded grace, and the caller's cancellation ends the reads
/// at any point. No Windows calls: it is tested on every platform.
/// </remarks>
internal static class GitOutputDrain
{
    /// <summary>Reads <paramref name="stdout"/> and <paramref name="stderr"/> until <paramref name="exited"/> and the grace after it.</summary>
    /// <param name="exited">Completes when the process has exited.</param>
    /// <param name="stdout">The process's standard output.</param>
    /// <param name="stderr">The process's standard error.</param>
    /// <param name="onCancelled">Kills the process and waits for it, when <paramref name="ct"/> is cancelled before it exits.</param>
    /// <param name="onExited">Runs once the process has exited, before the grace starts.</param>
    /// <param name="grace">How long the streams are still read after the process has exited.</param>
    /// <param name="ct">The caller's cancellation, in force until this method returns.</param>
    /// <returns>The text that arrived on each stream.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled, before or after the process exited.</exception>
    public static async Task<(string Stdout, string Stderr)> CollectAsync(
        Task exited, Stream stdout, Stream stderr, Func<Task> onCancelled, Action onExited, TimeSpan grace, CancellationToken ct)
    {
        // The caller's cancellation also ends the reads; the grace only adds a deadline once the process has exited.
        using var drain = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var stdoutTask = ReadAllAsync(stdout, drain.Token);
        var stderrTask = ReadAllAsync(stderr, drain.Token);

        try
        {
            await exited.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await onCancelled().ConfigureAwait(false);
            await drain.CancelAsync().ConfigureAwait(false);
            await ((Task)Task.WhenAll(stdoutTask, stderrTask)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw;
        }

        onExited();
        drain.CancelAfter(grace);
        var output = await stdoutTask.ConfigureAwait(false);
        var error = await stderrTask.ConfigureAwait(false);

        // The reads keep what arrived when they are cancelled, so a cancellation while draining is reported here.
        ct.ThrowIfCancellationRequested();
        return (output, error);
    }

    /// <summary>
    /// Reads <paramref name="stream"/> until every writer has closed it, or until <paramref name="ct"/> is cancelled,
    /// and returns what arrived either way.
    /// </summary>
    private static async Task<string> ReadAllAsync(Stream stream, CancellationToken ct)
    {
        using var bytes = new MemoryStream();
        var buffer = new byte[4096];
        try
        {
            int read;
            while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                bytes.Write(buffer, 0, read);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
            // A writer outside the job held the stream past the grace, or the pipe broke; keep what arrived.
        }

        return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
    }
}
