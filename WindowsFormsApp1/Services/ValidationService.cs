using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CADability.GeoObject;
using YourCADabilityApp.Models;
using YourPluginNamespace;

namespace YourCADabilityApp.Services
{
    public class ValidationResult
    {
        public bool HasErrors { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
        public List<string> Warnings { get; set; } = new List<string>();

        public string GetFullMessage()
        {
            var message = "";
            if (Errors.Any()) message += "❌ НАРУШЕНИЯ:\n" + string.Join("\n", Errors) + "\n\n";
            if (Warnings.Any()) message += "⚠️ ПРЕДУПРЕЖДЕНИЯ:\n" + string.Join("\n", Warnings);
            return message;
        }

        public bool ShouldContinue()
        {
            if (!HasErrors) return true;
            var result = MessageBox.Show(GetFullMessage() + "\n\nПродолжить несмотря на нарушения?", "Обнаружены нарушения", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            return result == DialogResult.Yes;
        }
    }

    public class ValidationService
    {
        private readonly GeometryService _geometryService;

        public ValidationService(GeometryService geometryService)
        {
            _geometryService = geometryService;
        }

        public ValidationResult ValidateAll(IReadOnlyList<CadLinkedObject> objects)
        {
            var result = new ValidationResult();
            var matrix = SettingsManager.Instance.CurrentSettings.DistanceMatrix;

            for (int i = 0; i < objects.Count; i++)
            {
                for (int j = i + 1; j < objects.Count; j++)
                {
                    var obj1 = objects[i];
                    var obj2 = objects[j];

                    // Игнорируем фоновые объекты без номеров
                    if (!obj1.HasLabel || !obj2.HasLabel) continue;

                    if (ObjectsIntersect(obj1, obj2))
                    {
                        result.Errors.Add($"Объекты {obj1.DisplayName} и {obj2.DisplayName} пересекаются");
                        result.HasErrors = true;
                    }

                    if (matrix != null)
                    {
                        int n1 = obj1.Number;
                        int n2 = obj2.Number;

                        if (n1 >= 0 && n2 >= 0 && n1 < matrix.GetLength(0) && n2 < matrix.GetLength(1))
                        {
                            float required = matrix[n1, n2];
                            if (required > 0)
                            {
                                double actual = CalculateDistance(obj1, obj2);
                                if (actual < required - 0.01)
                                {
                                    result.Errors.Add($"Нормативное расстояние между {obj1.DisplayName} и {obj2.DisplayName}: " +
                                                      $"требуется {required:F2}, фактическое {actual:F2}");
                                    result.HasErrors = true;
                                }
                                else if (actual < required + 2.0)
                                {
                                    result.Warnings.Add($"Расстояние между {obj1.DisplayName} и {obj2.DisplayName} близко к минимальному: {actual:F2} / {required:F2}");
                                }
                            }
                        }
                    }
                }
            }

            return result;
        }

        private bool ObjectsIntersect(CadLinkedObject obj1, CadLinkedObject obj2)
        {
            var rect1 = obj1.GetExtent();
            var rect2 = obj2.GetExtent();
            
            bool overlapX = Math.Max(0, Math.Min(rect1.Right, rect2.Right) - Math.Max(rect1.Left, rect2.Left)) > 0;
            bool overlapY = Math.Max(0, Math.Min(rect1.Top, rect2.Top) - Math.Max(rect1.Bottom, rect2.Bottom)) > 0;
            
            if (!overlapX || !overlapY) return false;

            if (obj1.Boundary != null && obj2.Boundary != null)
            {
                for(int i = 0; i < obj1.Boundary.PointCount; i++)
                {
                    var pt = obj1.Boundary.GetPoint(i);
                    if (_geometryService.IsPointInsidePolyline(obj2.Boundary, pt.x, pt.y)) return true;
                }
                for(int i = 0; i < obj2.Boundary.PointCount; i++)
                {
                    var pt = obj2.Boundary.GetPoint(i);
                    if (_geometryService.IsPointInsidePolyline(obj1.Boundary, pt.x, pt.y)) return true;
                }
            }
            
            return true;
        }

        private double CalculateDistance(CadLinkedObject obj1, CadLinkedObject obj2)
        {
            double minDistance = double.MaxValue;
            if (obj1.Boundary != null && obj2.Boundary != null)
            {
                for (int i = 0; i < obj1.Boundary.PointCount; i++)
                {
                    var pt1 = obj1.Boundary.GetPoint(i);
                    double dist = _geometryService.DistanceToPolyline(pt1, obj2.Boundary);
                    if (dist < minDistance) minDistance = dist;
                }
                return minDistance;
            }
            else
            {
                var c1 = _geometryService.GetObjectCenter(obj1);
                var c2 = _geometryService.GetObjectCenter(obj2);
                return Math.Sqrt(Math.Pow(c1.x - c2.x, 2) + Math.Pow(c1.y - c2.y, 2));
            }
        }
    }
}
