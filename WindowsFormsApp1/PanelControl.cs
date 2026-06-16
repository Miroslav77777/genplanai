using System.Drawing;
using System.Windows.Forms;

namespace YourCADabilityApp
{
    public class PanelControl : UserControl
    {
        public PanelControl()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.White;

            var label = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Arial", 12),
                Text = "ПАНЕЛЬ РАБОТАЕТ",
                BackColor = Color.White,
                ForeColor = Color.Black
            };

            Controls.Add(label);
        }
    }
}