using System;
using System.Windows.Forms;

namespace YourCADabilityApp
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            // Load .env file into environment variables so services pick up settings
            try
            {
                var envFile = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".env");
                if (System.IO.File.Exists(envFile))
                {
                    foreach (var line in System.IO.File.ReadAllLines(envFile))
                    {
                        var t = line?.Trim();
                        if (string.IsNullOrEmpty(t) || t.StartsWith("#")) continue;
                        var idx = t.IndexOf('=');
                        if (idx <= 0) continue;
                        var key = t.Substring(0, idx).Trim();
                        var val = t.Substring(idx + 1).Trim();
                        Environment.SetEnvironmentVariable(key, val);
                    }
                }
            }
            catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}