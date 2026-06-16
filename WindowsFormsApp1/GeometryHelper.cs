using CADability;
using CADability.GeoObject;
using System;

namespace YourPluginNamespace
{
    internal static class GeometryHelper
    {
        public static bool IsNumericText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            return double.TryParse(
                text.Trim(),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out _)
                || double.TryParse(text.Trim(), out _);
        }

        public static bool IsPointInsidePolyline(CADability.GeoObject.Polyline poly, double x, double y)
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

        public static double DistancePointToSegment(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax;
            double dy = by - ay;
            double lenSq = dx * dx + dy * dy;

            if (lenSq < 1e-12)
            {
                double ex = px - ax;
                double ey = py - ay;
                return Math.Sqrt(ex * ex + ey * ey);
            }

            double t = Math.Max(0, Math.Min(1, ((px - ax) * dx + (py - ay) * dy) / lenSq));
            double fx = ax + t * dx - px;
            double fy = ay + t * dy - py;
            return Math.Sqrt(fx * fx + fy * fy);
        }

        public static double DistanceToPolyline(GeoPoint point, CADability.GeoObject.Polyline poly)
        {
            if (poly == null || poly.PointCount < 2) return double.MaxValue;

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
    }
}