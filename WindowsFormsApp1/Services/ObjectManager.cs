using CADability;
using CADability.GeoObject;
using System;
using System.Collections.Generic;
using System.Linq;
using YourCADabilityApp.Models;
using YourPluginNamespace;

namespace YourCADabilityApp.Services
{
    public class ObjectManager
    {
        private List<CadLinkedObject> _objects = new List<CadLinkedObject>();
        private List<CircleData> _circles = new List<CircleData>();
        private readonly List<HistoryEntry> _history = new List<HistoryEntry>();
        private GeometryService _geometryService;
        private int _historyIndex = -1;
        private bool _isApplyingHistory;

        public IReadOnlyList<CadLinkedObject> Objects => _objects;
        public IReadOnlyList<CircleData> Circles => _circles;
        public IReadOnlyList<HistoryEntry> History => _history;
        public int HistoryIndex => _historyIndex;
        public bool CanUndo => _historyIndex >= 0;
        public bool CanRedo => _historyIndex < _history.Count - 1;

        public event Action ObjectsChanged;
        public event Action HistoryChanged;

        public ObjectManager(GeometryService geometryService)
        {
            _geometryService = geometryService;
        }

        public void Clear()
        {
            _objects.Clear();
            _circles.Clear();
            ClearHistory();
            ObjectsChanged?.Invoke();
        }

        public void AddPolyline(Polyline polyline)
        {
            var linked = new CadLinkedObject
            {
                Boundary = polyline,
                Label = null
            };
            linked.Geometry.Add(polyline);
            _objects.Add(linked);
        }

        public void AddCircle(CircleData circle)
        {
            _circles.Add(circle);
            var linked = new CadLinkedObject
            {
                Boundary = circle.Visual,
                Label = null
            };
            linked.Geometry.Add(circle.Visual);
            _objects.Add(linked);
        }

        public void BuildLinkedObjects(List<Polyline> polylines, List<CircleData> circles, List<DxfText> texts)
        {
            _objects.Clear();
            _circles = circles;

            var allCandidates = new List<CadLinkedObject>();

            foreach (var poly in polylines)
            {
                var linked = new CadLinkedObject
                {
                    Boundary = poly,
                    Label = null
                };
                linked.Geometry.Add(poly);
                allCandidates.Add(linked);
            }

            foreach (var circle in circles)
            {
                var linked = new CadLinkedObject
                {
                    Boundary = circle.Visual,
                    Label = null
                };
                linked.Geometry.Add(circle.Visual);
                allCandidates.Add(linked);
            }

            var numericTexts = texts
                .Where(t => t != null && _geometryService.IsNumericText(t.Text))
                .ToList();

            foreach (var text in numericTexts)
            {
                CadLinkedObject bestObject = null;
                double bestArea = double.MaxValue;

                foreach (var obj in allCandidates)
                {
                    if (obj.Boundary == null) continue;
                    if (!_geometryService.IsPointInsidePolyline(obj.Boundary, text.X, text.Y)) continue;

                    double area = _geometryService.GetPolylineArea(obj.Boundary);
                    if (area < bestArea)
                    {
                        bestArea = area;
                        bestObject = obj;
                    }
                }

                if (bestObject != null && bestObject.Label == null)
                {
                    bestObject.Label = text;
                    if (int.TryParse(text.Text, out int parsedNum))
                    {
                        bestObject.Number = parsedNum;
                    }
                }
            }

            _objects = allCandidates;
            ClearHistory();
            ObjectsChanged?.Invoke();
        }

        public void RemoveObject(CadLinkedObject obj)
        {
            RemoveObjectInternal(obj, true);
        }

