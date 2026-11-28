using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HebrewTaskbarWidget.Tests;

/// <summary>מריץ תהליך על שולחן עבודה נפרד של Windows, כך שהחלונות שלו לא מופיעים על מסך המשתמש.</summary>
internal static partial class HiddenDesktop
{
    private const uint DESKTOP_ALL_ACCESS = 0x01FF, STARTF_USESHOWWINDOW = 0x1, CREATE_UNICODE_ENVIRONMENT = 0x400;
    private const uint WAIT_TIMEOUT = 0x102, INFINITE_EXIT = 259;

    /// <summary>מחזיר את קוד היציאה, או null אם עבר הזמן (התהליך נהרג).</summary>
    public static int? Run(string exe, string arguments, string workingDirectory, TimeSpan timeout)
    {
        string name = "TarichonTests_" + Environment.ProcessId;
        IntPtr desktop = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, DESKTOP_ALL_ACCESS, IntPtr.Zero);
        if (desktop == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "CreateDesktop נכשל");
        }

        IntPtr desktopName = Marshal.StringToHGlobalUni(name);
        try
        {
            var si = new STARTUPINFOW { cb = Marshal.SizeOf<STARTUPINFOW>(), lpDesktop = desktopName, dwFlags = STARTF_USESHOWWINDOW };
            string commandLine = $"\"{exe}\" {arguments}";
            if (!CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, false, CREATE_UNICODE_ENVIRONMENT,
                    IntPtr.Zero, workingDirectory, ref si, out PROCESS_INFORMATION pi))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "CreateProcess נכשל");
            }

            try
            {
                if (WaitForSingleObject(pi.hProcess, (uint)timeout.TotalMilliseconds) == WAIT_TIMEOUT)
                {
                    TerminateProcess(pi.hProcess, 1);
                    WaitForSingleObject(pi.hProcess, 5000);
                    return null;
                }

                GetExitCodeProcess(pi.hProcess, out uint code);
                return code == INFINITE_EXIT ? null : unchecked((int)code);
            }
            finally
            {
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(desktopName);
            CloseDesktop(desktop);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STARTUPINFOW
    {
        public int cb;
        public IntPtr lpReserved, lpDesktop, lpTitle;
        public uint dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public ushort wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess, hThread;
        public uint dwProcessId, dwThreadId;
    }

    [LibraryImport("user32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr CreateDesktopW(string name, IntPtr device, IntPtr devmode, uint flags, uint access, IntPtr attributes);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseDesktop(IntPtr desktop);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(string? app, string commandLine, IntPtr pa, IntPtr ta, bool inherit, uint flags,
        IntPtr env, string cwd, ref STARTUPINFOW si, out PROCESS_INFORMATION pi);

    [LibraryImport("kernel32.dll")]
    private static partial uint WaitForSingleObject(IntPtr handle, uint ms);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(IntPtr process, out uint code);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateProcess(IntPtr process, uint code);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);
}
