using System;

namespace YourCADabilityApp.Models
{
 
    public class PlacedObject
    {
        public Point2D Position { get; set; }
        public double Rotation { get; set; }
        public ObjectInfo ObjectInfo { get; set; }

        public PlacedObject()
        {
            Position = new Point2D();
            ObjectInfo = new ObjectInfo();
            Rotation = 0;
        }

        public PlacedObject(double x, double y, double rotation, ObjectInfo info)
        {
            Position = new Point2D(x, y);
            Rotation = rotation;
            ObjectInfo = info ?? new ObjectInfo();
        }
    }


    public class ObjectInfo
    {
        public int Number { get; set; }
        public string Shape { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double Radius { get; set; }

        public ObjectInfo()
        {
            Shape = "прямоугольник";
            Width = 10;
            Height = 10;
            Radius = 5;
            Number = 0;
        }

        public ObjectInfo(int number, string shape, double width, double height, double radius)
        {
            Number = number;
            Shape = shape;
            Width = width;
            Height = height;
            Radius = radius;
        }
    }
}