        private void RemoveObjectInternal(CadLinkedObject obj, bool recordHistory)
        {
            if (obj == null) return;
            var objectIndex = _objects.IndexOf(obj);
            if (objectIndex < 0) return;

            var circleData = _circles.FirstOrDefault(c => ReferenceEquals(c.Visual, obj.Boundary));
            var circleIndex = circleData == null ? -1 : _circles.IndexOf(circleData);
            if (circleData != null)
            {
                _circles.Remove(circleData);
            }

            _objects.Remove(obj);
            Record(new DeleteHistoryEntry(this, obj, objectIndex, circleData, circleIndex), recordHistory);
            ObjectsChanged?.Invoke();
        }

        public void MoveObject(CadLinkedObject obj, GeoVector delta)
        {
            MoveObjectInternal(obj, delta, true);
        }

        private void MoveObjectInternal(CadLinkedObject obj, GeoVector delta, bool recordHistory)
        {
            if (obj == null) return;
            obj.Move(delta);

            var circleData = _circles.FirstOrDefault(c => ReferenceEquals(c.Visual, obj.Boundary));
            if (circleData != null)
                circleData.UpdateFromVisual();

            Record(new MoveHistoryEntry(this, obj, delta), recordHistory);
            ObjectsChanged?.Invoke();
        }

        public void RotateObject(CadLinkedObject obj, double angleRad, GeoPoint center)
        {
            RotateObjectInternal(obj, angleRad, center, true);
        }

        private void RotateObjectInternal(CadLinkedObject obj, double angleRad, GeoPoint center, bool recordHistory)
        {
            if (obj == null) return;
            obj.Rotate(angleRad, center);

            var circleData = _circles.FirstOrDefault(c => ReferenceEquals(c.Visual, obj.Boundary));
            if (circleData != null)
                circleData.UpdateFromVisual();

            Record(new RotateHistoryEntry(this, obj, angleRad, center), recordHistory);
            ObjectsChanged?.Invoke();
        }

        public void SwapObjects(CadLinkedObject obj1, CadLinkedObject obj2)
        {
            if (obj1 == null || obj2 == null || ReferenceEquals(obj1, obj2)) return;
            var center1 = _geometryService.GetObjectCenter(obj1);
            var center2 = _geometryService.GetObjectCenter(obj2);

            var delta1 = new GeoVector(center2.x - center1.x, center2.y - center1.y, 0);
            var delta2 = new GeoVector(center1.x - center2.x, center1.y - center2.y, 0);

            MoveObjectInternal(obj1, delta1, false);
            MoveObjectInternal(obj2, delta2, false);
            Record(new SwapHistoryEntry(this, obj1, obj2), true);
            ObjectsChanged?.Invoke();
        }

        public void Undo()
        {
            if (!CanUndo) return;
            _isApplyingHistory = true;
            try
            {
                _history[_historyIndex].Undo();
                _historyIndex--;
            }
            finally
            {
                _isApplyingHistory = false;
            }
            ObjectsChanged?.Invoke();
            HistoryChanged?.Invoke();
        }

        public void Redo()
        {
            if (!CanRedo) return;
            _isApplyingHistory = true;
            try
            {
                _historyIndex++;
                _history[_historyIndex].Redo();
            }
            finally
            {
                _isApplyingHistory = false;
            }
            ObjectsChanged?.Invoke();
            HistoryChanged?.Invoke();
        }

        public void ClearHistory()
        {
            _history.Clear();
            _historyIndex = -1;
            HistoryChanged?.Invoke();
        }

        private void Record(HistoryEntry entry, bool recordHistory)
        {
            if (_isApplyingHistory || !recordHistory || entry == null) return;

            if (_historyIndex < _history.Count - 1)
            {
                _history.RemoveRange(_historyIndex + 1, _history.Count - _historyIndex - 1);
            }

            _history.Add(entry);
            _historyIndex = _history.Count - 1;
            HistoryChanged?.Invoke();
        }

        private void InsertObject(CadLinkedObject obj, int objectIndex, CircleData circleData, int circleIndex)
        {
            if (obj == null || _objects.Contains(obj)) return;

            if (objectIndex < 0 || objectIndex > _objects.Count) _objects.Add(obj);
            else _objects.Insert(objectIndex, obj);

            if (circleData != null && !_circles.Contains(circleData))
            {
                if (circleIndex < 0 || circleIndex > _circles.Count) _circles.Add(circleData);
                else _circles.Insert(circleIndex, circleData);
            }
        }

