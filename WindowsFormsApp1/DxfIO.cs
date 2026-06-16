using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using YourCADabilityApp.Models;

namespace YourCADabilityApp
{
    // Классы для хранения данных
    public class DxfText
    {
        public string Text { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
        public double Height { get; set; }
        public double Rotation { get; set; }
        public int ColorIndex { get; set; }
    }

    public class DxfCircle
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Radius { get; set; }
        public int ColorIndex { get; set; }
    }

    public class DxfReadResult
    {
        public List<PlanPolyline> Polylines { get; set; } = new List<PlanPolyline>();
        public List<DxfText> Texts { get; set; } = new List<DxfText>();
        public List<DxfCircle> Circles { get; set; } = new List<DxfCircle>();
    }

    public static class DxfIO
    {
        // Основной метод для чтения всех данных
        public static DxfReadResult ReadAllData(string filePath)
        {
            var lines = File.ReadAllLines(filePath, Encoding.UTF8);
            var result = new DxfReadResult();

            int i = 0;
            while (i < lines.Length)
            {
                string code = lines[i].Trim();
                string value = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                i += 2;

                if (code == "0")
                {
                    string entityType = value.ToUpperInvariant();

                    switch (entityType)
                    {
                        case "LWPOLYLINE":
                            var poly = ParseLwPolyline(lines, ref i);
                            if (poly != null && poly.NumberOfVertices >= 2)
                                result.Polylines.Add(poly);
                            break;

                        case "POLYLINE":
                            poly = ParsePolylineR12(lines, ref i);
                            if (poly != null && poly.NumberOfVertices >= 2)
                                result.Polylines.Add(poly);
                            break;

                        case "LINE":
                            poly = ParseLine(lines, ref i);
                            if (poly != null)
                                result.Polylines.Add(poly);
                            break;

                        case "ARC":
                            poly = ParseArc(lines, ref i, 64);
                            if (poly != null && poly.NumberOfVertices >= 2)
                                result.Polylines.Add(poly);
                            break;

                        case "CIRCLE":
                            var circle = ParseCircle(lines, ref i);
                            if (circle != null)
                                result.Circles.Add(circle);
                            break;

                        case "TEXT":
                        case "MTEXT":
                            var text = ParseText(lines, ref i);
                            if (text != null && !string.IsNullOrEmpty(text.Text))
                                result.Texts.Add(text);
                            break;
                    }
                }
            }

            return result;
        }

        // Для обратной совместимости
        public static List<PlanPolyline> ReadClosedPolylines(string filePath)
        {
            var all = ReadAllPolylines(filePath);
            var result = new List<PlanPolyline>();
            foreach (var p in all)
                if (p.Closed) result.Add(p);
            return result;
        }

        public static List<PlanPolyline> ReadAllPolylines(string filePath)
        {
            var data = ReadAllData(filePath);
            return data.Polylines;
        }

        // Парсинг ARC
        private static PlanPolyline ParseArc(string[] lines, ref int i, int segments)
        {
            double cx = 0, cy = 0, radius = 0, startAngle = 0, endAngle = 360;

            while (i < lines.Length)
            {
                string code = lines[i].Trim();
                string value = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                i += 2;

                if (code == "0")
                {
                    i -= 2;
                    break;
                }
                if (code == "10") cx = ParseDouble(value);
                if (code == "20") cy = ParseDouble(value);
                if (code == "40") radius = ParseDouble(value);
                if (code == "50") startAngle = ParseDouble(value);
                if (code == "51") endAngle = ParseDouble(value);
            }

            var poly = new PlanPolyline { Closed = false };

            double startRad = startAngle * Math.PI / 180.0;
            double endRad = endAngle * Math.PI / 180.0;

            if (endRad < startRad)
                endRad += 2 * Math.PI;

            double step = (endRad - startRad) / segments;

            for (int s = 0; s <= segments; s++)
            {
                double angle = startRad + s * step;
                poly.AddVertex(
                    cx + radius * Math.Cos(angle),
                    cy + radius * Math.Sin(angle));
            }

            return poly;
        }


        private static DxfCircle ParseCircle(string[] lines, ref int i)
        {
            var circle = new DxfCircle();
            circle.ColorIndex = 7;

            while (i < lines.Length)
            {
                string code = lines[i].Trim();
                string value = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                i += 2;

                if (code == "0")
                {
                    i -= 2;
                    break;
                }

                switch (code)
                {
                    case "10":
                        circle.X = ParseDouble(value);
                        break;
                    case "20":
                        circle.Y = ParseDouble(value);
                        break;
                    case "40":
                        circle.Radius = ParseDouble(value);
                        break;
                    case "62":
                        if (int.TryParse(value, out int color))
                            circle.ColorIndex = color;
                        break;
                }
            }

            return circle.Radius > 0 ? circle : null;
        }


