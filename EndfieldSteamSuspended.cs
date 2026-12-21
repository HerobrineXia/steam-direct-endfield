using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static partial class EndfieldSteamDirect
{
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(IntPtr process, uint code);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint timeout);

    static void LogSuspended(string message)
    {
        try {
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EndfieldSteamSuspended");
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, "launch.log"), DateTime.Now.ToString("s") + " " + message + Environment.NewLine);
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static void LaunchSuspended()
    {
        string image = FindLauncherImage();
        var si = new StartupInfoEx();
        // The parent is created with plain STARTUPINFO and CREATE_SUSPENDED.
        // Its initial thread is never resumed, so no launcher code is executed.
        si.startup.cb = Marshal.SizeOf(typeof(StartupInfo));
        ProcessInfo parent;
        if (!CreateProcess(image, new StringBuilder("\"" + image + "\""), IntPtr.Zero, IntPtr.Zero,
            false, 0x00000004, IntPtr.Zero, Path.GetDirectoryName(image), ref si, out parent))
            throw new Win32Exception();
        try {
            LogSuspended("Created suspended parent PID=" + parent.pid + "; image=" + image);
            CreateGameWithParent(parent.pid);
            LogSuspended("Created game with suspended parent; waiting for game exit.");
            var absent = Stopwatch.StartNew();
            while (absent.Elapsed.TotalSeconds < 12) {
                if (Running()) absent.Restart();
                Thread.Sleep(1000);
            }
            LogSuspended("Game no longer running.");
        } finally {
            // Only terminate the suspended process created by this invocation.
            // Never terminate a pre-existing official launcher or the game.
            if (WaitForSingleObject(parent.process, 0) == 0 || TerminateProcess(parent.process, 0)) {
                WaitForSingleObject(parent.process, 5000);
                LogSuspended("Cleaned suspended parent PID=" + parent.pid);
            } else {
                LogSuspended("Suspended parent cleanup failed: " + Marshal.GetLastWin32Error());
            }
            CloseHandle(parent.thread);
            CloseHandle(parent.process);
        }
    }
}
