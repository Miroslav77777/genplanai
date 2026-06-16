using CADability;
using CADability.GeoObject;
using System;
using YourCADabilityApp.Models;

namespace YourCADabilityApp.Models
{
    public class CircleData
    {
        public DxfCircle Original { get; set; }
        public Polyline Visual { get; set; }

        public void UpdateVisual()
        {
            if (Visual != null && Original != null)
            {
                int segments = 64;
                Visual = Polyline.Construct();
                double step = 2 * Math.PI / segments;
                for (int i = 0; i <= segments; i++)
                {
                    double angle = i * step;
                    double x = Original.X + Original.Radius * Math.Cos(angle);
                    double y = Original.Y + Original.Radius * Math.Sin(angle);
                    Visual.AddPoint(new GeoPoint(x, y, 0));
                }
                var firstPoint = Visual.GetPoint(0);
                Visual.AddPoint(firstPoint);
            }
        }

        public void UpdateFromVisual()
        {
            if (Visual != null && Visual.PointCount > 0)
            {
                double sumX = 0, sumY = 0;
                int count = Visual.PointCount - 1;
                for (int i = 0; i < count; i++)
                {
                    var pt = Visual.GetPoint(i);
                    sumX += pt.x;
                    sumY += pt.y;
                }
                Original.X = sumX / count;
                Original.Y = sumY / count;
            }
        }
    }
}