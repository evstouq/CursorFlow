using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CursorFlowApp
{
    internal class AppContext : ApplicationContext
    {
        private readonly Settings _settings;
        private readonly OverlayForm _overlay;
        private readonly SettingsForm _settingsForm;
        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _openItem;
        private readonly ToolStripMenuItem _toggleItem;
        private readonly ToolStripMenuItem _restoreItem;
        private Icon _ownedTrayIcon;
        private readonly ToolStripMenuItem _exitItem;

        public AppContext()
        {
            _settings = Settings.Load();
            Loc.Load(_settings.Language);

            _overlay = new OverlayForm(_settings);
            _settingsForm = new SettingsForm(_settings, _overlay);

            ContextMenuStrip menu = new ContextMenuStrip();
            _openItem = new ToolStripMenuItem();
            _openItem.Font = new Font(_openItem.Font, FontStyle.Bold);
            _openItem.Click += delegate { ShowSettings(); };
            menu.Items.Add(_openItem);

            _toggleItem = new ToolStripMenuItem();
            _toggleItem.Click += delegate { _overlay.SetEnabled(!_settings.Enabled); };
            menu.Items.Add(_toggleItem);

            menu.Items.Add(new ToolStripSeparator());

            _restoreItem = new ToolStripMenuItem();
            _restoreItem.Click += delegate
            {
                _overlay.SetEnabled(false);
                Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
            };
            menu.Items.Add(_restoreItem);

            _exitItem = new ToolStripMenuItem();
            _exitItem.Click += delegate { ExitApp(); };
            menu.Items.Add(_exitItem);

            _tray = new NotifyIcon();
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += delegate { ShowSettings(); };
            UpdateTrayVisuals();
            _tray.Visible = true;

            _overlay.ActiveStateChanged += delegate(bool enabled)
            {
                _toggleItem.Text = enabled ? Loc.T("app.tray.pause") : Loc.T("app.tray.resume");
                _settingsForm.SyncEnabled(enabled);
            };

            _settingsForm.LanguageOrThemeChanged += delegate
            {
                UpdateTrayVisuals();
            };

            AppDomain.CurrentDomain.ProcessExit += delegate { _overlay.RestoreSystemCursors(); };
            AppDomain.CurrentDomain.UnhandledException += delegate { _overlay.RestoreSystemCursors(); };
            Application.ApplicationExit += delegate { _overlay.RestoreSystemCursors(); };

            _overlay.Show();
        }

        private void UpdateTrayVisuals()
        {
            ThemePalette p = ThemePalette.ForMode(_settings.Theme);
            _tray.Text = Loc.T("app.tray.tooltip");
            _openItem.Text = Loc.T("app.tray.settings");
            _toggleItem.Text = _settings.Enabled ? Loc.T("app.tray.pause") : Loc.T("app.tray.resume");
            _restoreItem.Text = Loc.T("app.tray.restore");
            _exitItem.Text = Loc.T("app.tray.exit");
            _tray.ContextMenuStrip.Renderer = new ThemedMenuRenderer(p);
            _tray.ContextMenuStrip.BackColor = p.CardBg;
            _tray.ContextMenuStrip.ForeColor = p.TextPrimary;
            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "app.ico");
            Icon nextIcon = null;
            if (File.Exists(icoPath))
            {
                try { nextIcon = new Icon(icoPath, 32, 32); } catch { }
            }
            if (nextIcon == null) nextIcon = CreateTrayIcon(p.Accent);
            _tray.Icon = nextIcon;
            if (_ownedTrayIcon != null) { try { _ownedTrayIcon.Dispose(); } catch { } }
            _ownedTrayIcon = nextIcon;
        }

        private void ShowSettings()
        {
            if (!_settingsForm.Visible) _settingsForm.Show();
            _settingsForm.WindowState = FormWindowState.Normal;
            _settingsForm.Activate();
        }

        private void ExitApp()
        {
            _tray.Visible = false;
            _tray.Dispose();
            if (_ownedTrayIcon != null) { try { _ownedTrayIcon.Dispose(); } catch { } _ownedTrayIcon = null; }
            _overlay.RestoreSystemCursors();
            _overlay.Close();
            _settingsForm.Dispose();
            CursorRenderer.ClearCustomCache();
            ExitThread();
        }

        private static Icon CreateTrayIcon(Color accent)
        {
            using (Bitmap bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (GraphicsPath bg = UiDraw.RoundedRect(new RectangleF(1, 1, 30, 30), 9f))
                using (Brush b = new SolidBrush(accent))
                    g.FillPath(b, bg);

                Settings s = new Settings();
                s.Size = 18f;
                s.OutlineWidth = 1.2f;
                s.EnableShadow = false;
                s.FillColorArgb = Color.White.ToArgb();
                s.OutlineColorArgb = Color.FromArgb(20, 20, 24).ToArgb();
                CursorRenderer.DrawCursor(g, CursorKind.Arrow, s, 10f, 6f, -6f, 1f);
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tmp.Clone();
                    }
                }
                finally
                {
                    Native.DestroyIcon(hIcon);
                }
            }
        }
    }

    internal static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--restore", StringComparison.OrdinalIgnoreCase))
            {
                Native.SystemParametersInfo(Native.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                return;
            }

            try
            {
                if (!Native.SetProcessDpiAwarenessContext(Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                    Native.SetProcessDPIAware();
            }
            catch
            {
                try { Native.SetProcessDPIAware(); } catch { }
            }

            bool createdNew;
            _mutex = new Mutex(true, "Local\\CursorFlow_SingleInstance", out createdNew);
            if (!createdNew)
            {
                Loc.Load(Settings.Load().Language);
                MessageBox.Show(Loc.T("app.already_running"), "CursorFlow", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new AppContext());
            GC.KeepAlive(_mutex);
        }
    }
}
