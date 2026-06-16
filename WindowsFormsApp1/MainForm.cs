using CADability;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using YourCADabilityApp.Models;
using YourCADabilityApp.Services;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using YourPluginNamespace;

namespace YourCADabilityApp
{
    public partial class MainForm : Form
    {
        private Panel _drawingPanel;
        private Panel _rightPanel;
        private Button _btnWsControl;
        private ToolStripButton _btnUndo;
        private ToolStripButton _btnRedo;
        private Label _lblSelected;
        private ToolStripComboBox _historyList;
        private Panel _webViewHost;
        private ToolStripStatusLabel _statusLabel;
        private WebView2 _webView;
        private string _frontendUrl;

        private ObjectManager _objectManager;
        private GeometryService _geometryService;
        private CommandService _commandService;
        private WebSocketServer _wsServer;
        private IntegratedAppHost _appHost;
        private ViewService _viewService;
        private RenderService _renderService;
        private DxfService _dxfService;
        private ValidationService _validationService;

        private CadLinkedObject _selectedObject;
        private string _currentFile;

        private Point _panStart;
        private bool _isPanning = false;

        public MainForm()
        {
            InitializeForm();
            InitializeServices();
            SubscribeToEvents();
        }

        private void InitializeServices()
        {
            _appHost = new IntegratedAppHost(AddLog);
            _appHost.ConfigureEnvironment();

            _geometryService = new GeometryService();
            _objectManager = new ObjectManager(_geometryService);
            _viewService = new ViewService();
            _renderService = new RenderService(_viewService);
            _dxfService = new DxfService();
            _validationService = new ValidationService(_geometryService);

            _objectManager.ObjectsChanged += () =>
            {
                if (_selectedObject != null && !_objectManager.Objects.Contains(_selectedObject))
                {
                    _selectedObject = null;
                    if (_lblSelected != null) _lblSelected.Text = "Выбран: (нет)";
                }
                _drawingPanel?.Invalidate();
            };
            _objectManager.HistoryChanged += UpdateHistoryUI;

            _commandService = new CommandService(_objectManager, _geometryService, _validationService);
            _commandService.OnLog = s => { try { AddLog(s); } catch { } };
            _commandService.RequestRefresh = () => { try { Invoke(new Action(() => _drawingPanel?.Invalidate())); } catch { } };
            _commandService.GetObjects = () => _objectManager.Objects;

            try
            {
                _wsServer = new WebSocketServer(_commandService);
                _wsServer.Start();
                AddLog("WebSocket server started");
                if (_btnWsControl != null) _btnWsControl.Text = "Stop WS";
            }
            catch (Exception ex)
            {
                AddLog("Не удалось запустить WebSocket сервер: " + ex.ToString());
                if (_btnWsControl != null) _btnWsControl.Text = "Start WS";
            }

            _appHost.Start();
            WaitForFrontendAndNavigate();
        }

