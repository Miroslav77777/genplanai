using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;

namespace YourCADabilityApp.Services
{
    public sealed class IntegratedAppHost : IDisposable
    {
        public const string FrontendVirtualHost = "cad-ai-chat.local";
        public const string WebSocketUrl = "ws://localhost:8081";
        public const string BackendUrl = "http://127.0.0.1:8000";

        private readonly Action<string> _log;
        private readonly List<Process> _startedProcesses = new List<Process>();
        private string _appsRoot;

        public IntegratedAppHost(Action<string> log)
        {
            _log = log ?? (_ => { });
        }

        public void ConfigureEnvironment()
        {
            SetIfEmpty("VITE_FRONTEND_URL", GetFrontendUrl());
            SetIfEmpty("VITE_WS_ADRESS", WebSocketUrl);
            SetIfEmpty("WS_BIND_ADDRESS", "http://localhost:8081");
            SetIfEmpty("BACKEND_URL", BackendUrl);
        }

        public void Start()
        {
            _appsRoot = FindAppsRoot();
            if (string.IsNullOrEmpty(_appsRoot))
            {
                _log("Папка apps не найдена. Чат и AI-бэкенд не запущены.");
                return;
            }

            StartFormatter();
            LogFrontendBuildStatus();
        }

        public void Stop()
        {
            foreach (var process in _startedProcesses.ToArray())
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill();
                        process.WaitForExit(2000);
                    }
                }
                catch { }
                finally
                {
                    try { process.Dispose(); } catch { }
                    _startedProcesses.Remove(process);
                }
            }
        }

        public static bool IsFrontendRunning()
        {
            var indexPath = GetFrontendIndexPath();
            return !string.IsNullOrWhiteSpace(indexPath) && File.Exists(indexPath);
        }

        public static string GetFrontendUrl()
        {
            return "https://" + FrontendVirtualHost + "/index.html";
        }

        public static string GetFrontendDistPath()
        {
            var appsRoot = FindAppsRoot();
            if (string.IsNullOrWhiteSpace(appsRoot)) return null;
            return Path.Combine(appsRoot, "aichat", "dist");
        }

        public static string GetFrontendIndexPath()
        {
            var distPath = GetFrontendDistPath();
            if (string.IsNullOrWhiteSpace(distPath)) return null;
            return Path.Combine(distPath, "index.html");
        }

        public void Dispose()
        {
            Stop();
        }

        private void StartFormatter()
        {
            if (IsTcpPortOpen("127.0.0.1", 8000, 300))
            {
                _log("OllamaFormatter уже доступен на http://127.0.0.1:8000");
                return;
            }

            var formatterDir = Path.Combine(_appsRoot, "OllamaFormatter");
            if (!Directory.Exists(formatterDir))
            {
                _log("apps\\OllamaFormatter не найден.");
                return;
            }

            var sourceApp = Path.Combine(formatterDir, "main.py");
            var preferDist = string.Equals(Environment.GetEnvironmentVariable("OLLAMA_FORMATTER_USE_DIST"), "1", StringComparison.OrdinalIgnoreCase);
            if (File.Exists(sourceApp) && !preferDist)
            {
                var pythonExe = Path.Combine(formatterDir, ".venv", "Scripts", "python.exe");
                if (!File.Exists(pythonExe)) pythonExe = "python";

                StartProcess(
                    "OllamaFormatter",
                    pythonExe,
                    "-m uvicorn main:app --host 127.0.0.1 --port 8000",
                    formatterDir,
                    null);
                return;
            }

            var bundledExe = Path.Combine(formatterDir, "OllamaFormatter.exe");
            if (File.Exists(bundledExe))
            {
                StartProcess(
                    "OllamaFormatter",
                    bundledExe,
                    string.Empty,
                    formatterDir,
                    null);
                return;
            }

            var distExe = Path.Combine(formatterDir, "dist", "OllamaFormatter.exe");
            if (File.Exists(distExe))
            {
                StartProcess(
                    "OllamaFormatter",
                    distExe,
                    string.Empty,
                    Path.GetDirectoryName(distExe),
                    null);
                return;
            }

            var fallbackPythonExe = Path.Combine(formatterDir, ".venv", "Scripts", "python.exe");
            if (!File.Exists(fallbackPythonExe)) fallbackPythonExe = "python";

            StartProcess(
                "OllamaFormatter",
                fallbackPythonExe,
                "-m uvicorn main:app --host 127.0.0.1 --port 8000",
                formatterDir,
                null);
        }

        private void LogFrontendBuildStatus()
        {
            var indexPath = GetFrontendIndexPath();
            if (!string.IsNullOrWhiteSpace(indexPath) && File.Exists(indexPath))
            {
                _log("AI Chat открыт из build: " + indexPath);
                return;
            }

            var frontendDir = Path.Combine(_appsRoot, "aichat");
            if (!Directory.Exists(frontendDir))
            {
                _log("apps\\aichat не найден.");
                return;
            }

            _log("AI Chat build не найден. Выполните: npm run build в apps\\aichat.");
        }

        private void StartProcess(string name, string fileName, string arguments, string workingDirectory, IDictionary<string, string> environment)
        {
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                if (environment != null)
                {
                    foreach (var pair in environment)
                    {
                        info.EnvironmentVariables[pair.Key] = pair.Value;
                    }
                }

                var process = new Process { StartInfo = info, EnableRaisingEvents = true };
                process.OutputDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) _log($"{name}: {e.Data}"); };
                process.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) _log($"{name}: {e.Data}"); };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                _startedProcesses.Add(process);
                _log($"{name} запущен.");
            }
            catch (Exception ex)
            {
                _log($"Не удалось запустить {name}: {ex.Message}");
            }
        }

        private static void SetIfEmpty(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)))
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }

        private static bool IsTcpPortOpen(string host, int port, int timeoutMs)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var result = client.BeginConnect(host, port, null, null);
                    var success = result.AsyncWaitHandle.WaitOne(timeoutMs);
                    if (!success) return false;
                    client.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string FindAppsRoot()
        {
            var candidates = new[]
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Environment.CurrentDirectory,
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..")),
                Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", ".."))
            };

            foreach (var candidate in candidates)
            {
                try
                {
                    var apps = Path.Combine(candidate, "apps");
                    var sourceFormatter = Path.Combine(apps, "OllamaFormatter", "main.py");
                    if (Directory.Exists(apps) && File.Exists(sourceFormatter)) return apps;
                }
                catch { }
            }

            foreach (var candidate in candidates)
            {
                try
                {
                    var apps = Path.Combine(candidate, "apps");
                    if (Directory.Exists(apps)) return apps;
                }
                catch { }
            }

            return null;
        }
    }
}