        private static DxfText ParseText(string[] lines, ref int i)
        {
            var text = new DxfText();
            text.Height = 2.5;
            text.ColorIndex = 7;

            while (i < lines.Length)
            {
                string code = lines[i].Trim();
                string value = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                i += 2;

                if (code == "0")
                {
                    i -= 2;
                    break;
                }

                switch (code)
                {
                    case "10":
                        text.X = ParseDouble(value);
                        break;
                    case "20":
                        text.Y = ParseDouble(value);
                        break;
                    case "40":
                        text.Height = ParseDouble(value);
                        break;
                    case "1":
                        text.Text = value;
                        break;
                    case "3":
                        if (string.IsNullOrEmpty(text.Text))
                            text.Text = value;
                        else
                            text.Text += " " + value;
                        break;
                    case "50":
                        text.Rotation = ParseDouble(value);
                        break;
                    case "62":
                        if (int.TryParse(value, out int color))
                            text.ColorIndex = color;
                        break;
                }
            }


            if (!string.IsNullOrEmpty(text.Text))
            {
                text.Text = text.Text.Replace("\\P", " ").Replace("\\p", " ");
                text.Text = text.Text.Trim();
            }

            return text;
        }


        private static PlanPolyline ParseLwPolyline(string[] lines, ref int i)
        {
            var poly = new PlanPolyline();
            bool closed = false;
            double x = 0, y = 0;
            bool hasX = false;

            while (i < lines.Length)
            {
                string code = lines[i].Trim();
                string value = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                i += 2;

                if (code == "0")
                {
                    i -= 2;
                    break;
                }

                if (code == "70")
                {
                    if (int.TryParse(value, out int flags))
                        closed = (flags & 1) == 1;
                }
                else if (code == "10")
                {
                    if (hasX) poly.AddVertex(x, y);
                    x = ParseDouble(value);
                    hasX = true;
                }
                else if (code == "20")
                {
                    y = ParseDouble(value);
                }
            }

            if (hasX) poly.AddVertex(x, y);
            poly.Closed = closed;

            return poly.NumberOfVertices >= 2 ? poly : null;
        }


        private static PlanPolyline ParsePolylineR12(string[] lines, ref int i)
        {
            var poly = new PlanPolyline();
            bool closed = false;

            while (i < lines.Length)
            {
                string code = lines[i].Trim();
                string value = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                i += 2;

                if (code == "0")
                {
                    string t = value.ToUpperInvariant();
                    if (t == "VERTEX")
                    {
                        double vx = 0, vy = 0;
                        while (i < lines.Length)
                        {
                            string vc = lines[i].Trim();
                            string vv = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                            i += 2;
                            if (vc == "0") { i -= 2; break; }
                            if (vc == "10") vx = ParseDouble(vv);
                            if (vc == "20") vy = ParseDouble(vv);
                        }
                        poly.AddVertex(vx, vy);
                    }
                    else if (t == "SEQEND")
                    {
                        break;
                    }
                    else
                    {
                        i -= 2;
                        break;
                    }
                }
                else if (code == "70")
                {
                    if (int.TryParse(value, out int flags))
                        closed = (flags & 1) == 1;
                }
            }

            poly.Closed = closed;
            return poly.NumberOfVertices >= 2 ? poly : null;
        }


        private static PlanPolyline ParseLine(string[] lines, ref int i)
        {
            double x1 = 0, y1 = 0, x2 = 0, y2 = 0;

            while (i < lines.Length)
            {
                string code = lines[i].Trim();
                string value = i + 1 < lines.Length ? lines[i + 1].Trim() : "";
                i += 2;

                if (code == "0") { i -= 2; break; }
                if (code == "10") x1 = ParseDouble(value);
                if (code == "20") y1 = ParseDouble(value);
                if (code == "11") x2 = ParseDouble(value);
                if (code == "21") y2 = ParseDouble(value);
            }

            var poly = new PlanPolyline { Closed = false };
            poly.AddVertex(x1, y1);
            poly.AddVertex(x2, y2);
            return poly;
        }


        public static void Export(
            string filePath,
            PlanPolyline boundary,
            List<PlanPolyline> roads,
            List<PlacedObject> placement)
        {
            using (var sw = new StreamWriter(filePath, false, Encoding.ASCII))
            {
                sw.WriteLine("0");
                sw.WriteLine("SECTION");
                sw.WriteLine("2");
                sw.WriteLine("HEADER");
                sw.WriteLine("9");
                sw.WriteLine("$ACADVER");
                sw.WriteLine("1");
                sw.WriteLine("AC1009");
                sw.WriteLine("0");
                sw.WriteLine("ENDSEC");

                sw.WriteLine("0");
                sw.WriteLine("SECTION");
                sw.WriteLine("2");
                sw.WriteLine("ENTITIES");

                if (boundary != null && boundary.NumberOfVertices >= 2)
                    WritePolylineR12(sw, boundary, 2);

                if (roads != null)
                {
                    foreach (var road in roads)
                    {
                        if (road != null && road.NumberOfVertices >= 2)
                            WritePolylineR12(sw, road, 8);
                    }
                }

                if (placement != null)
                {
                    foreach (var obj in placement)
                    {
                        if (obj == null) continue;

                        if (obj.ObjectInfo.Shape == "прямоугольник")
                            WritePolylineR12(sw, CreateRectanglePolyline(obj), 4);
                        else if (obj.ObjectInfo.Shape == "круг")
                            WriteCircleR12(sw, obj.Position.x, obj.Position.y, obj.ObjectInfo.Radius, 4);

                        WriteTextR12(sw, obj.ObjectInfo.Number.ToString(), obj.Position.x, obj.Position.y, 2.0, 7);
                    }
                }

                sw.WriteLine("0");
                sw.WriteLine("ENDSEC");
                sw.WriteLine("0");
                sw.WriteLine("EOF");
            }
        }