        private void InitializeForm()
        {
            this.Text = "CADability DXF Редактор";
            this.Size = new Size(1400, 800);
            this.MinimumSize = new Size(900, 600);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(30, 30, 30);

            var menuStrip = new MenuStrip();
            menuStrip.Renderer = new DarkToolStripRenderer();
            menuStrip.BackColor = Color.FromArgb(30, 30, 30);
            menuStrip.ForeColor = Color.White;

            var fileMenu = new ToolStripMenuItem("Файл") { ForeColor = Color.White };
            var openMenuItem = new ToolStripMenuItem("Открыть DXF", null, OpenFile_Click) { ForeColor = Color.White };
            openMenuItem.ShortcutKeys = Keys.Control | Keys.O;
            var saveMenuItem = new ToolStripMenuItem("Сохранить", null, SaveFile_Click) { ForeColor = Color.White };
            saveMenuItem.ShortcutKeys = Keys.Control | Keys.S;
            var saveAsMenuItem = new ToolStripMenuItem("Сохранить как...", null, SaveAsFile_Click) { ForeColor = Color.White };
            saveAsMenuItem.ShortcutKeys = Keys.Control | Keys.Shift | Keys.S;
            var settingsMenuItem = new ToolStripMenuItem("Настройки", null, (s, e) => new SettingsForm().ShowDialog()) { ForeColor = Color.White };
            var exitMenuItem = new ToolStripMenuItem("Выход", null, (s, e) => Application.Exit()) { ForeColor = Color.White };

            fileMenu.DropDownItems.AddRange(new ToolStripItem[] {
                openMenuItem,
                new ToolStripSeparator(),
                saveMenuItem,
                saveAsMenuItem,
                new ToolStripSeparator(),
                settingsMenuItem,
                new ToolStripSeparator(),
                exitMenuItem
            });
            menuStrip.Items.Add(fileMenu);

            _btnUndo = new ToolStripButton("Undo") { Enabled = false };
            _btnRedo = new ToolStripButton("Redo") { Enabled = false };
            _historyList = new ToolStripComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
            _btnUndo.Click += (s, e) => { _objectManager?.Undo(); AddLog("Откат изменения"); };
            _btnRedo.Click += (s, e) => { _objectManager?.Redo(); AddLog("Повтор изменения"); };
            menuStrip.Items.Add(new ToolStripSeparator());
            menuStrip.Items.Add(_btnUndo);
            menuStrip.Items.Add(_btnRedo);
            menuStrip.Items.Add(new ToolStripLabel("История:"));
            menuStrip.Items.Add(_historyList);

            var statusStrip = new StatusStrip();
            statusStrip.BackColor = Color.FromArgb(30, 30, 30);
            statusStrip.ForeColor = Color.White;
            _statusLabel = new ToolStripStatusLabel("Готов");
            _statusLabel.ForeColor = Color.LightGreen;
            statusStrip.Items.Add(_statusLabel);

            _drawingPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(20, 20, 20)
            };
            _drawingPanel.Paint += DrawingPanel_Paint;
            _drawingPanel.MouseWheel += DrawingPanel_MouseWheel;
            _drawingPanel.MouseDown += DrawingPanel_MouseDown;
            _drawingPanel.MouseMove += DrawingPanel_MouseMove;
            _drawingPanel.MouseUp += DrawingPanel_MouseUp;
            _drawingPanel.MouseClick += DrawingPanel_MouseClick;

            _rightPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 480,
                BackColor = Color.FromArgb(30, 30, 30),
                Padding = new Padding(8)
            };

            _lblSelected = new Label { Text = "Выбран: (нет)", AutoSize = false, Width = 340, Height = 28, BorderStyle = BorderStyle.FixedSingle, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White };
            _webViewHost = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };

            _btnWsControl = new Button { Text = "Start WS", Dock = DockStyle.Top, Height = 28, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(60, 60, 60) };
            _btnWsControl.Click += (s, e) =>
            {
                try
                {
                    if (_wsServer == null)
                    {
                        _wsServer = new WebSocketServer(_commandService);
                    }
                    if (_wsServer.IsRunning)
                    {
                        _wsServer.Stop();
                        AddLog("WebSocket server stopped");
                        _btnWsControl.Text = "Start WS";
                    }
                    else
                    {
                        _wsServer.Start();
                        AddLog("WebSocket server started (manual)");
                        _btnWsControl.Text = "Stop WS";
                    }
                }
                catch (Exception ex)
                {
                    AddLog("Ошибка при управлении WebSocket сервером: " + ex.ToString());
                }
            };

            _rightPanel.Controls.Add(_webViewHost);
            _rightPanel.Controls.Add(_btnWsControl);

            _frontendUrl = IntegratedAppHost.GetFrontendUrl();
            if (string.IsNullOrWhiteSpace(_frontendUrl))
                _frontendUrl = "about:blank";

#if USE_WEBVIEW2
            try
            {
                _webView = new WebView2();
                _webView.Dock = DockStyle.Fill;
                _webViewHost.Controls.Add(_webView);

                _webView.CoreWebView2InitializationCompleted += (s, ev) =>
                {
                    if (ev.IsSuccess)
                    {
                        ConfigureFrontendVirtualHost();
                    }
                    WaitForFrontendAndNavigate();
                };
                _ = _webView.EnsureCoreWebView2Async(null).ContinueWith(t =>
                {
                    if (t.IsFaulted) this.Invoke(new Action(() => AddLog("WebView2 init failed: " + (t.Exception?.GetBaseException().Message ?? ""))));
                    else this.Invoke(new Action(() => { if (_statusLabel != null) _statusLabel.Text = "WS: WebView2 embedded"; }));
                });
            }
            catch (Exception ex)
            {
                AddLog("Ошибка инициализации WebView2: " + ex.Message);
            }
