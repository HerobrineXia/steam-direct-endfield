using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static partial class EndfieldSteamDirect
{
    static string Launcher;
    static string Game;
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo {
        public int cb;
        public string reserved, desktop, title;
        public int x, y, width, height, countX, countY, fill, flags;
        public short show, reservedSize;
        public IntPtr reservedPtr, stdin, stdout, stderr;
    }
    [StructLayout(LayoutKind.Sequential)] struct StartupInfoEx { public StartupInfo startup; public IntPtr attributes; }
    [StructLayout(LayoutKind.Sequential)] struct ProcessInfo { public IntPtr process, thread; public int pid, tid; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returnSize);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr environment, string cwd, ref StartupInfoEx startup, out ProcessInfo process);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder text, ref int size);

    [STAThread] static int Main(string[] args)
    {
        try {
            InitializePaths(args);
            if (args.Length > 0 && args[0] == "--check") {
#if SUSPENDED
                FindLauncherImage();
#endif
                return File.Exists(Game) && File.Exists(Launcher) && Marshal.SizeOf(typeof(StartupInfoEx)) == 112 ? 0 : 1;
            }
            if (args.Length > 0 && args[0] == "--launch-helper") { LaunchDirect(); return 0; }
            bool created;
            using (var mutex = new Mutex(true, @"Local\EndfieldSteamDirect", out created)) {
                if (!created) return 0;
                if (!File.Exists(Game) || !File.Exists(Launcher)) throw new FileNotFoundException("未找到游戏或官方启动器，请检查安装路径。");
                if (!Running()) {
                    var info = new ProcessStartInfo(Application.ExecutablePath,
                        "--launch-helper --game-path \"" + Game + "\" --launcher-path \"" + Launcher + "\"") {
                        UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Game)
                    };
                    if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) info.Verb = "runas";
                    using (var helper = Process.Start(info)) {
                        if (helper == null) throw new Exception("无法启动助手。");
                        helper.WaitForExit();
                        if (helper.ExitCode != 0) return helper.ExitCode;
#if SUSPENDED
                        return 0; // This helper stays alive until the game exits and cleanup finishes.
#endif
                    }
                }
                var absent = Stopwatch.StartNew();
                while (absent.Elapsed.TotalSeconds < 12) {
                    if (Running()) absent.Restart();
                    Thread.Sleep(1000);
                }
            }
            return 0;
        } catch (Win32Exception e) {
            if (Array.IndexOf(args, "--check") >= 0) return 1;
            if (e.NativeErrorCode == 1223) return 2;
            return Error(e.Message);
        } catch (Exception e) {
            if (Array.IndexOf(args, "--check") >= 0) return 1;
            return Error(e.Message);
        }
    }

    static int Error(string text) {
        MessageBox.Show(text, "终末地 Steam 启动", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return 1;
    }
    static string PathOf(int pid) {
        IntPtr h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return null;
        try {
            int size = 32768;
            var text = new StringBuilder(size);
            return QueryFullProcessImageName(h, 0, text, ref size) ? text.ToString() : null;
        } finally { CloseHandle(h); }
    }
    static bool Running() {
        bool found = false;
        foreach (var p in Process.GetProcessesByName("Endfield")) using (p) {
            try {
                // Do not use HasExited: it requests a SYNCHRONIZE handle, which the
                // protected/elevated game can deny to a normal Steam process.
                // Enumeration plus limited path query is sufficient for polling.
                string path = PathOf(p.Id);
                if (path == null || string.Equals(path, Game, StringComparison.OrdinalIgnoreCase)) found = true;
            } catch (InvalidOperationException) { }
        }
        return found;
    }
    static int FindLauncher() {
        int pid = 0;
        string root = Path.GetDirectoryName(Launcher) + "\\";
        foreach (var p in Process.GetProcessesByName("Games")) using (p) {
            string path = PathOf(p.Id);
            if (path != null && path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) pid = p.Id;
        }
        return pid;
    }
    static void LaunchDirect() {
        if (Running()) return;
#if SUSPENDED
        LaunchSuspended();
#else
        int pid = FindLauncher();
        if (pid == 0) {
            using (var launcher = Process.Start(new ProcessStartInfo(Launcher, "--game=endfield --reason=6") {
                UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(Launcher)
            })) { }
            var wait = Stopwatch.StartNew();
            while ((pid = FindLauncher()) == 0 && wait.Elapsed.TotalSeconds < 60) Thread.Sleep(500);
            if (pid == 0) throw new Exception("官方启动器未能启动。");
            // Allow official startup initialization to complete before creating the game.
            Thread.Sleep(3000);
        }
        if (Running()) return;
        CreateGameWithParent(pid);
#endif
    }
    static void CreateGameWithParent(int pid) {
        IntPtr parent = OpenProcess(0x0080, false, pid); // PROCESS_CREATE_PROCESS
        if (parent == IntPtr.Zero) throw new Win32Exception();
        IntPtr list = IntPtr.Zero, value = IntPtr.Zero;
        bool initialized = false;
        try {
            IntPtr size = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
            list = Marshal.AllocHGlobal(size);
            if (!InitializeProcThreadAttributeList(list, 1, 0, ref size)) throw new Win32Exception();
            initialized = true;
            value = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(value, parent);
            // Windows-supported parent selection; no injection or modification of either process.
            if (!UpdateProcThreadAttribute(list, 0, new IntPtr(0x00020000), value, new IntPtr(IntPtr.Size), IntPtr.Zero, IntPtr.Zero)) throw new Win32Exception();
            var si = new StartupInfoEx();
            si.startup.cb = Marshal.SizeOf(typeof(StartupInfoEx));
            si.attributes = list;
            ProcessInfo result;
            var command = new StringBuilder("\"" + Game + "\" -launcher_lang=zh-cn -launcher_sub_channel=1");
            if (!CreateProcess(Game, command, IntPtr.Zero, IntPtr.Zero, false, 0x00080000, IntPtr.Zero, Path.GetDirectoryName(Game), ref si, out result)) throw new Win32Exception();
            CloseHandle(result.thread);
            CloseHandle(result.process);
        } finally {
            if (initialized) DeleteProcThreadAttributeList(list);
            if (list != IntPtr.Zero) Marshal.FreeHGlobal(list);
            if (value != IntPtr.Zero) Marshal.FreeHGlobal(value);
            CloseHandle(parent);
        }
    }
}
