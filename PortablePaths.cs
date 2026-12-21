using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Windows.Forms;
using Microsoft.Win32;

internal static partial class EndfieldSteamDirect
{
    static void InitializePaths(string[] args)
    {
        string gameArgument = null, launcherArgument = null;
        for (int i = 0; i < args.Length; i++) {
            if (args[i] == "--game-path" || args[i] == "--launcher-path") {
                string name = args[i];
                if (++i == args.Length) throw new ArgumentException(name + " 缺少路径。");
                if (name == "--game-path") gameArgument = args[i]; else launcherArgument = args[i];
            } else if (args[i] != "--check" && args[i] != "--launch-helper") {
                throw new ArgumentException("未知参数：" + args[i]);
            }
        }
        if (gameArgument != null) Game = Path.GetFullPath(gameArgument);
        else {
            Game = Path.Combine(Environment.CurrentDirectory, "Endfield.exe");
            if (!File.Exists(Game)) Game = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Endfield.exe");
        }
        if (!File.Exists(Game) || !string.Equals(Path.GetFileName(Game), "Endfield.exe", StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("未找到 Endfield.exe。请将 Steam 的“起始位置”设置为游戏目录，或把本程序放在 Endfield.exe 旁边。");

        if (launcherArgument != null) {
            Launcher = NormalizeLauncher(launcherArgument);
            if (Launcher == null) throw new FileNotFoundException("指定位置未找到官方 Launcher.exe 及版本目录中的 Games.exe。");
        } else {
            foreach (string candidate in RegisteredLaunchers()) {
                Launcher = NormalizeLauncher(candidate);
                if (Launcher != null) break;
            }
        }
        if (Launcher == null && Array.IndexOf(args, "--check") < 0 && Array.IndexOf(args, "--launch-helper") < 0) {
            using (var dialog = new OpenFileDialog()) {
                dialog.Title = "请选择鹰角官方启动器 Launcher.exe（不是游戏 Endfield.exe）";
                dialog.Filter = "官方启动器 (Launcher.exe)|Launcher.exe";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog() == DialogResult.OK) Launcher = NormalizeLauncher(dialog.FileName);
            }
        }
        if (Launcher == null) throw new FileNotFoundException("未找到官方启动器。请正常安装启动器，或使用 --launcher-path 指定其 Launcher.exe 完整路径。");
    }

    static string NormalizeLauncher(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        try {
            string path = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
            if (Directory.Exists(path)) path = Path.Combine(path, "Launcher.exe");
            path = Path.GetFullPath(path);
            if (!File.Exists(path) || !string.Equals(Path.GetFileName(path), "Launcher.exe", StringComparison.OrdinalIgnoreCase)) return null;
            return FindLauncherImageAt(path) == null ? null : path;
        } catch (IOException) { return null; }
          catch (UnauthorizedAccessException) { return null; }
          catch (ArgumentException) { return null; }
          catch (NotSupportedException) { return null; }
          catch (SecurityException) { return null; }
    }

    static string FindLauncherImageAt(string launcher)
    {
        string selected = null;
        Version newest = new Version(0, 0);
        foreach (string directory in Directory.GetDirectories(Path.GetDirectoryName(launcher))) {
            Version version;
            string image = Path.Combine(directory, "Games.exe");
            if (Version.TryParse(Path.GetFileName(directory), out version) && version > newest && File.Exists(image)) {
                selected = image;
                newest = version;
            }
        }
        return selected;
    }

    static string FindLauncherImage()
    {
        string image = FindLauncherImageAt(Launcher);
        if (image == null) throw new FileNotFoundException("未找到官方启动器版本目录中的 Games.exe。");
        return image;
    }

    static List<string> RegisteredLaunchers()
    {
        var result = new List<string>();
        foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 }) {
            foreach (RegistryHive hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine }) {
                try {
                    using (var root = RegistryKey.OpenBaseKey(hive, view))
                    using (var key = root.OpenSubKey(@"Software\Hypergryph\Launcher")) {
                        if (key == null) continue;
                        AddInstallPath(result, key);
                        foreach (string name in key.GetSubKeyNames()) using (var child = key.OpenSubKey(name)) {
                            if (child != null) AddInstallPath(result, child);
                        }
                    }
                } catch (SecurityException) { } catch (UnauthorizedAccessException) { } catch (IOException) { }
            }
            try {
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, view)) {
                    foreach (string name in root.GetSubKeyNames()) {
                        if (!name.StartsWith("hypergryphlauncher-", StringComparison.OrdinalIgnoreCase)) continue;
                        using (var command = root.OpenSubKey(name + @"\shell\open\command")) {
                            string text = command == null ? null : command.GetValue(null) as string;
                            if (string.IsNullOrWhiteSpace(text)) continue;
                            text = Environment.ExpandEnvironmentVariables(text.Trim());
                            if (text.StartsWith("\"")) {
                                int end = text.IndexOf('"', 1);
                                if (end > 1) result.Add(text.Substring(1, end - 1));
                            } else {
                                int end = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                                if (end >= 0) result.Add(text.Substring(0, end + 4));
                            }
                        }
                    }
                }
            } catch (SecurityException) { } catch (UnauthorizedAccessException) { } catch (IOException) { }
        }
        return result;
    }

    static void AddInstallPath(List<string> result, RegistryKey key)
    {
        string path = key.GetValue("install_path") as string;
        if (!string.IsNullOrWhiteSpace(path)) result.Add(path);
    }
}
