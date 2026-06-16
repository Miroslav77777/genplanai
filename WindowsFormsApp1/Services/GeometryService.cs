// Services/GeometryService.cs
using CADability;
using CADability.GeoObject;
using System;
using YourCADabilityApp.Models;
using YourPluginNamespace;

namespace YourCADabilityApp.Services
{
    public class GeometryService
    {
        public bool IsNumericText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;

            return double.TryParse(
                text.Trim(),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out _)
                || double.TryParse(text.Trim(), out _);
        }

        public bool IsPointInsidePolyline(Polyline poly, double x, double y)
        {
            if (poly == null || poly.PointCount < 3) return false;

            bool inside = false;
            int count = poly.PointCount;

            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                var pi = poly.GetPoint(i);
                var pj = poly.GetPoint(j);

                bool intersect =
                    ((pi.y > y) != (pj.y > y)) &&
                    (x < (pj.x - pi.x) * (y - pi.y) / ((pj.y - pi.y) + 1e-20) + pi.x);

                if (intersect)
                    inside = !inside;
            }

            return inside;
        }

        public double GetPolylineArea(Polyline poly)
        {
            if (poly == null || poly.PointCount < 3) return double.MaxValue;

            double area = 0.0;
            int count = poly.PointCount;

            int effectiveCount = count;
            if (count > 1)
            {
                var first = poly.GetPoint(0);
                var last = poly.GetPoint(count - 1);
                if (Math.Abs(first.x - last.x) < 1e-9 && Math.Abs(first.y - last.y) < 1e-9)
                    effectiveCount--;
            }

            if (effectiveCount < 3) return double.MaxValue;

            for (int i = 0; i < effectiveCount; i++)
            {
                var a = poly.GetPoint(i);
                var b = poly.GetPoint((i + 1) % effectiveCount);
                area += a.x * b.y - b.x * a.y;
            }

            return Math.Abs(area) * 0.5;
        }

        public double DistanceToPolyline(GeoPoint point, Polyline poly)
        {
            double minDist = double.MaxValue;
            for (int i = 0; i < poly.PointCount - 1; i++)
            {
                var a = poly.GetPoint(i);
                var b = poly.GetPoint(i + 1);
                double d = DistancePointToSegment(point.x, point.y, a.x, a.y, b.x, b.y);
                if (d < minDist) minDist = d;
            }
            return minDist;
        }

        private double DistancePointToSegment(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay;
            double lenSq = dx * dx + dy * dy;
            if (lenSq < 1e-12)
            {
                double ex = px - ax, ey = py - ay;
                return Math.Sqrt(ex * ex + ey * ey);
            }
            double t = Math.Max(0, Math.Min(1, ((px - ax) * dx + (py - ay) * dy) / lenSq));
            double fx = ax + t * dx - px;
            double fy = ay + t * dy - py;
            return Math.Sqrt(fx * fx + fy * fy);
        }

        public GeoPoint GetObjectCenter(CadLinkedObject obj)
        {
            if (obj?.Boundary != null && obj.Boundary.PointCount > 0)
            {
                double sumX = 0, sumY = 0;
                int count = 0;

                for (int i = 0; i < obj.Boundary.PointCount; i++)
                {
                    var pt = obj.Boundary.GetPoint(i);
                    sumX += pt.x;
                    sumY += pt.y;
                    count++;
                }

                if (count > 0)
                    return new GeoPoint(sumX / count, sumY / count, 0);
            }

            if (obj?.Label != null)
                return new GeoPoint(obj.Label.X, obj.Label.Y, 0);

            return GeoPoint.Origin;
        }

        public Polyline ConvertCircleToPolyline(DxfCircle circle)
        {
            int segments = 64;
            var result = Polyline.Construct();

            double step = 2 * Math.PI / segments;
            for (int i = 0; i <= segments; i++)
            {
                double angle = i * step;
                double x = circle.X + circle.Radius * Math.Cos(angle);
                double y = circle.Y + circle.Radius * Math.Sin(angle);
                result.AddPoint(new GeoPoint(x, y, 0));
            }
            var firstPoint = result.GetPoint(0);
            result.AddPoint(firstPoint);

            return result;
        }

        public Polyline ConvertToCadabilityPolyline(PlanPolyline source)
        {
            if (source == null || source.NumberOfVertices < 2) return null;

            var result = Polyline.Construct();

            for (int i = 0; i < source.NumberOfVertices; i++)
            {
                var pt = source.GetPointAt(i);
                result.AddPoint(new GeoPoint(pt.x, pt.y, 0));
            }

            if (source.Closed && source.NumberOfVertices >= 2)
            {
                var firstPoint = result.GetPoint(0);
                result.AddPoint(firstPoint);
            }

            return result;
        }

        public PlanPolyline ConvertFromCadabilityPolyline(Polyline poly)
        {
            if (poly == null) return null;

            var result = new PlanPolyline();
            int pointCount = poly.PointCount;

            if (pointCount < 2) return null;

            for (int i = 0; i < pointCount; i++)
            {
                var pt = poly.GetPoint(i);
                result.AddVertex(pt.x, pt.y);
            }

            if (pointCount >= 2)
            {
                var first = poly.GetPoint(0);
                var last = poly.GetPoint(pointCount - 1);
                result.Closed = Math.Abs(first.x - last.x) < 0.001 &&
                                Math.Abs(first.y - last.y) < 0.001;
            }

            return result;
        }
    }
}