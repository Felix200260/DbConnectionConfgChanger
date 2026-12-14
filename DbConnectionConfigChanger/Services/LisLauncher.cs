using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace DbConnectionConfigChanger.Services
{
    public class LisLauncher
    {
        private const string LisProcessName = "Mic.Lis.Startup";
        private static readonly TimeSpan ProcessStartTimeout = TimeSpan.FromSeconds(5);
        private static readonly TimeSpan WindowReadyTimeout = TimeSpan.FromSeconds(20);

        public void LaunchLis(string exePath)
        {
            if (string.IsNullOrEmpty(exePath))
            {
                throw new ArgumentException("Путь к ЛИС не указан", nameof(exePath));
            }

            if (!File.Exists(exePath))
            {
                throw new FileNotFoundException($"Файл ЛИС не найден: {exePath}");
            }

            try
            {
                var existingProcesses = Process.GetProcessesByName(LisProcessName);
                foreach (var existingProcess in existingProcesses)
                {
                    try
                    {
                        existingProcess.Kill();
                        existingProcess.WaitForExit(5000);
                    }
                    catch
                    {
                    }
                }

                var startInfo = new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = Path.GetDirectoryName(exePath),
                    UseShellExecute = false,
                    CreateNoWindow = false
                };

                var startedProcess = Process.Start(startInfo);

                var process = startedProcess ?? WaitForLisProcessStart(ProcessStartTimeout);
                if (process == null)
                {
                    throw new Exception("ЛИС не запустился в течение 5 секунд. Попробуйте запустить его вручную из папки:\n" + Path.GetDirectoryName(exePath));
                }

                var windowReady = WaitForLisWindowReady(process.Id, WindowReadyTimeout);
                if (!windowReady)
                {
                    throw new Exception("ЛИС запущен, но окно входа не появилось вовремя. Подождите ещё немного или запустите ЛИС вручную из папки:\n" + Path.GetDirectoryName(exePath));
                }
            }
            catch (Exception ex)
            {
                if (ex.Message.Contains("ЛИС не запустился") || ex.Message.Contains("ЛИС запущен, но окно входа"))
                {
                    throw;
                }
                throw new Exception($"Ошибка при запуске ЛИС: {ex.Message}\n\nПопробуйте запустить вручную: {exePath}", ex);
            }
        }

        private static Process WaitForLisProcessStart(TimeSpan timeout)
        {
            var elapsed = TimeSpan.Zero;
            while (elapsed < timeout)
            {
                var runningProcesses = Process.GetProcessesByName(LisProcessName);
                if (runningProcesses.Length > 0)
                {
                    return runningProcesses[0];
                }

                Thread.Sleep(500);
                elapsed += TimeSpan.FromMilliseconds(500);
            }

            return null;
        }

        private static bool WaitForLisWindowReady(int processId, TimeSpan timeout)
        {
            var elapsed = TimeSpan.Zero;
            while (elapsed < timeout)
            {
                try
                {
                    var process = Process.GetProcessById(processId);
                    if (process.HasExited)
                    {
                        return false;
                    }
                }
                catch
                {
                    return false;
                }

                if (TryGetVisibleWindowForProcess(processId, out _))
                {
                    return true;
                }

                Thread.Sleep(500);
                elapsed += TimeSpan.FromMilliseconds(500);
            }

            return false;
        }

        private static bool TryGetVisibleWindowForProcess(int processId, out IntPtr windowHandle)
        {
            var foundHandle = IntPtr.Zero;
            EnumWindows((hWnd, _) =>
            {
                if (!IsWindowVisible(hWnd))
                {
                    return true;
                }

                GetWindowThreadProcessId(hWnd, out var windowProcessId);
                if (windowProcessId != (uint)processId)
                {
                    return true;
                }

                foundHandle = hWnd;
                return false;
            }, IntPtr.Zero);

            windowHandle = foundHandle;
            return windowHandle != IntPtr.Zero;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    }
}