#else
            _webViewHost.Controls.Clear();
            var lb = new Label { Text = _frontendUrl, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            _webViewHost.Controls.Add(lb);
            AddLog("WebView2 not enabled in build. Use button to open frontend in browser.");
#endif

            this.Controls.Add(_drawingPanel);
            this.Controls.Add(_rightPanel);
            this.Controls.Add(menuStrip);
            this.Controls.Add(statusStrip);

            menuStrip.BringToFront();
            statusStrip.BringToFront();
        }

        private void SubscribeToEvents()
        {
        }

        private void UpdateHistoryUI()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(UpdateHistoryUI));
                return;
            }

            if (_objectManager == null) return;

            if (_btnUndo != null) _btnUndo.Enabled = _objectManager.CanUndo;
            if (_btnRedo != null) _btnRedo.Enabled = _objectManager.CanRedo;

            if (_historyList != null)
            {
                _historyList.ComboBox.BeginUpdate();
                try
                {
                    _historyList.Items.Clear();
                    for (int i = 0; i < _objectManager.History.Count; i++)
                    {
                        var marker = i == _objectManager.HistoryIndex ? "▶ " : "  ";
                        _historyList.Items.Add(marker + _objectManager.History[i].Description);
                    }
                    if (_objectManager.HistoryIndex >= 0 && _objectManager.HistoryIndex < _historyList.Items.Count)
                    {
                        _historyList.SelectedIndex = _objectManager.HistoryIndex;
                    }
                    else if (_historyList.Items.Count == 0)
                    {
                        _historyList.Text = string.Empty;
                    }
                }
                finally
                {
                    _historyList.ComboBox.EndUpdate();
                }
            }
        }

        private void ConfigureFrontendVirtualHost()
        {
#if USE_WEBVIEW2
            try
            {
                var distPath = IntegratedAppHost.GetFrontendDistPath();
                if (!string.IsNullOrWhiteSpace(distPath) && System.IO.Directory.Exists(distPath))
                {
                    _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                        IntegratedAppHost.FrontendVirtualHost,
                        distPath,
                        CoreWebView2HostResourceAccessKind.Allow);
                    AddLog("AI Chat build подключен через https://" + IntegratedAppHost.FrontendVirtualHost);
                }
            }
            catch (Exception ex)
            {
                AddLog("Не удалось подключить build чата: " + ex.Message);
            }
