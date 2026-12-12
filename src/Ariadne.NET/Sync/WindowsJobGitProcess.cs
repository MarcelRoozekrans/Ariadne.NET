using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Ariadne.NET.Sync;

/// <summary>
/// Runs git on Windows inside its own job object, so that a cancelled git is killed with every process it started.
/// </summary>
/// <remarks>
/// <para>
/// <c>Process.Kill(entireProcessTree: true)</c> finds descendants by their recorded parent process id. Git for Windows
/// runs shell commands through the MSYS2 runtime, whose fork emulation leaves a process such as <c>sleep.exe</c>
/// recorded as the child of a process that has already exited, so that kill misses it and the process keeps running.
/// </para>
/// <para>
/// Here git is created with <c>CreateProcessW</c> and <c>PROC_THREAD_ATTRIBUTE_JOB_LIST</c>, so git and everything it
/// starts belong to the job from their first instruction, whatever their recorded parent. The job has
/// <c>JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE</c>: terminating it, or closing it when the command ends, kills whatever is
/// still in it. Only the three standard stream handles are inherited, through <c>PROC_THREAD_ATTRIBUTE_HANDLE_LIST</c>,
/// so a git started concurrently does not keep another one's pipes open. Standard input is <c>NUL</c>, so git never
/// waits for input.
/// </para>
/// <para>
/// Output arrives through named pipes whose ends in this process are overlapped, so a read can be cancelled. That
/// matters because the child's ends are inheritable for a moment before git starts: a process this host starts at that
/// moment with plain <c>Process.Start</c>, which inherits every inheritable handle, can hold a write end and keep the
/// pipe open after git is gone. So the output is read only for a short grace once git has exited or been killed.
/// </para>
/// <para>The model is Thalos.NET's <c>WindowsJobProcess</c>, which starts stdio MCP servers the same way.</para>
/// </remarks>
[SupportedOSPlatform("windows")]
internal static partial class WindowsJobGitProcess
{
    private const uint ExtendedStartupInfoPresent = 0x0008_0000;
    private const uint CreateNoWindow = 0x0800_0000;
    private const uint StartfUseStdHandles = 0x0000_0100;
    private const uint JobObjectLimitKillOnJobClose = 0x2000;
    private const int JobObjectBasicAccountingInformation = 1;
    private const int JobObjectExtendedLimitInformation = 9;
    private static readonly nint ProcThreadAttributeHandleList = 0x0002_0002;
    private static readonly nint ProcThreadAttributeJobList = 0x0002_000D;
    private const uint GenericRead = 0x8000_0000;
    private const uint GenericWrite = 0x4000_0000;
    private const uint FileReadAttributes = 0x0080;
    private const uint FileShareRead = 0x0001;
    private const uint FileShareWrite = 0x0002;
    private const uint OpenExisting = 3;
    private const int PipeBufferSize = 4096;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(15);

    /// <summary>How long output is still read once git has exited or been killed; see the class remarks.</summary>
    private static readonly TimeSpan DrainGrace = TimeSpan.FromSeconds(5);

    /// <summary>How long a cancellation waits for the killed processes to be gone before it gives up waiting.</summary>
    private static readonly TimeSpan TreeExitTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Runs git with <paramref name="arguments"/> and returns its exit code and output.</summary>
    /// <exception cref="Win32Exception">git is not on <c>PATH</c>, or Windows refused to create the job or the process.</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="ct"/> was cancelled; the job was terminated and its processes were waited for.
    /// </exception>
    public static async Task<GitProcessResult> RunAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var git = WindowsGitCommandLine.ResolveGit(Environment.GetEnvironmentVariable("PATH") ?? string.Empty, File.Exists);
        var commandLine = WindowsGitCommandLine.Build(git, arguments);

        using var job = CreateJob();
        var (output, childOutput) = OutputPipe();
        using var outputStream = output;
        var (error, childError) = OutputPipe();
        using var errorStream = error;
        SafeWaitHandle process;
        using (var input = OpenNul())
        using (childOutput)
        using (childError)
        {
            // The child's ends close when this block ends: the child has its own copies once it is created.
            process = CreateProcess(git, commandLine, job, input, childOutput, childError);
        }

        using var exit = new ProcessWaitHandle(process);
        // The caller's cancellation also ends the reads; the grace below only adds a deadline once git has exited.
        using var drain = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var stdoutTask = ReadAllAsync(output, drain.Token);
        var stderrTask = ReadAllAsync(error, drain.Token);

        try
        {
            await WaitAsync(exit).WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Terminate(job);
            await WaitForEmptyJobAsync(job, TreeExitTimeout).ConfigureAwait(false);
            await drain.CancelAsync().ConfigureAwait(false);
            await ((Task)Task.WhenAll(stdoutTask, stderrTask)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw;
        }

        // git has exited: whatever it left running is killed, and its output is read for a bounded grace.
        Terminate(job);
        drain.CancelAfter(DrainGrace);
        ThrowIfFailed(GetExitCodeProcess(process, out var exitCode));
        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);

