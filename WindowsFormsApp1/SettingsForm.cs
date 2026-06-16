using System;
using System.Drawing;
using System.Windows.Forms;
using YourCADabilityApp.Services;

namespace YourCADabilityApp
{
    public class SettingsForm : Form
    {
        private ComboBox _cbOllamaModel;
        private Button _btnLoadCsv;
        private Label _lblCsvStatus;
        private Button _btnSave;
        private Button _btnCancel;

        public SettingsForm()
        {
            InitializeComponent();
            LoadSettings();
        }

        private void InitializeComponent()
        {
            this.Text = "Настройки";
            this.Size = new Size(500, 350);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(30, 30, 30);
            this.ForeColor = Color.White;

            var titleFont = new Font("Segoe UI", 14, FontStyle.Bold);
            var labelFont = new Font("Segoe UI", 10);

            var lblTitle = new Label
            {
                Text = "Настройки приложения",
                Font = titleFont,
                Location = new Point(20, 20),
                AutoSize = true,
                ForeColor = Color.FromArgb(200, 200, 200)
            };
            this.Controls.Add(lblTitle);

            var lblModel = new Label
            {
                Text = "Модель Ollama:",
                Font = labelFont,
                Location = new Point(20, 80),
                AutoSize = true
            };
            this.Controls.Add(lblModel);

            _cbOllamaModel = new ComboBox
            {
                Location = new Point(150, 78),
                Width = 300,
                Font = labelFont,
                BackColor = Color.FromArgb(45, 45, 45),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _cbOllamaModel.Items.AddRange(new object[] { "llama3", "mistral", "gemma", "phi3" });
            this.Controls.Add(_cbOllamaModel);

            var lblMatrix = new Label
            {
                Text = "Матрица норм:",
                Font = labelFont,
                Location = new Point(20, 140),
                AutoSize = true
            };
            this.Controls.Add(lblMatrix);

            _btnLoadCsv = new Button
            {
                Text = "Загрузить CSV",
                Location = new Point(150, 135),
                Width = 150,
                Height = 30,
                Font = labelFont,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(60, 60, 60),
                Cursor = Cursors.Hand
            };
            _btnLoadCsv.FlatAppearance.BorderColor = Color.Gray;
            _btnLoadCsv.Click += BtnLoadCsv_Click;
            this.Controls.Add(_btnLoadCsv);

            _lblCsvStatus = new Label
            {
                Text = "Нет загруженного файла",
                Font = new Font("Segoe UI", 9),
                Location = new Point(150, 175),
                Size = new Size(300, 40),
                ForeColor = Color.Gray
            };
            this.Controls.Add(_lblCsvStatus);

            _btnSave = new Button
            {
                Text = "Сохранить",
                Location = new Point(240, 250),
                Width = 100,
                Height = 35,
                Font = labelFont,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 120, 215),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            _btnSave.FlatAppearance.BorderSize = 0;
            _btnSave.Click += BtnSave_Click;
            this.Controls.Add(_btnSave);

            _btnCancel = new Button
            {
                Text = "Отмена",
                Location = new Point(350, 250),
                Width = 100,
                Height = 35,
                Font = labelFont,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(60, 60, 60),
                Cursor = Cursors.Hand
            };
            _btnCancel.FlatAppearance.BorderColor = Color.Gray;
            _btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };
            this.Controls.Add(_btnCancel);
        }

        private void LoadSettings()
        {
            var settings = SettingsManager.Instance.CurrentSettings;
            _cbOllamaModel.Text = settings.OllamaModelName;

            if (settings.DistanceMatrix != null)
            {
                _lblCsvStatus.Text = $"Загружена матрица: {settings.DistanceMatrix.GetLength(0)}x{settings.DistanceMatrix.GetLength(1)}\n{settings.LastCsvPath}";
                _lblCsvStatus.ForeColor = Color.LightGreen;
            }

            LoadOllamaModelsAsync();
        }

        private async void LoadOllamaModelsAsync()
        {
            try
            {
                using (var client = new System.Net.Http.HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(2);
                    var response = await client.GetStringAsync("http://localhost:11434/api/tags");
                    var models = new System.Collections.Generic.List<string>();
                    
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(response, "\"name\"\\s*:\\s*\"([^\"]+)\""))
                    {
                        models.Add(m.Groups[1].Value);
                    }

                    if (models.Count > 0)
                    {
                        this.Invoke((MethodInvoker)delegate
                        {
                            var current = _cbOllamaModel.Text;
                            _cbOllamaModel.Items.Clear();
                            _cbOllamaModel.Items.AddRange(models.ToArray());
                            if (models.Contains(current))
                            {
                                _cbOllamaModel.Text = current;
                            }
                        });
                    }
                }
            }
            catch { }
        }

        private void BtnLoadCsv_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog { Filter = "CSV файлы (*.csv)|*.csv|Все файлы (*.*)|*.*", Title = "Выберите матрицу расстояний" })
            {
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    if (SettingsManager.Instance.LoadDistanceMatrixCsv(dlg.FileName, out string error))
                    {
                        var settings = SettingsManager.Instance.CurrentSettings;
                        _lblCsvStatus.Text = $"Загружена матрица: {settings.DistanceMatrix.GetLength(0)}x{settings.DistanceMatrix.GetLength(1)}\n{settings.LastCsvPath}";
                        _lblCsvStatus.ForeColor = Color.LightGreen;
                    }
                    else
                    {
                        _lblCsvStatus.Text = $"Ошибка: {error}";
                        _lblCsvStatus.ForeColor = Color.IndianRed;
                        MessageBox.Show($"Не удалось загрузить CSV:\n{error}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            var model = _cbOllamaModel.Text.Trim();
            if (string.IsNullOrEmpty(model))
            {
                MessageBox.Show("Введите или выберите модель Ollama", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SettingsManager.Instance.SaveOllamaModel(model);
            
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
