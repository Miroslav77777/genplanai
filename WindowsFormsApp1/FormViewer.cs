using CADability;
using CADability.GeoObject;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using YourCADabilityApp.Models;

namespace YourCADabilityApp
{

    public class FormViewer : Form
    {

        private Panel _canvas;
        private Button _btnLoadDxf;
        private Button _btnSaveDxf;
        private Button _btnCreateRect;
        private Button _btnDelete;
        private Button _btnMoveUp;
        private Button _btnMoveDown;
        private Button _btnMoveLeft;
        private Button _btnMoveRight;
        private Button _btnRotateLeft;
        private Button _btnRotateRight;
        private Label _labelStatus;
        private Label _labelSelected;
        private TextBox _tbDistance;
        private TextBox _tbAngle;
        private ListBox _lbObjects;

       
        private List<IGeoObject> _geoObjects = new List<IGeoObject>();
        private IGeoObject _selectedObject;
        private string _currentFile;

  
        private double _scale = 1.0;
        private double _offsetX = 0;
        private double _offsetY = 0;
        private System.Drawing.Point _panStart;
        private bool _isPanning = false;

  
        private static readonly Pen PenDefault = new Pen(Color.Gray, 1f);
        private static readonly Pen PenSelected = new Pen(Color.Yellow, 3f);

        public FormViewer()
        {
            InitializeUI();
        }

