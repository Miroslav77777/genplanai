using CADability;
using CADability.GeoObject;
using System;
using System.Collections.Generic;
using System.Linq;
using YourCADabilityApp;
using YourCADabilityApp.Models;

namespace YourPluginNamespace
{
    public sealed class CadObjectService
    {
        private readonly CADability.IView _view;
        private readonly List<CadLinkedObject> _objects = new List<CadLinkedObject>();
        private CadLinkedObject _selectedObject;

        public IReadOnlyList<CadLinkedObject> Objects => _objects;
        public CadLinkedObject SelectedObject => _selectedObject;
        public bool HasSelection => _selectedObject != null;

        public event Action<SelectedInfo> SelectionChanged;
        public event Action<string> Log;

        public CadObjectService(CADability.IView view)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
        }

        public void SetObjects(IEnumerable<CADability.GeoObject.Polyline> polylines, IEnumerable<DxfText> texts)
        {
            _objects.Clear();
            _selectedObject = null;

            var polyList = polylines?.Where(p => p != null).ToList() ?? new List<CADability.GeoObject.Polyline>();
            var textList = texts?.Where(t => t != null).ToList() ?? new List<DxfText>();
            var usedTexts = new HashSet<DxfText>();

            foreach (var poly in polyList)
            {
                var linked = new CadLinkedObject
                {
                    Boundary = poly
                };
                linked.Geometry.Add(poly);

                var innerNumericText = textList
                    .Where(t => !usedTexts.Contains(t))
                    .Where(t => GeometryHelper.IsNumericText(t.Text))
                    .FirstOrDefault(t => GeometryHelper.IsPointInsidePolyline(poly, t.X, t.Y));

                if (innerNumericText != null)
                {
                    linked.Label = innerNumericText;
                    usedTexts.Add(innerNumericText);
                }

                _objects.Add(linked);
            }

            RaiseSelectionChanged(SelectedInfo.None);
            RaiseLog($"✓ Сформировано объектов: {_objects.Count}, связанных текстов: {usedTexts.Count}");
        }

        public void ClearSelection()
        {
            _selectedObject = null;
            RaiseSelectionChanged(SelectedInfo.None);
            RaiseLog("Выбор сброшен");
            RefreshView();
        }

