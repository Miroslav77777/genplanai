using System.Collections.Generic;

namespace YourCADabilityApp.Models
{
    public class AppSettings
    {
        public string OllamaModelName { get; set; } = "llama3";
        // Матрица нормативных расстояний, где индекс массива - это индекс объекта
        public float[,] DistanceMatrix { get; set; }
        // Путь к последнему загруженному CSV
        public string LastCsvPath { get; set; }
    }
}