        // The reads keep what arrived when they are cancelled, so a cancellation while draining is reported here.
        ct.ThrowIfCancellationRequested();
        return new GitProcessResult(unchecked((int)exitCode), stdout, stderr);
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
            // A writer outside the job held the pipe past the grace, or the pipe broke; keep what arrived.
        }

        return Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
    }

    /// <summary>
    /// A pipe for one output stream: this process's end is an overlapped named pipe that only the current user can
    /// connect to, the child's end an inheritable synchronous handle to the same pipe.
    /// </summary>
    private static (NamedPipeServerStream Parent, SafeFileHandle Child) OutputPipe()
    {
        var name = $"ariadne-git-{Environment.ProcessId}-{Guid.NewGuid():N}";
        var parent = new NamedPipeServerStream(
            name, PipeDirection.In, maxNumberOfServerInstances: 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, PipeBufferSize, PipeBufferSize);
        SafeFileHandle? child = null;
        var connected = false;
        try
        {
            child = OpenInheritable(@"\\.\pipe\" + name, GenericWrite | FileReadAttributes, share: 0);
            parent.WaitForConnection(); // returns at once: the child's end is connected already
            connected = true;
            return (parent, child);
        }
        finally
        {
            if (!connected)
            {
                child?.Dispose();
                parent.Dispose();
            }
        }
    }

    /// <summary>An inheritable handle to <c>NUL</c>, git's standard input.</summary>
    private static SafeFileHandle OpenNul() => OpenInheritable("NUL", GenericRead, FileShareRead | FileShareWrite);

    private static SafeFileHandle OpenInheritable(string path, uint access, uint share)
    {
        var attributes = new SecurityAttributes { Length = (uint)Marshal.SizeOf<SecurityAttributes>(), InheritHandle = 1 };
        var handle = CreateFileW(path, access, share, ref attributes, OpenExisting, 0, 0);
        var opened = !handle.IsInvalid;
        try
        {
            ThrowIfFailed(opened);
            return handle;
        }
        finally
        {
            if (!opened)
            {
                handle.Dispose();
            }
        }
    }

    private static void Terminate(SafeJobHandle job)
    {
        // A job whose processes have all exited cannot fail to terminate in a way that matters; the wait below decides.
        _ = TerminateJobObject(job, 1);
    }

    /// <summary>Waits until the job reports no active process, or until <paramref name="timeout"/> has passed.</summary>
    private static async Task WaitForEmptyJobAsync(SafeJobHandle job, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (ActiveProcesses(job) > 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(PollInterval).ConfigureAwait(false);
        }
    }

    private static uint ActiveProcesses(SafeJobHandle job)
    {
        var info = default(BasicAccountingInformation);
        ThrowIfFailed(QueryInformationJobObject(
            job, JobObjectBasicAccountingInformation, ref info, (uint)Marshal.SizeOf<BasicAccountingInformation>(), 0));
        return info.ActiveProcesses;
    }

    private static Task WaitAsync(WaitHandle process)
    {
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = ThreadPool.RegisterWaitForSingleObject(
            process, static (state, _) => ((TaskCompletionSource)state!).TrySetResult(), exited, Timeout.Infinite, executeOnlyOnce: true);
        return exited.Task.ContinueWith(
            _ => registration.Unregister(null), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private static SafeJobHandle CreateJob()
    {
        var job = CreateJobObjectW(0, null);
        var configured = false;
        try
        {
            ThrowIfFailed(!job.IsInvalid);
            var limits = default(ExtendedLimitInformation);
            limits.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
            configured = SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref limits, (uint)Marshal.SizeOf<ExtendedLimitInformation>());
            ThrowIfFailed(configured);
            return job;
        }
        finally
        {
            if (!configured)
            {
                job.Dispose(); // a job without the kill-on-close limit must not be used
            }
        }
    }

    /// <summary>
    /// <c>CreateProcessW</c> for <paramref name="git"/> inside <paramref name="job"/>, inheriting exactly the three
    /// standard stream handles. The environment and working directory are this process's.
    /// </summary>
    private static SafeWaitHandle CreateProcess(
        string git, string commandLine, SafeJobHandle job, SafeHandle input, SafeHandle output, SafeHandle error)
    {
        SafeHandle[] handles = [job, input, output, error];
        var referenced = 0;
        try
        {
            foreach (var handle in handles)
            {
                var added = false;
                handle.DangerousAddRef(ref added);
                referenced++;
            }

            return CreateProcess(
                git, commandLine, job.DangerousGetHandle(), input.DangerousGetHandle(), output.DangerousGetHandle(), error.DangerousGetHandle());
        }
        finally
        {
            foreach (ref readonly var handle in handles.AsSpan(0, referenced))
            {
                handle.DangerousRelease();
            }
        }
    }

    private static SafeWaitHandle CreateProcess(string git, string commandLine, nint job, nint input, nint output, nint error)
    {
        var inherited = Marshal.AllocHGlobal(3 * nint.Size);
        var jobs = Marshal.AllocHGlobal(nint.Size);
        var attributeList = nint.Zero;
        var attributesInitialized = false;
        var line = nint.Zero;
        try
        {
            Marshal.WriteIntPtr(inherited, 0, input);
            Marshal.WriteIntPtr(inherited, nint.Size, output);
            Marshal.WriteIntPtr(inherited, 2 * nint.Size, error);
            Marshal.WriteIntPtr(jobs, job);

            // Inherit exactly the three standard stream handles, and start inside the job.
            nint size = 0;
            _ = InitializeProcThreadAttributeList(0, 2, 0, ref size);
            attributeList = Marshal.AllocHGlobal(size);
            attributesInitialized = InitializeProcThreadAttributeList(attributeList, 2, 0, ref size);
            ThrowIfFailed(attributesInitialized);
            ThrowIfFailed(UpdateProcThreadAttribute(attributeList, 0, ProcThreadAttributeHandleList, inherited, 3 * nint.Size, 0, 0));
            ThrowIfFailed(UpdateProcThreadAttribute(attributeList, 0, ProcThreadAttributeJobList, jobs, nint.Size, 0, 0));

            var startup = Startup(input, output, error, attributeList);

            // CreateProcessW may write to its command line, so it gets a buffer of its own. No environment block and no
            // directory: git gets this process's environment and working directory.
            line = Marshal.StringToHGlobalUni(commandLine);
            ThrowIfFailed(CreateProcessW(
                git, line, 0, 0, inheritHandles: true, ExtendedStartupInfoPresent | CreateNoWindow, 0, null, ref startup, out var info));

            _ = CloseHandle(info.Thread);
            return new SafeWaitHandle(info.Process, ownsHandle: true);
        }
        finally
        {
            if (attributesInitialized)
            {
                DeleteProcThreadAttributeList(attributeList);
            }

            Marshal.FreeHGlobal(attributeList);
            Marshal.FreeHGlobal(inherited);
            Marshal.FreeHGlobal(jobs);
            Marshal.FreeHGlobal(line);
        }
    }

    private static StartupInfoEx Startup(nint input, nint output, nint error, nint attributeList)
    {
        var startup = default(StartupInfoEx);
        startup.StartupInfo.Size = (uint)Marshal.SizeOf<StartupInfoEx>();
        startup.StartupInfo.Flags = StartfUseStdHandles;
        startup.StartupInfo.StdInput = input;
        startup.StartupInfo.StdOutput = output;
        startup.StartupInfo.StdError = error;
        startup.AttributeList = attributeList;
        return startup;
    }

    /// <summary>Throws the last Win32 error when <paramref name="succeeded"/> is false: every call above reports failure that way.</summary>
    /// <exception cref="Win32Exception">The call failed.</exception>
    private static void ThrowIfFailed(bool succeeded)
    {
        if (!succeeded)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeJobHandle CreateJobObjectW(nint attributes, string? name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetInformationJobObject(SafeJobHandle job, int infoClass, ref ExtendedLimitInformation info, uint length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QueryInformationJobObject(SafeJobHandle job, int infoClass, ref BasicAccountingInformation info, uint length, nint returnLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateJobObject(SafeJobHandle job, uint exitCode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool InitializeProcThreadAttributeList(nint list, int count, int flags, ref nint size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateProcThreadAttribute(nint list, uint flags, nint attribute, nint value, nint size, nint previous, nint returnSize);

    [LibraryImport("kernel32.dll")]
    private static partial void DeleteProcThreadAttributeList(nint list);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessW(
        string application, nint commandLine, nint processAttributes, nint threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles, uint flags, nint environment, string? currentDirectory,
        ref StartupInfoEx startupInfo, out ProcessInformation processInformation);

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(
        string name, uint access, uint share, ref SecurityAttributes attributes, uint creation, uint flags, nint template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(SafeWaitHandle process, out uint exitCode);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    /// <summary>A process handle as a <see cref="WaitHandle"/>, which signals once the process has exited.</summary>
    private sealed class ProcessWaitHandle : WaitHandle
    {
        public ProcessWaitHandle(SafeWaitHandle handle) => SafeWaitHandle = handle;
    }

    private sealed class SafeJobHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
    {
        protected override bool ReleaseHandle() => CloseHandle(handle);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public uint Length;
        public nint SecurityDescriptor;
        public int InheritHandle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public uint Size;
        public nint Reserved;
        public nint Desktop;
        public nint Title;
        public uint X;
        public uint Y;
        public uint XSize;
        public uint YSize;
        public uint XCountChars;
        public uint YCountChars;
        public uint FillAttribute;
        public uint Flags;
        public ushort ShowWindow;
        public ushort Reserved2Size;
        public nint Reserved2;
        public nint StdInput;
        public nint StdOutput;
        public nint StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfoEx
    {
        public StartupInfo StartupInfo;
        public nint AttributeList;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public nint Process;
        public nint Thread;
        public uint ProcessId;
        public uint ThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimitInformation
    {
        public BasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicAccountingInformation
    {
        public long TotalUserTime;
        public long TotalKernelTime;
        public long ThisPeriodTotalUserTime;
        public long ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount;
        public uint TotalProcesses;
        public uint ActiveProcesses;
        public uint TotalTerminatedProcesses;
    }
}
