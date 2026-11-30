using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PlayTime
{
    public static class Theme
    {
        public static readonly Color Window     = Color.FromArgb(28, 28, 33);
        public static readonly Color Sidebar    = Color.FromArgb(23, 23, 27);
        public static readonly Color Card       = Color.FromArgb(38, 38, 44);
        public static readonly Color CardHover  = Color.FromArgb(42, 42, 49);
        public static readonly Color Border     = Color.FromArgb(51, 51, 59);
        public static readonly Color BorderHov  = Color.FromArgb(74, 74, 85);
        public static readonly Color Divider    = Color.FromArgb(42, 42, 49);
        public static readonly Color Accent     = Color.FromArgb(122, 111, 240);
        public static readonly Color AccentDim  = Color.FromArgb(58, 54, 96);
        public static readonly Color Green      = Color.FromArgb(80, 200, 120);
        public static readonly Color GreenBrd   = Color.FromArgb(46, 92, 65);
        public static readonly Color GreenBg    = Color.FromArgb(30, 42, 35);
        public static readonly Color TextWhite  = Color.White;
        public static readonly Color TextMain   = Color.FromArgb(232, 232, 236);
        public static readonly Color TextSoft   = Color.FromArgb(168, 168, 178);
        public static readonly Color TextDim    = Color.FromArgb(139, 139, 150);
        public static readonly Color TextFaint  = Color.FromArgb(90, 90, 100);
    }

    public static class Ui
    {
        public static float Scale = 1f;
        public static int S(int v) { return (int)Math.Round(v * Scale); }

        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRounded(Graphics g, Rectangle r, int radius, Color fill, Color border)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Rounded(r, radius))
            {
                using (Brush b = new SolidBrush(fill)) g.FillPath(b, path);
                using (Pen pen = new Pen(border)) g.DrawPath(pen, path);
            }
            g.SmoothingMode = SmoothingMode.None;
        }
    }

    public class TrackedApp
    {
        public string ExePath;
        public string DisplayName;
        public long LastPlayedUnix;
        public bool IsRunning;

        public Dictionary<string, long> Daily = new Dictionary<string, long>();

        public long TotalSeconds
        {
            get { long t = 0; foreach (long v in Daily.Values) t += v; return t; }
        }

        public void AddSeconds(long secs)
        {
            string key = DateTime.Now.ToString("yyyy-MM-dd");
            long cur;
            Daily.TryGetValue(key, out cur);
            Daily[key] = cur + secs;
            LastPlayedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        public string ProcessName { get { return Path.GetFileNameWithoutExtension(ExePath); } }

        public string TimeLabel
        {
            get
            {
                if (TotalSeconds < 60) return "0 min";
                if (TotalSeconds < 3600) return (TotalSeconds / 60) + " min";
                return string.Format("{0:0.0} hours", TotalSeconds / 3600.0);
            }
        }

        public string LastPlayedLabel
        {
            get
            {
                if (LastPlayedUnix <= 0) return "Last played never";
                DateTime then = DateTimeOffset.FromUnixTimeSeconds(LastPlayedUnix).LocalDateTime.Date;
                int days = (int)(DateTime.Now.Date - then).TotalDays;
                if (days <= 0) return "Last played today";
                if (days == 1) return "Last played yesterday";
                if (days < 7) return string.Format("Last played {0} days ago", days);
                if (days < 14) return "Last played last week";
                if (days < 60) return string.Format("Last played {0} weeks ago", days / 7);
                return string.Format("Last played {0} months ago", days / 30);
            }
        }
    }

    public class InstalledApp
    {
        public string Name;
        public string ExePath;
    }

    public class BufferedFlowPanel : FlowLayoutPanel
    {
        public BufferedFlowPanel() { DoubleBuffered = true; }
    }

    public class InputFilter : IMessageFilter
    {
        private const int WM_MOUSEWHEEL = 0x20A;
        private const int WM_LBUTTONDOWN = 0x201;
        private const int WM_RBUTTONDOWN = 0x204;

        private MainForm form;
        public InputFilter(MainForm form) { this.form = form; }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg == WM_MOUSEWHEEL)
            {
                if (form.IsGridHit(Cursor.Position))
                {
                    short delta = unchecked((short)((long)m.WParam >> 16));
                    form.ScrollGridBy(delta);
                    return true;
                }
                return false;
            }
            if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN)
            {
                Control c = Control.FromHandle(m.HWnd);
                if (c != null && !(c is TextBoxBase) && c.FindForm() == form)
                    form.DropFocus();
            }
            return false;
        }
    }


    public class HoverPanel : Panel
    {
        protected bool Hover;
        public HoverPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            MouseEnter += delegate { Hover = true; Invalidate(); };
            MouseLeave += delegate { Hover = false; Invalidate(); };
            MouseDown += delegate
            {
                Form f = FindForm();
                if (f != null) f.ActiveControl = null;
            };
        }
    }

    public class MyProgramCard : HoverPanel
    {
        public TrackedApp App;
        private Image icon;
        private static readonly Font NameFont = new Font("Segoe UI Semibold", 8.5f);
        private static readonly Font TimeFont = new Font("Segoe UI Semibold", 11f);

        public MyProgramCard(TrackedApp app, Image icon)
        {
            App = app;
            this.icon = icon;
            Size = new Size(Ui.S(152), Ui.S(118));
            Margin = new Padding(Ui.S(5));
            BackColor = Theme.Window;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color border = Hover ? Theme.BorderHov : Theme.Border;
            Ui.FillRounded(g, r, Ui.S(6), Hover ? Theme.CardHover : Theme.Card, border);

            int iconSize = Ui.S(34);
            int textW = Width - Ui.S(16);
            int gap = Ui.S(8);

            int lineH = TextRenderer.MeasureText(g, "Ag", NameFont, Size.Empty, TextFormatFlags.NoPadding).Height;
            Size measured = TextRenderer.MeasureText(g, App.DisplayName, NameFont,
                new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            int nameH = Math.Min(measured.Height, lineH * 2);
            int timeH = TextRenderer.MeasureText(g, "0 min", TimeFont, Size.Empty, TextFormatFlags.NoPadding).Height;

            int blockH = iconSize + gap + nameH + Ui.S(6) + timeH;
            int startY = Math.Max(Ui.S(10), (Height - blockH) / 2);

            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (icon != null)
                g.DrawImage(icon, new Rectangle((Width - iconSize) / 2, startY, iconSize, iconSize));

            Rectangle nameRect = new Rectangle(Ui.S(8), startY + iconSize + gap, textW, nameH);
            TextRenderer.DrawText(g, App.DisplayName, NameFont, nameRect, Theme.TextSoft,
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);

            Rectangle timeRect = new Rectangle(Ui.S(8), nameRect.Bottom + Ui.S(6), textW, timeH);
            TextRenderer.DrawText(g, App.TimeLabel, TimeFont, timeRect, Theme.TextWhite,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);

            if (App.IsRunning)
            {
                int d = Ui.S(9);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Brush b = new SolidBrush(Theme.Green))
                    g.FillEllipse(b, Width - d - Ui.S(10), Ui.S(10), d, d);
                g.SmoothingMode = SmoothingMode.None;
            }
        }
    }

    public class AllProgramTile : HoverPanel
    {
        public InstalledApp App;
        public bool Tracked;
        private Image icon;
        private static readonly Font NameFont = new Font("Segoe UI Semibold", 8.5f);

        public AllProgramTile(InstalledApp app, Image icon, bool tracked)
        {
            App = app;
            this.icon = icon;
            Tracked = tracked;
            Size = new Size(Ui.S(152), Ui.S(104));
            Margin = new Padding(Ui.S(5));
            BackColor = Theme.Window;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color border = Hover ? Theme.Accent : Theme.Border;
            Ui.FillRounded(g, r, Ui.S(6), Hover ? Theme.CardHover : Theme.Card, border);

            int iconSize = Ui.S(32);
            int textW = Width - Ui.S(16);
            int gap = Ui.S(8);

            int lineH = TextRenderer.MeasureText(g, "Ag", NameFont, Size.Empty, TextFormatFlags.NoPadding).Height;
            Size measured = TextRenderer.MeasureText(g, App.Name, NameFont,
                new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            int nameH = Math.Min(measured.Height, lineH * 2);

            int blockH = iconSize + gap + nameH;
            int startY = Math.Max(Ui.S(8), (Height - blockH) / 2);

            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (icon != null)
                g.DrawImage(icon, new Rectangle((Width - iconSize) / 2, startY, iconSize, iconSize));

            Rectangle nameRect = new Rectangle(Ui.S(8), startY + iconSize + gap, textW, nameH);
            TextRenderer.DrawText(g, App.Name, NameFont, nameRect, Theme.TextMain,
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);

            if (Tracked)
            {
                int d = Ui.S(9);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Brush b = new SolidBrush(Theme.Green))
                    g.FillEllipse(b, Width - d - Ui.S(10), Ui.S(10), d, d);
                g.SmoothingMode = SmoothingMode.None;
            }
        }
    }

    public class NavItem : HoverPanel
    {
        public bool Active;
        private string glyph;
        private string text;
        private static readonly Font TextFontN = new Font("Segoe UI", 9.5f);
        private static readonly Font TextFontB = new Font("Segoe UI Semibold", 9.5f);

        public NavItem(string glyph, string text)
        {
            this.glyph = glyph;
            this.text = text;
            Size = new Size(Ui.S(154), Ui.S(34));
            Cursor = Cursors.Hand;
            BackColor = Theme.Sidebar;
        }

        public void SetActive(bool active) { Active = active; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Active || Hover)
                Ui.FillRounded(g, r, Ui.S(5), Active ? Theme.Card : Color.FromArgb(34, 34, 42),
                    Active ? Theme.Card : Color.FromArgb(34, 34, 42));
            if (Active)
                using (Brush b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, 0, Ui.S(8), Ui.S(3), Height - Ui.S(16));

            Color c = Active ? Theme.TextWhite : Theme.TextSoft;
            Rectangle gr = new Rectangle(Ui.S(12), 0, Ui.S(18), Height);
            TextRenderer.DrawText(g, glyph, TextFontN, gr, c,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            Rectangle tr = new Rectangle(Ui.S(32), 0, Width - Ui.S(36), Height);
            TextRenderer.DrawText(g, text, Active ? TextFontB : TextFontN, tr, c,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }
    }

    public class SidebarButton : HoverPanel
    {
        private string text;
        private static readonly Font F = new Font("Segoe UI", 8.5f);

        public SidebarButton(string text)
        {
            this.text = text;
            Size = new Size(Ui.S(154), Ui.S(30));
            Cursor = Cursors.Hand;
            BackColor = Theme.Sidebar;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Ui.FillRounded(e.Graphics, r, Ui.S(5), Theme.Sidebar, Hover ? Theme.BorderHov : Theme.Border);
            TextRenderer.DrawText(e.Graphics, text, F, r, Hover ? Theme.TextMain : Theme.TextSoft,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    public class StartupToggle : HoverPanel
    {
        public bool Checked;
        private static readonly Font F = new Font("Segoe UI", 8.5f);
        private static readonly Font CheckFont = new Font("Segoe UI", 7f, FontStyle.Bold);

        public StartupToggle(bool initial)
        {
            Checked = initial;
            Height = Ui.S(44);
            Dock = DockStyle.Bottom;
            Cursor = Cursors.Hand;
            BackColor = Theme.Sidebar;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (Pen p = new Pen(Theme.Divider)) g.DrawLine(p, 0, 0, Width, 0);
            int box = Ui.S(14);
            Rectangle br = new Rectangle(Ui.S(14), (Height - box) / 2, box, box);
            Ui.FillRounded(g, br, Ui.S(3), Checked ? Theme.Accent : Color.Transparent,
                Checked ? Theme.Accent : Theme.BorderHov);
            if (Checked)
                TextRenderer.DrawText(g, "✓", CheckFont, br, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Rectangle tr = new Rectangle(br.Right + Ui.S(8), 0, Width - br.Right - Ui.S(10), Height);
            TextRenderer.DrawText(g, "Start with Windows", F, tr, Hover ? Theme.TextMain : Theme.TextSoft,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }
    }

    public class AccentButton : HoverPanel
    {
        private string text;
        private static readonly Font F = new Font("Segoe UI Semibold", 9f);

        public AccentButton(string text)
        {
            this.text = text;
            Size = new Size(Ui.S(160), Ui.S(32));
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = Hover ? Color.FromArgb(104, 93, 220) : Theme.Accent;
            Ui.FillRounded(e.Graphics, r, Ui.S(5), bg, bg);
            TextRenderer.DrawText(e.Graphics, text, F, r, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }


    public class MainForm : Form
    {
        private const int PollIntervalSeconds = 5;
        private const string RunKeyName = "PlayTime";

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);
        private const int EM_SETCUEBANNER = 0x1501;
        internal const string ShowEventName = "PlayTime_ShowEvent_9c1f";
        private System.Threading.EventWaitHandle showEvent;

        private Panel gridHost;
        private BufferedFlowPanel grid;
        private int scrollY;
        private Panel emptyPanel;
        private Label emptyTitle;
        private Label emptyHint;
        private AccentButton emptyBrowse;
        private TextBox searchBox;
        private Label lblViewSubtitle;
        private NavItem navMy;
        private NavItem navAll;
        private StartupToggle startupToggle;
        private NotifyIcon trayIcon;
        private Timer pollTimer;

        private List<TrackedApp> apps = new List<TrackedApp>();
        private List<InstalledApp> installedApps;
        private bool dirty;
        private Timer flushTimer;
        private static readonly byte[] SignKey =
            System.Text.Encoding.UTF8.GetBytes("PTT-v4-integrity-9c1f-do-not-share");
        private static readonly Font LogoNameFont = new Font("Segoe UI Semibold", 9.5f);
        private static readonly Font LogoSubFont = new Font("Segoe UI", 7f);
        private static readonly Bitmap LogoBitmap = LoadLogo();
        private static readonly Icon AppIcon32 = IconFromBitmap(32);
        private static readonly Icon AppIcon16 = IconFromBitmap(16);

        private static Bitmap LoadLogo()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("PlayTime.icon.png"))
            using (Bitmap tmp = new Bitmap(s))
                return new Bitmap(tmp);
        }

        private static Icon IconFromBitmap(int size)
        {
            using (Bitmap b = new Bitmap(size, size))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(LogoBitmap, new Rectangle(0, 0, size, size));
                }
                IntPtr h = b.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(h))
                        return (Icon)tmp.Clone();
                }
                finally { DestroyIcon(h); }
            }
        }
        private Dictionary<string, Image> iconCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private bool showingTracked = true;
        private bool reallyExit;
        private string dataFile;

        public MainForm(bool startMinimized)
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dataDir = Path.Combine(appData, "AppHours");
            Directory.CreateDirectory(dataDir);
            dataFile = Path.Combine(dataDir, "data.txt");
            string oldFile = Path.Combine(appData, "PlayTime", "data.txt");
            if (!File.Exists(dataFile) && File.Exists(oldFile))
            {
                try { File.Copy(oldFile, dataFile); }
                catch { }
            }

            Text = "PlayTime";
            ClientSize = new Size(Ui.S(853), Ui.S(620));
            MinimumSize = new Size(Ui.S(680), Ui.S(420));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Window;
            Icon = AppIcon32;
            Font = new Font("Segoe UI", 9f);

            BuildGrid();
            BuildHeader();
            BuildSidebar();
            BuildTray();
            gridHost.SendToBack();
            Load += delegate { ActiveControl = null; };
            Shown += delegate { ActiveControl = null; UpdateGridLayout(); };

            pollTimer = new Timer();
            pollTimer.Interval = PollIntervalSeconds * 1000;
            pollTimer.Tick += OnPoll;
            pollTimer.Start();

            flushTimer = new Timer();
            flushTimer.Interval = 30000;
            flushTimer.Tick += delegate { Flush(); };
            flushTimer.Start();

            LoadData();
            ShowTrackedView();
            StartShowListener();

            if (startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Load += delegate { Hide(); };
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1;
            try { DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch { }
        }


        private void BuildSidebar()
        {
            Panel sidebar = new Panel();
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = Ui.S(170);
            sidebar.BackColor = Theme.Sidebar;
            sidebar.MouseDown += delegate { ActiveControl = null; };
            sidebar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Divider))
                    e.Graphics.DrawLine(p, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
                Rectangle lr = new Rectangle(Ui.S(14), Ui.S(16), Ui.S(26), Ui.S(26));
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(LogoBitmap, lr);
                TextRenderer.DrawText(e.Graphics, "PlayTime", LogoNameFont,
                    new Rectangle(lr.Right + Ui.S(9), Ui.S(15), Ui.S(110), Ui.S(16)), Theme.TextWhite,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(e.Graphics, "TRACKER", LogoSubFont,
                    new Rectangle(lr.Right + Ui.S(9), Ui.S(31), Ui.S(110), Ui.S(13)), Theme.TextDim,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };

            navMy = new NavItem("◧", "My Programs");
            navMy.Location = new Point(Ui.S(8), Ui.S(58));
            navMy.Click += delegate { ShowTrackedView(); };

            navAll = new NavItem("▦", "All Programs");
            navAll.Location = new Point(Ui.S(8), Ui.S(94));
            navAll.Click += delegate { ShowAllAppsView(); };

            SidebarButton btnBrowse = new SidebarButton("+ Add .exe manually");
            btnBrowse.Location = new Point(Ui.S(8), Ui.S(140));
            btnBrowse.Click += OnBrowseClick;

            startupToggle = new StartupToggle(IsStartupEnabled());
            startupToggle.Click += delegate
            {
                startupToggle.Checked = !startupToggle.Checked;
                startupToggle.Invalidate();
                ApplyStartup(startupToggle.Checked);
            };

            sidebar.Controls.Add(navMy);
            sidebar.Controls.Add(navAll);
            sidebar.Controls.Add(btnBrowse);
            sidebar.Controls.Add(startupToggle);
            Controls.Add(sidebar);
        }

        private void BuildHeader()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = Ui.S(52);
            header.BackColor = Theme.Window;
            header.MouseDown += delegate { ActiveControl = null; };
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Divider))
                    e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            lblViewSubtitle = new Label();
            lblViewSubtitle.ForeColor = Theme.TextDim;
            lblViewSubtitle.Font = new Font("Segoe UI", 8.5f);
            lblViewSubtitle.AutoSize = true;
            lblViewSubtitle.BackColor = Theme.Window;
            lblViewSubtitle.Location = new Point(Ui.S(20), Ui.S(18));

            Panel searchWrap = new Panel();
            searchWrap.Size = new Size(Ui.S(220), Ui.S(28));
            searchWrap.BackColor = Theme.Card;
            searchWrap.Padding = new Padding(Ui.S(9), Ui.S(6), Ui.S(9), Ui.S(4));
            searchWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                Rectangle r = new Rectangle(0, 0, searchWrap.Width - 1, searchWrap.Height - 1);
                using (Pen p = new Pen(searchBox.Focused ? Theme.Accent : Theme.Border))
                    e.Graphics.DrawRectangle(p, r);
            };

            searchBox = new TextBox();
            searchBox.TabStop = false;
            searchBox.BorderStyle = BorderStyle.None;
            searchBox.BackColor = Theme.Card;
            searchBox.ForeColor = Theme.TextMain;
            searchBox.Dock = DockStyle.Fill;
            searchBox.Font = new Font("Segoe UI", 9f);
            searchBox.TextChanged += delegate { RebuildCurrentView(); };
            searchBox.GotFocus += delegate { searchWrap.Invalidate(); };
            searchBox.LostFocus += delegate { searchWrap.Invalidate(); };
            searchBox.HandleCreated += delegate
            {
                SendMessage(searchBox.Handle, EM_SETCUEBANNER, (IntPtr)1,
                    showingTracked ? "Search tracked…" : "Search all programs…");
            };
            searchWrap.Controls.Add(searchBox);

            header.Controls.Add(lblViewSubtitle);
            header.Controls.Add(searchWrap);
            EventHandler layout = delegate
            {
                searchWrap.Location = new Point(header.Width - searchWrap.Width - Ui.S(20), Ui.S(12));
            };
            header.Resize += layout;
            Controls.Add(header);
            header.BringToFront();
        }

        private void BuildGrid()
        {
            gridHost = new Panel();
            gridHost.Dock = DockStyle.Fill;
            gridHost.BackColor = Theme.Window;

            grid = new BufferedFlowPanel();
            grid.AutoScroll = false;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.BackColor = Theme.Window;
            grid.Location = new Point(0, 0);
            gridHost.Controls.Add(grid);
            gridHost.Resize += delegate { UpdateGridLayout(); };

            Controls.Add(gridHost);
            Application.AddMessageFilter(new InputFilter(this));
        }

        private void UpdateGridLayout()
        {
            if (grid == null || gridHost == null || gridHost.ClientSize.Width <= 0) return;
            int basePad = Ui.S(14);
            int itemOuter = Ui.S(152) + Ui.S(5) * 2;
            int inset = Ui.S(170);
            int topInset = Ui.S(52);
            int w = gridHost.ClientSize.Width;
            int avail = Math.Max(itemOuter, w - inset - basePad * 2);
            int cols = Math.Max(1, avail / itemOuter);
            int leftover = Math.Max(0, avail - cols * itemOuter);
            int padLR = basePad + leftover / 2;
            grid.Padding = new Padding(inset + padLR, topInset + basePad, padLR, basePad);
            grid.MaximumSize = new Size(w, 0);
            grid.MinimumSize = new Size(w, 0);
            ApplyScroll();
        }

        private void ApplyScroll()
        {
            int max = Math.Max(0, grid.Height - gridHost.ClientSize.Height);
            if (scrollY > max) scrollY = max;
            if (scrollY < 0) scrollY = 0;
            grid.Location = new Point(0, -scrollY);
        }

        public void ScrollGridBy(int wheelDelta)
        {
            scrollY -= (wheelDelta / 120) * Ui.S(90);
            ApplyScroll();
        }

        public bool IsGridHit(Point screenPoint)
        {
            return gridHost != null && gridHost.IsHandleCreated && gridHost.Visible &&
                   gridHost.RectangleToScreen(gridHost.ClientRectangle).Contains(screenPoint);
        }

        public void DropFocus() { ActiveControl = null; }

        private void BuildTray()
        {
            trayIcon = new NotifyIcon();
            trayIcon.Icon = AppIcon16;
            trayIcon.Text = "PlayTime";
            trayIcon.Visible = true;
            trayIcon.DoubleClick += delegate { ShowFromTray(); };
            ContextMenu menu = new ContextMenu();
            menu.MenuItems.Add("Open", delegate { ShowFromTray(); });
            menu.MenuItems.Add("Exit", delegate { reallyExit = true; Close(); });
            trayIcon.ContextMenu = menu;
        }


        private void ShowTrackedView()
        {
            showingTracked = true;
            navMy.SetActive(true);
            navAll.SetActive(false);
            SendMessage(searchBox.Handle, EM_SETCUEBANNER, (IntPtr)1, "Search tracked…");
            RebuildCurrentView();
        }

        private void ShowAllAppsView()
        {
            showingTracked = false;
            navMy.SetActive(false);
            navAll.SetActive(true);
            SendMessage(searchBox.Handle, EM_SETCUEBANNER, (IntPtr)1, "Search all programs…");
            if (installedApps == null)
            {
                lblViewSubtitle.Text = "scanning Start Menu…";
                Application.DoEvents();
                installedApps = ScanInstalledApps();
            }
            RebuildCurrentView();
        }

        private void RebuildCurrentView()
        {
            string filter = searchBox.Text.Trim();
            grid.SuspendLayout();
            if (emptyPanel != null) emptyPanel.Visible = false;
            while (grid.Controls.Count > 0)
            {
                Control c = grid.Controls[0];
                grid.Controls.RemoveAt(0);
                c.Dispose();
            }
            scrollY = 0;

            if (showingTracked)
            {
                int running = apps.Count(a => a.IsRunning);
                lblViewSubtitle.Text = string.Format("{0} tracked · {1} running", apps.Count, running);

                List<TrackedApp> list = apps
                    .OrderByDescending(a => a.TotalSeconds)
                    .Where(a => filter.Length == 0 ||
                                a.DisplayName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                for (int i = 0; i < list.Count; i++)
                {
                    TrackedApp app = list[i];
                    MyProgramCard card = new MyProgramCard(app, GetIcon(app.ExePath));
                    TrackedApp captured = app;
                    ContextMenu m = new ContextMenu();
                    m.MenuItems.Add("Remove from tracking", delegate { RemoveApp(captured); });
                    card.ContextMenu = m;
                    grid.Controls.Add(card);
                }

                if (list.Count == 0) AddEmptyState(
                    filter.Length > 0 ? string.Format("No matches for \"{0}\"", filter) : "Nothing tracked yet",
                    filter.Length > 0 ? "Try a different search." : "Pick programs from All Programs to start counting hours.",
                    filter.Length == 0);
            }
            else
            {
                List<InstalledApp> all = installedApps ?? new List<InstalledApp>();
                lblViewSubtitle.Text = string.Format("{0} found in Start Menu", all.Count);

                List<InstalledApp> list = all
                    .Where(a => filter.Length == 0 ||
                                a.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                foreach (InstalledApp ia in list)
                {
                    bool tracked = apps.Any(a =>
                        string.Equals(a.ExePath, ia.ExePath, StringComparison.OrdinalIgnoreCase));
                    AllProgramTile tile = new AllProgramTile(ia, GetIcon(ia.ExePath), tracked);
                    InstalledApp captured = ia;
                    tile.Click += delegate { ToggleTrack(captured); };
                    grid.Controls.Add(tile);
                }

                if (list.Count == 0) AddEmptyState(
                    string.Format("No programs match \"{0}\"", filter),
                    "Try a different search, or add an .exe manually.", false);
            }
            grid.ResumeLayout();
            UpdateGridLayout();
        }

        private void AddEmptyState(string title, string hint, bool showBrowseButton)
        {
            if (emptyPanel == null)
            {
                emptyPanel = new Panel();
                emptyPanel.Dock = DockStyle.Fill;
                emptyPanel.BackColor = Theme.Window;

                emptyTitle = new Label();
                emptyTitle.Font = new Font("Segoe UI Semibold", 11f);
                emptyTitle.ForeColor = Theme.TextSoft;
                emptyTitle.AutoSize = true;
                emptyTitle.BackColor = Theme.Window;

                emptyHint = new Label();
                emptyHint.Font = new Font("Segoe UI", 9f);
                emptyHint.ForeColor = Theme.TextDim;
                emptyHint.AutoSize = true;
                emptyHint.BackColor = Theme.Window;

                emptyBrowse = new AccentButton("Browse All Programs");
                emptyBrowse.Click += delegate { ShowAllAppsView(); };

                emptyPanel.Controls.Add(emptyTitle);
                emptyPanel.Controls.Add(emptyHint);
                emptyPanel.Controls.Add(emptyBrowse);
                EventHandler center = delegate { CenterEmptyState(); };
                emptyPanel.Resize += center;
                emptyTitle.SizeChanged += center;
                emptyHint.SizeChanged += center;
                gridHost.Controls.Add(emptyPanel);
            }
            emptyTitle.Text = title;
            emptyHint.Text = hint;
            emptyBrowse.Visible = showBrowseButton;
            emptyPanel.Visible = true;
            emptyPanel.BringToFront();
            CenterEmptyState();
        }

        private void CenterEmptyState()
        {
            if (emptyPanel == null) return;
            int cy = emptyPanel.Height / 2 - Ui.S(44);
            int inset = Ui.S(170);
            int availW = emptyPanel.Width - inset;
            emptyTitle.Location = new Point(inset + (availW - emptyTitle.Width) / 2, cy);
            emptyHint.Location = new Point(inset + (availW - emptyHint.Width) / 2, cy + Ui.S(28));
            emptyBrowse.Location = new Point(inset + (availW - emptyBrowse.Width) / 2, cy + Ui.S(56));
        }


        private void ToggleTrack(InstalledApp ia)
        {
            TrackedApp existing = apps.FirstOrDefault(a =>
                string.Equals(a.ExePath, ia.ExePath, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (MessageBox.Show(this,
                    string.Format("Stop tracking \"{0}\" and delete its play time?", ia.Name),
                    "PlayTime", MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    apps.Remove(existing);
                    SaveData();
                    RebuildCurrentView();
                }
                return;
            }
            TrackedApp app = new TrackedApp();
            app.ExePath = ia.ExePath;
            app.DisplayName = ia.Name;
            apps.Add(app);
            SaveData();
            RebuildCurrentView();
        }

        private void RemoveApp(TrackedApp app)
        {
            if (MessageBox.Show(this,
                string.Format("Stop tracking \"{0}\" and delete its play time?", app.DisplayName),
                "PlayTime", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            apps.Remove(app);
            SaveData();
            RebuildCurrentView();
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Choose a program to track";
                dlg.Filter = "Programs (*.exe)|*.exe";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (apps.Any(a => string.Equals(a.ExePath, dlg.FileName, StringComparison.OrdinalIgnoreCase)))
                {
                    MessageBox.Show(this, "This program is already tracked.", "PlayTime");
                    return;
                }
                TrackedApp app = new TrackedApp();
                app.ExePath = dlg.FileName;
                app.DisplayName = Path.GetFileNameWithoutExtension(dlg.FileName);
                apps.Add(app);
                SaveData();
                ShowTrackedView();
            }
        }

        private void ApplyStartup(bool enable)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (enable)
                    key.SetValue(RunKeyName,
                        string.Format("\"{0}\" /minimized", Application.ExecutablePath));
                else
                    key.DeleteValue(RunKeyName, false);
            }
        }

        private bool IsStartupEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                return key != null && key.GetValue(RunKeyName) != null;
            }
        }

        private void OnPoll(object sender, EventArgs e)
        {
            HashSet<string> trackedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackedApp app in apps) trackedNames.Add(app.ProcessName);

            HashSet<string> runningNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> runningPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> resolvedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string name = p.ProcessName;
                    runningNames.Add(name);
                    // Resolve full path only for names we track, to disambiguate same-named exes.
                    if (trackedNames.Contains(name))
                    {
                        string path = p.MainModule.FileName;
                        if (!string.IsNullOrEmpty(path))
                        {
                            runningPaths.Add(path);
                            resolvedNames.Add(name);
                        }
                    }
                }
                catch { }
                p.Dispose();
            }
            bool changed = false;
            foreach (TrackedApp app in apps)
            {
                // Prefer exact path match; fall back to name only when no path
                // for that name could be resolved (permissions / bitness).
                bool isRunning = runningPaths.Contains(app.ExePath)
                    || (!resolvedNames.Contains(app.ProcessName) && runningNames.Contains(app.ProcessName));
                if (isRunning)
                {
                    app.AddSeconds(PollIntervalSeconds);
                    changed = true;
                }
                app.IsRunning = isRunning;
            }
            if (changed) dirty = true;
            if (showingTracked)
            {
                foreach (Control c in grid.Controls)
                    if (c is MyProgramCard) c.Invalidate();
                int running = apps.Count(a => a.IsRunning);
                lblViewSubtitle.Text = string.Format("{0} tracked · {1} running", apps.Count, running);
            }
        }


        private void ShowFromTray()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
        }

        internal static bool SignalExistingInstance()
        {
            try
            {
                using (System.Threading.EventWaitHandle ev = System.Threading.EventWaitHandle.OpenExisting(ShowEventName))
                    ev.Set();
                return true;
            }
            catch { return false; }
        }

        private void StartShowListener()
        {
            showEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShowEventName);
            System.Threading.Thread t = new System.Threading.Thread(delegate ()
            {
                while (true)
                {
                    showEvent.WaitOne();
                    try { BeginInvoke((MethodInvoker)ShowFromTray); }
                    catch { }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!reallyExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Flush();
                Hide();
                ShowInTaskbar = false;
                return;
            }
            Flush();
            trayIcon.Visible = false;
            base.OnFormClosing(e);
        }


        private Image GetIcon(string exePath)
        {
            Image img;
            if (iconCache.TryGetValue(exePath, out img)) return img;
            try
            {
                using (Icon ic = Icon.ExtractAssociatedIcon(exePath))
                    img = ic.ToBitmap();
            }
            catch
            {
                img = SystemIcons.Application.ToBitmap();
            }
            iconCache[exePath] = img;
            return img;
        }

        private static List<InstalledApp> ScanInstalledApps()
        {
            Dictionary<string, InstalledApp> found =
                new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
            string[] roots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
            };
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                string[] lnks;
                try { lnks = Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories); }
                catch { continue; }
                foreach (string lnk in lnks)
                {
                    string name = Path.GetFileNameWithoutExtension(lnk);
                    if (name.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    try
                    {
                        object sc = shellType.InvokeMember("CreateShortcut",
                            BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                        string target = (string)sc.GetType().InvokeMember("TargetPath",
                            BindingFlags.GetProperty, null, sc, null);
                        if (string.IsNullOrEmpty(target)) continue;
                        if (!target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                        if (!File.Exists(target)) continue;
                        if (target.StartsWith(windir, StringComparison.OrdinalIgnoreCase)) continue;
                        string fn = Path.GetFileNameWithoutExtension(target).ToLowerInvariant();
                        if (fn.StartsWith("unins") || fn.Contains("setup") || fn.Contains("install")) continue;
                        if (!found.ContainsKey(target))
                        {
                            InstalledApp ia = new InstalledApp();
                            ia.Name = name;
                            ia.ExePath = target;
                            found[target] = ia;
                        }
                    }
                    catch { }
                }
            }
            return found.Values.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private void Flush()
        {
            if (!dirty) return;
            if (SaveData()) dirty = false;
        }

        private static string Sign(string payload)
        {
            using (System.Security.Cryptography.HMACSHA256 h = new System.Security.Cryptography.HMACSHA256(SignKey))
            {
                byte[] hash = h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload));
                System.Text.StringBuilder sb = new System.Text.StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace("|", "").Replace("\r", "").Replace("\n", "");
        }

        private bool SaveData()
        {
            System.Text.StringBuilder body = new System.Text.StringBuilder();
            foreach (TrackedApp app in apps)
            {
                body.Append("A|").Append(Clean(app.ExePath)).Append('|')
                    .Append(Clean(app.DisplayName)).Append('|')
                    .Append(app.LastPlayedUnix).Append('\n');
                foreach (KeyValuePair<string, long> d in app.Daily)
                {
                    if (d.Value <= 0) continue;
                    body.Append("D|").Append(Clean(app.ExePath)).Append('|')
                        .Append(d.Key).Append('|').Append(d.Value).Append('\n');
                }
            }
            string content = "PTT4\n" + Sign(body.ToString()) + "\n" + body.ToString();

            // Antivirus, backup or sync tools can briefly hold data.txt open; retry, then defer to the next flush.
            string tmp = dataFile + ".tmp";
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    File.WriteAllText(tmp, content, new System.Text.UTF8Encoding(false));
                    if (File.Exists(dataFile)) File.Replace(tmp, dataFile, null);
                    else File.Move(tmp, dataFile);
                    return true;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                System.Threading.Thread.Sleep(200);
            }
            dirty = true;
            return false;
        }

        private void LoadData()
        {
            apps.Clear();
            if (!File.Exists(dataFile)) return;
            string raw;
            try { raw = File.ReadAllText(dataFile); }
            catch { return; }

            if (!raw.StartsWith("PTT4"))
            {
                LoadLegacy(raw);
                dirty = true;
                return;
            }

            string[] lines = raw.Replace("\r", "").Split('\n');
            if (lines.Length < 2) return;
            string sig = lines[1];
            string body = string.Join("\n", lines.Skip(2).ToArray());
            if (Sign(body) != sig)
            {
                // Signature mismatch can mean tampering or a truncated/corrupt
                // write (power loss). Keep a backup, but recover the data rather
                // than discarding the user's history; re-sign on next save.
                try { File.Copy(dataFile, dataFile + ".unverified", true); }
                catch { }
                dirty = true;
            }
            ParsePayload(body);
        }

        private void ParsePayload(string body)
        {
            Dictionary<string, TrackedApp> byPath =
                new Dictionary<string, TrackedApp>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in body.Split('\n'))
            {
                if (line.Length == 0) continue;
                string[] p = line.Split('|');
                if (p[0] == "A" && p.Length >= 4)
                {
                    TrackedApp app = GetOrAddByPath(byPath, p[1]);
                    app.DisplayName = p[2];
                    long lp; long.TryParse(p[3], out lp);
                    app.LastPlayedUnix = lp;
                }
                else if (p[0] == "D" && p.Length >= 4)
                {
                    TrackedApp app = GetOrAddByPath(byPath, p[1]);
                    long secs; long.TryParse(p[3], out secs);
                    if (secs > 0) app.Daily[p[2]] = secs;
                }
            }
        }

        private TrackedApp GetOrAddByPath(Dictionary<string, TrackedApp> byPath, string exePath)
        {
            TrackedApp app;
            if (!byPath.TryGetValue(exePath, out app))
            {
                app = new TrackedApp();
                app.ExePath = exePath;
                app.DisplayName = Path.GetFileNameWithoutExtension(exePath);
                byPath[exePath] = app;
                apps.Add(app);
            }
            return app;
        }

        private void LoadLegacy(string raw)
        {
            foreach (string line in raw.Replace("\r", "").Split('\n'))
            {
                if (line.Length == 0) continue;
                string[] parts = line.Split(new char[] { '|' }, 4);
                TrackedApp app = new TrackedApp();
                long secs; long last = 0;
                if (parts.Length == 4 && long.TryParse(parts[0], out secs) && long.TryParse(parts[1], out last))
                {
                    app.LastPlayedUnix = last;
                    app.DisplayName = parts[2];
                    app.ExePath = parts[3];
                }
                else if (parts.Length == 3 && long.TryParse(parts[0], out secs))
                {
                    app.DisplayName = parts[1];
                    app.ExePath = parts[2];
                }
                else if (parts.Length == 2 && long.TryParse(parts[0], out secs))
                {
                    app.ExePath = parts[1];
                    app.DisplayName = Path.GetFileNameWithoutExtension(parts[1]);
                }
                else continue;
                DateTime d = last > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(last).LocalDateTime
                    : DateTime.Now;
                if (secs > 0) app.Daily[d.ToString("yyyy-MM-dd")] = secs;
                apps.Add(app);
            }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool createdNew;
            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, "PlayTime_SingleInstance_9c1f", out createdNew))
            {
                if (!createdNew)
                {
                    MainForm.SignalExistingInstance();
                    return;
                }
                bool minimized = args.Any(a => a.Equals("/minimized", StringComparison.OrdinalIgnoreCase));
                Application.EnableVisualStyles();
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    Ui.Scale = g.DpiX / 96f;
                Application.Run(new MainForm(minimized));
            }
        }
    }
}
