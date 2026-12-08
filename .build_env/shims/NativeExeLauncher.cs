using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static class Program
{
    private const int STD_OUTPUT_HANDLE = -11;
    private const int STD_ERROR_HANDLE = -12;
    private const int ATTACH_PARENT_PROCESS = -1;
    private const uint PROCESS_DUP_HANDLE = 0x0040;
    private const uint PROCESS_QUERY_INFORMATION = 0x0400;
    private const uint PROCESS_VM_READ = 0x0010;
    private const uint PROCESS_SUSPEND_RESUME = 0x0800;
    private const uint DUPLICATE_SAME_ACCESS = 0x00000002;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetStdHandle(int nStdHandle, IntPtr hHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite, out uint lpNumberOfBytesWritten, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FlushFileBuffers(IntPtr hFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, out IntPtr lpBuffer, int dwSize, out IntPtr lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DuplicateHandle(IntPtr hSourceProcessHandle, IntPtr hSourceHandle, IntPtr hTargetProcessHandle, out IntPtr lpTargetHandle, uint dwDesiredAccess, bool bInheritHandle, uint dwOptions);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr ProcessHandle, int ProcessInformationClass, ref PROCESS_BASIC_INFORMATION ProcessInformation, int ProcessInformationLength, out int ReturnLength);

    [DllImport("ntdll.dll")]
    private static extern int NtSuspendProcess(IntPtr ProcessHandle);

    [DllImport("ntdll.dll")]
    private static extern int NtResumeProcess(IntPtr ProcessHandle);

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_BASIC_INFORMATION
    {
        public IntPtr Reserved1;
        public IntPtr PebBaseAddress;
        public IntPtr Reserved2_0;
        public IntPtr Reserved2_1;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

    [DllImport("kernel32.dll")]
    private static extern bool SetInformationJobObject(IntPtr hJob, int JobObjectInfoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

    [DllImport("kernel32.dll")]
    private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    private static IntPtr CreateKillOnCloseJob()
    {
        try
        {
            IntPtr hJob = CreateJobObject(IntPtr.Zero, null);
            if (hJob == IntPtr.Zero) return IntPtr.Zero;

            JOBOBJECT_EXTENDED_LIMIT_INFORMATION info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE

            int length = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr ptr = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(info, ptr, false);
                SetInformationJobObject(hJob, 9, ptr, (uint)length);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
            return hJob;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    private static void TryAcquireParentStdHandles(out IntPtr dupOut, out IntPtr dupErr, out IntPtr suspendedParent)
    {
        dupOut = IntPtr.Zero;
        dupErr = IntPtr.Zero;
        suspendedParent = IntPtr.Zero;
        try
        {
            IntPtr curOut = GetStdHandle(STD_OUTPUT_HANDLE);
            if (curOut != IntPtr.Zero && curOut != new IntPtr(-1))
            {
                return;
            }

            if (IntPtr.Size != 8) return;

            PROCESS_BASIC_INFORMATION pbi = new PROCESS_BASIC_INFORMATION();
            int retLen;
            if (NtQueryInformationProcess(GetCurrentProcess(), 0, ref pbi, Marshal.SizeOf(pbi), out retLen) != 0)
                return;

            int parentPid = pbi.InheritedFromUniqueProcessId.ToInt32();
            if (parentPid <= 0) return;

            IntPtr hParent = OpenProcess(PROCESS_SUSPEND_RESUME | PROCESS_DUP_HANDLE | PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, false, parentPid);
            if (hParent == IntPtr.Zero) return;

            bool keepParentHandle = false;
            try
            {
                if (NtSuspendProcess(hParent) == 0)
                {
                    suspendedParent = hParent;
                    keepParentHandle = true;
                }

                PROCESS_BASIC_INFORMATION parentPbi = new PROCESS_BASIC_INFORMATION();
                if (NtQueryInformationProcess(hParent, 0, ref parentPbi, Marshal.SizeOf(parentPbi), out retLen) == 0 &&
                    parentPbi.PebBaseAddress != IntPtr.Zero)
                {
                    IntPtr procParams;
                    IntPtr bytesRead;
                    if (ReadProcessMemory(hParent, new IntPtr(parentPbi.PebBaseAddress.ToInt64() + 0x20), out procParams, IntPtr.Size, out bytesRead) &&
                        procParams != IntPtr.Zero)
                    {
                        IntPtr parentStdOut;
                        if (ReadProcessMemory(hParent, new IntPtr(procParams.ToInt64() + 0x28), out parentStdOut, IntPtr.Size, out bytesRead) &&
                            parentStdOut != IntPtr.Zero && parentStdOut != new IntPtr(-1))
                        {
                            if (DuplicateHandle(hParent, parentStdOut, GetCurrentProcess(), out dupOut, 0, true, DUPLICATE_SAME_ACCESS))
                            {
                                SetStdHandle(STD_OUTPUT_HANDLE, dupOut);
                            }
                        }

                        IntPtr parentStdErr;
                        if (ReadProcessMemory(hParent, new IntPtr(procParams.ToInt64() + 0x30), out parentStdErr, IntPtr.Size, out bytesRead) &&
                            parentStdErr != IntPtr.Zero && parentStdErr != new IntPtr(-1))
                        {
                            if (DuplicateHandle(hParent, parentStdErr, GetCurrentProcess(), out dupErr, 0, true, DUPLICATE_SAME_ACCESS))
                            {
                                SetStdHandle(STD_ERROR_HANDLE, dupErr);
                            }
                        }
                    }
                }
            }
            finally
            {
                if (!keepParentHandle)
                {
                    CloseHandle(hParent);
                }
            }
        }
        catch
        {
        }
    }

    private static void WriteRawText(int stdHandleId, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            IntPtr handle = GetStdHandle(stdHandleId);
            if (handle != IntPtr.Zero && handle != new IntPtr(-1))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                uint written;
                WriteFile(handle, bytes, (uint)bytes.Length, out written, IntPtr.Zero);
                FlushFileBuffers(handle);
            }
        }
        catch
        {
        }
    }

    private static void DetachInheritedStdHandlesForGuiLaunch()
    {
        try
        {
            IntPtr hOut = GetStdHandle(STD_OUTPUT_HANDLE);
            if (hOut != IntPtr.Zero && hOut != new IntPtr(-1))
            {
                CloseHandle(hOut);
                SetStdHandle(STD_OUTPUT_HANDLE, IntPtr.Zero);
            }
            IntPtr hErr = GetStdHandle(STD_ERROR_HANDLE);
            if (hErr != IntPtr.Zero && hErr != new IntPtr(-1))
            {
                CloseHandle(hErr);
                SetStdHandle(STD_ERROR_HANDLE, IntPtr.Zero);
            }
        }
        catch
        {
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        IntPtr dupOut = IntPtr.Zero;
        IntPtr dupErr = IntPtr.Zero;
        IntPtr suspendedParent = IntPtr.Zero;
        if (args != null && args.Length > 0)
        {
            TryAcquireParentStdHandles(out dupOut, out dupErr, out suspendedParent);
        }

        try
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string rootDir = exeDir;
            if (string.Equals(Path.GetFileName(exeDir), "app", StringComparison.OrdinalIgnoreCase))
            {
                DirectoryInfo parent = Directory.GetParent(exeDir);
                if (parent != null) rootDir = parent.FullName;
            }

            string buildEnv = Path.Combine(rootDir, ".build_env");
            string tempDir = Path.Combine(buildEnv, "temp");
            string dotnetHome = Path.Combine(buildEnv, "dotnet_home");
            string appData = Path.Combine(buildEnv, "appdata");
            string localAppData = Path.Combine(buildEnv, "localappdata");

            Directory.CreateDirectory(tempDir);
            Directory.CreateDirectory(dotnetHome);
            Directory.CreateDirectory(appData);
            Directory.CreateDirectory(localAppData);

            Environment.SetEnvironmentVariable("TEMP", tempDir);
            Environment.SetEnvironmentVariable("TMP", tempDir);
            Environment.SetEnvironmentVariable("DOTNET_CLI_HOME", dotnetHome);
            Environment.SetEnvironmentVariable("APPDATA", appData);
            Environment.SetEnvironmentVariable("LOCALAPPDATA", localAppData);
            Environment.SetEnvironmentVariable("DOTNET_CLI_TELEMETRY_OPTOUT", "1");
            Environment.SetEnvironmentVariable("DOTNET_SKIP_FIRST_TIME_EXPERIENCE", "1");

            bool isHeadlessCli = false;
            bool isTestRun = false;
            StringBuilder argBuilder = new StringBuilder();

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i];
                    if (string.Equals(a, "--test", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "test", StringComparison.OrdinalIgnoreCase))
                    {
                        isTestRun = true;
                        isHeadlessCli = true;
                    }
                    else if (string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(a, "--verify", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(a, "--generate-icons", StringComparison.OrdinalIgnoreCase))
                    {
                        isHeadlessCli = true;
                    }

                    if (argBuilder.Length > 0) argBuilder.Append(' ');
                    argBuilder.Append('"').Append(a.Replace("\"", "\\\"")).Append('"');
                }
            }

            if (!isHeadlessCli && suspendedParent != IntPtr.Zero)
            {
                try { NtResumeProcess(suspendedParent); } catch { }
                CloseHandle(suspendedParent);
                suspendedParent = IntPtr.Zero;
            }

            string appDir = Path.Combine(rootDir, "app");
            string targetDll = isTestRun
                ? Path.Combine(appDir, "MemoCounter.Core.Tests.dll")
                : Path.Combine(appDir, "MemoCounter.App.dll");

            string dotnetExe = @"C:\Program Files\dotnet\dotnet.exe";
            if (!File.Exists(dotnetExe))
            {
                dotnetExe = "dotnet.exe";
            }

            string fullArgs = "\"" + targetDll + "\"";
            if (argBuilder.Length > 0)
            {
                fullArgs += " " + argBuilder.ToString();
            }

            if (!isHeadlessCli)
            {
                DetachInheritedStdHandlesForGuiLaunch();
            }

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = dotnetExe,
                Arguments = fullArgs,
                WorkingDirectory = rootDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = isHeadlessCli,
                RedirectStandardError = isHeadlessCli
            };

            IntPtr hJob = CreateKillOnCloseJob();

            if (isHeadlessCli)
            {
                bool createdNew;
                using (Mutex cliMutex = new Mutex(false, @"Local\MemoCounterHeadlessCliMutex", out createdNew))
                {
                    bool hasLock = false;
                    try
                    {
                        hasLock = cliMutex.WaitOne(15000);
                    }
                    catch (AbandonedMutexException)
                    {
                        hasLock = true;
                    }

                    try
                    {
                        using (Process proc = Process.Start(psi))
                        {
                            if (proc == null) return 1;
                            if (hJob != IntPtr.Zero)
                            {
                                try { AssignProcessToJobObject(hJob, proc.Handle); } catch { }
                            }

                            string stdout = proc.StandardOutput.ReadToEnd();
                            string stderr = proc.StandardError.ReadToEnd();
                            proc.WaitForExit();

                            if (!string.IsNullOrEmpty(stdout)) WriteRawText(STD_OUTPUT_HANDLE, stdout);
                            if (!string.IsNullOrEmpty(stderr)) WriteRawText(STD_ERROR_HANDLE, stderr);
                            return proc.ExitCode;
                        }
                    }
                    finally
                    {
                        if (hasLock)
                        {
                            try { cliMutex.ReleaseMutex(); } catch { }
                        }
                    }
                }
            }
            else
            {
                bool createdNew;
                using (Mutex guiMutex = new Mutex(true, @"Local\MemoCounterGuiMutex", out createdNew))
                {
                    if (!createdNew) return 0;
                    try
                    {
                        using (Process proc = Process.Start(psi))
                        {
                            if (proc == null) return 1;
                            if (hJob != IntPtr.Zero)
                            {
                                try { AssignProcessToJobObject(hJob, proc.Handle); } catch { }
                            }

                            proc.WaitForExit();
                            return proc.ExitCode;
                        }
                    }
                    finally
                    {
                        try { guiMutex.ReleaseMutex(); } catch { }
                    }
                }
            }
        }
        finally
        {
            if (dupOut != IntPtr.Zero) CloseHandle(dupOut);
            if (dupErr != IntPtr.Zero) CloseHandle(dupErr);
            if (suspendedParent != IntPtr.Zero)
            {
                try { NtResumeProcess(suspendedParent); } catch { }
                CloseHandle(suspendedParent);
            }
        }
    }
}
