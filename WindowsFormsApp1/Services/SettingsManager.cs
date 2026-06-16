using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using YourCADabilityApp.Models;

namespace YourCADabilityApp.Services
{
    public class SettingsManager
    {
        private static SettingsManager _instance;
        public static SettingsManager Instance => _instance ?? (_instance = new SettingsManager());

        public AppSettings CurrentSettings { get; private set; }

        private SettingsManager()
        {
            CurrentSettings = new AppSettings();
            LoadFromEnv();
        }

        public void SaveOllamaModel(string modelName)
        {
            CurrentSettings.OllamaModelName = modelName;
            UpdateEnvFile("OLLAMA_MODEL", modelName);
            NotifyPythonBackend(modelName);
        }

        private async void NotifyPythonBackend(string modelName)
        {
            try
            {
                using (var client = new System.Net.Http.HttpClient())
                {
                    var json = $"{{\"model\": \"{modelName}\"}}";
                    var content = new System.Net.Http.StringContent(json, System.Text.Encoding.UTF8, "application/json");
                    await client.PostAsync("http://127.0.0.1:8000/set_model", content);
                }
            }
            catch { }
        }

        public bool LoadDistanceMatrixCsv(string filePath, out string error)
        {
            error = string.Empty;
            try
            {
                var lines = File.ReadAllLines(filePath);
                if (lines.Length == 0)
                {
                    error = "Файл пуст";
                    return false;
                }

                char delimiter = ';';
                if (lines.Any(l => l.Contains(";"))) delimiter = ';';
                else if (lines.Any(l => l.Contains("\t"))) delimiter = '\t';
                else if (lines.Any(l => l.Contains(","))) delimiter = ',';

                List<float[]> rows = new List<float[]>();
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = line.Split(new[] { delimiter }, StringSplitOptions.RemoveEmptyEntries);
                    var row = new float[parts.Length];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        var cleaned = parts[i].Trim().Replace("\"", "").Replace(',', '.');
                        
                        if (string.IsNullOrWhiteSpace(cleaned))
                        {
                            row[i] = 0f;
                        }
                        else if (float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
                        {
                            row[i] = val;
                        }
                        else
                        {
                            error = $"Неверный формат числа: {parts[i]}";
                            return false;
                        }
                    }
                    rows.Add(row);
                }

                if (rows.Count > 0)
                {
                    int cols = rows[0].Length;
                    float[,] matrix = new float[rows.Count, cols];
                    List<string> normalizedLines = new List<string>();

                    for (int i = 0; i < rows.Count; i++)
                    {
                        var normalizedRow = new List<string>();
                        for (int j = 0; j < Math.Min(cols, rows[i].Length); j++)
                        {
                            matrix[i, j] = rows[i][j];
                            normalizedRow.Add(matrix[i, j].ToString("0.###", CultureInfo.InvariantCulture));
                        }
                        normalizedLines.Add(string.Join(";", normalizedRow));
                    }
                    CurrentSettings.DistanceMatrix = matrix;
                    CurrentSettings.LastCsvPath = filePath;

                    try
                    {
                        File.WriteAllLines(filePath, normalizedLines);
                    }
                    catch { }

                    return true;
                }
                
                error = "Не удалось прочитать данные";
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private void LoadFromEnv()
        {
            try
            {
                var envFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".env");
                if (File.Exists(envFile))
                {
                    var lines = File.ReadAllLines(envFile);
                    foreach (var line in lines)
                    {
                        if (line.StartsWith("OLLAMA_MODEL="))
                        {
                            CurrentSettings.OllamaModelName = line.Substring("OLLAMA_MODEL=".Length).Trim();
                        }
                    }
                }
            }
            catch { }
        }

        private void UpdateEnvFile(string key, string value)
        {
            try
            {
                var envFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".env");
                List<string> lines = new List<string>();
                bool found = false;

                if (File.Exists(envFile))
                {
                    lines = File.ReadAllLines(envFile).ToList();
                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (lines[i].StartsWith($"{key}="))
                        {
                            lines[i] = $"{key}={value}";
                            found = true;
                            break;
                        }
                    }
                }

                if (!found)
                {
                    lines.Add($"{key}={value}");
                }

                File.WriteAllLines(envFile, lines);
                Environment.SetEnvironmentVariable(key, value);
            }
            catch { }
        }
    }
}