        private static PlanPolyline CreateRectanglePolyline(PlacedObject obj)
        {
            double halfW = obj.ObjectInfo.Width / 2.0;
            double halfH = obj.ObjectInfo.Height / 2.0;
            double rad = obj.Rotation * Math.PI / 180.0;
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);

            var poly = new PlanPolyline();

            var corners = new[]
            {
                new { x = -halfW, y = -halfH },
                new { x =  halfW, y = -halfH },
                new { x =  halfW, y =  halfH },
                new { x = -halfW, y =  halfH }
            };

            foreach (var c in corners)
            {
                double x = obj.Position.x + c.x * cos - c.y * sin;
                double y = obj.Position.y + c.x * sin + c.y * cos;
                poly.AddVertex(x, y);
            }
            poly.Closed = true;

            return poly;
        }

        private static void WritePolylineR12(StreamWriter sw, PlanPolyline poly, int colorIndex)
        {
            if (poly == null || poly.NumberOfVertices < 2) return;

            int vertexCount = poly.Closed ? poly.NumberOfVertices - 1 : poly.NumberOfVertices;
            if (vertexCount < 2) return;

            sw.WriteLine("0");
            sw.WriteLine("POLYLINE");
            sw.WriteLine("8");
            sw.WriteLine("0");
            sw.WriteLine("62");
            sw.WriteLine(colorIndex.ToString());
            sw.WriteLine("66");
            sw.WriteLine("1");
            sw.WriteLine("70");
            sw.WriteLine(poly.Closed ? "1" : "0");

            for (int i = 0; i < vertexCount; i++)
            {
                var pt = poly.GetPointAt(i);
                sw.WriteLine("0");
                sw.WriteLine("VERTEX");
                sw.WriteLine("8");
                sw.WriteLine("0");
                sw.WriteLine("10");
                sw.WriteLine(pt.x.ToString("F6", CultureInfo.InvariantCulture));
                sw.WriteLine("20");
                sw.WriteLine(pt.y.ToString("F6", CultureInfo.InvariantCulture));
                sw.WriteLine("30");
                sw.WriteLine("0");
            }

            sw.WriteLine("0");
            sw.WriteLine("SEQEND");
            sw.WriteLine("8");
            sw.WriteLine("0");
        }

        private static void WriteCircleR12(StreamWriter sw, double cx, double cy, double radius, int colorIndex)
        {
            sw.WriteLine("0");
            sw.WriteLine("CIRCLE");
            sw.WriteLine("8");
            sw.WriteLine("0");
            sw.WriteLine("62");
            sw.WriteLine(colorIndex.ToString());
            sw.WriteLine("10");
            sw.WriteLine(cx.ToString("F6", CultureInfo.InvariantCulture));
            sw.WriteLine("20");
            sw.WriteLine(cy.ToString("F6", CultureInfo.InvariantCulture));
            sw.WriteLine("30");
            sw.WriteLine("0");
            sw.WriteLine("40");
            sw.WriteLine(radius.ToString("F6", CultureInfo.InvariantCulture));
        }

        private static void WriteTextR12(StreamWriter sw, string text, double x, double y, double height, int colorIndex)
        {
            sw.WriteLine("0");
            sw.WriteLine("TEXT");
            sw.WriteLine("8");
            sw.WriteLine("0");
            sw.WriteLine("62");
            sw.WriteLine(colorIndex.ToString());
            sw.WriteLine("10");
            sw.WriteLine(x.ToString("F6", CultureInfo.InvariantCulture));
            sw.WriteLine("20");
            sw.WriteLine(y.ToString("F6", CultureInfo.InvariantCulture));
            sw.WriteLine("30");
            sw.WriteLine("0");
            sw.WriteLine("40");
            sw.WriteLine(height.ToString("F6", CultureInfo.InvariantCulture));
            sw.WriteLine("1");
            sw.WriteLine(text);
        }

        private static double ParseDouble(string s)
        {
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
                return result;
            return 0;
        }
    }
}