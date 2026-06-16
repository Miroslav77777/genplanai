using CADability;
using CADability.GeoObject;
using System;
using System.Collections.Generic;
using System.Linq;
using YourCADabilityApp;
using YourCADabilityApp.Models;

namespace YourPluginNamespace
{
    public sealed class CadLinkedObject
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Порядковый номер или числовой ID для матрицы расстояний
        /// </summary>
        public int Number { get; set; } = -1;

        /// <summary>
        /// Внешний контур объекта
        /// </summary>
        public CADability.GeoObject.Polyline Boundary { get; set; }

        /// <summary>
        /// Текст внутри контура, если найден
        /// </summary>
        public DxfText Label { get; set; }

        /// <summary>
        /// Все геометрические объекты, если нужно расширять дальше
        /// </summary>
        public List<IGeoObject> Geometry { get; } = new List<IGeoObject>();

        public bool HasLabel => Label != null;

        public string DisplayName
        {
            get
            {
                if (Label != null && !string.IsNullOrWhiteSpace(Label.Text))
                    return $"Group [{Label.Text}]";
                return "Group";
            }
        }

        public void Move(GeoVector delta)
        {
            if (Boundary != null)
                Boundary.Modify(ModOp.Translate(delta.x, delta.y, delta.z));

            foreach (var geo in Geometry.Where(g => !ReferenceEquals(g, Boundary)))
            {
                geo.Modify(ModOp.Translate(delta.x, delta.y, delta.z));
            }

            if (Label != null)
            {
                Label.X += delta.x;
                Label.Y += delta.y;
            }
        }

        public void Rotate(double angleRad, GeoPoint center)
        {
            var toOrigin = ModOp.Translate(-center.x, -center.y, -center.z);
            var rotation = ModOp.Rotate(GeoVector.ZAxis, angleRad);
            var back = ModOp.Translate(center.x, center.y, center.z);
            var transform = back * rotation * toOrigin;

            if (Boundary != null)
                Boundary.Modify(transform);

            foreach (var geo in Geometry.Where(g => !ReferenceEquals(g, Boundary)))
            {
                geo.Modify(transform);
            }

            if (Label != null)
            {
                var p = new GeoPoint(Label.X, Label.Y, 0);
                p = transform * p;
                Label.X = p.x;
                Label.Y = p.y;
            }
        }

        public BoundingRect GetExtent()
        {
            var rect = new BoundingRect();
            bool hasAny = false;

            void AddPoint(double x, double y)
            {
                if (!hasAny)
                {
                    rect.Left = x;
                    rect.Right = x;
                    rect.Bottom = y;
                    rect.Top = y;
                    hasAny = true;
                }
                else
                {
                    if (x < rect.Left) rect.Left = x;
                    if (x > rect.Right) rect.Right = x;
                    if (y < rect.Bottom) rect.Bottom = y;
                    if (y > rect.Top) rect.Top = y;
                }
            }

            if (Boundary != null)
            {
                for (int i = 0; i < Boundary.PointCount; i++)
                {
                    var pt = Boundary.GetPoint(i);
                    AddPoint(pt.x, pt.y);
                }
            }

            foreach (var geo in Geometry.Where(g => !ReferenceEquals(g, Boundary)))
            {
                if (geo is CADability.GeoObject.Polyline poly)
                {
                    for (int i = 0; i < poly.PointCount; i++)
                    {
                        var pt = poly.GetPoint(i);
                        AddPoint(pt.x, pt.y);
                    }
                }
            }

            if (Label != null)
            {
                AddPoint(Label.X, Label.Y);
            }

            return rect;
        }

        public GeoPoint GetCenter()
        {
            var ext = GetExtent();
            return new GeoPoint(
                (ext.Left + ext.Right) / 2.0,
                (ext.Bottom + ext.Top) / 2.0,
                0);
        }

        public bool ContainsTextPoint()
        {
            if (Boundary == null || Label == null) return false;
            return GeometryHelper.IsPointInsidePolyline(Boundary, Label.X, Label.Y);
        }
    }
}