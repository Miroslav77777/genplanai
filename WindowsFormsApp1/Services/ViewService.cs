// Services/ViewService.cs
using CADability;
using CADability.GeoObject;
using System;
using System.Collections.Generic;
using System.Drawing;
using YourPluginNamespace;

namespace YourCADabilityApp.Services
{
    public class ViewService
    {
        public double Scale { get; set; } = 1.0;
        public double OffsetX { get; set; } = 0;
        public double OffsetY { get; set; } = 0;

        public PointF WorldToScreen(double wx, double wy)
        {
            return new PointF((float)(wx * Scale + OffsetX), (float)(-wy * Scale + OffsetY));
        }

        public GeoPoint ScreenToWorld(double screenX, double screenY)
        {
            double worldX = (screenX - OffsetX) / Scale;
            double worldY = -(screenY - OffsetY) / Scale;
            return new GeoPoint(worldX, worldY, 0);
        }

        public void FitToView(IReadOnlyList<CadLinkedObject> objects, int panelWidth, int panelHeight,
            out double newScale, out double newOffsetX, out double newOffsetY)
        {
            newScale = Scale;
            newOffsetX = OffsetX;
            newOffsetY = OffsetY;

            if (objects.Count == 0) return;

            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;

            foreach (var obj in objects)
            {
                if (obj.Boundary != null)
                {
                    for (int i = 0; i < obj.Boundary.PointCount; i++)
                    {
                        var pt = obj.Boundary.GetPoint(i);
                        if (!double.IsNaN(pt.x) && !double.IsInfinity(pt.x))
                        {
                            minX = Math.Min(minX, pt.x);
                            maxX = Math.Max(maxX, pt.x);
                        }
                        if (!double.IsNaN(pt.y) && !double.IsInfinity(pt.y))
                        {
                            minY = Math.Min(minY, pt.y);
                            maxY = Math.Max(maxY, pt.y);
                        }
                    }
                }

                if (obj.Label != null)
                {
                    if (!double.IsNaN(obj.Label.X) && !double.IsInfinity(obj.Label.X) &&
                        !double.IsNaN(obj.Label.Y) && !double.IsInfinity(obj.Label.Y))
                    {
                        minX = Math.Min(minX, obj.Label.X);
                        maxX = Math.Max(maxX, obj.Label.X);
                        minY = Math.Min(minY, obj.Label.Y);
                        maxY = Math.Max(maxY, obj.Label.Y);
                    }
                }
            }

            if (minX == double.MaxValue) return;

            double w = maxX - minX, h = maxY - minY;
            if (w < 1e-6) w = 100;
            if (h < 1e-6) h = 100;

            double margin = 50;
            double scaleX = (panelWidth - margin * 2) / w;
            double scaleY = (panelHeight - margin * 2) / h;
            newScale = Math.Min(scaleX, scaleY);
            newScale = Math.Max(0.001, Math.Min(1000, newScale));

            newOffsetX = margin + (panelWidth - margin * 2 - w * newScale) / 2 - minX * newScale;
            newOffsetY = margin + (panelHeight - margin * 2 - h * newScale) / 2 + maxY * newScale;
        }

        public void Zoom(double factor, int mouseX, int mouseY)
        {
            double newScale = Scale * factor;
            if (newScale < 0.001 || newScale > 1000) return;

            // adjust offsets so the point under the mouse remains under the mouse after zoom
            OffsetX = mouseX - (mouseX - OffsetX) * factor;
            OffsetY = mouseY - (mouseY - OffsetY) * factor;
            Scale = newScale;
        }

        public void Pan(int deltaX, int deltaY)
        {
            OffsetX += deltaX;
            OffsetY += deltaY;
        }
    }
}