        private void InitializeUI()
        {
            Text = "CADability DXF Редактор";
            Size = new Size(1200, 700);
            MinimumSize = new Size(800, 500);
            BackColor = Color.FromArgb(30, 30, 30);

  
            var splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterDistance = 900,
                BackColor = Color.FromArgb(45, 45, 45)
            };

         
            _canvas = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(20, 20, 20)
            };
            _canvas.Paint += Canvas_Paint;
            _canvas.MouseWheel += Canvas_MouseWheel;
            _canvas.MouseDown += Canvas_MouseDown;
            _canvas.MouseMove += Canvas_MouseMove;
            _canvas.MouseUp += Canvas_MouseUp;
            _canvas.MouseClick += Canvas_MouseClick;

        
            var rightPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(45, 45, 45),
                Padding = new Padding(10)
            };

  
            int y = 10;


            var title = new Label
            {
                Text = "Управление объектами",
                Font = new Font("Arial", 12, FontStyle.Bold),
                Location = new System.Drawing.Point(10, y),
                Size = new Size(250, 30),
                ForeColor = Color.White
            };
            rightPanel.Controls.Add(title);
            y += 40;

   
            _btnLoadDxf = CreateButton("📂 Загрузить DXF", 10, y);
            _btnLoadDxf.Click += BtnLoadDxf_Click;
            rightPanel.Controls.Add(_btnLoadDxf);

            _btnSaveDxf = CreateButton("💾 Сохранить DXF", 140, y);
            _btnSaveDxf.Click += BtnSaveDxf_Click;
            rightPanel.Controls.Add(_btnSaveDxf);
            y += 45;


            rightPanel.Controls.Add(CreateSeparator(10, y));
            y += 15;


            var lblSelectedTitle = new Label
            {
                Text = "Выбранный объект:",
                Location = new System.Drawing.Point(10, y),
                Size = new Size(250, 20),
                ForeColor = Color.LightGray
            };
            rightPanel.Controls.Add(lblSelectedTitle);
            y += 25;

            _labelSelected = new Label
            {
                Text = "(нет)",
                Location = new System.Drawing.Point(10, y),
                Size = new Size(250, 40),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(5, 0, 0, 0)
            };
            rightPanel.Controls.Add(_labelSelected);
            y += 50;

 
            var moveTitle = new Label
            {
                Text = "Перемещение",
                Font = new Font("Arial", 10, FontStyle.Bold),
                Location = new System.Drawing.Point(10, y),
                Size = new Size(250, 20),
                ForeColor = Color.White
            };
            rightPanel.Controls.Add(moveTitle);
            y += 25;

            var lblDistance = new Label
            {
                Text = "Расстояние:",
                Location = new System.Drawing.Point(10, y),
                Size = new Size(70, 25),
                ForeColor = Color.LightGray
            };
            rightPanel.Controls.Add(lblDistance);

            _tbDistance = new TextBox
            {
                Location = new System.Drawing.Point(85, y),
                Size = new Size(60, 25),
                Text = "10",
                TextAlign = HorizontalAlignment.Right,
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White
            };
            rightPanel.Controls.Add(_tbDistance);
            y += 35;

            _btnMoveUp = CreateButton("↑ Вверх", 10, y);
            _btnMoveUp.Click += (s, e) => MoveSelected(0, GetDistance());
            rightPanel.Controls.Add(_btnMoveUp);

            _btnMoveDown = CreateButton("↓ Вниз", 90, y);
            _btnMoveDown.Click += (s, e) => MoveSelected(0, -GetDistance());
            rightPanel.Controls.Add(_btnMoveDown);
            y += 40;

            _btnMoveLeft = CreateButton("← Влево", 10, y);
            _btnMoveLeft.Click += (s, e) => MoveSelected(-GetDistance(), 0);
            rightPanel.Controls.Add(_btnMoveLeft);

            _btnMoveRight = CreateButton("→ Вправо", 90, y);
            _btnMoveRight.Click += (s, e) => MoveSelected(GetDistance(), 0);
            rightPanel.Controls.Add(_btnMoveRight);
            y += 45;


            var rotTitle = new Label
            {
                Text = "Поворот",
                Font = new Font("Arial", 10, FontStyle.Bold),
                Location = new System.Drawing.Point(10, y),
                Size = new Size(250, 20),
                ForeColor = Color.White
            };
            rightPanel.Controls.Add(rotTitle);
            y += 25;

            var lblAngle = new Label
            {
                Text = "Угол (град):",
                Location = new System.Drawing.Point(10, y),
                Size = new Size(70, 25),
                ForeColor = Color.LightGray
            };
            rightPanel.Controls.Add(lblAngle);

            _tbAngle = new TextBox
            {
                Location = new System.Drawing.Point(85, y),
                Size = new Size(60, 25),
                Text = "15",
                TextAlign = HorizontalAlignment.Right,
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White
            };
            rightPanel.Controls.Add(_tbAngle);
            y += 35;

            _btnRotateLeft = CreateButton("↻ По часовой", 10, y);
            _btnRotateLeft.Click += (s, e) => RotateSelected(-GetAngleRad());
            rightPanel.Controls.Add(_btnRotateLeft);

            _btnRotateRight = CreateButton("↺ Против", 90, y);
            _btnRotateRight.Click += (s, e) => RotateSelected(GetAngleRad());
            rightPanel.Controls.Add(_btnRotateRight);
            y += 45;


            _btnCreateRect = CreateButton("⬜ Создать прямоугольник", 10, y);
            _btnCreateRect.Click += BtnCreateRect_Click;
            rightPanel.Controls.Add(_btnCreateRect);
            y += 40;

            _btnDelete = CreateButton("🗑 Удалить выбранный", 10, y);
            _btnDelete.BackColor = Color.FromArgb(80, 40, 40);
            _btnDelete.Click += BtnDelete_Click;
            rightPanel.Controls.Add(_btnDelete);
            y += 50;


            var objectsTitle = new Label
            {
                Text = "Список объектов:",
                Location = new System.Drawing.Point(10, y),
                Size = new Size(250, 20),
                ForeColor = Color.White
            };
            rightPanel.Controls.Add(objectsTitle);
            y += 25;

            _lbObjects = new ListBox
            {
                Location = new System.Drawing.Point(10, y),
                Size = new Size(260, 150),
                BackColor = Color.FromArgb(40, 40, 40),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            _lbObjects.SelectedIndexChanged += LbObjects_SelectedIndexChanged;
            rightPanel.Controls.Add(_lbObjects);
            y += 160;


            _labelStatus = new Label
            {
                Text = "Готов",
                Location = new System.Drawing.Point(10, y),
                Size = new Size(260, 30),
                ForeColor = Color.LightGreen,
                BackColor = Color.Transparent
            };
            rightPanel.Controls.Add(_labelStatus);


            splitContainer.Panel1.Controls.Add(_canvas);
            splitContainer.Panel2.Controls.Add(rightPanel);
            Controls.Add(splitContainer);
        }

        private Button CreateButton(string text, int x, int y)
        {
            return new Button
            {
                Text = text,
                Location = new System.Drawing.Point(x, y),
                Size = new Size(80, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White,
                FlatAppearance = { BorderColor = Color.Gray }
            };
        }

        private Panel CreateSeparator(int x, int y)
        {
            return new Panel
            {
                Location = new System.Drawing.Point(x, y),
                Size = new Size(260, 1),
                BackColor = Color.Gray
            };
        }


        private void BtnLoadDxf_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog
            {
                Filter = "DXF файлы (*.dxf)|*.dxf|Все файлы (*.*)|*.*",
                Title = "Выберите DXF файл"
            })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;

                try
                {
                    var polylines = DxfIO.ReadAllPolylines(dlg.FileName);
                    _geoObjects.Clear();

                    foreach (var poly in polylines)
                    {
                        var cadPoly = ConvertToCadabilityPolyline(poly);
                        if (cadPoly != null)
                        {
                            _geoObjects.Add(cadPoly);
                        }
                    }

                    _currentFile = dlg.FileName;
                    _selectedObject = null;
                    UpdateObjectsList();
                    FitToView();
                    _canvas.Invalidate();
                    _labelStatus.Text = $"Загружено {_geoObjects.Count} объектов";
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка загрузки: {ex.Message}", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnSaveDxf_Click(object sender, EventArgs e)
        {
            if (_currentFile == null)
            {
                using (var dlg = new SaveFileDialog
                {
                    Filter = "DXF файлы (*.dxf)|*.dxf",
                    FileName = "output.dxf"
                })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    _currentFile = dlg.FileName;
                }
            }

            try
            {
                var exportPolylines = new List<PlanPolyline>();
                foreach (var obj in _geoObjects)
                {
                    var poly = ConvertFromCadabilityPolyline(obj);
                    if (poly != null)
                    {
                        exportPolylines.Add(poly);
                    }
                }

                DxfIO.Export(_currentFile, null, exportPolylines, null);
                _labelStatus.Text = $"Сохранено {exportPolylines.Count} объектов";
                MessageBox.Show("Файл успешно сохранён!", "Успех",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnCreateRect_Click(object sender, EventArgs e)
        {
            var rect = Polyline.Construct();
            rect.AddPoint(new GeoPoint(100, 100, 0));
            rect.AddPoint(new GeoPoint(200, 100, 0));
            rect.AddPoint(new GeoPoint(200, 150, 0));
            rect.AddPoint(new GeoPoint(100, 150, 0));
            rect.AddPoint(new GeoPoint(100, 100, 0));

            _geoObjects.Add(rect);
            UpdateObjectsList();
            FitToView();
            _canvas.Invalidate();
            _labelStatus.Text = "Создан прямоугольник";
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            if (_selectedObject != null)
            {
                _geoObjects.Remove(_selectedObject);
                _selectedObject = null;
                UpdateObjectsList();
                _canvas.Invalidate();
                _labelStatus.Text = "Объект удалён";
            }
        }

        private void LbObjects_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_lbObjects.SelectedIndex >= 0 && _lbObjects.SelectedIndex < _geoObjects.Count)
            {
                _selectedObject = _geoObjects[_lbObjects.SelectedIndex];
                _labelSelected.Text = $"Тип: {_selectedObject.GetType().Name}";
                _canvas.Invalidate();
            }
        }

        private void MoveSelected(double dx, double dy)
        {
            if (_selectedObject == null)
            {
                MessageBox.Show("Сначала выберите объект!", "Внимание",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var translation = ModOp.Translate(dx, dy, 0);
                _selectedObject.Modify(translation);
                UpdateObjectsList();
                _canvas.Invalidate();
                _labelStatus.Text = $"Перемещён на ({dx}, {dy})";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void RotateSelected(double angleRad)
        {
            if (_selectedObject == null)
            {
                MessageBox.Show("Сначала выберите объект!", "Внимание",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var polyline = _selectedObject as CADability.GeoObject.Polyline;
                if (polyline != null)
                {
                    var center = GetObjectCenter(polyline);

              
                    var newPolyline = Polyline.Construct();
                    double cos = Math.Cos(angleRad);
                    double sin = Math.Sin(angleRad);

                    for (int i = 0; i < polyline.PointCount; i++)
                    {
                        var pt = polyline.GetPoint(i);
        
                        double dx = pt.x - center.x;
                        double dy = pt.y - center.y;
      
                        double newX = center.x + dx * cos - dy * sin;
                        double newY = center.y + dx * sin + dy * cos;
                        newPolyline.AddPoint(new GeoPoint(newX, newY, 0));
                    }

   
                    int index = _geoObjects.IndexOf(_selectedObject);
                    if (index >= 0)
                    {
                        _geoObjects[index] = newPolyline;
                        _selectedObject = newPolyline;
                        UpdateObjectsList();
                        _canvas.Invalidate();
                        _labelStatus.Text = $"Повёрнут на {angleRad * 180 / Math.PI:F1}°";
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка поворота: {ex.Message}", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(_canvas.BackColor);

            foreach (var obj in _geoObjects)
            {
                var polyline = obj as CADability.GeoObject.Polyline;
                if (polyline != null)
                {
                    bool isSelected = object.ReferenceEquals(obj, _selectedObject);
                    DrawPolyline(g, polyline, isSelected ? PenSelected : PenDefault);
                }
            }
        }

        private void DrawPolyline(Graphics g, CADability.GeoObject.Polyline poly, Pen pen)
        {
            int n = poly.PointCount;
            if (n < 2) return;

            for (int i = 0; i < n - 1; i++)
            {
                var a = poly.GetPoint(i);
                var b = poly.GetPoint(i + 1);
                var sa = WorldToScreen(a.x, a.y);
                var sb = WorldToScreen(b.x, b.y);
                g.DrawLine(pen, sa, sb);
            }
        }


        private void Canvas_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            double worldX = (e.X - _offsetX) / _scale;
            double worldY = (e.Y - _offsetY) / _scale;
            worldY = -worldY;

            var clickPoint = new GeoPoint(worldX, worldY, 0);

            IGeoObject closest = null;
            double minDist = double.MaxValue;

            foreach (var obj in _geoObjects)
            {
                var poly = obj as CADability.GeoObject.Polyline;
                if (poly != null)
                {
                    double dist = DistanceToPolyline(clickPoint, poly);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        closest = obj;
                    }
                }
            }

            double threshold = 10.0 / _scale;
            if (closest != null && minDist <= threshold)
            {
                _selectedObject = closest;
                UpdateObjectsList();
                _canvas.Invalidate();
                _labelStatus.Text = $"Выбран объект: {closest.GetType().Name}";
            }
        }

        private double DistanceToPolyline(GeoPoint point, CADability.GeoObject.Polyline poly)
        {
            double minDist = double.MaxValue;
            int n = poly.PointCount;

            for (int i = 0; i < n - 1; i++)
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


        private PointF WorldToScreen(double wx, double wy)
        {
            return new PointF(
                (float)(wx * _scale + _offsetX),
                (float)(-wy * _scale + _offsetY));
        }

        private void FitToView()
        {
            if (_geoObjects.Count == 0) return;

            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;

            foreach (var obj in _geoObjects)
            {
                var poly = obj as CADability.GeoObject.Polyline;
                if (poly != null)
                {
                    for (int i = 0; i < poly.PointCount; i++)
                    {
                        var pt = poly.GetPoint(i);
                        minX = Math.Min(minX, pt.x);
                        minY = Math.Min(minY, pt.y);
                        maxX = Math.Max(maxX, pt.x);
                        maxY = Math.Max(maxY, pt.y);
                    }
                }
            }

            if (minX == double.MaxValue) return;

            double w = maxX - minX;
            double h = maxY - minY;
            if (w < 1e-6 || h < 1e-6) return;

            double margin = 50;
            double scaleX = (_canvas.Width - margin * 2) / w;
            double scaleY = (_canvas.Height - margin * 2) / h;
            _scale = Math.Min(scaleX, scaleY);

            _offsetX = margin + (_canvas.Width - margin * 2 - w * _scale) / 2 - minX * _scale;
            _offsetY = margin + (_canvas.Height - margin * 2 - h * _scale) / 2 + maxY * _scale;
        }

        private void Canvas_MouseWheel(object sender, MouseEventArgs e)
        {
            double zoomFactor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
            _offsetX = e.X - (e.X - _offsetX) * zoomFactor;
            _offsetY = e.Y - (e.Y - _offsetY) * zoomFactor;
            _scale *= zoomFactor;
            _canvas.Invalidate();
        }

        private void Canvas_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                _isPanning = true;
                _panStart = new System.Drawing.Point(e.X, e.Y);
                _canvas.Cursor = Cursors.Hand;
            }
        }

        private void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning) return;
            _offsetX += e.X - _panStart.X;
            _offsetY += e.Y - _panStart.Y;
            _panStart = new System.Drawing.Point(e.X, e.Y);
            _canvas.Invalidate();
        }

        private void Canvas_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                _isPanning = false;
                _canvas.Cursor = Cursors.Default;
            }
        }


        private void UpdateObjectsList()
        {
            _lbObjects.Items.Clear();
            for (int i = 0; i < _geoObjects.Count; i++)
            {
                var obj = _geoObjects[i];
                string type = obj.GetType().Name;
                bool isSelected = object.ReferenceEquals(obj, _selectedObject);
                _lbObjects.Items.Add($"[{(isSelected ? "✓" : " ")}] {i}: {type}");
                if (isSelected) _lbObjects.SelectedIndex = i;
            }
        }

        private double GetDistance()
        {
            if (double.TryParse(_tbDistance.Text, out double d) && d > 0)
                return d;
            return 10;
        }

        private double GetAngleRad()
        {
            if (double.TryParse(_tbAngle.Text, out double deg))
                return deg * Math.PI / 180.0;
            return 15 * Math.PI / 180.0;
        }

        private GeoPoint GetObjectCenter(IGeoObject obj)
        {
            var poly = obj as CADability.GeoObject.Polyline;
            if (poly != null && poly.PointCount > 0)
            {
                double sumX = 0, sumY = 0;
                for (int i = 0; i < poly.PointCount; i++)
                {
                    var pt = poly.GetPoint(i);
                    sumX += pt.x;
                    sumY += pt.y;
                }
                return new GeoPoint(sumX / poly.PointCount, sumY / poly.PointCount, 0);
            }
            return GeoPoint.Origin;
        }

        private CADability.GeoObject.Polyline ConvertToCadabilityPolyline(PlanPolyline source)
        {
            if (source == null || source.NumberOfVertices < 2) return null;
            var result = Polyline.Construct();
            for (int i = 0; i < source.NumberOfVertices; i++)
            {
                var pt = source.GetPointAt(i);
                result.AddPoint(new GeoPoint(pt.x, pt.y, 0));
            }
            if (source.Closed && source.NumberOfVertices > 2)
            {
                var first = source.GetPointAt(0);
                result.AddPoint(new GeoPoint(first.x, first.y, 0));
            }
            return result;
        }

        private PlanPolyline ConvertFromCadabilityPolyline(IGeoObject source)
        {
            var polyline = source as CADability.GeoObject.Polyline;
            if (polyline == null) return null;
            var result = new PlanPolyline();
            for (int i = 0; i < polyline.PointCount; i++)
            {
                var pt = polyline.GetPoint(i);
                result.AddVertex(pt.x, pt.y);
            }
            if (polyline.PointCount > 2)
            {
                var first = polyline.GetPoint(0);
                var last = polyline.GetPoint(polyline.PointCount - 1);
                result.Closed = Math.Abs(first.x - last.x) < 0.001 &&
                               Math.Abs(first.y - last.y) < 0.001;
            }
            return result;
        }
    }
}