#endif
        }

        private void NavigateFrontend()
        {
#if USE_WEBVIEW2
            try
            {
                if (_webView?.CoreWebView2 != null && !string.IsNullOrWhiteSpace(_frontendUrl))
                {
                    _webView.CoreWebView2.Navigate(_frontendUrl);
                    AddLog("Открыт встроенный чат: " + _frontendUrl);
                }
            }
            catch (Exception ex)
            {
                AddLog("Не удалось открыть чат в WebView2: " + ex.Message);
            }
#endif
        }

        private async void WaitForFrontendAndNavigate()
        {
            for (var attempt = 0; attempt < 40; attempt++)
            {
                if (IntegratedAppHost.IsFrontendRunning())
                {
                    _frontendUrl = IntegratedAppHost.GetFrontendUrl();
                    NavigateFrontend();
                    return;
                }

                await Task.Delay(500);
            }

            AddLog("AI Chat build не найден. Выполните npm run build в apps\\aichat.");
            NavigateFrontend();
        }

        private void OpenFile_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "DXF файлы (*.dxf)|*.dxf|Все файлы (*.*)|*.*";
                dialog.Title = "Выберите DXF файл";

                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    LoadDXFFile(dialog.FileName);
                }
            }
        }

        private void SaveFile_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_currentFile))
            {
                SaveAsFile_Click(sender, e);
            }
            else
            {
                SaveDXFFile(_currentFile);
            }
        }

        private void SaveAsFile_Click(object sender, EventArgs e)
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = "DXF файлы (*.dxf)|*.dxf";
                dialog.Title = "Сохранить DXF файл";
                dialog.FileName = string.IsNullOrEmpty(_currentFile) ? "output.dxf" : System.IO.Path.GetFileName(_currentFile);

                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    _currentFile = dialog.FileName;
                    SaveDXFFile(_currentFile);
                }
            }
        }

        private void LoadDXFFile(string filePath)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                var dxfData = DxfIO.ReadAllData(filePath);

                var polylines = new List<CADability.GeoObject.Polyline>();
                var circles = new List<CircleData>();
                var texts = new List<DxfText>();

                foreach (var poly in dxfData.Polylines)
                {
                    var cadPoly = _geometryService.ConvertToCadabilityPolyline(poly);
                    if (cadPoly != null)
                        polylines.Add(cadPoly);
                }

                foreach (var circle in dxfData.Circles)
                {
                    if (circle.Radius > 0 && circle.Radius < 1e9 &&
                        !double.IsNaN(circle.X) && !double.IsNaN(circle.Y))
                    {
                        var circleData = new CircleData
                        {
                            Original = circle,
                            Visual = _geometryService.ConvertCircleToPolyline(circle)
                        };
                        circles.Add(circleData);
                    }
                }

                foreach (var text in dxfData.Texts)
                {
                    if (text.Height > 0 && text.Height < 1e6 &&
                        !double.IsNaN(text.X) && !double.IsNaN(text.Y))
                    {
                        texts.Add(text);
                    }
                }

                _objectManager.BuildLinkedObjects(polylines, circles, texts);

                _currentFile = filePath;
                _selectedObject = null;
                _lblSelected.Text = "Выбран: (нет)";

                FitToView();
                _drawingPanel.Invalidate();

                AddLog($"✓ Загружено: объектов {_objectManager.Objects.Count}, кругов {circles.Count}, текстов {texts.Count}");
            }
            catch (Exception ex)
            {
                AddLog($"✗ Ошибка загрузки: {ex.Message}");
                MessageBox.Show($"Ошибка: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void SaveDXFFile(string filePath)
        {
            try
            {
                Cursor = Cursors.WaitCursor;

                var exportPolylines = new List<PlanPolyline>();
                var exportCircles = new List<DxfCircle>();
                var exportTexts = new List<DxfText>();

                foreach (var obj in _objectManager.Objects)
                {
                    var circleData = _objectManager.Circles.FirstOrDefault(c => ReferenceEquals(c.Visual, obj.Boundary));

                    if (circleData != null)
                    {
                        circleData.UpdateFromVisual();
                        exportCircles.Add(circleData.Original);
                    }
                    else
                    {
                        var planPoly = _geometryService.ConvertFromCadabilityPolyline(obj.Boundary);
                        if (planPoly != null && planPoly.NumberOfVertices >= 2)
                            exportPolylines.Add(planPoly);
                    }

                    if (obj.Label != null)
                        exportTexts.Add(obj.Label);
                }

                _dxfService.ExportWithCirclesAndText(filePath, exportPolylines, exportCircles, exportTexts);

                AddLog($"✓ Сохранено: {exportPolylines.Count} линий, {exportCircles.Count} кругов, {exportTexts.Count} текстов");
                MessageBox.Show($"Файл сохранен!", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AddLog($"✗ Ошибка сохранения: {ex.Message}");
                MessageBox.Show($"Ошибка сохранения:\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void FitToView()
        {
            _viewService.FitToView(_objectManager.Objects, _drawingPanel.Width, _drawingPanel.Height,
                out double newScale, out double newOffsetX, out double newOffsetY);

            _viewService.Scale = newScale;
            _viewService.OffsetX = newOffsetX;
            _viewService.OffsetY = newOffsetY;
        }

        private void MoveSelected(GeoVector delta)
        {
            if (_selectedObject == null)
            {
                AddLog("Сначала выберите объект!");
                return;
            }

            try
            {
                _objectManager.MoveObject(_selectedObject, delta);

                var result = _validationService.ValidateAll(_objectManager.Objects);
                if (!result.ShouldContinue())
                {
                    _objectManager.Undo();
                    return;
                }

                _drawingPanel.Invalidate();
                AddLog($"✓ Перемещён на ({delta.x:F1}, {delta.y:F1})");
            }
            catch (Exception ex)
            {
                AddLog($"✗ Ошибка: {ex.Message}");
            }
        }

        private void RotateSelected(double angleRad)
        {
            if (_selectedObject == null)
            {
                AddLog("Сначала выберите объект!");
                return;
            }

            try
            {
                var center = _geometryService.GetObjectCenter(_selectedObject);
                _objectManager.RotateObject(_selectedObject, angleRad, center);

                var result = _validationService.ValidateAll(_objectManager.Objects);
                if (!result.ShouldContinue())
                {
                    _objectManager.Undo();
                    return;
                }

                _drawingPanel.Invalidate();
                AddLog($"✓ Повёрнут на {angleRad * 180 / Math.PI:F1}°");
            }
            catch (Exception ex)
            {
                AddLog($"✗ Ошибка: {ex.Message}");
            }
        }

        private void DeleteSelected()
        {
            if (_selectedObject == null)
            {
                AddLog("Сначала выберите объект!");
                return;
            }

            _objectManager.RemoveObject(_selectedObject);
            _selectedObject = null;
            _lblSelected.Text = "Выбран: (нет)";
            _drawingPanel.Invalidate();
            AddLog("✓ Объект удалён");
        }

        private void SwapWithSecond()
        {
            if (_selectedObject == null)
            {
                AddLog("Сначала выберите первый объект!");
                return;
            }

            var second = _objectManager.Objects.FirstOrDefault(o => !ReferenceEquals(o, _selectedObject));
            if (second == null)
            {
                AddLog("Не найден второй объект для обмена");
                return;
            }

            _objectManager.SwapObjects(_selectedObject, second);

            var result = _validationService.ValidateAll(_objectManager.Objects);
            if (!result.ShouldContinue())
            {
                _objectManager.Undo();
                return;
            }

            _drawingPanel.Invalidate();
            AddLog("✓ Объекты поменяны местами");
        }

        private void PickObject()
        {
            AddLog("Щёлкните по контуру или цифре объекта...");
        }

        private void ClearSelection()
        {
            _selectedObject = null;
            _lblSelected.Text = "Выбран: (нет)";
            _drawingPanel.Invalidate();
            AddLog("Выбор сброшен");
        }

        private void DrawingPanel_Paint(object sender, PaintEventArgs e)
        {
            _renderService.Render(e.Graphics, _objectManager.Objects, _selectedObject,
                _viewService.Scale, _viewService.OffsetX, _viewService.OffsetY);
        }

        private void DrawingPanel_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            var clickPoint = _viewService.ScreenToWorld(e.X, e.Y);

            CadLinkedObject closest = null;
            double minDist = double.MaxValue;

            foreach (var obj in _objectManager.Objects)
            {
                if (obj.Boundary != null)
                {
                    double dist = _geometryService.DistanceToPolyline(clickPoint, obj.Boundary);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        closest = obj;
                    }
                }

                if (obj.Label != null)
                {
                    double dx = clickPoint.x - obj.Label.X;
                    double dy = clickPoint.y - obj.Label.Y;
                    double textDist = Math.Sqrt(dx * dx + dy * dy);

                    if (textDist < minDist)
                    {
                        minDist = textDist;
                        closest = obj;
                    }
                }
            }

            double threshold = 10.0 / _viewService.Scale;
            if (closest != null && minDist <= threshold)
            {
                _selectedObject = closest;
                _lblSelected.Text = $"Выбран: {closest.DisplayName}";
                _drawingPanel.Invalidate();
                AddLog($"Выбран объект: {closest.DisplayName}");
            }
        }

        private void DrawingPanel_MouseWheel(object sender, MouseEventArgs e)
        {
            double factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
            _viewService.Zoom(factor, e.X, e.Y);
            _drawingPanel.Invalidate();
        }

        private void DrawingPanel_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                _isPanning = true;
                _panStart = new Point(e.X, e.Y);
                _drawingPanel.Cursor = Cursors.Hand;
            }
        }

        private void DrawingPanel_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning) return;
            int deltaX = e.X - _panStart.X;
            int deltaY = e.Y - _panStart.Y;
            _viewService.Pan(deltaX, deltaY);
            _panStart = new Point(e.X, e.Y);
            _drawingPanel.Invalidate();
        }

        private void DrawingPanel_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                _isPanning = false;
                _drawingPanel.Cursor = Cursors.Default;
            }
        }

        private void AddLog(string text)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AddLog(text)));
                return;
            }

            try
            {
                if (_statusLabel != null) _statusLabel.Text = text;
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { _wsServer?.Stop(); } catch { }
            try { _appHost?.Dispose(); } catch { }
            base.OnFormClosing(e);
        }
    }

    public class DarkToolStripRenderer : ToolStripProfessionalRenderer
    {
        public DarkToolStripRenderer() : base(new DarkColorTable()) { }
    }

    public class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Color.FromArgb(45, 45, 45);
        public override Color ImageMarginGradientBegin => Color.FromArgb(45, 45, 45);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(45, 45, 45);
        public override Color ImageMarginGradientEnd => Color.FromArgb(45, 45, 45);
        public override Color MenuBorder => Color.Gray;
        public override Color MenuItemBorder => Color.FromArgb(80, 80, 80);
        public override Color MenuItemSelected => Color.FromArgb(80, 80, 80);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(80, 80, 80);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(80, 80, 80);
        public override Color MenuStripGradientBegin => Color.FromArgb(30, 30, 30);
        public override Color MenuStripGradientEnd => Color.FromArgb(30, 30, 30);
    }
}
