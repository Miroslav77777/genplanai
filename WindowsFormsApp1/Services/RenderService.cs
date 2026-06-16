// Services/RenderService.cs
using CADability.GeoObject;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using YourCADabilityApp.Models;
using YourPluginNamespace;

namespace YourCADabilityApp.Services
{
    public class RenderService
    {
        private static readonly Pen PenDefault = new Pen(Color.Gray, 1f);
        private static readonly Pen PenSelected = new Pen(Color.Yellow, 3f);
        private static readonly Brush TextBrush = new SolidBrush(Color.Lime);

        private ViewService _viewService;

        public RenderService(ViewService viewService)
        {
            _viewService = viewService;
        }

        public void Render(Graphics g, IReadOnlyList<CadLinkedObject> objects,
            CadLinkedObject selectedObject, double scale, double offsetX, double offsetY)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            foreach (var obj in objects)
            {
                if (obj.Boundary != null)
                {
                    bool isSelected = ReferenceEquals(obj, selectedObject);
                    DrawPolyline(g, obj.Boundary, isSelected ? PenSelected : PenDefault, scale, offsetX, offsetY);
                }

                if (obj.Label != null)
                {
                    DrawText(g, obj.Label, scale, offsetX, offsetY);
                }
            }
        }

        private void DrawPolyline(Graphics g, Polyline poly, Pen pen, double scale, double offsetX, double offsetY)
        {
            try
            {
                for (int i = 0; i < poly.PointCount - 1; i++)
                {
                    var a = poly.GetPoint(i);
                    var b = poly.GetPoint(i + 1);
                    var sa = _viewService.WorldToScreen(a.x, a.y);
                    var sb = _viewService.WorldToScreen(b.x, b.y);

                    if (Math.Abs(sa.X) < 100000 && Math.Abs(sa.Y) < 100000 &&
                        Math.Abs(sb.X) < 100000 && Math.Abs(sb.Y) < 100000)
                    {
                        g.DrawLine(pen, sa, sb);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка отрисовки полилинии: {ex.Message}");
            }
        }

        private void DrawText(Graphics g, DxfText text, double scale, double offsetX, double offsetY)
        {
            try
            {
                var screenPt = _viewService.WorldToScreen(text.X, text.Y);
                float fontSize = (float)Math.Max(6, Math.Min(72, text.Height * scale));

                if (fontSize > 0 && fontSize < 200 &&
                    screenPt.X > -10000 && screenPt.X < 10000 &&
                    screenPt.Y > -10000 && screenPt.Y < 10000 &&
                    !string.IsNullOrEmpty(text.Text))
                {
                    using (var font = new Font("Arial", fontSize, FontStyle.Bold))
                    {
                        g.DrawString(text.Text, font, Brushes.Black,
                            screenPt.X - 1, screenPt.Y - fontSize - 1);
                        g.DrawString(text.Text, font, Brushes.Black,
                            screenPt.X + 1, screenPt.Y - fontSize + 1);
                        g.DrawString(text.Text, font, TextBrush,
                            screenPt.X, screenPt.Y - fontSize);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка отрисовки текста: {ex.Message}");
            }
        }
    }
}