        public abstract class HistoryEntry
        {
            public abstract string Description { get; }
            internal abstract void Undo();
            internal abstract void Redo();
        }

        private sealed class MoveHistoryEntry : HistoryEntry
        {
            private readonly ObjectManager _manager;
            private readonly CadLinkedObject _obj;
            private readonly GeoVector _delta;

            public MoveHistoryEntry(ObjectManager manager, CadLinkedObject obj, GeoVector delta)
            {
                _manager = manager;
                _obj = obj;
                _delta = delta;
            }

            public override string Description => $"Перемещение {_obj.DisplayName}";
            internal override void Undo() => _manager.MoveObjectInternal(_obj, new GeoVector(-_delta.x, -_delta.y, -_delta.z), false);
            internal override void Redo() => _manager.MoveObjectInternal(_obj, _delta, false);
        }

        private sealed class RotateHistoryEntry : HistoryEntry
        {
            private readonly ObjectManager _manager;
            private readonly CadLinkedObject _obj;
            private readonly double _angleRad;
            private readonly GeoPoint _center;

            public RotateHistoryEntry(ObjectManager manager, CadLinkedObject obj, double angleRad, GeoPoint center)
            {
                _manager = manager;
                _obj = obj;
                _angleRad = angleRad;
                _center = center;
            }

            public override string Description => $"Поворот {_obj.DisplayName}";
            internal override void Undo() => _manager.RotateObjectInternal(_obj, -_angleRad, _center, false);
            internal override void Redo() => _manager.RotateObjectInternal(_obj, _angleRad, _center, false);
        }

        private sealed class SwapHistoryEntry : HistoryEntry
        {
            private readonly ObjectManager _manager;
            private readonly CadLinkedObject _obj1;
            private readonly CadLinkedObject _obj2;

            public SwapHistoryEntry(ObjectManager manager, CadLinkedObject obj1, CadLinkedObject obj2)
            {
                _manager = manager;
                _obj1 = obj1;
                _obj2 = obj2;
            }

            public override string Description => $"Обмен {_obj1.DisplayName} и {_obj2.DisplayName}";
            internal override void Undo() => _manager.SwapObjectsWithoutHistory(_obj1, _obj2);
            internal override void Redo() => _manager.SwapObjectsWithoutHistory(_obj1, _obj2);
        }

        private sealed class DeleteHistoryEntry : HistoryEntry
        {
            private readonly ObjectManager _manager;
            private readonly CadLinkedObject _obj;
            private readonly int _objectIndex;
            private readonly CircleData _circleData;
            private readonly int _circleIndex;

            public DeleteHistoryEntry(ObjectManager manager, CadLinkedObject obj, int objectIndex, CircleData circleData, int circleIndex)
            {
                _manager = manager;
                _obj = obj;
                _objectIndex = objectIndex;
                _circleData = circleData;
                _circleIndex = circleIndex;
            }

            public override string Description => $"Удаление {_obj.DisplayName}";
            internal override void Undo() => _manager.InsertObject(_obj, _objectIndex, _circleData, _circleIndex);
            internal override void Redo() => _manager.RemoveObjectInternal(_obj, false);
        }

        private void SwapObjectsWithoutHistory(CadLinkedObject obj1, CadLinkedObject obj2)
        {
            if (obj1 == null || obj2 == null || ReferenceEquals(obj1, obj2)) return;
            var center1 = _geometryService.GetObjectCenter(obj1);
            var center2 = _geometryService.GetObjectCenter(obj2);

            MoveObjectInternal(obj1, new GeoVector(center2.x - center1.x, center2.y - center1.y, 0), false);
            MoveObjectInternal(obj2, new GeoVector(center1.x - center2.x, center1.y - center2.y, 0), false);
        }
    }
}
