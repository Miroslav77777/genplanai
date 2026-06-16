using System;
using System.Collections.Generic;

namespace YourCADabilityApp.Models
{
 
    public class PlanPolyline
    {
        private List<Point2D> _vertices = new List<Point2D>();

        public bool Closed { get; set; }
        public int NumberOfVertices => _vertices.Count;

        public PlanPolyline()
        {
            Closed = false;
        }

        public void AddVertex(double x, double y)
        {
            _vertices.Add(new Point2D(x, y));
        }

        public Point2D GetPointAt(int index)
        {
            if (index < 0 || index >= _vertices.Count)
                throw new IndexOutOfRangeException("Индекс вершины вне диапазона");
            return _vertices[index];
        }

        public List<Point2D> GetVertices()
        {
            return new List<Point2D>(_vertices);
        }

        public void Clear()
        {
            _vertices.Clear();
        }
    }

 
    public struct Point2D
    {
        public double x;
        public double y;

        public Point2D(double x, double y)
        {
            this.x = x;
            this.y = y;
        }

        public override string ToString()
        {
            return $"({x:F2}, {y:F2})";
        }
    }
}