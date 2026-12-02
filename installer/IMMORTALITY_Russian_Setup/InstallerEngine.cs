using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ImmortalityRussianSetup
{
    public sealed class InstallProgress
    {
        public double Percent { get; set; }
        public string Status { get; set; }
    }

    public static class InstallerEngine
    {
        private const string GameExe = "Immortality.exe";
        private const string DataDir = "Immortality_Data";
        private const string ResourceFile = "resources.assets";
        private const string BackupFile = "resources.assets.original";
        private const string PluginFolder = @"BepInEx\plugins\ImmortalityRussianVoice";
        private const string BepInExZipName = "BepInEx_win_x64_5.4.23.2.zip";

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            path = path.Trim().Trim('"');
            try { return Path.GetFullPath(path).TrimEnd('\\', '/'); }
            catch { return path; }
        }

        public static bool IsValidGamePath(string path)
        {
            path = NormalizePath(path);
            if (string.IsNullOrEmpty(path)) return false;
            return File.Exists(Path.Combine(path, GameExe))
                && Directory.Exists(Path.Combine(path, DataDir))
                && File.Exists(Path.Combine(path, DataDir, ResourceFile));
        }

        public static bool IsGameRunning()
        {
            return Process.GetProcessesByName("Immortality").Length > 0;
        }

        public static bool IsInstalled(string path)
        {
            path = NormalizePath(path);
            if (!IsValidGamePath(path)) return false;
            return File.Exists(Path.Combine(path, DataDir, BackupFile))
                && Directory.Exists(Path.Combine(path, PluginFolder));
        }

        public static string DetectGamePath()
        {
            var candidates = new List<string>();

            // GOG
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                candidates.Add(RegValue(RegistryHive.CurrentUser, view, @"Software\GOG.com\Games\2070887279", "path"));
                candidates.Add(RegValue(RegistryHive.CurrentUser, view, @"Software\GOG.com\Games\2070887279", "gamepath"));
                candidates.Add(RegValue(RegistryHive.LocalMachine, view, @"SOFTWARE\GOG.com\Games\2070887279", "path"));
                candidates.Add(RegValue(RegistryHive.LocalMachine, view, @"SOFTWARE\WOW6432Node\GOG.com\Games\2070887279", "path"));
            }

            // Uninstall entries
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                        using (var uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                        {
                            if (uninstall == null) continue;
                            foreach (var subName in uninstall.GetSubKeyNames())
                            {
                                using (var sub = uninstall.OpenSubKey(subName))
                                {
                                    var display = sub?.GetValue("DisplayName") as string;
                                    if (display != null && display.IndexOf("IMMORTALITY", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        candidates.Add(sub.GetValue("InstallLocation") as string);
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }

            // Steam
            var steamPath = RegValue(RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Valve\Steam", "SteamPath");
            if (!string.IsNullOrEmpty(steamPath))
            {
                steamPath = steamPath.Replace('/', '\\');
                candidates.Add(Path.Combine(steamPath, @"steamapps\common\IMMORTALITY"));
                var vdf = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        {
                            var lib = m.Groups[1].Value.Replace("\\\\", "\\").Replace('/', '\\');
                            candidates.Add(Path.Combine(lib, @"steamapps\common\IMMORTALITY"));
                        }
                    }
                    catch { }
                }
            }

            // Common locations on all fixed drives
            try
            {
                foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed))
                {
                    var root = drive.RootDirectory.FullName;
                    candidates.Add(Path.Combine(root, "Games", "IMMORTALITY"));
                    candidates.Add(Path.Combine(root, "Games", "Immortality"));
                    candidates.Add(Path.Combine(root, "IMMORTALITY"));
                    candidates.Add(Path.Combine(root, "Immortality"));
                    candidates.Add(Path.Combine(root, @"Program Files (x86)\GOG Galaxy\Games\IMMORTALITY"));
                    candidates.Add(Path.Combine(root, @"Program Files\GOG Galaxy\Games\IMMORTALITY"));
                    candidates.Add(Path.Combine(root, @"Program Files (x86)\Steam\steamapps\common\IMMORTALITY"));
                    candidates.Add(Path.Combine(root, @"Program Files\Steam\steamapps\common\IMMORTALITY"));
                }
            }
            catch { }

            // The installer itself may be in the game folder
            candidates.Add(AppDomain.CurrentDomain.BaseDirectory);

            foreach (var candidate in candidates.Where(c => !string.IsNullOrWhiteSpace(c)))
            {
                var normalized = NormalizePath(candidate);
                if (IsValidGamePath(normalized)) return normalized;
            }
            return string.Empty;
        }

        public static void Install(string gameDir, bool installVoice, bool setLanguage, IProgress<InstallProgress> progress)
        {
            gameDir = NormalizePath(gameDir);
            if (!IsValidGamePath(gameDir)) throw new InvalidOperationException("Не найден Immortality.exe. Укажите папку с игрой.");
            if (IsGameRunning()) throw new InvalidOperationException("Игра запущена. Закройте её и повторите установку.");

            var tempRoot = Path.Combine(Path.GetTempPath(), "IMMORTALITY_RU_Setup", Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempRoot);
                Report(progress, 1, "Распаковка файлов мода...");
                ExtractPayload(tempRoot, p => Report(progress, 1 + p * 11, "Распаковка файлов мода..."));

                var textSource = Path.Combine(tempRoot, "files", "resources.assets.russian");
                var bepZip = Path.Combine(tempRoot, "third_party", BepInExZipName);
                var pluginSource = Path.Combine(tempRoot, "plugin");
                var voiceSource = Path.Combine(tempRoot, "voice");
                if (!File.Exists(textSource)) throw new InvalidOperationException("В установщике повреждён файл перевода.");
                if (!File.Exists(bepZip)) throw new InvalidOperationException("В установщике повреждён BepInEx.");

                Report(progress, 14, "Резервная копия оригинального файла...");
                var dataDir = Path.Combine(gameDir, DataDir);
                var resourcePath = Path.Combine(dataDir, ResourceFile);
                var backupPath = Path.Combine(dataDir, BackupFile);
                if (!File.Exists(backupPath))
                {
                    File.Copy(resourcePath, backupPath, false);
                }

                Report(progress, 18, "Установка русского текста...");
                File.Copy(textSource, resourcePath, true);

                Report(progress, 22, "Установка BepInEx...");
                if (!Directory.Exists(Path.Combine(gameDir, "BepInEx")) || !File.Exists(Path.Combine(gameDir, "winhttp.dll")))
                {
                    ExtractZip(bepZip, gameDir, p => Report(progress, 22 + p * 3, "Установка BepInEx..."));
                }

                Report(progress, 26, "Установка плагина озвучки...");
                var pluginDir = Path.Combine(gameDir, PluginFolder);
                var voiceDir = Path.Combine(pluginDir, "voice");
                Directory.CreateDirectory(pluginDir);
                Directory.CreateDirectory(voiceDir);
                foreach (var dll in Directory.GetFiles(pluginSource, "*.dll"))
                {
                    File.Copy(dll, Path.Combine(pluginDir, Path.GetFileName(dll)), true);
                }

                if (installVoice)
                {
                    var voiceZips = Directory.GetFiles(voiceSource, "*.zip");
                    long totalEntries = 0;
                    foreach (var zip in voiceZips)
                    {
                        using (var archive = ZipFile.OpenRead(zip))
                            totalEntries += archive.Entries.Count;
                    }
                    if (totalEntries == 0) throw new InvalidOperationException("В установщике нет голосовых файлов.");

                    Report(progress, 30, "Распаковка озвучки...");
                    long done = 0;
                    foreach (var zip in voiceZips)
                    {
                        using (var archive = ZipFile.OpenRead(zip))
                        {
                            foreach (var entry in archive.Entries)
                            {
                                var target = SafeCombine(voiceDir, entry.FullName);
                                if (string.IsNullOrEmpty(entry.Name))
                                {
                                    Directory.CreateDirectory(target);
                                }
                                else
                                {
                                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                                    entry.ExtractToFile(target, true);
                                }
                                done++;
                                if (done % 50 == 0 || done == totalEntries)
                                    Report(progress, 30 + 65.0 * done / totalEntries, $"Распаковка озвучки... {done:N0} / {totalEntries:N0}");
                            }
                        }
                    }
                }
                else
                {
                    Report(progress, 95, "Озвучка пропущена.");
                }

                if (setLanguage)
                {
                    Report(progress, 97, "Включение русского языка...");
                    TrySetLanguage();
                }

                Report(progress, 100, "Готово!");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        public static void Uninstall(string gameDir, IProgress<InstallProgress> progress)
        {
            gameDir = NormalizePath(gameDir);
            if (!IsValidGamePath(gameDir)) throw new InvalidOperationException("Не найден Immortality.exe. Укажите папку с игрой.");
            if (IsGameRunning()) throw new InvalidOperationException("Игра запущена. Закройте её и повторите.");

            Report(progress, 10, "Восстановление оригинального файла...");
            var dataDir = Path.Combine(gameDir, DataDir);
            var resourcePath = Path.Combine(dataDir, ResourceFile);
            var backupPath = Path.Combine(dataDir, BackupFile);
            if (File.Exists(backupPath))
            {
                File.Copy(backupPath, resourcePath, true);
            }
            else
            {
                throw new InvalidOperationException("Резервная копия resources.assets.original не найдена.");
            }

            Report(progress, 70, "Удаление плагина и озвучки...");
            var pluginDir = Path.Combine(gameDir, PluginFolder);
            if (Directory.Exists(pluginDir)) Directory.Delete(pluginDir, true);

            Report(progress, 100, "Перевод удалён.");
        }

        private static void Report(IProgress<InstallProgress> progress, double percent, string status)
        {
            if (progress == null) return;
            progress.Report(new InstallProgress
            {
                Percent = Math.Max(0, Math.Min(100, percent)),
                Status = status
            });
        }

        private static string RegValue(RegistryHive hive, RegistryView view, string path, string name)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var key = baseKey.OpenSubKey(path))
                    return key?.GetValue(name) as string;
            }
            catch { return null; }
        }

        private static void ExtractPayload(string destination, Action<double> onProgress)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (stream == null) throw new InvalidOperationException("В установщике отсутствуют файлы мода.");
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    int total = archive.Entries.Count;
                    int i = 0;
                    foreach (var entry in archive.Entries)
                    {
                        var target = SafeCombine(destination, entry.FullName);
                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            Directory.CreateDirectory(target);
                        }
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(target));
                            entry.ExtractToFile(target, true);
                        }
                        i++;
                        if (i % 2 == 0 || i == total) onProgress?.Invoke((double)i / Math.Max(1, total));
                    }
                }
            }
        }

        private static void ExtractZip(string zipPath, string destination, Action<double> onProgress)
        {
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                int total = archive.Entries.Count;
                int i = 0;
                foreach (var entry in archive.Entries)
                {
                    var target = SafeCombine(destination, entry.FullName);
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(target);
                    }
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        entry.ExtractToFile(target, true);
                    }
                    i++;
                    if (i % 5 == 0 || i == total) onProgress?.Invoke((double)i / Math.Max(1, total));
                }
            }
        }

        private static string SafeCombine(string root, string relative)
        {
            var fullRoot = Path.GetFullPath(root);
            var target = Path.GetFullPath(Path.Combine(fullRoot, relative));
            if (!target.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Некорректный путь в архиве.");
            return target;
        }

        private static void TrySetLanguage()
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Half Mermaid Productions\Immortality"))
                {
                    if (key == null) return;
                    var name = key.GetValueNames()
                        .FirstOrDefault(n => n.StartsWith("SetLanguage_", StringComparison.OrdinalIgnoreCase))
                        ?? "SetLanguage_h2594521845";
                    key.SetValue(name, Encoding.ASCII.GetBytes("Swedish\0"), RegistryValueKind.Binary);
                }
            }
            catch { }
        }
    }
}
