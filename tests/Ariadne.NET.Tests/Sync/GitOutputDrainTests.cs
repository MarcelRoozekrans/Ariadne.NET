using System.Diagnostics;
using System.Text;
using Ariadne.NET.Sync;
using FluentAssertions;

namespace Ariadne.NET.Tests.Sync;

/// <summary>
/// How git's output is collected on Windows when a writer outside the job keeps a pipe open after git is gone. The
/// streams here stand for such a pipe: they return what was written, then never end until their read is cancelled.
/// </summary>
public sealed class GitOutputDrainTests
{
    private static readonly TimeSpan LongGrace = TimeSpan.FromMinutes(5);

    [Fact]
    public async Task CancelledWhileDraining_ThrowsAtOnce_NotAfterTheGrace()
    {
        using var cts = new CancellationTokenSource();
        var stopwatch = Stopwatch.StartNew();
        var collect = GitOutputDrain.CollectAsync(
            Task.CompletedTask, new HeldOpenStream("out"), new HeldOpenStream("err"), NotCancelledBeforeExit, () => { }, LongGrace, cts.Token);

        await Task.Delay(100);
        await cts.CancelAsync();

        await collect.Invoking(t => t).Should().ThrowAsync<OperationCanceledException>();
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30), "the caller's cancellation must end the drain, not the grace");
    }

    [Fact]
    public async Task WriterHoldsThePipePastTheGrace_ReturnsWhatArrived()
    {
        var exitedRan = false;

        var (stdout, stderr) = await GitOutputDrain.CollectAsync(
            Task.CompletedTask, new HeldOpenStream("tags"), new HeldOpenStream("warning"), NotCancelledBeforeExit,
            () => exitedRan = true, TimeSpan.FromMilliseconds(100), CancellationToken.None);

        stdout.Should().Be("tags");
        stderr.Should().Be("warning");
        exitedRan.Should().BeTrue();
    }

    [Fact]
    public async Task StreamsThatEnd_ReturnEverything_WithoutWaitingForTheGrace()
    {
        var stopwatch = Stopwatch.StartNew();

        var (stdout, stderr) = await GitOutputDrain.CollectAsync(
            Task.CompletedTask, new MemoryStream("abc\n"u8.ToArray()), new MemoryStream(), NotCancelledBeforeExit, () => { }, LongGrace,
            CancellationToken.None);

        stdout.Should().Be("abc\n");
        stderr.Should().BeEmpty();
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task CancelledBeforeTheProcessExits_KillsIt_AndThrows()
    {
        using var cts = new CancellationTokenSource();
        var killed = false;
        var neverExits = new TaskCompletionSource().Task;
        var collect = GitOutputDrain.CollectAsync(
            neverExits, new HeldOpenStream(string.Empty), new HeldOpenStream(string.Empty),
            () =>
            {
                killed = true;
                return Task.CompletedTask;
            },
            () => throw new InvalidOperationException("the process never exited"), LongGrace, cts.Token);

        await cts.CancelAsync();

        await collect.Invoking(t => t).Should().ThrowAsync<OperationCanceledException>();
        killed.Should().BeTrue();
    }

    private static Task NotCancelledBeforeExit() => throw new InvalidOperationException("the process had already exited");

    /// <summary>Returns <c>text</c> once, then blocks every read until it is cancelled, like a pipe a writer keeps open.</summary>
    private sealed class HeldOpenStream(string text) : Stream
    {
        private readonly byte[] _pending = Encoding.UTF8.GetBytes(text);
        private bool _sent;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_sent && _pending.Length > 0)
            {
                _sent = true;
                _pending.CopyTo(buffer);
                return _pending.Length;
            }

            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