        public void PickObjectByPoint(GeoPoint worldPoint, double threshold)
        {
            try
            {
                CadLinkedObject closest = null;
                double minDist = double.MaxValue;

                foreach (var obj in _objects)
                {
                    if (obj.Boundary == null) continue;

                    double dist = GeometryHelper.DistanceToPolyline(worldPoint, obj.Boundary);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        closest = obj;
                    }

                    if (obj.Label != null)
                    {
                        double tx = obj.Label.X;
                        double ty = obj.Label.Y;
                        double textDist = Math.Sqrt(
                            (worldPoint.x - tx) * (worldPoint.x - tx) +
                            (worldPoint.y - ty) * (worldPoint.y - ty));

                        if (textDist < minDist)
                        {
                            minDist = textDist;
                            closest = obj;
                        }
                    }
                }

                if (closest != null && minDist <= threshold)
                {
                    _selectedObject = closest;
                    RaiseSelectionChanged(BuildSelectedInfoSafe(closest));
                    RaiseLog($"✓ Выбран объект: {closest.DisplayName}");
                    RefreshView();
                }
                else
                {
                    RaiseLog("Объект не найден в точке выбора");
                }
            }
            catch (Exception ex)
            {
                RaiseLog($"✗ Ошибка выбора: {ex.Message}");
            }
        }

        public void PickObject()
        {
            RaiseLog("Используйте выбор по точке: PickObjectByPoint(...)");
        }

        public void MoveSelected(GeoVector delta)
        {
            if (!HasSelection)
                throw new InvalidOperationException("Сначала выберите объект.");

            try
            {
                _selectedObject.Move(delta);
                RefreshView();
                RaiseLog($"✓ Перемещение выполнено: ({delta.x:F2}, {delta.y:F2})");
            }
            catch (Exception ex)
            {
                RaiseLog($"✗ Ошибка перемещения: {ex.Message}");
                throw;
            }
        }

        public void RotateSelected(double angleRad)
        {
            if (!HasSelection)
                throw new InvalidOperationException("Сначала выберите объект.");

            try
            {
                var center = _selectedObject.GetCenter();
                _selectedObject.Rotate(angleRad, center);
                RefreshView();
                RaiseLog($"✓ Поворот выполнен на {angleRad * 180.0 / Math.PI:F1}°");
            }
            catch (Exception ex)
            {
                RaiseLog($"✗ Ошибка поворота: {ex.Message}");
                throw;
            }
        }

        public void DeleteSelected()
        {
            if (!HasSelection)
                throw new InvalidOperationException("Сначала выберите объект.");

            try
            {
                _objects.Remove(_selectedObject);
                _selectedObject = null;
                RefreshView();
                RaiseSelectionChanged(SelectedInfo.None);
                RaiseLog("✓ Объект удалён");
            }
            catch (Exception ex)
            {
                RaiseLog($"✗ Ошибка удаления: {ex.Message}");
                throw;
            }
        }

        public void SwapWithSecond()
        {
            if (!HasSelection)
                throw new InvalidOperationException("Сначала выберите первый объект.");

            try
            {
                var secondObject = _objects.FirstOrDefault(o => !ReferenceEquals(o, _selectedObject));
                if (secondObject == null)
                {
                    RaiseLog("Не найден второй объект для обмена");
                    return;
                }

                var center1 = _selectedObject.GetCenter();
                var center2 = secondObject.GetCenter();

                var delta1 = new GeoVector(center2.x - center1.x, center2.y - center1.y, 0);
                var delta2 = new GeoVector(center1.x - center2.x, center1.y - center2.y, 0);

                _selectedObject.Move(delta1);
                secondObject.Move(delta2);

                RefreshView();
                RaiseLog("✓ Объекты поменяны местами");
            }
            catch (Exception ex)
            {
                RaiseLog($"✗ Ошибка обмена: {ex.Message}");
                throw;
            }
        }

        public IEnumerable<DxfText> GetAllTexts()
        {
            return _objects
                .Where(o => o.Label != null)
                .Select(o => o.Label);
        }

        public IEnumerable<CADability.GeoObject.Polyline> GetAllPolylines()
        {
            return _objects
                .Where(o => o.Boundary != null)
                .Select(o => o.Boundary);
        }

        private SelectedInfo BuildSelectedInfoSafe(CadLinkedObject obj)
        {
            if (obj == null) return SelectedInfo.None;

            try
            {
                string typeName = obj.HasLabel
                    ? $"LinkedObject[{obj.Label.Text}]"
                    : "LinkedObject";

                return new SelectedInfo(typeName, obj.Id);
            }
            catch
            {
                return new SelectedInfo("LinkedObject", "unknown");
            }
        }

        private void RefreshView()
        {
            try
            {
                var method = _view.GetType().GetMethod("Invalidate", Type.EmptyTypes);
                if (method != null)
                {
                    method.Invoke(_view, null);
                    return;
                }
            }
            catch { }

            try
            {
                var method = _view.GetType().GetMethod("Invalidate", new[] { typeof(int), typeof(System.Drawing.Rectangle) });
                if (method != null)
                {
                    method.Invoke(_view, new object[] { 0, new System.Drawing.Rectangle(0, 0, 2000, 2000) });
                }
            }
            catch { }
        }

        private void RaiseSelectionChanged(SelectedInfo info)
        {
            SelectionChanged?.Invoke(info);
        }

        private void RaiseLog(string text)
        {
            Log?.Invoke(text);
            System.Diagnostics.Debug.WriteLine($"[CadObjectService] {text}");
        }
    }

    public struct SelectedInfo
    {
        public static readonly SelectedInfo None = new SelectedInfo("(нет)", null);

        public readonly string TypeName;
        public readonly string Id;

        public bool HasValue => Id != null;

        public SelectedInfo(string typeName, string id)
        {
            TypeName = typeName ?? "Unknown";
            Id = id;
        }

        public override string ToString()
        {
            return HasValue ? $"{TypeName} ({Id})" : "(нет)";
        }
    }
}