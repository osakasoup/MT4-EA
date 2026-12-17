using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MiniClock
{
    public enum ClockMode
    {
        Digital = 0,
        Analog = 1
    }

    public enum ClockTheme
    {
        Dark = 0,
        Light = 1,
        Neon = 2,
        Minimal = 3
    }

    public enum ClockSize
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    internal static class NativeMethods
    {
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int ULW_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public const int HWND_BROADCAST = 0xffff;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int x;
            public int y;
            public POINT(int x, int y) { this.x = x; this.y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int cx, int cy) { this.cx = cx; this.cy = cy; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);
    }

    internal class ClockSettings
    {
        public ClockMode Mode = ClockMode.Digital;
        public ClockTheme Theme = ClockTheme.Dark;
        public ClockSize Size = ClockSize.Medium;
        public bool AlwaysOnTop = true;
        public bool Use24Hour = true;
        public bool ShowSeconds = true;
        public bool ShowDate = true;
        public double Opacity = 0.95;
        public int PosX = int.MinValue;
        public int PosY = int.MinValue;

        private static string GetFilePath()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "MiniClock");
            return Path.Combine(dir, "settings.txt");
        }

        public static ClockSettings Load()
        {
            ClockSettings s = new ClockSettings();
            try
            {
                string path = GetFilePath();
                if (!File.Exists(path)) return s;
                string[] lines = File.ReadAllLines(path);
                foreach (string raw in lines)
                {
                    int idx = raw.IndexOf('=');
                    if (idx <= 0) continue;
                    string key = raw.Substring(0, idx).Trim();
                    string val = raw.Substring(idx + 1).Trim();
                    int intVal;
                    bool boolVal;
                    double dblVal;
                    if (key == "Mode" && int.TryParse(val, out intVal) && Enum.IsDefined(typeof(ClockMode), intVal))
                        s.Mode = (ClockMode)intVal;
                    else if (key == "Theme" && int.TryParse(val, out intVal) && Enum.IsDefined(typeof(ClockTheme), intVal))
                        s.Theme = (ClockTheme)intVal;
                    else if (key == "Size" && int.TryParse(val, out intVal) && Enum.IsDefined(typeof(ClockSize), intVal))
                        s.Size = (ClockSize)intVal;
                    else if (key == "AlwaysOnTop" && bool.TryParse(val, out boolVal))
                        s.AlwaysOnTop = boolVal;
                    else if (key == "Use24Hour" && bool.TryParse(val, out boolVal))
                        s.Use24Hour = boolVal;
                    else if (key == "ShowSeconds" && bool.TryParse(val, out boolVal))
                        s.ShowSeconds = boolVal;
                    else if (key == "ShowDate" && bool.TryParse(val, out boolVal))
                        s.ShowDate = boolVal;
                    else if (key == "Opacity" && double.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dblVal))
                        s.Opacity = Math.Max(0.35, Math.Min(1.0, dblVal));
                    else if (key == "PosX" && int.TryParse(val, out intVal))
                        s.PosX = intVal;
                    else if (key == "PosY" && int.TryParse(val, out intVal))
                        s.PosY = intVal;
                }
            }
            catch
            {
                // Ignore corrupt settings file and fall back to defaults
            }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = GetFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                List<string> lines = new List<string>();
                lines.Add("Mode=" + ((int)Mode).ToString());
                lines.Add("Theme=" + ((int)Theme).ToString());
                lines.Add("Size=" + ((int)Size).ToString());
                lines.Add("AlwaysOnTop=" + AlwaysOnTop.ToString());
                lines.Add("Use24Hour=" + Use24Hour.ToString());
                lines.Add("ShowSeconds=" + ShowSeconds.ToString());
                lines.Add("ShowDate=" + ShowDate.ToString());
                lines.Add("Opacity=" + Opacity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                lines.Add("PosX=" + PosX.ToString());
                lines.Add("PosY=" + PosY.ToString());
                File.WriteAllLines(path, lines.ToArray());
            }
            catch
            {
                // Ignore save failures
            }
        }
    }

    internal struct ThemePalette
    {
        public Color BgTop;
        public Color BgBottom;
        public Color Border;
        public Color HoverBorder;
        public Color PrimaryText;
        public Color SecondaryText;
        public Color Accent;
        public Color ShadowColor;
        public Color ButtonBg;
        public Color ButtonHoverBg;
        public Color CloseHoverBg;
        public bool MinimalHud;
    }

    public class MiniClockForm : Form
    {
        private readonly ClockSettings _settings;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly ContextMenuStrip _menu;
        private readonly NotifyIcon _trayIcon;
        private readonly Icon _appIcon;
        private readonly int _wmShowMe;

        private float _dpiScale = 1.0f;
        private bool _isDragging = false;
        private Point _dragStartScreen;
        private Point _dragStartForm;
        private bool _isHovered = false;
        private bool _hoverClose = false;
        private bool _hoverMenu = false;

        private RectangleF _closeButtonRect;
        private RectangleF _menuButtonRect;

        private int _lastRenderedSecond = -1;
        private string _lastRenderedKey = "";

        // Menu items for syncing check states
        private ToolStripMenuItem _miDigital;
        private ToolStripMenuItem _miAnalog;
        private ToolStripMenuItem _miTopMost;
        private ToolStripMenuItem _mi24Hour;
        private ToolStripMenuItem _miShowSeconds;
        private ToolStripMenuItem _miShowDate;
        private ToolStripMenuItem _miThemeDark;
        private ToolStripMenuItem _miThemeLight;
        private ToolStripMenuItem _miThemeNeon;
        private ToolStripMenuItem _miThemeMinimal;
        private ToolStripMenuItem _miSizeSmall;
        private ToolStripMenuItem _miSizeMedium;
        private ToolStripMenuItem _miSizeLarge;
        private readonly Dictionary<int, ToolStripMenuItem> _opacityItems = new Dictionary<int, ToolStripMenuItem>();

        private static readonly string[] WeekdaysZh = new string[]
        {
            "週日", "週一", "週二", "週三", "週四", "週五", "週六"
        };

        public MiniClockForm(int wmShowMe)
        {
            _wmShowMe = wmShowMe;
            _settings = ClockSettings.Load();

            using (Graphics g = CreateGraphics())
            {
                _dpiScale = g.DpiX / 96.0f;
            }

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = _settings.AlwaysOnTop;
            Text = "小時鐘";

            _appIcon = CreateClockIcon();
            Icon = _appIcon;

            _menu = BuildContextMenu();

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "小時鐘 (右鍵設定 / 左鍵顯示)";
            _trayIcon.ContextMenuStrip = _menu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += TrayIcon_MouseClick;

            UpdateWindowDimensions();
            RestoreOrInitLocation();
            SyncMenuChecks();

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 120;
            _timer.Tick += Timer_Tick;
            _timer.Start();

            MouseDown += MiniClockForm_MouseDown;
            MouseMove += MiniClockForm_MouseMove;
            MouseUp += MiniClockForm_MouseUp;
            MouseLeave += MiniClockForm_MouseLeave;
            MouseDoubleClick += MiniClockForm_MouseDoubleClick;
            MouseWheel += MiniClockForm_MouseWheel;
            KeyDown += MiniClockForm_KeyDown;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RenderClock(true);
        }

        protected override void WndProc(ref Message m)
        {
            if (_wmShowMe != 0 && m.Msg == _wmShowMe)
            {
                ShowAndActivate();
                return;
            }
            base.WndProc(ref m);
        }

        private void ShowAndActivate()
        {
            if (!Visible) Show();
            WindowState = FormWindowState.Normal;
            EnsureOnScreen();
            bool prevTop = TopMost;
            TopMost = true;
            BringToFront();
            Activate();
            TopMost = prevTop;
            RenderClock(true);
        }

        private float S(float px)
        {
            return px * _dpiScale;
        }

        private int Si(float px)
        {
            return (int)Math.Round(px * _dpiScale);
        }

        private float SizeFactor()
        {
            switch (_settings.Size)
            {
                case ClockSize.Small: return 0.78f;
                case ClockSize.Large: return 1.28f;
                default: return 1.0f;
            }
        }

        private void UpdateWindowDimensions()
        {
            float f = SizeFactor();
            int pad = Si(14);
            int w, h;
            if (_settings.Mode == ClockMode.Digital)
            {
                float baseW = _settings.ShowSeconds ? 248f : 196f;
                if (!_settings.Use24Hour) baseW += 28f;
                float baseH = _settings.ShowDate ? 104f : 78f;
                w = Si(baseW * f) + pad * 2;
                h = Si(baseH * f) + pad * 2;
            }
            else
            {
                int d = Si(196f * f);
                w = d + pad * 2;
                h = d + pad * 2;
            }
            Size = new Size(w, h);
        }

        private void RestoreOrInitLocation()
        {
            if (_settings.PosX == int.MinValue || _settings.PosY == int.MinValue)
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                int margin = Si(18);
                Location = new Point(wa.Right - Width - margin, wa.Top + margin);
            }
            else
            {
                Location = new Point(_settings.PosX, _settings.PosY);
                EnsureOnScreen();
            }
        }

        private void EnsureOnScreen()
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            int x = Left;
            int y = Top;
            if (x + Width < vs.Left + 40) x = vs.Left + 20;
            if (x > vs.Right - 40) x = vs.Right - Width - 20;
            if (y + Height < vs.Top + 40) y = vs.Top + 20;
            if (y > vs.Bottom - 40) y = vs.Bottom - Height - 20;
            Location = new Point(x, y);
        }

        private ContextMenuStrip BuildContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = new Font("Microsoft JhengHei UI", 9.5f);

            // Mode
            ToolStripMenuItem miMode = new ToolStripMenuItem("顯示模式");
            _miDigital = new ToolStripMenuItem("數位時鐘", null, delegate { SetMode(ClockMode.Digital); });
            _miAnalog = new ToolStripMenuItem("指針時鐘", null, delegate { SetMode(ClockMode.Analog); });
            miMode.DropDownItems.Add(_miDigital);
            miMode.DropDownItems.Add(_miAnalog);
            menu.Items.Add(miMode);

            // Theme
            ToolStripMenuItem miTheme = new ToolStripMenuItem("外觀主題");
            _miThemeDark = new ToolStripMenuItem("深色玻璃", null, delegate { SetTheme(ClockTheme.Dark); });
            _miThemeLight = new ToolStripMenuItem("淺色簡約", null, delegate { SetTheme(ClockTheme.Light); });
            _miThemeNeon = new ToolStripMenuItem("霓虹科技", null, delegate { SetTheme(ClockTheme.Neon); });
            _miThemeMinimal = new ToolStripMenuItem("極簡透明", null, delegate { SetTheme(ClockTheme.Minimal); });
            miTheme.DropDownItems.AddRange(new ToolStripItem[] { _miThemeDark, _miThemeLight, _miThemeNeon, _miThemeMinimal });
            menu.Items.Add(miTheme);

            // Size
            ToolStripMenuItem miSize = new ToolStripMenuItem("視窗大小");
            _miSizeSmall = new ToolStripMenuItem("小", null, delegate { SetClockSize(ClockSize.Small); });
            _miSizeMedium = new ToolStripMenuItem("中", null, delegate { SetClockSize(ClockSize.Medium); });
            _miSizeLarge = new ToolStripMenuItem("大", null, delegate { SetClockSize(ClockSize.Large); });
            miSize.DropDownItems.AddRange(new ToolStripItem[] { _miSizeSmall, _miSizeMedium, _miSizeLarge });
            menu.Items.Add(miSize);

            // Opacity
            ToolStripMenuItem miOpacity = new ToolStripMenuItem("不透明度");
            int[] levels = new int[] { 100, 90, 80, 65, 50 };
            foreach (int pct in levels)
            {
                int localPct = pct;
                ToolStripMenuItem item = new ToolStripMenuItem(localPct.ToString() + "%", null, delegate { SetOpacityValue(localPct / 100.0); });
                _opacityItems[localPct] = item;
                miOpacity.DropDownItems.Add(item);
            }
            menu.Items.Add(miOpacity);

            menu.Items.Add(new ToolStripSeparator());

            _miTopMost = new ToolStripMenuItem("視窗置頂", null, delegate
            {
                _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
                TopMost = _settings.AlwaysOnTop;
                SaveAndRefresh();
            });
            menu.Items.Add(_miTopMost);

            _mi24Hour = new ToolStripMenuItem("24 小時制", null, delegate
            {
                _settings.Use24Hour = !_settings.Use24Hour;
                ResizeKeepingCenter();
                SaveAndRefresh();
            });
            menu.Items.Add(_mi24Hour);

            _miShowSeconds = new ToolStripMenuItem("顯示秒數", null, delegate
            {
                _settings.ShowSeconds = !_settings.ShowSeconds;
                ResizeKeepingCenter();
                SaveAndRefresh();
            });
            menu.Items.Add(_miShowSeconds);

            _miShowDate = new ToolStripMenuItem("顯示日期", null, delegate
            {
                _settings.ShowDate = !_settings.ShowDate;
                ResizeKeepingCenter();
                SaveAndRefresh();
            });
            menu.Items.Add(_miShowDate);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miResetPos = new ToolStripMenuItem("重設位置至右上角", null, delegate
            {
                _settings.PosX = int.MinValue;
                _settings.PosY = int.MinValue;
                RestoreOrInitLocation();
                _settings.PosX = Left;
                _settings.PosY = Top;
                SaveAndRefresh();
            });
            menu.Items.Add(miResetPos);

            ToolStripMenuItem miExit = new ToolStripMenuItem("結束小時鐘", null, delegate
            {
                ExitApplication();
            });
            menu.Items.Add(miExit);

            return menu;
        }

        private void SyncMenuChecks()
        {
            _miDigital.Checked = (_settings.Mode == ClockMode.Digital);
            _miAnalog.Checked = (_settings.Mode == ClockMode.Analog);

            _miThemeDark.Checked = (_settings.Theme == ClockTheme.Dark);
            _miThemeLight.Checked = (_settings.Theme == ClockTheme.Light);
            _miThemeNeon.Checked = (_settings.Theme == ClockTheme.Neon);
            _miThemeMinimal.Checked = (_settings.Theme == ClockTheme.Minimal);

            _miSizeSmall.Checked = (_settings.Size == ClockSize.Small);
            _miSizeMedium.Checked = (_settings.Size == ClockSize.Medium);
            _miSizeLarge.Checked = (_settings.Size == ClockSize.Large);

            _miTopMost.Checked = _settings.AlwaysOnTop;
            _mi24Hour.Checked = _settings.Use24Hour;
            _mi24Hour.Enabled = (_settings.Mode == ClockMode.Digital);
            _miShowSeconds.Checked = _settings.ShowSeconds;
            _miShowDate.Checked = _settings.ShowDate;

            int currentPct = (int)Math.Round(_settings.Opacity * 100);
            foreach (KeyValuePair<int, ToolStripMenuItem> kv in _opacityItems)
            {
                kv.Value.Checked = (Math.Abs(kv.Key - currentPct) <= 5);
            }
        }

        private void ResizeKeepingCenter()
        {
            Point center = new Point(Left + Width / 2, Top + Height / 2);
            UpdateWindowDimensions();
            Location = new Point(center.X - Width / 2, center.Y - Height / 2);
            EnsureOnScreen();
            _settings.PosX = Left;
            _settings.PosY = Top;
        }

        private void SetMode(ClockMode mode)
        {
            if (_settings.Mode == mode) return;
            _settings.Mode = mode;
            ResizeKeepingCenter();
            SaveAndRefresh();
        }

        private void SetTheme(ClockTheme theme)
        {
            _settings.Theme = theme;
            SaveAndRefresh();
        }

        private void SetClockSize(ClockSize size)
        {
            if (_settings.Size == size) return;
            _settings.Size = size;
            ResizeKeepingCenter();
            SaveAndRefresh();
        }

        private void SetOpacityValue(double opacity)
        {
            _settings.Opacity = Math.Max(0.35, Math.Min(1.0, opacity));
            SaveAndRefresh();
        }

        private void SaveAndRefresh()
        {
            SyncMenuChecks();
            _settings.Save();
            RenderClock(true);
        }

        private void TrayIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowAndActivate();
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            RenderClock(false);
        }

        private void MiniClockForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                ExitApplication();
            }
        }

        private void MiniClockForm_MouseWheel(object sender, MouseEventArgs e)
        {
            double step = (e.Delta > 0) ? 0.05 : -0.05;
            SetOpacityValue(_settings.Opacity + step);
        }

        private void MiniClockForm_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_closeButtonRect.Contains(e.Location) || _menuButtonRect.Contains(e.Location)) return;
            SetMode(_settings.Mode == ClockMode.Digital ? ClockMode.Analog : ClockMode.Digital);
        }

        private void MiniClockForm_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                _menu.Show(this, e.Location);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                if (_isHovered && _closeButtonRect.Contains(e.Location))
                {
                    ExitApplication();
                    return;
                }
                if (_isHovered && _menuButtonRect.Contains(e.Location))
                {
                    _menu.Show(this, new Point((int)_menuButtonRect.Left, (int)_menuButtonRect.Bottom + 4));
                    return;
                }
                _isDragging = true;
                _dragStartScreen = Cursor.Position;
                _dragStartForm = Location;
                Capture = true;
            }
        }

        private void MiniClockForm_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging)
            {
                Point cur = Cursor.Position;
                int nx = _dragStartForm.X + (cur.X - _dragStartScreen.X);
                int ny = _dragStartForm.Y + (cur.Y - _dragStartScreen.Y);

                // Magnetic edge snapping to current screen working area
                Rectangle wa = Screen.FromPoint(cur).WorkingArea;
                int snap = Si(12);
                int pad = Si(14);
                if (Math.Abs((nx + pad) - wa.Left) <= snap) nx = wa.Left - pad;
                else if (Math.Abs((nx + Width - pad) - wa.Right) <= snap) nx = wa.Right - Width + pad;
                if (Math.Abs((ny + pad) - wa.Top) <= snap) ny = wa.Top - pad;
                else if (Math.Abs((ny + Height - pad) - wa.Bottom) <= snap) ny = wa.Bottom - Height + pad;

                Location = new Point(nx, ny);
                return;
            }

            bool prevHover = _isHovered;
            bool prevClose = _hoverClose;
            bool prevMenu = _hoverMenu;

            _isHovered = true;
            _hoverClose = _closeButtonRect.Contains(e.Location);
            _hoverMenu = _menuButtonRect.Contains(e.Location);

            Cursor = (_hoverClose || _hoverMenu) ? Cursors.Hand : Cursors.SizeAll;

            if (prevHover != _isHovered || prevClose != _hoverClose || prevMenu != _hoverMenu)
            {
                RenderClock(true);
            }
        }

        private void MiniClockForm_MouseUp(object sender, MouseEventArgs e)
        {
            if (_isDragging)
            {
                _isDragging = false;
                Capture = false;
                _settings.PosX = Left;
                _settings.PosY = Top;
                _settings.Save();
            }
        }

        private void MiniClockForm_MouseLeave(object sender, EventArgs e)
        {
            if (_isHovered || _hoverClose || _hoverMenu)
            {
                _isHovered = false;
                _hoverClose = false;
                _hoverMenu = false;
                Cursor = Cursors.Default;
                RenderClock(true);
            }
        }

        private ThemePalette GetPalette()
        {
            ThemePalette p = new ThemePalette();
            switch (_settings.Theme)
            {
                case ClockTheme.Light:
                    p.BgTop = Color.FromArgb(244, 252, 253, 255);
                    p.BgBottom = Color.FromArgb(236, 236, 241, 248);
                    p.Border = Color.FromArgb(65, 15, 23, 42);
                    p.HoverBorder = Color.FromArgb(130, 59, 130, 246);
                    p.PrimaryText = Color.FromArgb(255, 15, 23, 42);
                    p.SecondaryText = Color.FromArgb(220, 71, 85, 105);
                    p.Accent = Color.FromArgb(255, 239, 68, 68);
                    p.ShadowColor = Color.FromArgb(55, 15, 23, 42);
                    p.ButtonBg = Color.FromArgb(25, 15, 23, 42);
                    p.ButtonHoverBg = Color.FromArgb(48, 15, 23, 42);
                    p.CloseHoverBg = Color.FromArgb(220, 239, 68, 68);
                    p.MinimalHud = false;
                    break;

                case ClockTheme.Neon:
                    p.BgTop = Color.FromArgb(232, 14, 18, 34);
                    p.BgBottom = Color.FromArgb(238, 8, 10, 22);
                    p.Border = Color.FromArgb(145, 34, 211, 238);
                    p.HoverBorder = Color.FromArgb(225, 244, 114, 182);
                    p.PrimaryText = Color.FromArgb(255, 103, 232, 249);
                    p.SecondaryText = Color.FromArgb(230, 192, 132, 252);
                    p.Accent = Color.FromArgb(255, 244, 114, 182);
                    p.ShadowColor = Color.FromArgb(95, 34, 211, 238);
                    p.ButtonBg = Color.FromArgb(35, 34, 211, 238);
                    p.ButtonHoverBg = Color.FromArgb(70, 34, 211, 238);
                    p.CloseHoverBg = Color.FromArgb(225, 244, 63, 94);
                    p.MinimalHud = false;
                    break;

                case ClockTheme.Minimal:
                    p.BgTop = _isHovered ? Color.FromArgb(145, 18, 22, 30) : Color.FromArgb(16, 0, 0, 0);
                    p.BgBottom = _isHovered ? Color.FromArgb(155, 14, 17, 24) : Color.FromArgb(16, 0, 0, 0);
                    p.Border = _isHovered ? Color.FromArgb(90, 255, 255, 255) : Color.FromArgb(0, 255, 255, 255);
                    p.HoverBorder = Color.FromArgb(115, 255, 255, 255);
                    p.PrimaryText = Color.FromArgb(255, 255, 255, 255);
                    p.SecondaryText = Color.FromArgb(235, 226, 232, 240);
                    p.Accent = Color.FromArgb(255, 56, 189, 248);
                    p.ShadowColor = Color.FromArgb(160, 0, 0, 0);
                    p.ButtonBg = Color.FromArgb(55, 255, 255, 255);
                    p.ButtonHoverBg = Color.FromArgb(95, 255, 255, 255);
                    p.CloseHoverBg = Color.FromArgb(220, 239, 68, 68);
                    p.MinimalHud = true;
                    break;

                default: // Dark
                    p.BgTop = Color.FromArgb(232, 30, 36, 48);
                    p.BgBottom = Color.FromArgb(238, 17, 21, 30);
                    p.Border = Color.FromArgb(65, 255, 255, 255);
                    p.HoverBorder = Color.FromArgb(135, 56, 189, 248);
                    p.PrimaryText = Color.FromArgb(255, 248, 250, 252);
                    p.SecondaryText = Color.FromArgb(220, 148, 163, 184);
                    p.Accent = Color.FromArgb(255, 56, 189, 248);
                    p.ShadowColor = Color.FromArgb(95, 0, 0, 0);
                    p.ButtonBg = Color.FromArgb(30, 255, 255, 255);
                    p.ButtonHoverBg = Color.FromArgb(60, 255, 255, 255);
                    p.CloseHoverBg = Color.FromArgb(220, 239, 68, 68);
                    p.MinimalHud = false;
                    break;
            }
            return p;
        }

        private void RenderClock(bool force)
        {
            if (IsDisposed || !IsHandleCreated) return;

            DateTime now = DateTime.Now;
            string key = string.Format("{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}",
                now.ToString("yyyyMMddHHmmss"),
                _settings.Mode,
                _settings.Theme,
                _settings.Size,
                _isHovered,
                _hoverClose,
                _hoverMenu,
                _settings.Opacity.ToString("0.00"));

            if (!force && now.Second == _lastRenderedSecond && key == _lastRenderedKey)
            {
                return;
            }

            _lastRenderedSecond = now.Second;
            _lastRenderedKey = key;

            using (Bitmap bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    ThemePalette palette = GetPalette();
                    if (_settings.Mode == ClockMode.Digital)
                    {
                        DrawDigitalClock(g, now, palette);
                    }
                    else
                    {
                        DrawAnalogClock(g, now, palette);
                    }
                }

                ApplyLayeredBitmap(bmp, (byte)Math.Round(_settings.Opacity * 255));
            }
        }

        private void DrawDigitalClock(Graphics g, DateTime now, ThemePalette p)
        {
            float pad = S(14);
            float f = SizeFactor();
            RectangleF card = new RectangleF(pad, pad, Width - pad * 2, Height - pad * 2);
            float radius = S(18 * f);

            // Soft drop shadow (skip when Minimal HUD idle)
            if (!p.MinimalHud || _isHovered)
            {
                DrawSoftShadowRoundedRect(g, card, radius, p.ShadowColor);
            }

            // Card background
            using (GraphicsPath path = CreateRoundedRectPath(card, radius))
            {
                using (LinearGradientBrush bgBrush = new LinearGradientBrush(card, p.BgTop, p.BgBottom, 90f))
                {
                    g.FillPath(bgBrush, path);
                }

                // Subtle top inner sheen for glass feel
                if (!p.MinimalHud)
                {
                    RectangleF sheenRect = new RectangleF(card.X + 1, card.Y + 1, card.Width - 2, card.Height * 0.45f);
                    using (GraphicsPath sheenPath = CreateRoundedRectPath(sheenRect, Math.Max(2f, radius - 1)))
                    using (LinearGradientBrush sheenBrush = new LinearGradientBrush(
                        sheenRect,
                        Color.FromArgb(_settings.Theme == ClockTheme.Light ? 80 : 22, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255),
                        90f))
                    {
                        g.FillPath(sheenBrush, sheenPath);
                    }
                }

                Color borderColor = _isHovered ? p.HoverBorder : p.Border;
                if (borderColor.A > 0)
                {
                    using (Pen borderPen = new Pen(borderColor, S(1.2f)))
                    {
                        g.DrawPath(borderPen, path);
                    }
                }
            }

            // Compute time strings
            int hour = _settings.Use24Hour ? now.Hour : (now.Hour % 12 == 0 ? 12 : now.Hour % 12);
            string hmText = string.Format("{0:00}:{1:00}", hour, now.Minute);
            string secText = now.ToString("ss");
            string ampmText = now.Hour >= 12 ? "PM" : "AM";

            float timeFontSize = S(36f * f);
            float secFontSize = S(17f * f);
            float ampmFontSize = S(10.5f * f);
            float dateFontSize = S(11.2f * f);

            using (Font timeFont = new Font("Segoe UI Semibold", timeFontSize, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Font secFont = new Font("Segoe UI Semibold", secFontSize, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Font ampmFont = new Font("Segoe UI Bold", ampmFontSize, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font dateFont = new Font("Microsoft JhengHei UI", dateFontSize, FontStyle.Regular, GraphicsUnit.Pixel))
            using (StringFormat sf = StringFormat.GenericTypographic)
            {
                sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;

                SizeF hmSize = g.MeasureString(hmText, timeFont, 1000, sf);
                SizeF secSize = _settings.ShowSeconds ? g.MeasureString(secText, secFont, 1000, sf) : SizeF.Empty;
                SizeF ampmSize = !_settings.Use24Hour ? g.MeasureString(ampmText, ampmFont, 1000, sf) : SizeF.Empty;

                float gap = S(5 * f);
                float sideColWidth = 0f;
                if (_settings.ShowSeconds || !_settings.Use24Hour)
                {
                    sideColWidth = Math.Max(secSize.Width, ampmSize.Width) + gap;
                }

                float totalW = hmSize.Width + sideColWidth;
                float startX = card.X + (card.Width - totalW) / 2f;

                float timeY;
                if (_settings.ShowDate)
                {
                    timeY = card.Y + card.Height * 0.14f;
                }
                else
                {
                    timeY = card.Y + (card.Height - hmSize.Height) / 2f - S(2 * f);
                }

                // Text shadow for Minimal HUD readability on bright wallpapers
                if (p.MinimalHud)
                {
                    using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(165, 0, 0, 0)))
                    {
                        g.DrawString(hmText, timeFont, shadowBrush, startX + S(1.5f), timeY + S(2f), sf);
                    }
                }

                using (SolidBrush primaryBrush = new SolidBrush(p.PrimaryText))
                {
                    g.DrawString(hmText, timeFont, primaryBrush, startX, timeY, sf);
                }

                // Side column: AM/PM and/or seconds
                float sideX = startX + hmSize.Width + gap;
                if (!_settings.Use24Hour && _settings.ShowSeconds)
                {
                    float ampmY = timeY + S(6 * f);
                    float secY = timeY + hmSize.Height - secSize.Height - S(4 * f);
                    DrawTextWithOptionalShadow(g, ampmText, ampmFont, p.SecondaryText, sideX, ampmY, sf, p.MinimalHud);
                    DrawTextWithOptionalShadow(g, secText, secFont, p.Accent, sideX, secY, sf, p.MinimalHud);
                }
                else if (_settings.ShowSeconds)
                {
                    float secY = timeY + hmSize.Height - secSize.Height - S(5 * f);
                    DrawTextWithOptionalShadow(g, secText, secFont, p.Accent, sideX, secY, sf, p.MinimalHud);
                }
                else if (!_settings.Use24Hour)
                {
                    float ampmY = timeY + hmSize.Height - ampmSize.Height - S(7 * f);
                    DrawTextWithOptionalShadow(g, ampmText, ampmFont, p.Accent, sideX, ampmY, sf, p.MinimalHud);
                }

                // Date row
                if (_settings.ShowDate)
                {
                    string dateText = string.Format("{0:yyyy/MM/dd}  {1}", now, WeekdaysZh[(int)now.DayOfWeek]);
                    SizeF dateSize = g.MeasureString(dateText, dateFont, 1000, sf);
                    float dateX = card.X + (card.Width - dateSize.Width) / 2f;
                    float dateY = card.Bottom - dateSize.Height - S(13 * f);
                    DrawTextWithOptionalShadow(g, dateText, dateFont, p.SecondaryText, dateX, dateY, sf, p.MinimalHud);
                }
            }

            // Hover buttons
            float btnSize = S(18 * Math.Max(0.85f, f * 0.92f));
            float inset = S(7);
            _menuButtonRect = new RectangleF(card.X + inset, card.Y + inset, btnSize, btnSize);
            _closeButtonRect = new RectangleF(card.Right - inset - btnSize, card.Y + inset, btnSize, btnSize);

            if (_isHovered)
            {
                DrawHoverControls(g, p);
            }
        }

        private void DrawAnalogClock(Graphics g, DateTime now, ThemePalette p)
        {
            float pad = S(14);
            float f = SizeFactor();
            RectangleF dial = new RectangleF(pad, pad, Width - pad * 2, Height - pad * 2);
            PointF center = new PointF(dial.X + dial.Width / 2f, dial.Y + dial.Height / 2f);
            float radius = dial.Width / 2f;

            // Soft circular drop shadow
            if (!p.MinimalHud || _isHovered)
            {
                for (int i = 4; i >= 1; i--)
                {
                    float spread = S(i * 2.2f);
                    int alpha = Math.Max(4, p.ShadowColor.A / (i * 2 + 1));
                    RectangleF sr = new RectangleF(dial.X - spread * 0.3f, dial.Y + spread * 0.5f, dial.Width + spread * 0.6f, dial.Height + spread * 0.6f);
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, p.ShadowColor)))
                    {
                        g.FillEllipse(sb, sr);
                    }
                }
            }

            // Dial fill
            using (LinearGradientBrush bgBrush = new LinearGradientBrush(dial, p.BgTop, p.BgBottom, 135f))
            {
                g.FillEllipse(bgBrush, dial);
            }

            // Border ring
            Color borderColor = _isHovered ? p.HoverBorder : p.Border;
            if (borderColor.A > 0)
            {
                using (Pen borderPen = new Pen(borderColor, S(1.5f)))
                {
                    g.DrawEllipse(borderPen, dial);
                }
            }

            // Tick marks
            for (int i = 0; i < 60; i++)
            {
                double angle = (i * 6.0 - 90.0) * Math.PI / 180.0;
                bool isMajor = (i % 15 == 0);
                bool isHour = (i % 5 == 0);

                float outerR = radius - S(8 * f);
                float innerR = isMajor ? (radius - S(19 * f)) : (isHour ? (radius - S(15 * f)) : (radius - S(11 * f)));

                float x1 = center.X + (float)(Math.Cos(angle) * innerR);
                float y1 = center.Y + (float)(Math.Sin(angle) * innerR);
                float x2 = center.X + (float)(Math.Cos(angle) * outerR);
                float y2 = center.Y + (float)(Math.Sin(angle) * outerR);

                Color tickColor = isMajor ? p.PrimaryText : (isHour ? Color.FromArgb(190, p.PrimaryText) : Color.FromArgb(85, p.SecondaryText));
                float width = isMajor ? S(2.3f * f) : (isHour ? S(1.5f * f) : S(1.0f * f));

                using (Pen pen = new Pen(tickColor, width))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
            }

            // Subtle date inside lower dial
            if (_settings.ShowDate)
            {
                string dateLabel = string.Format("{0:MM/dd} {1}", now, WeekdaysZh[(int)now.DayOfWeek]);
                using (Font df = new Font("Microsoft JhengHei UI", S(10.5f * f), FontStyle.Regular, GraphicsUnit.Pixel))
                using (StringFormat sf = StringFormat.GenericTypographic)
                {
                    SizeF ds = g.MeasureString(dateLabel, df, 400, sf);
                    float dx = center.X - ds.Width / 2f;
                    float dy = center.Y + radius * 0.34f - ds.Height / 2f;
                    DrawTextWithOptionalShadow(g, dateLabel, df, p.SecondaryText, dx, dy, sf, p.MinimalHud);
                }
            }

            // Hands
            double secAngle = (now.Second * 6.0 - 90.0) * Math.PI / 180.0;
            double minAngle = ((now.Minute + now.Second / 60.0) * 6.0 - 90.0) * Math.PI / 180.0;
            double hourAngle = (((now.Hour % 12) + now.Minute / 60.0) * 30.0 - 90.0) * Math.PI / 180.0;

            // Hour hand
            DrawHand(g, center, hourAngle, radius * 0.50f, radius * 0.12f, p.PrimaryText, S(4.2f * f));
            // Minute hand
            DrawHand(g, center, minAngle, radius * 0.72f, radius * 0.15f, p.PrimaryText, S(2.8f * f));
            // Second hand
            if (_settings.ShowSeconds)
            {
                DrawHand(g, center, secAngle, radius * 0.79f, radius * 0.22f, p.Accent, S(1.5f * f));
            }

            // Center cap
            float capR = S(4.2f * f);
            using (SolidBrush capBrush = new SolidBrush(_settings.ShowSeconds ? p.Accent : p.PrimaryText))
            {
                g.FillEllipse(capBrush, center.X - capR, center.Y - capR, capR * 2, capR * 2);
            }
            float innerCapR = S(1.6f * f);
            using (SolidBrush innerBrush = new SolidBrush(p.BgBottom))
            {
                g.FillEllipse(innerBrush, center.X - innerCapR, center.Y - innerCapR, innerCapR * 2, innerCapR * 2);
            }

            // Hover buttons placed at top-left / top-right corners outside/touching circle rim
            float btnSize = S(20 * Math.Max(0.85f, f * 0.92f));
            _menuButtonRect = new RectangleF(dial.X + S(2), dial.Y + S(2), btnSize, btnSize);
            _closeButtonRect = new RectangleF(dial.Right - btnSize - S(2), dial.Y + S(2), btnSize, btnSize);

            if (_isHovered)
            {
                DrawHoverControls(g, p);
            }
        }

        private void DrawHand(Graphics g, PointF center, double angleRad, float length, float tail, Color color, float thickness)
        {
            float cos = (float)Math.Cos(angleRad);
            float sin = (float)Math.Sin(angleRad);
            PointF start = new PointF(center.X - cos * tail, center.Y - sin * tail);
            PointF end = new PointF(center.X + cos * length, center.Y + sin * length);

            // Subtle hand shadow
            using (Pen shadowPen = new Pen(Color.FromArgb(65, 0, 0, 0), thickness))
            {
                shadowPen.StartCap = LineCap.Round;
                shadowPen.EndCap = LineCap.Round;
                g.DrawLine(shadowPen, start.X + S(1), start.Y + S(1.5f), end.X + S(1), end.Y + S(1.5f));
            }

            using (Pen pen = new Pen(color, thickness))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, start, end);
            }
        }

        private void DrawTextWithOptionalShadow(Graphics g, string text, Font font, Color color, float x, float y, StringFormat sf, bool withShadow)
        {
            if (withShadow)
            {
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(160, 0, 0, 0)))
                {
                    g.DrawString(text, font, shadow, x + S(1.2f), y + S(1.5f), sf);
                }
            }
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.DrawString(text, font, brush, x, y, sf);
            }
        }

        private void DrawHoverControls(Graphics g, ThemePalette p)
        {
            // Menu button (3 dots)
            using (SolidBrush bg = new SolidBrush(_hoverMenu ? p.ButtonHoverBg : p.ButtonBg))
            {
                g.FillEllipse(bg, _menuButtonRect);
            }
            float dotR = S(1.3f);
            float cy = _menuButtonRect.Y + _menuButtonRect.Height / 2f;
            float cx = _menuButtonRect.X + _menuButtonRect.Width / 2f;
            float dx = S(3.8f);
            using (SolidBrush dotBrush = new SolidBrush(p.PrimaryText))
            {
                g.FillEllipse(dotBrush, cx - dx - dotR, cy - dotR, dotR * 2, dotR * 2);
                g.FillEllipse(dotBrush, cx - dotR, cy - dotR, dotR * 2, dotR * 2);
                g.FillEllipse(dotBrush, cx + dx - dotR, cy - dotR, dotR * 2, dotR * 2);
            }

            // Close button (X)
            using (SolidBrush bg = new SolidBrush(_hoverClose ? p.CloseHoverBg : p.ButtonBg))
            {
                g.FillEllipse(bg, _closeButtonRect);
            }
            Color xColor = _hoverClose ? Color.White : p.PrimaryText;
            float m = _closeButtonRect.Width * 0.30f;
            using (Pen xPen = new Pen(xColor, S(1.6f)))
            {
                xPen.StartCap = LineCap.Round;
                xPen.EndCap = LineCap.Round;
                g.DrawLine(xPen, _closeButtonRect.Left + m, _closeButtonRect.Top + m, _closeButtonRect.Right - m, _closeButtonRect.Bottom - m);
                g.DrawLine(xPen, _closeButtonRect.Right - m, _closeButtonRect.Top + m, _closeButtonRect.Left + m, _closeButtonRect.Bottom - m);
            }
        }

        private void DrawSoftShadowRoundedRect(Graphics g, RectangleF rect, float radius, Color shadowColor)
        {
            for (int i = 4; i >= 1; i--)
            {
                float spread = S(i * 2.0f);
                int alpha = Math.Max(4, shadowColor.A / (i * 2 + 1));
                RectangleF sr = new RectangleF(
                    rect.X - spread * 0.35f,
                    rect.Y + spread * 0.45f,
                    rect.Width + spread * 0.7f,
                    rect.Height + spread * 0.7f);
                using (GraphicsPath sp = CreateRoundedRectPath(sr, radius + spread * 0.25f))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, shadowColor)))
                {
                    g.FillPath(sb, sp);
                }
            }
        }

        private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.1f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void ApplyLayeredBitmap(Bitmap bitmap, byte opacity)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                NativeMethods.SIZE size = new NativeMethods.SIZE(bitmap.Width, bitmap.Height);
                NativeMethods.POINT pointSource = new NativeMethods.POINT(0, 0);
                NativeMethods.POINT topPos = new NativeMethods.POINT(Left, Top);
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = NativeMethods.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = opacity;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                NativeMethods.UpdateLayeredWindow(
                    Handle,
                    screenDc,
                    ref topPos,
                    ref size,
                    memDc,
                    ref pointSource,
                    0,
                    ref blend,
                    NativeMethods.ULW_ALPHA);
            }
            finally
            {
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(memDc, oldBitmap);
                    NativeMethods.DeleteObject(hBitmap);
                }
                NativeMethods.DeleteDC(memDc);
            }
        }

        private static Icon CreateClockIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    using (LinearGradientBrush bg = new LinearGradientBrush(
                        new Rectangle(2, 2, 28, 28),
                        Color.FromArgb(255, 30, 41, 59),
                        Color.FromArgb(255, 15, 23, 42),
                        135f))
                    {
                        g.FillEllipse(bg, 2, 2, 28, 28);
                    }
                    using (Pen ring = new Pen(Color.FromArgb(255, 56, 189, 248), 2.2f))
                    {
                        g.DrawEllipse(ring, 2.5f, 2.5f, 27, 27);
                    }
                    using (Pen hands = new Pen(Color.White, 2.2f))
                    {
                        hands.StartCap = LineCap.Round;
                        hands.EndCap = LineCap.Round;
                        g.DrawLine(hands, 16, 16, 16, 9);
                        g.DrawLine(hands, 16, 16, 22, 18);
                    }
                    using (SolidBrush dot = new SolidBrush(Color.FromArgb(255, 56, 189, 248)))
                    {
                        g.FillEllipse(dot, 14, 14, 4, 4);
                    }
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    return (Icon)Icon.FromHandle(hIcon).Clone();
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private void ExitApplication()
        {
            _settings.PosX = Left;
            _settings.PosY = Top;
            _settings.Save();
            _timer.Stop();
            _trayIcon.Visible = false;
            Application.Exit();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_timer != null) _timer.Dispose();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_menu != null) _menu.Dispose();
                if (_appIcon != null) _appIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        private const string MutexName = "Local\\Antigravity_MiniClock_SingleInstance_v1";
        private const string ShowMessageName = "Antigravity_MiniClock_ShowMe_v1";

        [STAThread]
        private static void Main()
        {
            int wmShowMe = NativeMethods.RegisterWindowMessage(ShowMessageName);
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    NativeMethods.PostMessage((IntPtr)NativeMethods.HWND_BROADCAST, wmShowMe, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                try { NativeMethods.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MiniClockForm(wmShowMe));
            }
        }
    }
}
