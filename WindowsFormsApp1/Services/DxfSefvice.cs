using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using YourCADabilityApp.Models;

namespace YourCADabilityApp.Services
{
    public class DxfService
    {
        public void WritePolylineR12(StreamWriter sw, PlanPolyline poly, int colorIndex)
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
                sw.WriteLine(pt.x.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
                sw.WriteLine("20");
                sw.WriteLine(pt.y.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
                sw.WriteLine("30");
                sw.WriteLine("0");
            }

            sw.WriteLine("0");
            sw.WriteLine("SEQEND");
            sw.WriteLine("8");
            sw.WriteLine("0");
        }

        public void WriteCircleR12(StreamWriter sw, double cx, double cy, double radius, int colorIndex)
        {
            sw.WriteLine("0");
            sw.WriteLine("CIRCLE");
            sw.WriteLine("8");
            sw.WriteLine("0");
            sw.WriteLine("62");
            sw.WriteLine(colorIndex.ToString());
            sw.WriteLine("10");
            sw.WriteLine(cx.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
            sw.WriteLine("20");
            sw.WriteLine(cy.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
            sw.WriteLine("30");
            sw.WriteLine("0");
            sw.WriteLine("40");
            sw.WriteLine(radius.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
        }

        public void WriteTextR12(StreamWriter sw, string text, double x, double y, double height, int colorIndex)
        {
            sw.WriteLine("0");
            sw.WriteLine("TEXT");
            sw.WriteLine("8");
            sw.WriteLine("0");
            sw.WriteLine("62");
            sw.WriteLine(colorIndex.ToString());
            sw.WriteLine("10");
            sw.WriteLine(x.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
            sw.WriteLine("20");
            sw.WriteLine(y.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
            sw.WriteLine("30");
            sw.WriteLine("0");
            sw.WriteLine("40");
            sw.WriteLine(height.ToString("F6", System.Globalization.CultureInfo.InvariantCulture));
            sw.WriteLine("1");
            sw.WriteLine(text);
        }

        public void ExportWithCirclesAndText(string filePath, List<PlanPolyline> polylines,
            List<DxfCircle> circles, List<DxfText> texts)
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

                foreach (var poly in polylines)
                {
                    WritePolylineR12(sw, poly, 7);
                }

                foreach (var circle in circles)
                {
                    WriteCircleR12(sw, circle.X, circle.Y, circle.Radius, 7);
                }

                foreach (var text in texts)
                {
                    WriteTextR12(sw, text.Text, text.X, text.Y, text.Height, 7);
                }

                sw.WriteLine("0");
                sw.WriteLine("ENDSEC");
                sw.WriteLine("0");
                sw.WriteLine("EOF");
            }
        }
    }
}