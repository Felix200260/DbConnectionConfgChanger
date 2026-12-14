using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using DbConnectionConfigChanger.Models;

namespace DbConnectionConfigChanger.Services
{
    public class LisFinder
    {
        private const string LisExeName = "Mic.Lis.Startup.exe";
        private const string ConfigFileName = "DbConnection.config";
        private static string _cachedLisPath;

        public LisInstallationInfo FindLis()
        {
            if (!string.IsNullOrEmpty(_cachedLisPath) && File.Exists(_cachedLisPath))
            {
                return CreateInstallationInfo(_cachedLisPath);
            }

            var result = FindByRunningProcess() 
                      ?? FindByStandardPaths() 
                      ?? FindByRegistry() 
                      ?? FindByDiskSearch();

            if (result != null)
            {
                _cachedLisPath = result.LisExePath;
            }

            return result;
        }

        private LisInstallationInfo FindByRunningProcess()
        {
            try
            {
                var process = Process.GetProcesses()
                    .FirstOrDefault(p => p.ProcessName.Equals("Mic.Lis.Startup", StringComparison.OrdinalIgnoreCase));

                if (process != null)
                {
                    var exePath = process.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                    {
                        return CreateInstallationInfo(exePath);
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private LisInstallationInfo FindByStandardPaths()
        {
            var standardPaths = new[]
            {
                @"C:\MedInfoCenter\LIS",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "MedInfoCenter", "LIS"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "MedInfoCenter", "LIS"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MedInfoCenter", "LIS")
            };

            foreach (var path in standardPaths)
            {
                var exePath = Path.Combine(path, LisExeName);
                if (File.Exists(exePath))
                {
                    return CreateInstallationInfo(exePath);
                }
            }

            return null;
        }

        private LisInstallationInfo FindByRegistry()
        {
            try
            {
                var registryKeys = new[]
                {
                    Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
                    Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
                };

                foreach (var key in registryKeys)
                {
                    if (key == null) continue;

                    foreach (var subKeyName in key.GetSubKeyNames())
                    {
                        using (var subKey = key.OpenSubKey(subKeyName))
                        {
                            var installLocation = subKey?.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(installLocation))
                            {
                                var exePath = Path.Combine(installLocation, LisExeName);
                                if (File.Exists(exePath))
                                {
                                    return CreateInstallationInfo(exePath);
                                }

                                var lisSubPath = Path.Combine(installLocation, "LIS", LisExeName);
                                if (File.Exists(lisSubPath))
                                {
                                    return CreateInstallationInfo(lisSubPath);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private LisInstallationInfo FindByDiskSearch()
        {
            try
            {
                var drives = DriveInfo.GetDrives()
                    .Where(d => d.IsReady && d.DriveType == DriveType.Fixed)
                    .Take(3)
                    .ToList();

                foreach (var drive in drives)
                {
                    try
                    {
                        var commonPaths = new[]
                        {
                            Path.Combine(drive.RootDirectory.FullName, "Program Files", "MedInfoCenter", "LIS"),
                            Path.Combine(drive.RootDirectory.FullName, "Program Files (x86)", "MedInfoCenter", "LIS"),
                            Path.Combine(drive.RootDirectory.FullName, "MedInfoCenter", "LIS"),
                            Path.Combine(drive.RootDirectory.FullName, "Users")
                        };

                        foreach (var path in commonPaths)
                        {
                            if (Directory.Exists(path))
                            {
                                var result = SearchInDirectory(path);
                                if (result != null)
                                {
                                    return result;
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private LisInstallationInfo SearchInDirectory(string directory, int maxDepth = 3, int currentDepth = 0)
        {
            if (currentDepth >= maxDepth)
                return null;

            try
            {
                var files = Directory.GetFiles(directory, LisExeName, SearchOption.TopDirectoryOnly);
                if (files.Length > 0)
                {
                    return CreateInstallationInfo(files[0]);
                }

                if (currentDepth < maxDepth - 1)
                {
                    var subdirs = Directory.GetDirectories(directory);
                    foreach (var subdir in subdirs)
                    {
                        try
                        {
                            var result = SearchInDirectory(subdir, maxDepth, currentDepth + 1);
                            if (result != null)
                            {
                                return result;
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private LisInstallationInfo CreateInstallationInfo(string exePath)
        {
            var directory = Path.GetDirectoryName(exePath);
            var configPath = Path.Combine(directory, ConfigFileName);

            if (!File.Exists(configPath))
            {
                var parentConfigPath = Path.Combine(Directory.GetParent(directory)?.FullName ?? "", ConfigFileName);
                if (File.Exists(parentConfigPath))
                {
                    configPath = parentConfigPath;
                }
            }

            return new LisInstallationInfo
            {
                LisExePath = exePath,
                LisDirectory = directory,
                ConfigFilePath = configPath
            };
        }
    }
}
