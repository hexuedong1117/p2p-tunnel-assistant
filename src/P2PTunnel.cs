using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Net;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("P2P 隧道助手")]
[assembly: System.Reflection.AssemblyProduct("P2P 隧道助手")]
[assembly: System.Reflection.AssemblyCompany("P2P Tunnel")]
[assembly: System.Reflection.AssemblyFileVersion("2.3.5.0")]
[assembly: System.Reflection.AssemblyVersion("2.3.5.0")]

namespace P2PTunnel
{
    // ============================ 数据模型 ============================

    public class ServerCfg
    {
        public string Name { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public string Token { get; set; }
        public string Stun { get; set; }
        public int LogDays { get; set; }
        public string Bandwidth { get; set; }
        public bool TcpMux { get; set; }

        public ServerCfg()
        {
            Name = "新服务器";
            Host = "";
            Port = 7000;
            Token = "";
            Stun = "stun.easyvoip.com:3478";
            LogDays = 3;
            Bandwidth = "";
            TcpMux = true;
        }
    }

    public class Tunnel
    {
        public string Name { get; set; }
        public bool IsVisitor { get; set; }
        public string TargetIp { get; set; }
        public int TargetPort { get; set; }
        public int LocalPort { get; set; }
        public string SecretOverride { get; set; }
        public string ServerOverride { get; set; }
        public string Type { get; set; }
        public int RemotePort { get; set; }
        public string RelayMode { get; set; }
        public int RelayPort { get; set; }
        public bool AutoStart { get; set; }
        // 被控端隧道属于本机，记录创建时使用的配置档，用于取服务器和连接密码
        public string OwnerDevice { get; set; }

        [ScriptIgnore]
        public string Status { get; set; }
        [ScriptIgnore]
        public string LastError { get; set; }
        [ScriptIgnore]
        public bool Running { get; set; }
        [ScriptIgnore]
        public string Mode { get; set; }
        [ScriptIgnore]
        public bool RelayActive { get; set; }
        [ScriptIgnore]
        public int ProbeCount { get; set; }

        public Tunnel()
        {
            Name = "";
            TargetIp = "127.0.0.1";
            Status = "未开启";
            LastError = "";
            Type = "xtcp";
        }
    }

    public class DeviceCfg
    {
        public string Name { get; set; }
        public string Secret { get; set; }
        public string ServerName { get; set; }
        public List<Tunnel> Visitors { get; set; }
        public List<Tunnel> Proxies { get; set; }

        public DeviceCfg()
        {
            Name = "新设备";
            Secret = "";
            ServerName = "";
            Visitors = new List<Tunnel>();
            Proxies = new List<Tunnel>();
        }
    }

    public class AppCfg
    {
        public List<ServerCfg> Servers { get; set; }
        public List<DeviceCfg> Devices { get; set; }
        // 被控端永远是本机，跨配置档共用一份；旧配置里的 DeviceCfg.Proxies 会迁移到这里
        public List<Tunnel> Proxies { get; set; }
        public string CurrentDevice { get; set; }
        public bool CloseToTray { get; set; }
        public bool AutoStartAll { get; set; }
        public bool StartWithWindows { get; set; }
        public string DefaultRelayMode { get; set; }

        public AppCfg()
        {
            Servers = new List<ServerCfg>();
            Devices = new List<DeviceCfg>();
            Proxies = new List<Tunnel>();
            CurrentDevice = "";
        }
    }

    // ============================ DPI 与布局基础 ============================

    static class Ui
    {
        public static float Scale = 1f;
        public static float RealScale = 1f;
        public static bool Forced;

        [DllImport("user32.dll")]
        static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        static extern uint GetDpiForSystem();

        public static void Init()
        {
            if (Forced) return;
            try
            {
                uint dpi = GetDpiForSystem();
                if (dpi >= 72 && dpi <= 480) Scale = dpi / 96f;
            }
            catch { Scale = 1f; }
        }

        public static void InitFromWindow(IntPtr h)
        {
            try
            {
                uint dpi = GetDpiForWindow(h);
                if (dpi >= 72 && dpi <= 480)
                {
                    RealScale = dpi / 96f;
                    if (!Forced) Scale = RealScale;
                }
            }
            catch { }
        }

        public static int S(int v) { return (int)Math.Round(v * Scale); }
        public static int S(float v) { return (int)Math.Round(v * Scale); }

        public static float FontSize(float pt)
        {
            if (!Forced) return pt;
            return pt * Scale / Math.Max(0.5f, RealScale);
        }

        public static void ScaleDialog(Form f)
        {
            if (Scale <= 1.001f) return;
            f.ClientSize = new Size(S(f.ClientSize.Width), S(f.ClientSize.Height));
            ScaleKids(f);
            ReflowArrows(f);
        }

        static void ReflowArrows(Control root)
        {
            foreach (Control c in root.Controls)
            {
                Panel p = c as Panel;
                if (p != null && p.Name == "cboArrow" && p.Tag is ComboBox)
                    PlaceArrow(p, (ComboBox)p.Tag);
                if (c.Controls.Count > 0) ReflowArrows(c);
            }
        }

        public static void PlaceArrow(Panel arrow, ComboBox c)
        {
            try
            {
                if (c.Parent == null) return;
                if (arrow.Parent != c.Parent) c.Parent.Controls.Add(arrow);
                arrow.BringToFront();
                arrow.SetBounds(c.Left + c.Width - S(24), c.Top + 1, S(24), Math.Max(S(16), c.Height - 2));
                arrow.Visible = c.Visible && c.Enabled;
            }
            catch { }
        }

        static void ScaleKids(Control p)
        {
            foreach (Control c in p.Controls)
            {
                c.SetBounds(S(c.Left), S(c.Top), S(c.Width), S(c.Height));
                ComboBox cb = c as ComboBox;
                if (cb != null) cb.ItemHeight = S(24);
                ScaleKids(c);
            }
        }
    }

    // ============================ 主题 ============================

    static class T
    {
        public static Color Bg1 = Color.FromArgb(17, 19, 26);
        public static Color Bg2 = Color.FromArgb(24, 27, 36);
        public static Color Side = Color.FromArgb(22, 25, 33);
        public static Color Card = Color.FromArgb(32, 36, 48);
        public static Color CardHover = Color.FromArgb(38, 43, 57);
        public static Color Line = Color.FromArgb(48, 54, 70);
        public static Color Text = Color.FromArgb(232, 236, 244);
        public static Color Sub = Color.FromArgb(146, 155, 172);
        public static Color Accent = Color.FromArgb(84, 140, 255);
        public static Color Ok = Color.FromArgb(53, 199, 123);
        public static Color Warn = Color.FromArgb(245, 185, 66);
        public static Color Err = Color.FromArgb(255, 107, 107);
        public static Color Btn = Color.FromArgb(43, 49, 64);

        public static Font F(float size, bool bold)
        {
            return new Font("Microsoft YaHei UI", Ui.FontSize(size), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }

        public static GraphicsPath Round(Rectangle r, int rad)
        {
            GraphicsPath gp = new GraphicsPath();
            int d = rad * 2;
            if (d <= 0) { gp.AddRectangle(r); return gp; }
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public static void Fill(Graphics g, Color c, Rectangle r, int rad)
        {
            using (GraphicsPath gp = Round(r, rad))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, gp);
        }

        public static void Stroke(Graphics g, Color c, Rectangle r, int rad, float w)
        {
            using (GraphicsPath gp = Round(r, rad))
            using (Pen p = new Pen(c, w))
                g.DrawPath(p, gp);
        }

        public static void Style(Control c, Color bg, Color fg)
        {
            c.BackColor = bg;
            c.ForeColor = fg;
        }

        public static void Combo(ComboBox c)
        {
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.ItemHeight = Ui.S(24);
            c.BackColor = Btn;
            c.ForeColor = Text;
            c.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                ComboBox cb = (ComboBox)s;
                bool edit = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
                Color bgc = (edit || e.Index != cb.SelectedIndex) ? Btn : Color.FromArgb(64, 100, 180);
                using (SolidBrush bg = new SolidBrush(bgc))
                    e.Graphics.FillRectangle(bg, e.Bounds);
                if (e.Index >= 0 && e.Index < cb.Items.Count)
                {
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.LineAlignment = StringAlignment.Center;
                        sf.Alignment = StringAlignment.Near;
                        using (SolidBrush fg = new SolidBrush(Text))
                            e.Graphics.DrawString(cb.Items[e.Index].ToString(), cb.Font, fg, new RectangleF(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), sf);
                    }
                }
            };
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string app, string idList);

        public static void FixCombo(ComboBox c)
        {
            try { if (c.IsHandleCreated) SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
            c.HandleCreated += delegate { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } };

            Panel arrow = new Panel();
            arrow.Name = "cboArrow";
            arrow.Tag = c;
            arrow.BackColor = Btn;
            arrow.Cursor = Cursors.Hand;
            arrow.TabStop = false;
            arrow.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen p = new Pen(Color.FromArgb(186, 196, 214), Math.Max(1.4f, 1.4f * Ui.Scale)))
                {
                    int cx = arrow.Width / 2;
                    int cy = arrow.Height / 2;
                    int d = Ui.S(4);
                    e.Graphics.DrawLines(p, new Point[] {
                        new Point(cx - d, cy - Ui.S(1)),
                        new Point(cx, cy + Ui.S(3)),
                        new Point(cx + d, cy - Ui.S(1))
                    });
                }
            };
            arrow.Click += delegate { try { c.Focus(); c.DroppedDown = true; } catch { } };

            EventHandler place = delegate
            {
                Ui.PlaceArrow(arrow, c);
            };
            c.ParentChanged += place;
            c.Move += place;
            c.Resize += place;
            c.VisibleChanged += place;
            c.EnabledChanged += place;
            Form frm = c.FindForm();
            if (frm != null) frm.Shown += delegate { place(null, EventArgs.Empty); };
            if (c.Parent != null) place(null, EventArgs.Empty);
        }

        public static void Darken(Control root)
        {
            foreach (Control c in root.Controls)
            {
                TextBox tb = c as TextBox;
                if (tb != null)
                {
                    tb.BackColor = Btn;
                    tb.ForeColor = Text;
                }
                if (c.Controls.Count > 0) Darken(c);
            }
        }
    }

    class ListBar : Panel
    {
        Panel target;
        bool drag;

        public ListBar(Panel p)
        {
            target = p;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        int MaxScroll()
        {
            return Math.Max(0, target.AutoScrollMinSize.Height - target.ClientSize.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(23, 26, 34)))
                g.FillRectangle(b, 0, 0, Width, Height);
            int max = MaxScroll();
            if (max <= 0) return;
            int track = Math.Max(Ui.S(10), Height - Ui.S(8));
            int vis = target.ClientSize.Height;
            int thumbH = Math.Max(Ui.S(30), (int)((float)vis / (vis + max) * track));
            int off = Math.Min(max, Math.Max(0, -target.AutoScrollPosition.Y));
            int thumbY = Ui.S(4) + (max == 0 ? 0 : (int)((float)off / max * (track - thumbH)));
            T.Fill(g, Color.FromArgb(78, 86, 108), new Rectangle(Math.Max(0, Width - Ui.S(5)), thumbY, Ui.S(4), thumbH), Ui.S(2));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            drag = true;
            Jump(e.Y);
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            drag = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (drag) Jump(e.Y);
            base.OnMouseMove(e);
        }

        void Jump(int y)
        {
            int max = MaxScroll();
            if (max <= 0) return;
            int track = Math.Max(1, Height - Ui.S(8));
            int v = (int)(Math.Max(0, Math.Min(track, y - Ui.S(4))) / (float)track * max);
            try { target.AutoScrollPosition = new Point(0, v); }
            catch { }
            Invalidate();
        }
    }

    // ============================ 存储 ============================

    static class Store
    {
        public static string OverrideDir;

        public static string Dir
        {
            get
            {
                if (!string.IsNullOrEmpty(OverrideDir)) return OverrideDir;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "P2PTunnel");
            }
        }
        public static string CfgFile { get { return Path.Combine(Dir, "config.json"); } }

        public static AppCfg Load()
        {
            try
            {
                if (File.Exists(CfgFile))
                {
                    string s = File.ReadAllText(CfgFile, Encoding.UTF8);
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    AppCfg c = js.Deserialize<AppCfg>(s);
                    if (c != null)
                    {
                        if (c.Servers == null) c.Servers = new List<ServerCfg>();
                        if (c.Devices == null) c.Devices = new List<DeviceCfg>();
                        if (string.IsNullOrEmpty(c.DefaultRelayMode)) c.DefaultRelayMode = "stcp";
                        foreach (DeviceCfg d in c.Devices)
                        {
                            if (d.Visitors == null) d.Visitors = new List<Tunnel>();
                            if (d.Proxies == null) d.Proxies = new List<Tunnel>();
                        }
                        return c;
                    }
                }
            }
            catch { }
            return Migrate();
        }

        static AppCfg Migrate()
        {
            AppCfg cfg = new AppCfg();
            cfg.DefaultRelayMode = "stcp";
            ServerCfg s = new ServerCfg();
            s.Name = "我的服务器";
            DeviceCfg dev = new DeviceCfg();
            dev.Name = "我的设备";
            bool migrated = false;
            try
            {
                string old = Path.Combine(Dir, "settings.txt");
                if (File.Exists(old))
                {
                    string[] lines = File.ReadAllLines(old, Encoding.UTF8);
                    foreach (string raw in lines)
                    {
                        string ln = raw.Trim();
                        if (ln.StartsWith("host=")) s.Host = ln.Substring(5);
                        else if (ln.StartsWith("port=")) { int p; if (int.TryParse(ln.Substring(5), out p)) s.Port = p; }
                        else if (ln.StartsWith("token=")) s.Token = ln.Substring(6);
                        else if (ln.StartsWith("secret=")) dev.Secret = ln.Substring(7);
                        else if (ln.StartsWith("[profile]")) dev.Name = ln.Substring(9).Trim();
                        else if (ln.StartsWith("v=1|"))
                        {
                            string[] p = ln.Split('|');
                            if (p.Length >= 3)
                            {
                                Tunnel t = new Tunnel();
                                t.IsVisitor = true;
                                t.Name = p[1];
                                int lp; int.TryParse(p[2], out lp);
                                t.LocalPort = lp;
                                dev.Visitors.Add(t);
                            }
                        }
                    }
                    migrated = true;
                }
            }
            catch { }

            if (!migrated)
            {
                // 首次启动不预置任何服务器地址、Token 或连接密码，避免把开发者环境带入用户配置。
                s.Host = "";
                s.Token = "";
                dev.Secret = "";
            }
            dev.ServerName = s.Name;
            cfg.Servers.Add(s);
            cfg.Devices.Add(dev);
            cfg.CurrentDevice = dev.Name;
            Save(cfg);
            return cfg;
        }

        public static void Save(AppCfg cfg)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                JavaScriptSerializer js = new JavaScriptSerializer();
                string s = js.Serialize(cfg);
                File.WriteAllText(CfgFile, s, new UTF8Encoding(false));
            }
            catch { }
        }
    }

    // ============================ 进程运行器 ============================

    class Runner
    {
        public Process Proc;
        public Tunnel Tun;
        public DeviceCfg Dev;
        public TcpForward Fwd;
    }

    // ============================ 主窗口 ============================

    class LogBar : Panel
    {
        MainForm host;
        TextBox box;
        bool drag;

        public LogBar(MainForm f, TextBox b)
        {
            host = f;
            box = b;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(24, 27, 35);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        int TotalLines()
        {
            try { return box.GetLineFromCharIndex(box.TextLength) + 1; }
            catch { return 1; }
        }

        int VisibleLines()
        {
            int lh = Math.Max(Ui.S(8), TextRenderer.MeasureText("Ag", box.Font).Height);
            return Math.Max(1, box.ClientSize.Height / lh);
        }

        int FirstLine()
        {
            try { return (int)MainForm.SendMessagePub(box.Handle, 0xCE, IntPtr.Zero, IntPtr.Zero); }
            catch { return 0; }
        }

        int MaxFirst()
        {
            return Math.Max(0, TotalLines() - VisibleLines());
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(31, 35, 46)))
                g.FillRectangle(tb, 0, 0, Width, Height);
            int maxFirst = MaxFirst();
            if (maxFirst <= 0) return;
            int track = Math.Max(Ui.S(10), Height - Ui.S(8));
            int vis = VisibleLines();
            int total = Math.Max(vis, TotalLines());
            int thumbH = Math.Max(Ui.S(24), (int)((float)vis / total * track));
            int first = Math.Min(FirstLine(), maxFirst);
            int thumbY = Ui.S(4);
            if (maxFirst > 0 && track > thumbH)
                thumbY += (int)((float)first / maxFirst * (track - thumbH));
            T.Fill(g, Color.FromArgb(74, 82, 102), new Rectangle(Math.Max(0, Width - Ui.S(5)), thumbY, Ui.S(4), thumbH), Ui.S(2));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            drag = true;
            DragTo(e.Y);
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            drag = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (drag) DragTo(e.Y);
            base.OnMouseMove(e);
        }

        void DragTo(int y)
        {
            try
            {
                int maxFirst = MaxFirst();
                if (maxFirst <= 0) return;
                int track = Math.Max(1, Height - Ui.S(8));
                int target = (int)(Math.Max(0, Math.Min(track, y - Ui.S(4))) / (float)track * maxFirst);
                int delta = target - FirstLine();
                if (delta != 0) MainForm.SendMessagePub(box.Handle, 0xB6, IntPtr.Zero, (IntPtr)delta);
                Invalidate();
            }
            catch { }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            try { MainForm.SendMessagePub(box.Handle, 0xB6, IntPtr.Zero, (IntPtr)(e.Delta > 0 ? -3 : 3)); }
            catch { }
            Invalidate();
            base.OnMouseWheel(e);
        }
    }

    public class MainForm : Form
    {
        AppCfg cfg;
        Bitmap logoBmp;
        static Icon appIcon;
        DeviceCfg cur;
        List<Runner> runners = new List<Runner>();
        Dictionary<Tunnel, DateTime> startAt = new Dictionary<Tunnel, DateTime>();

        ComboBox cboDev, cboSrv;
        NotifyIcon tray;
        bool exiting;
        Label lblDev, lblSrv, lbDevT, lbSrvT, lblCount, lblLogT;
        Panel listVis, listProxy;
        ListBar barVis, barProxy;
        Button btnAllStart, btnAllStop, btnMin, btnClose, btnLogClear, btnLogCopy, btnLogToggle;
        Button btnTabV, btnTabP, btnAdd, btnNewDev, btnRenDev, btnDelDev, btnManageSrv, btnSettings;
        TextBox txtLog;
        LogBar logBar;
        ToolTip tips;
        bool visitorTab = true;
        bool demoMode;
        bool logExpanded = true;
        bool inRowLayout;
        internal Dictionary<Tunnel, RowView> Rows = new Dictionary<Tunnel, RowView>();
        internal Dictionary<Tunnel, RowView> RowsP = new Dictionary<Tunnel, RowView>();
        internal ToolTip Tips { get { return tips; } }


        public MainForm()
        {
            Ui.Init();
            System.Windows.Forms.Timer probe = new System.Windows.Forms.Timer();
            probe.Interval = 7000;
            probe.Tick += delegate { try { ProbeTick(); } catch { } };
            probe.Start();
            cfg = Store.Load();
            logoBmp = LoadLogo();
            Icon = AppIcon();
            CleanOrphans();
            if (cfg.Devices.Count == 0) { DeviceCfg d = new DeviceCfg(); d.Name = "本机"; cfg.Devices.Add(d); cfg.CurrentDevice = d.Name; }
            if (cfg.Servers.Count == 0) cfg.Servers.Add(new ServerCfg());
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-demo") >= 0) BuildDemo();
            NormalizeGlobalProxies();
            cur = cfg.Devices[0];
            foreach (DeviceCfg d in cfg.Devices) if (d.Name == cfg.CurrentDevice) cur = d;

            Text = "P2P 隧道助手";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            BackColor = T.Bg1;
            Font = T.F(9f, false);

            IntPtr probeHandle = Handle;
            Ui.InitFromWindow(probeHandle);

            Rectangle wa = Screen.FromHandle(probeHandle).WorkingArea;
            int w = Ui.S(1120), h = Ui.S(740);
            if (w > wa.Width - Ui.S(24)) w = Math.Max(Ui.S(880), wa.Width - Ui.S(24));
            if (h > wa.Height - Ui.S(24)) h = Math.Max(Ui.S(560), wa.Height - Ui.S(24));
            ClientSize = new Size(w, h);
            MinimumSize = new Size(Ui.S(880), Ui.S(560));
            // 显式居中到工作区，避免高 DPI 下 CenterScreen 把窗口推出屏幕
            Location = new Point(wa.Left + Math.Max(0, (wa.Width - Width) / 2), wa.Top + Math.Max(0, (wa.Height - Height) / 2));

            BuildUi();
            InitTray();
            Application.ApplicationExit += delegate { KillAllSilent(); };
            LoadDevices();
            LoadServers();
            LayoutUi();
            ApplyTab();
            RefreshAll();
            Shown += delegate
            {
                LayoutUi();
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-diag") >= 0) DumpDiag();
                try { BeginInvoke((MethodInvoker)delegate { AutoStartOnLaunch(); }); } catch { }
            };
        }

        void BuildDemo()
        {
            demoMode = true;
            cfg = new AppCfg();
            cfg.Servers = new List<ServerCfg>();
            cfg.Devices = new List<DeviceCfg>();
            ServerCfg s = new ServerCfg();
            s.Name = "演示服务器";
            s.Host = "frps.example.com";
            s.Port = 7000;
            s.Token = "";
            s.Stun = "stun.easyvoip.com:3478";
            s.TcpMux = true;
            cfg.Servers.Add(s);
            DeviceCfg d = new DeviceCfg();
            d.Name = "演示设备";
            d.Secret = "demo";
            d.ServerName = s.Name;
            string[] names = new string[] { "nas-web", "nas-smb", "nas-ssh", "nas-dav" };
            int[] ports = new int[] { 8100, 8101, 8102, 8105 };
            for (int i = 0; i < names.Length; i++)
            {
                Tunnel t = new Tunnel();
                t.IsVisitor = true;
                t.Name = names[i];
                t.LocalPort = ports[i];
                t.Type = "xtcp";
                t.Running = i < 2;
                t.Status = i == 0 ? "运行中" : (i == 1 ? "运行中" : (i == 2 ? "失败" : "未开启"));
                t.Mode = i == 0 ? "直连 xtcp" : (i == 1 ? "中转 stcp" : "");
                t.LastError = i == 2 ? "连不上对端，对方可能未启动" : "";
                d.Visitors.Add(t);
            }
            Tunnel lng = new Tunnel();
            lng.IsVisitor = true;
            lng.Name = "设计部-文件服务器-备份通道（长名称测试）";
            lng.LocalPort = 8123;
            lng.Type = "xtcp";
            lng.Status = "未开启";
            d.Visitors.Add(lng);
            Tunnel p1 = new Tunnel();
            p1.IsVisitor = false;
            p1.Name = "rdp-3389";
            p1.TargetIp = "127.0.0.1";
            p1.TargetPort = 3389;
            p1.Type = "xtcp";
            p1.Status = "未开启";
            d.Proxies.Add(p1);
            cfg.Devices.Add(d);
            cfg.CurrentDevice = d.Name;
            cfg.DefaultRelayMode = "stcp";
        }

        // 被控端是本机，不应随配置档切换。把旧配置里分散在各档的 Proxies
        // 合并到 AppCfg.Proxies，并清空 DeviceCfg.Proxies，后续保存即完成迁移。
        void NormalizeGlobalProxies()
        {
            if (cfg.Proxies == null) cfg.Proxies = new List<Tunnel>();
            if (cfg.Devices == null) return;
            foreach (DeviceCfg d in cfg.Devices)
            {
                if (d.Proxies == null) { d.Proxies = new List<Tunnel>(); continue; }
                foreach (Tunnel p in d.Proxies)
                {
                    if (p == null) continue;
                    if (string.IsNullOrEmpty(p.OwnerDevice)) p.OwnerDevice = d.Name;
                    bool dup = false;
                    foreach (Tunnel q in cfg.Proxies)
                    {
                        if (string.Equals(q.Name, p.Name, StringComparison.OrdinalIgnoreCase)
                            && q.TargetPort == p.TargetPort && q.RemotePort == p.RemotePort)
                        { dup = true; break; }
                    }
                    if (!dup) cfg.Proxies.Add(p);
                }
                d.Proxies.Clear();
            }
            foreach (Tunnel p in cfg.Proxies)
            {
                bool found = false;
                foreach (DeviceCfg d in cfg.Devices) if (d.Name == p.OwnerDevice) { found = true; break; }
                if (!found) p.OwnerDevice = string.IsNullOrEmpty(cfg.CurrentDevice)
                    ? (cfg.Devices.Count > 0 ? cfg.Devices[0].Name : "")
                    : cfg.CurrentDevice;
            }
        }

        [DllImport("user32.dll")]
        static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        public void Shot(string path)
        {
            try
            {
                LayoutUi();
                Refresh();
                Application.DoEvents();
                using (Bitmap b = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height)))
                {
                    bool printed = false;
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        IntPtr hdc = g.GetHdc();
                        try { printed = PrintWindow(Handle, hdc, 2); }
                        catch { }
                        finally { g.ReleaseHdc(hdc); }
                    }
                    if (!printed) DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                    b.Save(path, ImageFormat.Png);
                }
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(path + ".err", ex.ToString()); } catch { }
            }
        }

        void DumpDiag()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                using (Graphics g = CreateGraphics())
                {
                    sb.AppendLine("graphicsDpiX=" + g.DpiX + " scale=" + Ui.Scale.ToString("0.###"));
                }
                sb.AppendLine("client=" + ClientSize.Width + "x" + ClientSize.Height);
                sb.AppendLine("minimum=" + MinimumSize.Width + "x" + MinimumSize.Height);
                sb.AppendLine("screen=" + Screen.FromHandle(Handle).Bounds);
                sb.AppendLine("workarea=" + Screen.FromHandle(Handle).WorkingArea);
                sb.AppendLine("titleButtons=" + btnMin.Left + "," + btnMin.Top + " " + btnClose.Left + "," + btnClose.Top);
                sb.AppendLine("tabs=" + btnTabV.Left + "," + btnTabV.Top + "," + btnTabV.Width);
                sb.AppendLine("listVis=" + listVis.Left + "," + listVis.Top + "," + listVis.Width + "x" + listVis.Height);
                sb.AppendLine("log=" + txtLog.Left + "," + txtLog.Top + "," + txtLog.Width + "x" + txtLog.Height + " visible=" + txtLog.Visible);
                if (cur.Visitors.Count > 0 && Rows.ContainsKey(cur.Visitors[0]))
                {
                    RowView r = Rows[cur.Visitors[0]];
                    sb.AppendLine("row0=" + r.Left + "," + r.Top + "," + r.Width + "x" + r.Height);
                }
                foreach (Control c in Controls)
                {
                    if (c.Name == "cboArrow")
                        sb.AppendLine("arrow=" + c.Left + "," + c.Top + "," + c.Width + "x" + c.Height
                            + " vis=" + c.Visible + " idx=" + Controls.GetChildIndex(c) + " parent=" + (c.Parent == this ? "this" : "other"));
                }
                sb.AppendLine("cboDev=" + cboDev.Left + "," + cboDev.Top + "," + cboDev.Width + "x" + cboDev.Height
                    + " idx=" + Controls.GetChildIndex(cboDev) + " visible=" + cboDev.Visible);
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "p2p_diag.txt"), sb.ToString());
            }
            catch { }
        }
        static void CleanOrphans()
        {
            try
            {
                string marker = Path.Combine(Store.Dir, "run");
                System.Management.ManagementObjectSearcher q =
                    new System.Management.ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='frpc.exe'");
                foreach (System.Management.ManagementObject o in q.Get())
                {
                    object cl = o["CommandLine"];
                    if (cl == null) continue;
                    if (cl.ToString().IndexOf(marker, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    try { Process.GetProcessById(Convert.ToInt32(o["ProcessId"])).Kill(); }
                    catch { }
                }
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int one = 1;
                DwmSetWindowAttribute(Handle, 20, ref one, 4);   // dark title
                int round = 2;
                DwmSetWindowAttribute(Handle, 33, ref round, 4);  // rounded corner
                int backdrop = 3;
                DwmSetWindowAttribute(Handle, 38, ref backdrop, 4); // acrylic backdrop
            }
            catch { }
            ApplyRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRegion();
            if (listVis != null) LayoutUi();
        }

        void ApplyRegion()
        {
            try
            {
                using (GraphicsPath gp = T.Round(new Rectangle(0, 0, Math.Max(2, Width), Math.Max(2, Height)), Ui.S(16)))
                    Region = new Region(gp);
            }
            catch { }
        }

        // ---------------- 背景与标题 ----------------
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(Width, 2), Math.Max(Height, 2)), T.Bg2, T.Bg1, 90f))
                g.FillRectangle(b, ClientRectangle);

            PaintGlow(g, Ui.S(-160), Ui.S(-230), Ui.S(620), Ui.S(520), Color.FromArgb(55, 84, 140, 255));
            PaintGlow(g, Width - Ui.S(430), Height - Ui.S(400), Ui.S(660), Ui.S(540), Color.FromArgb(40, 120, 90, 255));

            Rectangle logo = new Rectangle(Ui.S(24), Ui.S(13), Ui.S(30), Ui.S(30));
            using (GraphicsPath gp = T.Round(logo, Ui.S(9)))
            {
                Region old = g.Clip;
                g.SetClip(gp, CombineMode.Replace);
                if (logoBmp != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    int sx = (int)(logoBmp.Width * 0.09), sy = (int)(logoBmp.Height * 0.09);
                    int sw = logoBmp.Width - sx * 2, sh = logoBmp.Height - sy * 2;
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ColorMatrix cm = new ColorMatrix(new float[][]
                        {
                            new float[] { 1.14f, 0, 0, 0, 0 },
                            new float[] { 0, 1.14f, 0, 0, 0 },
                            new float[] { 0, 0, 1.16f, 0, 0 },
                            new float[] { 0, 0, 0, 1, 0 },
                            new float[] { 0.02f, 0.02f, 0.04f, 0, 1 }
                        });
                        ia.SetColorMatrix(cm);
                        g.DrawImage(logoBmp, logo, sx, sy, sw, sh, GraphicsUnit.Pixel, ia);
                    }
                }
                else
                {
                    using (LinearGradientBrush lb = new LinearGradientBrush(logo, T.Accent, Color.FromArgb(120, 200, 255), 45f))
                        g.FillPath(lb, gp);
                }
                g.Clip = old;
            }

            Font ft = T.F(10.5f, true);
            Font fs = T.F(8f, false);
            using (SolidBrush b = new SolidBrush(T.Text))
                g.DrawString("P2P 隧道助手", ft, b, Ui.S(64), Ui.S(15));
            SizeF title = g.MeasureString("P2P 隧道助手", ft);
            using (SolidBrush b = new SolidBrush(T.Sub))
                g.DrawString("直连优先，支持中转", fs, b, Ui.S(64) + title.Width + Ui.S(10), Ui.S(19));

            if (btnTabV != null && btnTabV.Visible)
            {
                Button tb = visitorTab ? btnTabV : btnTabP;
                using (SolidBrush br = new SolidBrush(T.Accent))
                    g.FillRectangle(br, tb.Left, tb.Bottom - Ui.S(2), tb.Width, Ui.S(2));
            }

            int sideX = Ui.S(16), sideY = Ui.S(56), sideW = Ui.S(252);
            T.Fill(g, T.Side, new Rectangle(sideX, sideY, sideW, Height - sideY - Ui.S(16)), Ui.S(14));
            T.Stroke(g, T.Line, new Rectangle(sideX, sideY, sideW, Height - sideY - Ui.S(16)), Ui.S(14), 1f);
        }

        static Icon AppIcon()
        {
            try
            {
                if (appIcon == null)
                    appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            return appIcon;
        }

        static Bitmap LoadLogo()
        {
            try
            {
                using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("AppLogo.png"))
                    if (s != null) return new Bitmap(s);
            }
            catch { }
            return null;
        }

        void PaintGlow(Graphics g, int x, int y, int w, int h, Color c)
        {
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(x, y, w, h);
                using (PathGradientBrush pb = new PathGradientBrush(gp))
                {
                    pb.CenterColor = c;
                    pb.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                    g.FillPath(pb, gp);
                }
            }
        }

        // ---------------- 控件搭建 ----------------

        void BuildUi()
        {
            tips = new ToolTip();
            tips.AutoPopDelay = 10000;
            tips.InitialDelay = 350;
            tips.ReshowDelay = 100;

            btnMin = MkIconBtn("—");
            btnMin.Click += delegate { WindowState = FormWindowState.Minimized; };
            btnClose = MkIconBtn("✕");
            btnClose.Click += delegate { if (cfg.CloseToTray) HideToTray(); else CloseApp(); };

            lbDevT = MkText("配置档", 0, 0, T.Sub, 8.5f, false);
            cboDev = MkCombo();
            cboDev.SelectedIndexChanged += delegate { SwitchDevice(); };

            btnNewDev = MkBtn("新建", 0, 0, 10, 10, false);
            btnNewDev.Click += delegate { NewDevice(); };
            btnRenDev = MkBtn("改名", 0, 0, 10, 10, false);
            btnRenDev.Click += delegate { RenameDevice(); };
            btnDelDev = MkBtn("删除", 0, 0, 10, 10, false);
            btnDelDev.Click += delegate { DeleteDevice(); };

            lbSrvT = MkText("云服务器", 0, 0, T.Sub, 8.5f, false);
            cboSrv = MkCombo();
            cboSrv.SelectedIndexChanged += delegate { ServerChanged(); };
            btnManageSrv = MkBtn("管理服务器…", 0, 0, 10, 10, false);
            btnManageSrv.Click += delegate { ManageServers(); };

            btnSettings = MkBtn("设置", 0, 0, 10, 10, false);
            btnSettings.Click += delegate { OpenSettings(); };
            lblCount = MkText("", 0, 0, T.Sub, 9f, false);

            lblDev = MkText("", 0, 0, T.Text, 18f, true);
            lblDev.AutoSize = false;
            lblDev.AutoEllipsis = true;
            lblSrv = MkText("", 0, 0, T.Sub, 9f, false);
            lblSrv.AutoSize = false;
            lblSrv.AutoEllipsis = true;

            btnAllStart = MkBtn("全部启动", 0, 0, 10, 10, true);
            btnAllStart.Click += delegate { StartAll(); };
            btnAllStop = MkBtn("全部停止", 0, 0, 10, 10, false);
            btnAllStop.Click += delegate { StopAll(); };

            btnTabV = MkBtn("访问端", 0, 0, 10, 10, false);
            btnTabV.Click += delegate { visitorTab = true; ApplyTab(); };
            btnTabP = MkBtn("被控端", 0, 0, 10, 10, false);
            btnTabP.Click += delegate { visitorTab = false; ApplyTab(); };
            btnAdd = MkBtn("+ 新增", 0, 0, 10, 10, false);
            btnAdd.Click += delegate { AddTunnel(visitorTab); };

            listVis = MkList();
            listProxy = MkList();
            barVis = new ListBar(listVis);
            barProxy = new ListBar(listProxy);
            Controls.Add(barVis);
            Controls.Add(barProxy);
            listVis.Scroll += delegate { ShowScrollBar(listVis.Handle, 3, false); barVis.Invalidate(); };
            listProxy.Scroll += delegate { ShowScrollBar(listProxy.Handle, 3, false); barProxy.Invalidate(); };

            lblLogT = MkText("日志", 0, 0, T.Sub, 8.5f, false);

            btnLogToggle = MkBtn("收起", 0, 0, 10, 10, false);
            btnLogToggle.Font = T.F(8.5f, false);
            btnLogToggle.Click += delegate { SetLogExpanded(!logExpanded); };
            btnLogCopy = MkBtn("复制", 0, 0, 10, 10, false);
            btnLogCopy.Font = T.F(8.5f, false);
            btnLogCopy.Click += delegate { try { if (txtLog.TextLength > 0) Clipboard.SetText(txtLog.Text); } catch { } };
            btnLogClear = MkBtn("清空", 0, 0, 10, 10, false);
            btnLogClear.Font = T.F(8.5f, false);
            btnLogClear.Click += delegate { txtLog.Clear(); };

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.None;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.BackColor = Color.FromArgb(24, 27, 35);
            txtLog.ForeColor = Color.FromArgb(178, 188, 205);
            txtLog.Font = new Font("Consolas", Ui.FontSize(8.5f));
            txtLog.WordWrap = true;
            txtLog.HandleCreated += delegate { try { SetWindowTheme(txtLog.Handle, "DarkMode_Explorer", null); } catch { } };
            Controls.Add(txtLog);

            logBar = new LogBar(this, txtLog);
            Controls.Add(logBar);
        }

        void LayoutUi()
        {
            if (cur == null || listVis == null) return;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            SuspendLayout();
            try
            {
                btnClose.SetBounds(w - Ui.S(48), Ui.S(12), Ui.S(36), Ui.S(30));
                btnMin.SetBounds(w - Ui.S(90), Ui.S(12), Ui.S(36), Ui.S(30));

                int sideX = Ui.S(16), sideY = Ui.S(56), sideW = Ui.S(252);
                int ix = sideX + Ui.S(16), iw = sideW - Ui.S(32);
                int y = sideY + Ui.S(24);
                lbDevT.SetBounds(ix, y, iw, Ui.S(20));
                y += Ui.S(24);
                cboDev.SetBounds(ix, y, iw, Ui.S(32));
                y += Ui.S(40);
                int bw = (iw - Ui.S(12)) / 3;
                btnNewDev.SetBounds(ix, y, bw, Ui.S(30));
                btnRenDev.SetBounds(ix + bw + Ui.S(6), y, bw, Ui.S(30));
                btnDelDev.SetBounds(ix + (bw + Ui.S(6)) * 2, y, bw, Ui.S(30));
                y += Ui.S(50);
                lbSrvT.SetBounds(ix, y, iw, Ui.S(20));
                y += Ui.S(24);
                cboSrv.SetBounds(ix, y, iw, Ui.S(32));
                y += Ui.S(40);
                btnManageSrv.SetBounds(ix, y, iw, Ui.S(30));

                int sideBottom = sideY + (h - sideY - Ui.S(16));
                btnSettings.SetBounds(ix, sideBottom - Ui.S(46), iw, Ui.S(34));
                lblCount.SetBounds(ix, btnSettings.Top - Ui.S(28), iw, Ui.S(22));

                int cx = sideX + sideW + Ui.S(16);
                int cw = Math.Max(Ui.S(380), w - cx - Ui.S(24));
                int headerY = Ui.S(64);
                int batchW = Ui.S(96);
                btnAllStop.SetBounds(cx + cw - batchW, headerY + Ui.S(4), batchW, Ui.S(34));
                btnAllStart.SetBounds(cx + cw - batchW * 2 - Ui.S(8), headerY + Ui.S(4), batchW, Ui.S(34));

                lblDev.SetBounds(cx, headerY, cw - batchW * 2 - Ui.S(24), Ui.S(34));
                lblSrv.SetBounds(cx, headerY + Ui.S(38), cw - batchW * 2 - Ui.S(24), Ui.S(22));

                int tabY = headerY + Ui.S(76);
                btnTabV.SetBounds(cx, tabY, Ui.S(112), Ui.S(32));
                btnTabP.SetBounds(cx + Ui.S(118), tabY, Ui.S(112), Ui.S(32));
                btnAdd.SetBounds(cx + cw - Ui.S(92), tabY, Ui.S(92), Ui.S(32));

                int logH = logExpanded ? Ui.S(150) : Ui.S(36);
                int logTop = h - Ui.S(18) - logH;
                int listTop = tabY + Ui.S(44);
                int listH = Math.Max(Ui.S(80), logTop - Ui.S(10) - listTop);
                Rectangle lr = new Rectangle(cx, listTop, cw, listH);
                listVis.Bounds = lr;
                listProxy.Bounds = lr;
                barVis.Bounds = new Rectangle(lr.Right - Ui.S(18), lr.Top + Ui.S(6), Ui.S(18), Math.Max(0, lr.Height - Ui.S(12)));
                barProxy.Bounds = barVis.Bounds;
                barVis.BringToFront();
                barProxy.BringToFront();

                lblLogT.SetBounds(cx, logTop + Ui.S(6), Ui.S(60), Ui.S(20));
                int bx = cx + cw;
                btnLogToggle.SetBounds(bx - Ui.S(58), logTop + Ui.S(4), Ui.S(58), Ui.S(24));
                btnLogCopy.SetBounds(bx - Ui.S(58) - Ui.S(64), logTop + Ui.S(4), Ui.S(58), Ui.S(24));
                btnLogClear.SetBounds(bx - Ui.S(58) - Ui.S(64) * 2, logTop + Ui.S(4), Ui.S(58), Ui.S(24));

                int barW = Ui.S(8);
                txtLog.SetBounds(cx, logTop + Ui.S(32), Math.Max(0, cw - barW - Ui.S(4)), Math.Max(0, logH - Ui.S(38)));
                txtLog.Visible = logExpanded;
                logBar.SetBounds(cx + cw - barW, txtLog.Top, barW, txtLog.Height);
                logBar.Visible = logExpanded;

                ApplyTabColors();
                RelayoutAll();
            }
            finally { ResumeLayout(); }
        }

        void ApplyTab()
        {
            ApplyTabColors();
            listVis.Visible = visitorTab;
            listProxy.Visible = !visitorTab;
            if (barVis != null) barVis.Visible = visitorTab;
            if (barProxy != null) barProxy.Visible = !visitorTab;
            if (barVis != null && visitorTab) barVis.BringToFront();
            if (barProxy != null && !visitorTab) barProxy.BringToFront();
            RelayoutAll();
        }

        void ApplyTabColors()
        {
            if (btnTabV == null) return;
            btnTabV.BackColor = visitorTab ? T.CardHover : T.Side;
            btnTabV.ForeColor = visitorTab ? T.Text : T.Sub;
            btnTabP.BackColor = visitorTab ? T.Side : T.CardHover;
            btnTabP.ForeColor = visitorTab ? T.Sub : T.Text;
        }

        void RelayoutAll()
        {
            if (cur == null) return;
            RelayoutList(listVis, cur.Visitors, Rows);
            RelayoutList(listProxy, cfg.Proxies, RowsP);
        }

        void RelayoutList(Panel host, List<Tunnel> list, Dictionary<Tunnel, RowView> map)
        {
            if (host == null || list == null || map == null) return;
            if (inRowLayout) return;
            inRowLayout = true;
            try
            {
                // 预留自绘滚动条和垂直滚动条的宽度，避免出现横向滚动条
                int w = host.ClientSize.Width - Ui.S(24) - Ui.S(18);
                if (w < Ui.S(220)) w = Ui.S(220);
                int y = Ui.S(10);
                foreach (Tunnel t in list)
                {
                    RowView r;
                    if (!map.TryGetValue(t, out r)) continue;
                    int hh = r.MeasureHeight(w);
                    r.SetBounds(Ui.S(12), y, w, hh);
                    y += hh + Ui.S(8);
                }
                host.AutoScrollMinSize = new Size(0, y + Ui.S(6));
                ShowScrollBar(host.Handle, 3, false);
                if (host == listVis && barVis != null) { barVis.Visible = visitorTab; barVis.Invalidate(); }
                if (host == listProxy && barProxy != null) { barProxy.Visible = !visitorTab; barProxy.Invalidate(); }
            }
            finally { inRowLayout = false; }
        }

        internal void OnListResize(Panel p)
        {
            if (cur == null) return;
            if (p == listVis) RelayoutList(listVis, cur.Visitors, Rows);
            else if (p == listProxy) RelayoutList(listProxy, cfg.Proxies, RowsP);
        }

        void SetLogExpanded(bool v)
        {
            logExpanded = v;
            btnLogToggle.Text = v ? "收起" : "展开";
            btnLogCopy.Visible = v;
            btnLogClear.Visible = v;
            LayoutUi();
        }

        internal void OpenLogFor(Tunnel t)
        {
            SetLogExpanded(true);
            AppendLogLine("—— " + t.Name + "：" + (string.IsNullOrEmpty(t.LastError) ? t.Status : t.LastError));
            try
            {
                txtLog.SelectionStart = txtLog.TextLength;
                txtLog.ScrollToCaret();
            }
            catch { }
        }

        Button MkIconBtn(string txt)
        {
            Button b = new Button();
            b.Text = txt;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = T.Bg1;
            b.ForeColor = T.Sub;
            b.Font = T.F(9f, false);
            b.TabStop = true;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.MouseOverBackColor = T.CardHover;
            Controls.Add(b);
            return b;
        }

        Label MkText(string txt, int x, int y, Color c, float size, bool bold)
        {
            Label l = new Label();
            l.Text = txt;
            l.AutoSize = true;
            l.BackColor = Color.Transparent;
            l.ForeColor = c;
            l.Font = T.F(size, bold);
            l.Location = new Point(x, y);
            Controls.Add(l);
            return l;
        }

        Button MkBtn(string txt, int x, int y, int w, int h, bool primary)
        {
            Button b = new Button();
            b.Text = txt;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Font = T.F(9f, primary);
            b.ForeColor = Color.White;
            b.BackColor = primary ? T.Accent : T.Btn;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(104, 156, 255) : T.CardHover;
            b.SetBounds(x, y, w, h);
            b.TabStop = true;
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            Controls.Add(b);
            return b;
        }

        ComboBox MkCombo()
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = T.Btn;
            c.ForeColor = T.Text;
            c.Font = T.F(9.5f, false);
            Controls.Add(c);
            T.Combo(c);
            T.FixCombo(c);
            return c;
        }

        Panel MkList()
        {
            Panel p = new Panel();
            p.BackColor = Color.FromArgb(23, 26, 34);
            p.AutoScroll = true;
            p.HorizontalScroll.Enabled = false;
            p.HorizontalScroll.Visible = false;
            p.AutoScrollMargin = new Size(0, Ui.S(4));
            p.HandleCreated += delegate { try { SetWindowTheme(p.Handle, "DarkMode_Explorer", null); } catch { } };
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                T.Stroke(e.Graphics, T.Line, new Rectangle(0, 0, p.Width - 1, p.Height - 1), Ui.S(12), 1f);
                if (p.Controls.Count == 0)
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(110, 120, 138)))
                        e.Graphics.DrawString("这个分类还没有隧道，点右上方「+ 新增」", T.F(9f, false), b, Ui.S(18), Ui.S(18));
                }
            };
            p.Resize += delegate { OnListResize(p); };
            Controls.Add(p);
            return p;
        }
        // ---------------- 列表填充 ----------------

        void FillList(Panel host, List<Tunnel> list, bool visitor, Dictionary<Tunnel, RowView> map)
        {
            host.SuspendLayout();
            List<Control> old = new List<Control>();
            foreach (Control c in host.Controls) old.Add(c);
            foreach (Control c in old) { host.Controls.Remove(c); c.Dispose(); }
            map.Clear();
            foreach (Tunnel t in list)
            {
                RowView r = new RowView(t, this, visitor);
                host.Controls.Add(r);
                map[t] = r;
            }
            host.ResumeLayout();
            RelayoutList(host, list, map);
            host.Invalidate();
        }

        void RefreshAll()
        {
            lblDev.Text = cur.Name;
            ServerCfg s = FindServer(EffectiveServerName(cur));
            lblSrv.Text = s == null ? "未绑定云服务器" : (s.Host + ":" + s.Port + "   ·   " + s.Name);
            FillList(listVis, cur.Visitors, true, Rows);
            FillList(listProxy, cfg.Proxies, false, RowsP);
            RefreshCount();
        }

        void RefreshCount()
        {
            int run = 0;
            foreach (Tunnel t in cur.Visitors) if (t.Running) run++;
            foreach (Tunnel t in cfg.Proxies) if (t.Running) run++;
            int total = cur.Visitors.Count + cfg.Proxies.Count;
            lblCount.Text = string.Format("运行 {0} / {1}", run, total);
            if (btnTabV != null)
            {
                btnTabV.Text = "访问端  " + cur.Visitors.Count;
                btnTabP.Text = "被控端  " + cfg.Proxies.Count;
            }
            if (btnAllStart != null)
            {
                bool canStart = total > 0 && run < total;
                btnAllStart.Enabled = canStart;
                btnAllStart.BackColor = canStart ? T.Accent : Color.FromArgb(52, 58, 74);
                btnAllStop.Enabled = run > 0;
                btnAllStop.BackColor = run > 0 ? T.Btn : Color.FromArgb(38, 43, 55);
            }
            ApplyTabColors();
        }
        string EffectiveServerName(DeviceCfg d)
        {
            if (!string.IsNullOrEmpty(d.ServerName)) return d.ServerName;
            return cfg.Servers.Count > 0 ? cfg.Servers[0].Name : "";
        }

        ServerCfg FindServer(string name)
        {
            foreach (ServerCfg s in cfg.Servers) if (s.Name == name) return s;
            return cfg.Servers.Count > 0 ? cfg.Servers[0] : null;
        }

        DeviceCfg FindDeviceOf(Tunnel t)
        {
            if (t == null || cfg == null || cfg.Devices == null) return null;
            foreach (DeviceCfg d in cfg.Devices)
            {
                if (d.Visitors != null && d.Visitors.Contains(t)) return d;
                if (d.Proxies != null && d.Proxies.Contains(t)) return d;
            }
            return null;
        }

        // 访问端按所属配置档找；被控端是全局的，按创建时记录的 OwnerDevice 找
        DeviceCfg FindOwnerOf(Tunnel t)
        {
            DeviceCfg d = FindDeviceOf(t);
            if (d != null) return d;
            if (t == null || cfg == null || cfg.Proxies == null || !cfg.Proxies.Contains(t)) return null;
            if (!string.IsNullOrEmpty(t.OwnerDevice))
                foreach (DeviceCfg x in cfg.Devices) if (x.Name == t.OwnerDevice) return x;
            if (cur != null) return cur;
            return cfg.Devices.Count > 0 ? cfg.Devices[0] : null;
        }

        void LoadDevices()
        {
            cboDev.Items.Clear();
            foreach (DeviceCfg d in cfg.Devices) cboDev.Items.Add(d.Name);
            int i = cfg.Devices.IndexOf(cur);
            if (i < 0) i = 0;
            if (cboDev.Items.Count > 0) cboDev.SelectedIndex = i;
        }

        void LoadServers()
        {
            cboSrv.Items.Clear();
            foreach (ServerCfg s in cfg.Servers) cboSrv.Items.Add(s.Name);
            int i = 0;
            for (int k = 0; k < cfg.Servers.Count; k++) if (cfg.Servers[k].Name == EffectiveServerName(cur)) i = k;
            if (cboSrv.Items.Count > 0) cboSrv.SelectedIndex = i;
        }

        void SwitchDevice()
        {
            if (cboDev.SelectedIndex < 0) return;
            // 配置档之间各自保持连接：切走只换当前显示，不停止旧档的隧道
            cur = cfg.Devices[cboDev.SelectedIndex];
            cfg.CurrentDevice = cur.Name;
            if (!demoMode) Store.Save(cfg);
            LoadServers();
            // 有访问端的配置档默认展示访问端；没有访问端时展示本机被控端，
            // 避免切换后被控端看起来随配置档消失。
            visitorTab = cur.Visitors.Count > 0 || cfg.Proxies.Count == 0;
            RefreshAll();
            ApplyTab();
            Log("切换到配置档：" + cur.Name + "（其他配置档继续运行）");
        }

        void ServerChanged()
        {
            if (cboSrv.SelectedIndex < 0) return;
            cur.ServerName = cfg.Servers[cboSrv.SelectedIndex].Name;
            Store.Save(cfg);
            RefreshAll();
        }

        void NewDevice()
        {
            string name = Input("新建配置档", "给这台设备起个名字", "新设备");
            if (string.IsNullOrEmpty(name)) return;
            DeviceCfg d = new DeviceCfg();
            d.Name = name;
            d.Secret = cur.Secret;
            d.ServerName = cur.ServerName;
            cfg.Devices.Add(d);
            Store.Save(cfg);
            cur = d;
            LoadDevices();
            RefreshAll();
        }

        void RenameDevice()
        {
            string name = Input("修改配置档名称", "改成什么名字", cur.Name);
            if (string.IsNullOrEmpty(name)) return;
            if (name == cur.Name) return;
            string old = cur.Name;
            cur.Name = name;
            foreach (Tunnel p in cfg.Proxies) if (p.OwnerDevice == old) p.OwnerDevice = name;
            cfg.CurrentDevice = name;
            Store.Save(cfg);
            LoadDevices();
            RefreshAll();
        }

        void DeleteDevice()
        {
            if (cfg.Devices.Count <= 1)
            {
                MessageBox.Show(this, "至少保留一个配置档。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "删除配置档「" + cur.Name + "」？只删除该档的访问端配置，本机被控端会保留。", "确认删除",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            string old = cur.Name;
            // 被控端是全局的本机配置，不随配置档删除；只停当前档的访问端
            if (cur.Visitors != null) foreach (Tunnel t in cur.Visitors) StopTunnel(t);
            cfg.Devices.Remove(cur);
            foreach (Tunnel p in cfg.Proxies) if (p.OwnerDevice == old) p.OwnerDevice = cfg.Devices[0].Name;
            cur = cfg.Devices[0];
            cfg.CurrentDevice = cur.Name;
            Store.Save(cfg);
            LoadDevices();
            LoadServers();
            RefreshAll();
        }

        void ManageServers()
        {
            using (ServerDlg dlg = new ServerDlg(cfg, EffectiveServerName(cur)))
            {
                dlg.ShowDialog(this);
                Store.Save(cfg);
                LoadServers();
                RefreshAll();
            }
        }

        // ---------------- 增删改 ----------------
        void AddTunnel(bool visitor)
        {
            Tunnel t = new Tunnel();
            t.IsVisitor = visitor;
            t.Name = visitor ? "new-visitor" : "new-proxy";
            t.LocalPort = visitor ? NextLocalPort() : 0;
            t.TargetPort = 0;
            if (!visitor)
            {
                t.OwnerDevice = cur.Name;
                if (cfg.Proxies.Count == 0 && Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    t.Name = "rdp-3389";
                    t.TargetIp = "127.0.0.1";
                    t.TargetPort = 3389;
                }
            }
            using (TunnelDlg dlg = new TunnelDlg(t, cur, cfg))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (visitor) cur.Visitors.Add(t); else cfg.Proxies.Add(t);
                Store.Save(cfg);
                RefreshAll();
            }
        }

        int NextLocalPort()
        {
            int p = 8100;
            while (p < 65000)
            {
                bool used = false;
                foreach (Tunnel x in cur.Visitors) if (x.LocalPort == p) { used = true; break; }
                if (!used) return p;
                p++;
            }
            return 8200;
        }

        internal void EditTunnel(Tunnel t)
        {
            bool visitor = t.IsVisitor;
            DeviceCfg owner = visitor ? cur : (FindOwnerOf(t) ?? cur);
            using (TunnelDlg dlg = new TunnelDlg(t, owner, cfg))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!visitor && string.IsNullOrEmpty(t.OwnerDevice)) t.OwnerDevice = owner == null ? "" : owner.Name;
                Store.Save(cfg);
                RefreshAll();
            }
        }

        internal void DeleteTunnel(Tunnel t)
        {
            StopTunnel(t);
            if (t.IsVisitor) cur.Visitors.Remove(t);
            else cfg.Proxies.Remove(t);
            Store.Save(cfg);
            RefreshAll();
        }

        // ---------------- 启停 ----------------
        void AutoStartOnLaunch()
        {
            if (cur == null) return;
            if (cfg.AutoStartAll)
            {
                StartAll();
                return;
            }
            foreach (Tunnel t in cur.Visitors) if (t.AutoStart) StartTunnel(t, true);
            foreach (Tunnel t in cfg.Proxies) if (t.AutoStart) StartTunnel(t, false);
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunValue = "P2PTunnel";

        internal static bool StartupEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    string v = k.GetValue(RunValue) as string;
                    if (string.IsNullOrEmpty(v)) return false;
                    v = v.Trim().Trim('"');
                    return string.Equals(v, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { return false; }
        }

        internal static bool SetStartupEnabled(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (k == null) return false;
                    if (on) k.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"", RegistryValueKind.String);
                    else k.DeleteValue(RunValue, false);
                }
                return true;
            }
            catch { return false; }
        }

        internal void StartAll()
        {
            foreach (Tunnel t in cur.Visitors) if (!t.Running) StartTunnel(t, true);
            foreach (Tunnel t in cfg.Proxies) if (!t.Running) StartTunnel(t, false);
        }

        void StopAll()
        {
            if (cur == null) return;
            if (cur.Visitors != null) foreach (Tunnel t in cur.Visitors) StopTunnel(t);
            if (cfg.Proxies != null) foreach (Tunnel t in cfg.Proxies) StopTunnel(t);
            // 兜底：停止当前档时，可能刚有中转进程挂到本档但还没进入隧道列表
            KillRunnersForDevice(cur);
        }

        // 退出程序时用：所有配置档的隧道都要收掉，不能只停当前档
        void StopAllProfiles()
        {
            if (cfg == null || cfg.Devices == null) return;
            foreach (DeviceCfg d in cfg.Devices)
            {
                if (d.Visitors != null) foreach (Tunnel t in d.Visitors) StopTunnel(t);
                if (d.Proxies != null) foreach (Tunnel t in d.Proxies) StopTunnel(t);
                KillRunnersForDevice(d);
            }
            if (cfg.Proxies != null) foreach (Tunnel t in cfg.Proxies) StopTunnel(t);
            KillAllSilent();
        }

        internal void ToggleTunnel(Tunnel t, bool visitor)
        {
            if (t.Running) StopTunnel(t); else StartTunnel(t, visitor);
        }

        string FrpcPath()
        {
            string p = Path.Combine(Application.StartupPath, "frpc.exe");
            if (File.Exists(p)) return p;
            return "frpc.exe";
        }

        string EffRelay(Tunnel t)
        {
            if (!string.IsNullOrEmpty(t.RelayMode))
            {
                if (t.RelayMode == "off") return "off";
                return t.RelayMode;
            }
            return string.IsNullOrEmpty(cfg.DefaultRelayMode) ? "stcp" : cfg.DefaultRelayMode;
        }

        bool CanRelay(Tunnel t)
        {
            if (!t.IsVisitor || t.RelayActive) return false;
            if (EffRelay(t) == "off") return false;
            string ty = string.IsNullOrEmpty(t.Type) ? "xtcp" : t.Type;
            return ty == "xtcp";
        }

        void StartTunnel(Tunnel t, bool visitor)
        {
            if (t.Running) return;
            DeviceCfg owner = FindOwnerOf(t);
            if (owner == null) owner = cur;
            if (owner == null) { SetStatus(t, "失败", "隧道不属于任何配置档"); return; }
            ServerCfg s = FindServer(string.IsNullOrEmpty(t.ServerOverride) ? EffectiveServerName(owner) : t.ServerOverride);
            if (s == null || string.IsNullOrEmpty(s.Host)) { SetStatus(t, "失败", "没有可用的云服务器"); return; }

            string secret = string.IsNullOrEmpty(t.SecretOverride) ? owner.Secret : t.SecretOverride;
            if (string.IsNullOrEmpty(secret)) { SetStatus(t, "失败", "连接密码为空"); return; }
            if (string.IsNullOrEmpty(t.Name)) { SetStatus(t, "失败", "隧道名为空"); return; }

            string cfgPath = Path.Combine(Store.Dir, "run", (visitor ? "v_" : "p_") + San(t.Name) + ".toml");

            // 先把状态切到“启动中”，避免进程先退出时又被旧状态覆盖
            KillRunnersFor(t);
            t.Running = true;
            t.RelayActive = false;
            t.ProbeCount = 0;
            t.Mode = visitor ? "打洞中" : "监听中";
            startAt[t] = DateTime.UtcNow;
            SetStatus(t, "启动中", "");
            Log("[" + t.Name + "] 启动中…");

            if (!Launch(t, owner, cfgPath, BuildToml(t, s, secret, visitor)))
            {
                t.Running = false;
                t.RelayActive = false;
                t.Mode = "";
                startAt.Remove(t);
                SetStatus(t, "失败", string.IsNullOrEmpty(t.LastError) ? "启动失败" : t.LastError);
            }
            else if (!demoMode && visitor)
            {
                // 不等到用户访问本地端口才打洞：启动后立即主动探测一次
                try { BeginInvoke((MethodInvoker)delegate { try { ProbeTick(); } catch { } }); } catch { }
            }
        }

        bool Launch(Tunnel t, DeviceCfg dev, string cfgPath, string toml)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath));
                File.WriteAllText(cfgPath, toml, new UTF8Encoding(false));
            }
            catch (Exception ex) { SetStatus(t, "失败", "写配置失败：" + ex.Message); return false; }

            ProcessStartInfo psi = new ProcessStartInfo(FrpcPath(), "-c \"" + cfgPath + "\"");
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WorkingDirectory = Application.StartupPath;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            Runner r = new Runner();
            r.Tun = t;
            r.Dev = dev;
            try
            {
                r.Proc = new Process();
                r.Proc.StartInfo = psi;
                r.Proc.OutputDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) OnLine(r, e.Data); };
                r.Proc.ErrorDataReceived += delegate(object o, DataReceivedEventArgs e) { if (e.Data != null) OnLine(r, e.Data); };
                r.Proc.EnableRaisingEvents = true;
                r.Proc.Exited += delegate { OnExit(r); };
                r.Proc.Start();
                r.Proc.BeginOutputReadLine();
                r.Proc.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                SetStatus(t, "失败", "启动失败：" + ex.Message);
                return false;
            }
            runners.Add(r);
            return true;
        }

        bool HasRunnerFor(Tunnel t)
        {
            foreach (Runner r in runners) if (r.Tun == t) return true;
            return false;
        }

        void StopRunner(Runner r)
        {
            try
            {
                if (r.Proc != null && !r.Proc.HasExited)
                {
                    r.Proc.Kill();
                    r.Proc.WaitForExit(1500);
                }
            }
            catch { }
            try { if (r.Fwd != null) r.Fwd.Stop(); } catch { }
        }

        void KillRunnersFor(Tunnel t)
        {
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                Runner r = runners[i];
                if (r.Tun != t) continue;
                StopRunner(r);
                runners.RemoveAt(i);
            }
        }

        void KillRunnersForDevice(DeviceCfg dev)
        {
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                Runner r = runners[i];
                if (r.Dev != dev) continue;
                StopRunner(r);
                runners.RemoveAt(i);
            }
        }

        void SwitchToRelay(Tunnel t)
        {
            if (!CanRelay(t)) return;
            DeviceCfg owner = FindOwnerOf(t);
            if (owner == null) return;
            string mode = EffRelay(t);
            ServerCfg s = FindServer(string.IsNullOrEmpty(t.ServerOverride) ? EffectiveServerName(owner) : t.ServerOverride);
            if (s == null) return;
            string secret = string.IsNullOrEmpty(t.SecretOverride) ? owner.Secret : t.SecretOverride;

            KillRunnersFor(t);
            t.RelayActive = true;
            t.ProbeCount = 0;

            if (mode == "tcp")
            {
                int rp = t.RelayPort > 0 ? t.RelayPort : t.LocalPort + 10000;
                TcpForward fwd = new TcpForward("127.0.0.1", s.Host, rp, t.LocalPort);
                try { fwd.Start(); }
                catch (Exception ex)
                {
                    SetStatus(t, "失败", "tcp 中转启动失败：" + ex.Message);
                    t.Running = false;
                    t.RelayActive = false;
                    startAt.Remove(t);
                    return;
                }
                Runner r = new Runner();
                r.Tun = t; r.Dev = owner; r.Fwd = fwd;
                runners.Add(r);
                t.Running = true;
                t.Mode = "中转 tcp";
                SetStatus(t, "运行中", "");
                Log("[" + t.Name + "] 打洞失败，已转 tcp 中转：" + s.Host + ":" + rp);
            }
            else
            {
                string cfgPath = Path.Combine(Store.Dir, "run", "r_" + San(t.Name) + ".toml");
                startAt[t] = DateTime.UtcNow;
                if (!Launch(t, owner, cfgPath, BuildRelayVisitorToml(t, s, secret)))
                {
                    t.Running = false;
                    t.RelayActive = false;
                    t.Mode = "";
                    startAt.Remove(t);
                    SetStatus(t, "失败", string.IsNullOrEmpty(t.LastError) ? "中转启动失败" : t.LastError);
                    return;
                }
                t.Running = true;
                t.Mode = "中转 stcp";
                SetStatus(t, "启动中", "");
                Log("[" + t.Name + "] 打洞失败，已转 stcp 中转");
            }
        }

        void ProbeTick()
        {
            if (cfg == null || cfg.Devices == null) return;
            if (cfg.Proxies != null) CheckStartupTimeout(cfg.Proxies);
            foreach (DeviceCfg d in cfg.Devices)
            {
                if (d.Visitors != null) CheckStartupTimeout(d.Visitors);
                if (d.Proxies != null) CheckStartupTimeout(d.Proxies);
                if (d.Visitors == null) continue;
                foreach (Tunnel t in d.Visitors)
                {
                    if (!t.Running || t.RelayActive) continue;
                    string ty = string.IsNullOrEmpty(t.Type) ? "xtcp" : t.Type;
                    if (ty != "xtcp") continue;
                    if (t.Mode == "直连 xtcp") continue;

                    // 主动连接本机监听端口，让 frpc 立即发起 xtcp 打洞；
                    // 不能因为没有配置中转就跳过，否则要等用户访问地址才触发
                    t.ProbeCount++;
                    try
                    {
                        using (System.Net.Sockets.TcpClient c = new System.Net.Sockets.TcpClient())
                        {
                            IAsyncResult ar = c.BeginConnect("127.0.0.1", t.LocalPort, null, null);
                            if (ar.AsyncWaitHandle.WaitOne(500)) c.EndConnect(ar);
                        }
                    }
                    catch { }
                    if (t.ProbeCount >= 2 && CanRelay(t)) SwitchToRelay(t);
                }
            }
        }

        // frpc 连不上服务器时会一直重试且不退出，超时后给出明确失败状态，避免永远停在“启动中”
        void CheckStartupTimeout(List<Tunnel> list)
        {
            if (list == null) return;
            foreach (Tunnel t in list)
            {
                if (!t.Running || t.Status != "启动中") continue;
                DateTime st;
                if (!startAt.TryGetValue(t, out st)) continue;
                if ((DateTime.UtcNow - st).TotalSeconds < 25) continue;
                KillRunnersFor(t);
                t.Running = false;
                t.RelayActive = false;
                t.ProbeCount = 0;
                t.Mode = "";
                startAt.Remove(t);
                SetStatus(t, "失败", "连接服务器超时");
                Log("[" + t.Name + "] 启动超时：25 秒内未连上服务器");
            }
        }
        void StopTunnel(Tunnel t)
        {
            bool wasRunning = t.Running || HasRunnerFor(t);
            KillRunnersFor(t);
            t.Running = false;
            t.RelayActive = false;
            t.ProbeCount = 0;
            t.Mode = "";
            startAt.Remove(t);
            SetStatus(t, "未开启", "");
            if (wasRunning) Log("[" + t.Name + "] 已停止");
        }

        void OnExit(Runner r)
        {
            if (!IsHandleCreated) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    Tunnel t = r.Tun;
                    if (t == null) return;
                    bool wasCurrent = runners.Remove(r);

                    // 同一条隧道还有别的运行器（例如刚切到中转、或停止后马上重新启动），
                    // 这次退出不能改动新实例的状态
                    foreach (Runner x in runners)
                        if (x.Tun == t) return;

                    bool wasRunning = t.Running;
                    t.Running = false;
                    t.RelayActive = false;
                    t.ProbeCount = 0;
                    t.Mode = "";
                    startAt.Remove(t);

                    if (!wasCurrent && !wasRunning)
                    {
                        SetStatus(t, "未开启", "");
                    }
                    else if (t.Status == "失败")
                    {
                        InvalidateRow(t);              // 保留已有的具体失败原因
                        RefreshCount();
                    }
                    else if (wasRunning)
                    {
                        SetStatus(t, "失败", "frpc 已退出，请查看日志");
                    }
                    else
                    {
                        SetStatus(t, "未开启", "");
                    }
                });
            }
            catch { }
        }

        static string CleanLogLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder b = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\x1b')
                {
                    // 跳过 ANSI 颜色序列，否则日志里会留下不可见的控制字符
                    i++;
                    while (i < s.Length && s[i] != 'm') i++;
                    continue;
                }
                if (c == '\r') continue;
                if (char.IsControl(c) && c != '\t') continue;
                b.Append(c);
            }
            return b.ToString().Trim();
        }

        void OnLine(Runner rr, string line)
        {
            if (!IsHandleCreated) return;
            line = CleanLogLine(line);
            if (line.Length == 0) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    // 只丢弃已经停止/替换的运行器；属于其他配置档的运行器要继续处理，
                    // 这样切走后打洞成功、失败中转或退出都不会漏状态
                    if (!runners.Contains(rr)) return;
                    Tunnel t = rr.Tun;
                    DeviceCfg owner = FindOwnerOf(t);
                    if (t == null || owner == null) return;

                    string label = owner == cur ? t.Name : owner.Name + " / " + t.Name;
                    Log("[" + label + "] " + line);
                    if (line.Contains("nat hole connection successful"))
                    {
                        t.Mode = "直连 xtcp";
                        t.ProbeCount = 0;
                        SetStatus(t, "运行中", "");
                        InvalidateRow(t);              // 打洞成功立即刷新该行状态
                    }
                    else if (line.Contains("start visitor success") || line.Contains("start proxy success"))
                    {
                        if (t.Mode != "直连 xtcp")
                        {
                            if (t.RelayActive) t.Mode = "中转 stcp";
                            else if (t.IsVisitor) t.Mode = "等待打洞";
                            else t.Mode = "监听中";
                        }
                        SetStatus(t, "运行中", "");
                    }
                    else if (line.Contains("nat hole connection failed") || line.Contains("open tunnel error"))
                    {
                        if (CanRelay(t)) SwitchToRelay(t);
                        else SetStatus(t, "失败", "连不上对端，对方可能未启动");
                    }
                    else if (line.Contains("token in login doesn't match"))
                        SetStatus(t, "失败", "Token 与服务端不一致");
                    else if (line.Contains("port already used"))
                        SetStatus(t, "失败", "本地端口被占用");
                    else if (line.Contains("login to server success"))
                    {
                        startAt[t] = DateTime.UtcNow;   // 已连上服务器，重新计算建立隧道的超时
                        SetStatus(t, "启动中", "");
                    }
                });
            }
            catch { }
        }

        void SetStatus(Tunnel t, string status, string err)
        {
            t.Status = status;
            if (!string.IsNullOrEmpty(err)) t.LastError = err;
            else if (status != "失败") t.LastError = "";
            InvalidateRow(t);
            RefreshCount();
        }

        void InvalidateRow(Tunnel t)
        {
            RowView r;
            // 必须调用 Sync 重算状态文字；只 Invalidate 会一直画着旧状态，
            // 出现“日志已启动、按钮变停止，但状态仍显示未启动”的问题
            if (Rows.TryGetValue(t, out r)) r.Sync();
            if (RowsP.TryGetValue(t, out r)) r.Sync();
        }

        static string San(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        string BuildToml(Tunnel t, ServerCfg s, string secret, bool visitor)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# generated by P2P Tunnel Assistant");
            sb.AppendLine("serverAddr = \"" + s.Host + "\"");
            sb.AppendLine("serverPort = " + s.Port);
            if (!string.IsNullOrEmpty(s.Stun)) sb.AppendLine("natHoleStunServer = \"" + s.Stun + "\"");
            if (!string.IsNullOrEmpty(s.Token))
            {
                sb.AppendLine("auth.method = \"token\"");
                sb.AppendLine("auth.token = \"" + s.Token + "\"");
            }
            if (s.TcpMux) sb.AppendLine("transport.tcpMux = true");
            if (!string.IsNullOrEmpty(s.Bandwidth)) sb.AppendLine("transport.bandwidthLimit = \"" + s.Bandwidth + "\"");
            sb.AppendLine("log.level = \"info\"");
            sb.AppendLine("log.maxDays = " + (s.LogDays <= 0 ? 3 : s.LogDays));
            sb.AppendLine();
            string ttype = string.IsNullOrEmpty(t.Type) ? "xtcp" : t.Type;
            if (visitor)
            {
                if (ttype != "stcp") ttype = "xtcp";
                sb.AppendLine("[[visitors]]");
                sb.AppendLine("name = \"" + t.Name + "-v\"");
                sb.AppendLine("type = \"" + ttype + "\"");
                sb.AppendLine("serverName = \"" + t.Name + "\"");
                sb.AppendLine("secretKey = \"" + secret + "\"");
                sb.AppendLine("bindAddr = \"127.0.0.1\"");
                sb.AppendLine("bindPort = " + t.LocalPort);
            }
            else
            {
                sb.AppendLine("[[proxies]]");
                sb.AppendLine("name = \"" + t.Name + "\"");
                sb.AppendLine("type = \"" + ttype + "\"");
                if (ttype == "xtcp" || ttype == "stcp")
                    sb.AppendLine("secretKey = \"" + secret + "\"");
                sb.AppendLine("localIP = \"" + (string.IsNullOrEmpty(t.TargetIp) ? "127.0.0.1" : t.TargetIp) + "\"");
                sb.AppendLine("localPort = " + t.TargetPort);
                if (ttype == "tcp" || ttype == "udp")
                    sb.AppendLine("remotePort = " + (t.RemotePort > 0 ? t.RemotePort : t.TargetPort));

                if (ttype == "xtcp" && EffRelay(t) != "off")
                {
                    sb.AppendLine();
                    sb.AppendLine("# 打洞失败时的中继入口（stcp，复用 7000 端口）");
                    sb.AppendLine("[[proxies]]");
                    sb.AppendLine("name = \"" + t.Name + "-relay\"");
                    sb.AppendLine("type = \"stcp\"");
                    sb.AppendLine("secretKey = \"" + secret + "\"");
                    sb.AppendLine("localIP = \"" + (string.IsNullOrEmpty(t.TargetIp) ? "127.0.0.1" : t.TargetIp) + "\"");
                    sb.AppendLine("localPort = " + t.TargetPort);
                }
            }
            return sb.ToString();
        }

        string BuildRelayVisitorToml(Tunnel t, ServerCfg s, string secret)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# relay fallback (stcp)");
            sb.AppendLine("serverAddr = \"" + s.Host + "\"");
            sb.AppendLine("serverPort = " + s.Port);
            if (!string.IsNullOrEmpty(s.Token))
            {
                sb.AppendLine("auth.method = \"token\"");
                sb.AppendLine("auth.token = \"" + s.Token + "\"");
            }
            if (s.TcpMux) sb.AppendLine("transport.tcpMux = true");
            sb.AppendLine("log.level = \"info\"");
            sb.AppendLine("log.maxDays = " + (s.LogDays <= 0 ? 3 : s.LogDays));
            sb.AppendLine();
            sb.AppendLine("[[visitors]]");
            sb.AppendLine("name = \"" + t.Name + "-relay-v\"");
            sb.AppendLine("type = \"stcp\"");
            sb.AppendLine("serverName = \"" + t.Name + "-relay\"");
            sb.AppendLine("secretKey = \"" + secret + "\"");
            sb.AppendLine("bindAddr = \"127.0.0.1\"");
            sb.AppendLine("bindPort = " + t.LocalPort);
            return sb.ToString();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        internal static IntPtr SendMessagePub(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam)
        {
            return SendMessage(hWnd, msg, wParam, lParam);
        }
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string app, string idList);

        void Log(string line)
        {
            AppendLogLine(line);
        }

        void AppendLogLine(string line)
        {
            try
            {
                line = System.Text.RegularExpressions.Regex.Replace(line, "\\x1B\\[[0-9;]*[A-Za-z]", "");
                if (txtLog == null || !txtLog.IsHandleCreated) return;
                bool atBottom = LogAtBottom();
                int first = (int)SendMessage(txtLog.Handle, 0xCE, IntPtr.Zero, IntPtr.Zero);
                if (txtLog.TextLength > 80000)
                {
                    txtLog.Text = txtLog.Text.Substring(txtLog.TextLength - 50000);
                    atBottom = true;
                }
                txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + line + "\r\n");
                if (atBottom)
                {
                    txtLog.SelectionStart = txtLog.TextLength;
                    txtLog.ScrollToCaret();
                }
                else
                {
                    int now = (int)SendMessage(txtLog.Handle, 0xCE, IntPtr.Zero, IntPtr.Zero);
                    SendMessage(txtLog.Handle, 0xB6, IntPtr.Zero, (IntPtr)(first - now));
                }
                if (logBar != null) logBar.Invalidate();
            }
            catch { }
        }

        bool LogAtBottom()
        {
            try
            {
                if (txtLog.TextLength == 0) return true;
                Point p = new Point(Ui.S(4), Math.Max(Ui.S(4), txtLog.ClientSize.Height - Ui.S(4)));
                int idx = txtLog.GetCharIndexFromPosition(p);
                return idx >= txtLog.TextLength - 2;
            }
            catch { return true; }
        }

        string Input(string title, string hint, string def)
        {
            using (Form f = new Form())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ClientSize = new Size(380, 156);
                f.BackColor = T.Card;
                f.ForeColor = T.Text;
                f.Load += delegate { T.Darken(f); };
                Label l = new Label();
                l.Text = hint; l.AutoSize = true; l.ForeColor = T.Sub;
                l.Location = new Point(20, 18); f.Controls.Add(l);
                TextBox tb = new TextBox();
                tb.Text = def; tb.SetBounds(20, 44, 340, 26);
                tb.BackColor = T.Btn; tb.ForeColor = T.Text; tb.BorderStyle = BorderStyle.FixedSingle;
                f.Controls.Add(tb);
                Button ok = DialogBtn("确定", 186, 100, T.Accent, true);
                ok.DialogResult = DialogResult.OK; f.Controls.Add(ok);
                Button no = DialogBtn("取消", 278, 100, T.Btn, false);
                no.DialogResult = DialogResult.Cancel; f.Controls.Add(no);
                f.AcceptButton = ok; f.CancelButton = no;
                if (f.ShowDialog(this) == DialogResult.OK) return tb.Text.Trim();
                return null;
            }
        }

        static Button DialogBtn(string txt, int x, int y, Color bg, bool primary)
        {
            Button b = new Button();
            b.Text = txt;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.Font = T.F(9f, primary);
            b.SetBounds(x, y, 84, 30);
            b.Cursor = Cursors.Hand;
            return b;
        }

        void KillAllSilent()
        {
            foreach (Runner r in runners)
            {
                try { if (r.Fwd != null) r.Fwd.Stop(); } catch { }
                try { if (r.Proc != null && !r.Proc.HasExited) r.Proc.Kill(); } catch { }
            }
            runners.Clear();
        }

        void CloseApp()
        {
            exiting = true;
            StopAllProfiles();
            Store.Save(cfg);
            if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && cfg.CloseToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
                if (tray != null) tray.ShowBalloonTip(2000, "P2P 隧道助手", "已最小化到托盘，隧道继续运行。", ToolTipIcon.Info);
                return;
            }
            exiting = true;
            StopAllProfiles();
            Store.Save(cfg);
            base.OnFormClosing(e);
        }

        void InitTray()
        {
            try
            {
                tray = new NotifyIcon();
                tray.Icon = AppIcon();
                tray.Text = "P2P 隧道助手";
                tray.Visible = true;
                ContextMenuStrip m = new ContextMenuStrip();
                m.Items.Add("打开窗口", null, delegate { RestoreWindow(); });
                m.Items.Add("全部启动", null, delegate { StartAll(); });
                m.Items.Add("全部停止", null, delegate { StopAll(); });
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add("退出", null, delegate { CloseApp(); });
                tray.ContextMenuStrip = m;
                tray.DoubleClick += delegate { RestoreWindow(); };
            }
            catch { }
        }

        void HideToTray()
        {
            Hide();
            ShowInTaskbar = false;
            if (tray != null) tray.ShowBalloonTip(2000, "P2P 隧道助手", "已最小化到托盘，隧道继续运行。", ToolTipIcon.Info);
        }

        void RestoreWindow()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        void OpenSettings()
        {
            using (SettingsDlg dlg = new SettingsDlg(cfg))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                Store.Save(cfg);
                Log("[设置] 已保存（关闭即最小化：" + (cfg.CloseToTray ? "开" : "关") + "，开机自启动：" + (cfg.StartWithWindows ? "开" : "关") + "，启动时全部连接：" + (cfg.AutoStartAll ? "开" : "关") + "）");
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int HTCLIENT = 1;
            const int HTCAPTION = 2;
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if ((int)m.Result == HTCLIENT)
                {
                    int lp = m.LParam.ToInt32();
                    Point p = PointToClient(new Point(lp & 0xFFFF, lp >> 16));
                    if (p.Y < Ui.S(56)) m.Result = (IntPtr)HTCAPTION;
                }
                return;
            }
            base.WndProc(ref m);
        }
    }

    // ============================ 隧道行 ============================

    class RowView : Panel
    {
        Tunnel t;
        MainForm hostForm;
        bool visitor;
        Rectangle rToggle, rEdit, rDel, rStatus, rInfo;
        int hoverPart;
        int pressPart;
        bool focused;
        Font fName, fSub, fStatus, fBtn;
        int padX, padY, gap, btnH, btnW1, btnW2, statusW;
        int layoutH;
        string subText, statusText;
        Color statusColor = T.Sub;
        bool narrow;

        public RowView(Tunnel tun, MainForm f, bool isVisitor)
        {
            t = tun;
            hostForm = f;
            visitor = isVisitor;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = Color.FromArgb(23, 26, 34);
            fName = T.F(10.5f, true);
            fSub = T.F(9f, false);
            fStatus = T.F(9f, true);
            fBtn = T.F(9f, true);
            padX = Ui.S(14);
            padY = Ui.S(10);
            gap = Ui.S(4);
            btnH = Ui.S(28);
            btnW1 = Ui.S(62);
            btnW2 = Ui.S(46);
            statusW = Ui.S(154);
            UpdateText();
            UpdateTip();
        }

        void UpdateText()
        {
            string ip = string.IsNullOrEmpty(t.TargetIp) ? "127.0.0.1" : t.TargetIp;
            if (visitor)
                subText = "本机 127.0.0.1:" + t.LocalPort + "  →  远端 " + t.Name;
            else
                subText = "本机 " + ip + ":" + t.TargetPort + "  →  暴露为 " + t.Name;

            string st = string.IsNullOrEmpty(t.Status) ? "未开启" : t.Status;
            if (st == "运行中")
            {
                string m = t.Mode == null ? "" : t.Mode;
                if (m.StartsWith("直连")) { statusText = "运行中 · 直连 XTCP"; statusColor = T.Ok; }
                else if (m.IndexOf("stcp", StringComparison.OrdinalIgnoreCase) >= 0) { statusText = "运行中 · 中转 STCP"; statusColor = T.Warn; }
                else if (m.IndexOf("tcp", StringComparison.OrdinalIgnoreCase) >= 0) { statusText = "运行中 · 中转 TCP"; statusColor = T.Warn; }
                else if (m.IndexOf("打洞") >= 0) { statusText = "运行中 · 打洞中"; statusColor = T.Warn; }
                else { statusText = "运行中"; statusColor = T.Ok; }
            }
            else if (st == "启动中") { statusText = "启动中"; statusColor = T.Warn; }
            else if (st == "失败")
            {
                string e = string.IsNullOrEmpty(t.LastError) ? "未知原因" : t.LastError;
                if (e.Length > 16) e = e.Substring(0, 15) + "…";
                statusText = "失败 · " + e;
                statusColor = T.Err;
            }
            else { statusText = "未启动"; statusColor = T.Sub; }
        }

        public void Sync()
        {
            UpdateText();
            UpdateTip();
            Invalidate();
        }

        void UpdateTip()
        {
            try
            {
                string tip = (t.Name == null ? "" : t.Name) + "\r\n" + subText;
                if (t.Status == "失败" && !string.IsNullOrEmpty(t.LastError))
                    tip += "\r\n失败原因：" + t.LastError + "\r\n点击状态文字可查看日志";
                hostForm.Tips.SetToolTip(this, tip);
            }
            catch { }
        }

        public int MeasureHeight(int width)
        {
            Calc(width);
            return layoutH;
        }

        void Calc(int width)
        {
            if (width < Ui.S(200)) width = Ui.S(200);
            int actionsW = btnW1 + btnW2 * 2 + Ui.S(6) * 2;
            int actionsX = width - padX - actionsW;

            Size nameSize = TextRenderer.MeasureText(t.Name == null ? "" : t.Name, fName, new Size(10000, 10000), TextFormatFlags.SingleLine);
            Size subSize = TextRenderer.MeasureText(subText, fSub, new Size(10000, 10000), TextFormatFlags.SingleLine);
            Size stSize = TextRenderer.MeasureText(statusText, fStatus, new Size(10000, 10000), TextFormatFlags.SingleLine);
            int nameH = Math.Max(nameSize.Height, fName.Height);
            int subH = Math.Max(subSize.Height, fSub.Height);
            int stH = Math.Max(stSize.Height, fStatus.Height);

            int textX = padX + Ui.S(16);
            narrow = width < Ui.S(620);
            int infoRight;
            if (narrow) infoRight = actionsX - Ui.S(8);
            else infoRight = actionsX - statusW - Ui.S(12);
            int infoW = Math.Max(Ui.S(80), infoRight - textX);
            rInfo = new Rectangle(textX, padY, infoW, nameH + gap + subH);

            if (narrow)
            {
                int stY = padY + nameH + gap + subH + gap;
                rStatus = new Rectangle(textX, stY, Math.Max(Ui.S(80), width - textX - padX), stH);
                layoutH = stY + stH + padY;
            }
            else
            {
                int stY = padY + Math.Max(0, (nameH + gap + subH - stH) / 2);
                rStatus = new Rectangle(actionsX - Ui.S(12) - statusW, stY, statusW, stH);
                layoutH = padY + nameH + gap + subH + padY;
            }
            layoutH = Math.Max(layoutH, Ui.S(56));

            int by = (layoutH - btnH) / 2;
            int bx = width - padX;
            rDel = new Rectangle(bx - btnW2, by, btnW2, btnH);
            bx -= btnW2 + Ui.S(6);
            rEdit = new Rectangle(bx - btnW2, by, btnW2, btnH);
            bx -= btnW2 + Ui.S(8);
            rToggle = new Rectangle(bx - btnW1, by, btnW1, btnH);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Calc(Width);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int part = 0;
            if (rToggle.Contains(e.Location)) part = 1;
            else if (rEdit.Contains(e.Location)) part = 2;
            else if (rDel.Contains(e.Location)) part = 3;
            else if (rStatus.Contains(e.Location) && t.Status == "失败") part = 4;
            if (part != hoverPart) { hoverPart = part; Invalidate(); }
            Cursor = part > 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverPart = 0;
            Invalidate();
            base.OnMouseLeave(e);
        }

        int PartAt(Point p)
        {
            if (rToggle.Contains(p)) return 1;
            if (rEdit.Contains(p)) return 2;
            if (rDel.Contains(p)) return 3;
            if (rStatus.Contains(p)) return 4;
            return 0;
        }

        void ActOn(int part)
        {
            if (part == 1) hostForm.ToggleTunnel(t, visitor);
            else if (part == 2) hostForm.EditTunnel(t);
            else if (part == 3) hostForm.DeleteTunnel(t);
            else if (part == 4 && t.Status == "失败") hostForm.OpenLogFor(t);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            pressPart = (e.Button == MouseButtons.Left && e.Clicks == 1) ? PartAt(e.Location) : 0;
            base.OnMouseDown(e);
        }

        // 在 MouseUp 直接执行行内操作：快速连点或双击时，第二次 Click 会被
        // WinForms 吞成 DoubleClick，导致“点停止没反应”
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && pressPart != 0)
            {
                int part = PartAt(e.Location);
                int pressed = pressPart;
                pressPart = 0;
                if (part == pressed)
                {
                    ActOn(pressed);
                    return;
                }
            }
            pressPart = 0;
            base.OnMouseUp(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            // 行内按钮已在 MouseUp 处理，这里只吞掉 Click，避免一次点击执行两次
            if (PartAt(e.Location) != 0) return;
            base.OnMouseClick(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (PartAt(e.Location) != 0) return;
            hostForm.EditTunnel(t);
        }

        protected override void OnEnter(EventArgs e) { focused = true; Invalidate(); base.OnEnter(e); }
        protected override void OnLeave(EventArgs e) { focused = false; Invalidate(); base.OnLeave(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Enter || keyData == Keys.Space) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { hostForm.ToggleTunnel(t, visitor); e.Handled = true; return; }
            if (e.KeyCode == Keys.E) { hostForm.EditTunnel(t); e.Handled = true; return; }
            if (e.KeyCode == Keys.Delete) { hostForm.DeleteTunnel(t); e.Handled = true; return; }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Calc(Width);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rr = new Rectangle(0, 0, Width - 1, Height - 1);
            T.Fill(g, hoverPart > 0 ? T.CardHover : T.Card, rr, Ui.S(10));
            T.Stroke(g, T.Line, rr, Ui.S(10), 1f);

            int dot = Ui.S(7);
            int dotY = rInfo.Top + (Math.Max(fName.Height, Ui.S(18)) - dot) / 2;
            using (SolidBrush b = new SolidBrush(statusColor))
                g.FillEllipse(b, padX, dotY, dot, dot);

            int nameH = Math.Max(fName.Height, Ui.S(18));
            Rectangle nameRect = new Rectangle(rInfo.X, rInfo.Y, rInfo.Width, nameH);
            DrawText(g, t.Name == null ? "" : t.Name, fName, nameRect, T.Text, TextFormatFlags.EndEllipsis);

            int subH = Math.Max(fSub.Height, Ui.S(16));
            Rectangle subRect = new Rectangle(rInfo.X, nameRect.Bottom + gap, rInfo.Width, subH);
            DrawText(g, subText, fSub, subRect, T.Sub, TextFormatFlags.EndEllipsis);

            TextFormatFlags stFlags = TextFormatFlags.EndEllipsis;
            if (!narrow) stFlags |= TextFormatFlags.Right;
            DrawText(g, statusText, fStatus, rStatus, statusColor, stFlags);

            DrawBtn(g, rToggle, t.Running ? "停止" : "启动", t.Running ? Color.FromArgb(56, 38, 40) : Color.FromArgb(32, 46, 40), t.Running ? T.Err : T.Ok, hoverPart == 1);
            DrawBtn(g, rEdit, "编辑", Color.FromArgb(41, 46, 60), T.Sub, hoverPart == 2);
            DrawBtn(g, rDel, "删除", Color.FromArgb(41, 46, 60), T.Sub, hoverPart == 3);

            if (focused)
            {
                using (GraphicsPath gp = T.Round(rr, Ui.S(10)))
                using (Pen p = new Pen(Color.FromArgb(160, T.Accent), 1.6f))
                    g.DrawPath(p, gp);
            }
        }

        void DrawText(Graphics g, string s, Font f, Rectangle r, Color c, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, s, f, r, c, flags | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
        }

        void DrawBtn(Graphics g, Rectangle r, string text, Color bg, Color fg, bool hover)
        {
            T.Fill(g, hover ? Color.FromArgb(56, 63, 80) : bg, r, Ui.S(8));
            TextRenderer.DrawText(g, text, fBtn, r, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    // ============================ 隧道编辑对话框 ============================

    class TunnelDlg : Form
    {
        Tunnel t;
        DeviceCfg dev;
        AppCfg cfg;
        TextBox txtName, txtLocal, txtIp, txtPort, txtSecret, txtRemote, txtRelayPort;
        ComboBox cboType, cboServerSel, cboRelay;
        CheckBox chkAutoStart;
        Label lblName, lblRemote, lblRelayPort;

        public TunnelDlg(Tunnel tun, DeviceCfg d, AppCfg c)
        {
            t = tun; dev = d; cfg = c;
            bool visitor = tun.IsVisitor;

            Text = visitor ? "访问端隧道" : "被控端隧道";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            AutoScaleMode = AutoScaleMode.None;
            Shown += delegate { T.Darken(this); };
            BackColor = T.Card;
            ForeColor = T.Text;
            Font = T.F(9f, false);

            int y = 22;
            lblName = Field("隧道名称（必填）", 20, ref y, out txtName, tun.Name);

            Label lType = new Label();
            lType.Text = "类型"; lType.AutoSize = true; lType.ForeColor = T.Sub;
            lType.Location = new Point(20, y);
            Controls.Add(lType);
            cboType = new ComboBox();
            cboType.DropDownStyle = ComboBoxStyle.DropDownList;
            cboType.FlatStyle = FlatStyle.Flat;
            cboType.BackColor = T.Btn; cboType.ForeColor = T.Text;
            cboType.Font = T.F(9f, false);
            cboType.SetBounds(20, y + 22, 240, 30);
            string[] types = visitor ? new string[] { "xtcp", "stcp" } : new string[] { "xtcp", "stcp", "tcp", "udp" };
            foreach (string s in types) cboType.Items.Add(s);
            T.Combo(cboType);
            cboType.SelectedItem = string.IsNullOrEmpty(tun.Type) ? "xtcp" : tun.Type;
            if (cboType.SelectedIndex < 0) cboType.SelectedIndex = 0;
            Controls.Add(cboType);
            T.FixCombo(cboType);
            Hint(visitor ? "xtcp 点对点直连 · stcp 走服务器中转" : "xtcp 直连 · stcp 中转 · tcp/udp 服务器端口转发", 20, y + 56);
            y += 20;
            y += 58;

            if (visitor)
            {
                Field("本机监听端口（必填）", 20, ref y, out txtLocal, tun.LocalPort.ToString());
            }
            else
            {
                Field("目标地址", 20, ref y, out txtIp, string.IsNullOrEmpty(tun.TargetIp) ? "127.0.0.1" : tun.TargetIp);
                Field("目标端口（必填）", 20, ref y, out txtPort, tun.TargetPort.ToString());

                lblRemote = new Label();
                lblRemote.Text = "远程端口（tcp/udp 必填，服务器上对外端口）"; lblRemote.AutoSize = true; lblRemote.ForeColor = T.Sub;
                lblRemote.Location = new Point(20, y);
                Controls.Add(lblRemote);
                txtRemote = new TextBox();
                txtRemote.Text = tun.RemotePort > 0 ? tun.RemotePort.ToString() : "";
                txtRemote.SetBounds(20, y + 22, 466, 26);
                txtRemote.BorderStyle = BorderStyle.FixedSingle;
                Controls.Add(txtRemote);
                y += 58;
                bool needNow = tun.Type == "tcp" || tun.Type == "udp";
                lblRemote.Visible = needNow; txtRemote.Visible = needNow;
                cboType.SelectedIndexChanged += delegate
                {
                    bool need = cboType.SelectedItem != null && (cboType.SelectedItem.ToString() == "tcp" || cboType.SelectedItem.ToString() == "udp");
                    lblRemote.Visible = need; txtRemote.Visible = need;
                };
            }

            Label lRelay = new Label();
            lRelay.Text = "xtcp 打洞失败自动中转";
            lRelay.AutoSize = true; lRelay.ForeColor = T.Sub;
            lRelay.Location = new Point(20, y);
            Controls.Add(lRelay);
            cboRelay = new ComboBox();
            cboRelay.DropDownStyle = ComboBoxStyle.DropDownList;
            cboRelay.FlatStyle = FlatStyle.Flat;
            cboRelay.BackColor = T.Btn; cboRelay.ForeColor = T.Text;
            cboRelay.Font = T.F(9f, false);
            cboRelay.SetBounds(20, y + 22, 466, 30);
            cboRelay.Items.Add("跟随设置");
            cboRelay.Items.Add("关闭");
            cboRelay.Items.Add("stcp 服务器中继（推荐）");
            cboRelay.Items.Add("tcp 服务器端口转发");
            T.Combo(cboRelay);
            cboRelay.SelectedIndex = string.IsNullOrEmpty(tun.RelayMode) ? 0 : (tun.RelayMode == "off" ? 1 : (tun.RelayMode == "stcp" ? 2 : 3));
            if (cboRelay.SelectedIndex < 0) cboRelay.SelectedIndex = 0;
            Controls.Add(cboRelay);
            T.FixCombo(cboRelay);
            y += 58;

            lblRelayPort = new Label();
            lblRelayPort.Text = "中转端口（tcp 用；留空 = 本机端口 + 10000）";
            lblRelayPort.AutoSize = true; lblRelayPort.ForeColor = T.Sub;
            lblRelayPort.Location = new Point(20, y);
            Controls.Add(lblRelayPort);
            txtRelayPort = new TextBox();
            txtRelayPort.Text = tun.RelayPort > 0 ? tun.RelayPort.ToString() : "";
            txtRelayPort.SetBounds(20, y + 22, 466, 26);
            txtRelayPort.BackColor = T.Btn; txtRelayPort.ForeColor = T.Text; txtRelayPort.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(txtRelayPort);
            bool needRelayPort = tun.RelayMode == "tcp" || (string.IsNullOrEmpty(tun.RelayMode) && cfg.DefaultRelayMode == "tcp");
            lblRelayPort.Visible = needRelayPort; txtRelayPort.Visible = needRelayPort;
            cboRelay.SelectedIndexChanged += delegate
            {
                bool need = cboRelay.SelectedIndex == 3 || (cboRelay.SelectedIndex == 0 && cfg.DefaultRelayMode == "tcp");
                lblRelayPort.Visible = need; txtRelayPort.Visible = need;
            };
            y += 58;

            Field("连接密码（留空 = 用整机密码）", 20, ref y, out txtSecret, tun.SecretOverride);
            Label lSrv = new Label();
            lSrv.Text = "云服务器（从已配置的里选）"; lSrv.AutoSize = true; lSrv.ForeColor = T.Sub;
            lSrv.Location = new Point(20, y);
            Controls.Add(lSrv);
            cboServerSel = new ComboBox();
            cboServerSel.DropDownStyle = ComboBoxStyle.DropDownList;
            cboServerSel.FlatStyle = FlatStyle.Flat;
            cboServerSel.BackColor = T.Btn; cboServerSel.ForeColor = T.Text;
            cboServerSel.Font = T.F(9f, false);
            cboServerSel.SetBounds(20, y + 22, 466, 26);
            cboServerSel.Items.Add("（跟随当前配置档）");
            foreach (ServerCfg sc in cfg.Servers) cboServerSel.Items.Add(sc.Name);
            int si = 0;
            if (!string.IsNullOrEmpty(tun.ServerOverride))
            {
                int found = cboServerSel.Items.IndexOf(tun.ServerOverride);
                if (found > 0) si = found;
            }
            T.Combo(cboServerSel);
            cboServerSel.SelectedIndex = si;
            Controls.Add(cboServerSel);
            T.FixCombo(cboServerSel);
            y += 58;

            chkAutoStart = new CheckBox();
            chkAutoStart.Text = "软件启动时自动运行这条隧道";
            chkAutoStart.Checked = tun.AutoStart;
            chkAutoStart.ForeColor = T.Text;
            chkAutoStart.SetBounds(20, y, 466, 26);
            Controls.Add(chkAutoStart);
            y += 34;

            Hint("整机密码：" + (string.IsNullOrEmpty(dev.Secret) ? "（未设置）" : dev.Secret), 20, y + 2);
            ClientSize = new Size(520, y + 120);

            Button ok = new Button();
            ok.Text = "保存"; ok.DialogResult = DialogResult.OK;
            ok.FlatStyle = FlatStyle.Flat; ok.FlatAppearance.BorderSize = 0;
            ok.BackColor = T.Accent; ok.ForeColor = Color.White; ok.Font = T.F(9f, true);
            ok.SetBounds(306, ClientSize.Height - 56, 96, 32); ok.Cursor = Cursors.Hand;
            ok.Click += delegate { Apply(); };
            Controls.Add(ok);

            Button no = new Button();
            no.Text = "取消"; no.DialogResult = DialogResult.Cancel;
            no.FlatStyle = FlatStyle.Flat; no.FlatAppearance.BorderSize = 0;
            no.BackColor = T.Btn; no.ForeColor = Color.White;
            no.SetBounds(408, ClientSize.Height - 56, 96, 32); no.Cursor = Cursors.Hand;
            Controls.Add(no);
            CancelButton = no;
            Ui.ScaleDialog(this);
        }

        Label Field(string label, int x, ref int y, out TextBox box, string val)
        {
            Label l = new Label();
            l.Text = label; l.AutoSize = true; l.ForeColor = T.Sub;
            l.Location = new Point(x, y);
            Controls.Add(l);
            box = new TextBox();
            box.Text = val;
            box.SetBounds(x, y + 22, 466, 26);
            box.BackColor = T.Btn; box.ForeColor = T.Text; box.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(box);
            y += 58;
            return l;
        }

        void Hint(string s, int x, int y)
        {
            Label l = new Label();
            l.Text = s; l.AutoSize = true; l.ForeColor = Color.FromArgb(120, 130, 148);
            l.Location = new Point(x, y);
            Controls.Add(l);
        }

        void Apply()
        {
            t.Name = txtName.Text.Trim();
            if (string.IsNullOrEmpty(t.Name)) t.Name = "unnamed";
            if (txtIp != null) t.TargetIp = string.IsNullOrEmpty(txtIp.Text.Trim()) ? "127.0.0.1" : txtIp.Text.Trim();
            if (txtLocal != null) { int v; int.TryParse(txtLocal.Text.Trim(), out v); t.LocalPort = v; }
            if (txtPort != null) { int v; int.TryParse(txtPort.Text.Trim(), out v); t.TargetPort = v; }
            t.SecretOverride = txtSecret.Text.Trim();
            t.RelayMode = cboRelay.SelectedIndex <= 0 ? "" : (cboRelay.SelectedIndex == 1 ? "off" : (cboRelay.SelectedIndex == 2 ? "stcp" : "tcp"));
            if (txtRelayPort != null) { int rr; int.TryParse(txtRelayPort.Text.Trim(), out rr); t.RelayPort = rr; }
            t.ServerOverride = cboServerSel.SelectedIndex <= 0 ? "" : cboServerSel.SelectedItem.ToString();
            t.Type = cboType.SelectedItem == null ? "xtcp" : cboType.SelectedItem.ToString();
            t.AutoStart = chkAutoStart.Checked;
            if (txtRemote != null)
            {
                int rp; int.TryParse(txtRemote.Text.Trim(), out rp);
                t.RemotePort = rp;
            }
        }
    }

    // ============================ 设置 ============================

    class SettingsDlg : Form
    {
        CheckBox chkTray, chkAuto, chkBoot;
        ComboBox cboRelay;

        public SettingsDlg(AppCfg cfg)
        {
            Text = "设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 392);
            AutoScaleMode = AutoScaleMode.None;
            BackColor = T.Card;
            ForeColor = T.Text;
            Font = T.F(9f, false);
            Shown += delegate { T.Darken(this); };

            chkTray = new CheckBox();
            chkTray.Text = "关闭窗口时最小化到托盘（隧道继续运行）";
            chkTray.Checked = cfg.CloseToTray;
            chkTray.ForeColor = T.Text;
            chkTray.SetBounds(24, 24, 410, 26);
            Controls.Add(chkTray);

            chkBoot = new CheckBox();
            chkBoot.Text = "开机自启动（登录 Windows 后自动打开本程序）";
            chkBoot.Checked = MainForm.StartupEnabled();
            chkBoot.ForeColor = T.Text;
            chkBoot.SetBounds(24, 60, 410, 26);
            Controls.Add(chkBoot);

            chkAuto = new CheckBox();
            chkAuto.Text = "程序启动时自动连接全部隧道（覆盖单条勾选）";
            chkAuto.Checked = cfg.AutoStartAll;
            chkAuto.ForeColor = T.Text;
            chkAuto.SetBounds(24, 96, 410, 26);
            Controls.Add(chkAuto);

            Label lRelay = new Label();
            lRelay.Text = "xtcp 打洞失败时自动切换（默认值，可被单条隧道覆盖）";
            lRelay.AutoSize = true;
            lRelay.ForeColor = T.Sub;
            lRelay.Location = new Point(24, 136);
            Controls.Add(lRelay);

            cboRelay = new ComboBox();
            cboRelay.DropDownStyle = ComboBoxStyle.DropDownList;
            cboRelay.FlatStyle = FlatStyle.Flat;
            cboRelay.BackColor = T.Btn; cboRelay.ForeColor = T.Text;
            cboRelay.Font = T.F(9f, false);
            cboRelay.SetBounds(24, 160, 410, 30);
            cboRelay.Items.Add("关闭（只用 xtcp）");
            cboRelay.Items.Add("stcp 服务器中继（推荐，复用 7000 端口）");
            cboRelay.Items.Add("tcp 服务器端口转发（需在云服务器放行端口）");
            T.Combo(cboRelay);
            cboRelay.SelectedIndex = cfg.DefaultRelayMode == "off" ? 0 : (cfg.DefaultRelayMode == "tcp" ? 2 : 1);
            Controls.Add(cboRelay);
            T.FixCombo(cboRelay);

            Label tip = new Label();
            tip.Text = "「开机自启动」只负责打开程序，不负责连接隧道。\n隧道是否自动连接，由每条隧道的「软件启动时自动运行」决定；\n勾选「全部隧道」时忽略单条设置。\n关闭即最小化只对右上角 × 生效；托盘右键「退出」才是真正退出。";
            tip.ForeColor = T.Sub;
            tip.SetBounds(24, 202, 412, 76);
            Controls.Add(tip);

            Button ok = new Button();
            ok.Text = "保存";
            ok.FlatStyle = FlatStyle.Flat; ok.FlatAppearance.BorderSize = 0;
            ok.BackColor = T.Accent; ok.ForeColor = Color.White; ok.Font = T.F(9f, true);
            ok.UseVisualStyleBackColor = false;
            ok.SetBounds(250, 336, 90, 32); ok.Cursor = Cursors.Hand;
            ok.Click += delegate
            {
                if (!MainForm.SetStartupEnabled(chkBoot.Checked))
                {
                    MessageBox.Show(this, "写入开机自启动失败，请检查当前用户权限后重试。", "设置",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                cfg.CloseToTray = chkTray.Checked;
                cfg.AutoStartAll = chkAuto.Checked;
                cfg.StartWithWindows = chkBoot.Checked;
                cfg.DefaultRelayMode = cboRelay.SelectedIndex == 0 ? "off" : (cboRelay.SelectedIndex == 2 ? "tcp" : "stcp");
                DialogResult = DialogResult.OK;
            };
            Controls.Add(ok);
            AcceptButton = ok;

            Button no = new Button();
            no.Text = "取消"; no.DialogResult = DialogResult.Cancel;
            no.FlatStyle = FlatStyle.Flat; no.FlatAppearance.BorderSize = 0;
            no.BackColor = T.Btn; no.ForeColor = Color.White;
            no.UseVisualStyleBackColor = false;
            no.SetBounds(348, 336, 90, 32); no.Cursor = Cursors.Hand;
            Controls.Add(no);
            CancelButton = no;
            Ui.ScaleDialog(this);
        }
    }
    // ============================ 服务器管理 ============================

    class ServerDlg : Form
    {
        AppCfg cfg;
        ListBox lst;
        TextBox txtName, txtHost, txtPort, txtToken, txtStun, txtDays, txtBw;
        CheckBox chkMux;
        Button btnAdv, btnOk, btnNo, btnAdd, btnDel;
        bool adv;
        Panel pnlAdv;

        public ServerDlg(AppCfg c, string current)
        {
            cfg = c;
            Text = "云服务器";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(720, 480);
            AutoScaleMode = AutoScaleMode.None;
            Shown += delegate { T.Darken(this); };
            BackColor = T.Card;
            ForeColor = T.Text;
            Font = T.F(9f, false);

            lst = new ListBox();
            lst.SetBounds(20, 20, 200, 380);
            lst.BackColor = T.Btn; lst.ForeColor = T.Text; lst.BorderStyle = BorderStyle.None;
            lst.Font = T.F(9.5f, false);
            lst.SelectedIndexChanged += delegate { LoadSel(); };
            Controls.Add(lst);

            btnAdd = MiniBtn("+ 新增", 20, 410);
            Button add = btnAdd;
            add.Click += delegate { AddServer(); };
            Controls.Add(add);
            btnDel = MiniBtn("删除", 106, 410);
            Button del = btnDel;
            del.Click += delegate { DelServer(); };
            Controls.Add(del);

            int x = 240, y = 22;
            Fld("名称（必填）", x, ref y, out txtName);
            Fld("地址 / 域名（必填）", x, ref y, out txtHost);
            Fld("端口（必填）", x, ref y, out txtPort);
            Fld("Token（必填，服务端开启鉴权时）", x, ref y, out txtToken);

            btnAdv = MiniBtn(adv ? "收起高级选项" : "高级选项 ▾", x, y);
            btnAdv.SetBounds(x, y, 180, 28);
            btnAdv.Click += delegate { adv = !adv; pnlAdv.Visible = adv; btnAdv.Text = adv ? "收起高级选项" : "高级选项 ▾"; int nh = Ui.S(adv ? 660 : 480); ClientSize = new Size(Ui.S(720), nh); btnOk.Top = nh - Ui.S(68); btnNo.Top = nh - Ui.S(68); btnAdd.Top = nh - Ui.S(68); btnDel.Top = nh - Ui.S(68); };
            Controls.Add(btnAdv);
            y += 34;

            pnlAdv = new Panel();
            pnlAdv.SetBounds(x, y, 460, 190);
            pnlAdv.BackColor = T.Card;
            pnlAdv.Visible = false;
            Controls.Add(pnlAdv);

            int ay = 0;
            FldIn(pnlAdv, "STUN 服务器（留空用默认）", 0, ref ay, out txtStun);
            FldIn(pnlAdv, "日志保留天数", 0, ref ay, out txtDays);
            FldIn(pnlAdv, "带宽限制（如 10MB，留空不限）", 0, ref ay, out txtBw);
            chkMux = new CheckBox();
            chkMux.Text = "启用 TCP 多路复用（tcpMux）";
            chkMux.ForeColor = T.Sub;
            chkMux.SetBounds(0, ay + 4, 300, 24);
            pnlAdv.Controls.Add(chkMux);

            btnOk = new Button();
            Button ok = btnOk;
            ok.Text = "完成"; ok.DialogResult = DialogResult.OK;
            ok.FlatStyle = FlatStyle.Flat; ok.FlatAppearance.BorderSize = 0;
            ok.BackColor = T.Accent; ok.ForeColor = Color.White; ok.Font = T.F(9f, true);
            ok.UseVisualStyleBackColor = false;
            ok.SetBounds(494, 412, 96, 32); ok.Cursor = Cursors.Hand;
            ok.Click += delegate { SaveSel(); };
            Controls.Add(ok);
            btnNo = new Button();
            Button no = btnNo;
            no.Text = "取消"; no.DialogResult = DialogResult.Cancel;
            no.FlatStyle = FlatStyle.Flat; no.FlatAppearance.BorderSize = 0;
            no.BackColor = T.Btn; no.ForeColor = Color.White;
            no.UseVisualStyleBackColor = false;
            no.SetBounds(600, 412, 96, 32); no.Cursor = Cursors.Hand;
            Controls.Add(no);
            CancelButton = no;

            foreach (ServerCfg s in cfg.Servers) lst.Items.Add(s.Name);
            int idx = 0;
            for (int i = 0; i < cfg.Servers.Count; i++) if (cfg.Servers[i].Name == current) idx = i;
            if (lst.Items.Count > 0) lst.SelectedIndex = idx;
            Ui.ScaleDialog(this);
        }

        Button MiniBtn(string txt, int x, int y)
        {
            Button b = new Button();
            b.Text = txt;
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0;
            b.BackColor = T.Btn; b.ForeColor = Color.White;
            b.SetBounds(x, y, 78, 28);
            b.Cursor = Cursors.Hand;
            return b;
        }

        void Fld(string label, int x, ref int y, out TextBox box)
        {
            Label l = new Label();
            l.Text = label; l.AutoSize = true; l.ForeColor = T.Sub;
            l.Location = new Point(x, y);
            Controls.Add(l);
            box = new TextBox();
            box.SetBounds(x, y + 20, 460, 26);
            box.BackColor = T.Btn; box.ForeColor = T.Text; box.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(box);
            y += 58;
        }

        void FldIn(Panel p, string label, int x, ref int y, out TextBox box)
        {
            Label l = new Label();
            l.Text = label; l.AutoSize = true; l.ForeColor = T.Sub;
            l.Location = new Point(x, y);
            p.Controls.Add(l);
            box = new TextBox();
            box.SetBounds(x, y + 18, 440, 24);
            box.BackColor = T.Btn; box.ForeColor = T.Text; box.BorderStyle = BorderStyle.FixedSingle;
            p.Controls.Add(box);
            y += 44;
        }

        ServerCfg Sel()
        {
            if (lst.SelectedIndex < 0 || lst.SelectedIndex >= cfg.Servers.Count) return null;
            return cfg.Servers[lst.SelectedIndex];
        }

        void LoadSel()
        {
            ServerCfg s = Sel();
            if (s == null) return;
            txtName.Text = s.Name;
            txtHost.Text = s.Host;
            txtPort.Text = s.Port.ToString();
            txtToken.Text = s.Token;
            txtStun.Text = s.Stun;
            txtDays.Text = s.LogDays.ToString();
            txtBw.Text = s.Bandwidth;
            chkMux.Checked = s.TcpMux;
        }

        void SaveSel()
        {
            ServerCfg s = Sel();
            if (s == null) return;
            s.Name = string.IsNullOrEmpty(txtName.Text.Trim()) ? "服务器" : txtName.Text.Trim();
            s.Host = txtHost.Text.Trim();
            int p; if (int.TryParse(txtPort.Text.Trim(), out p)) s.Port = p;
            s.Token = txtToken.Text.Trim();
            s.Stun = txtStun.Text.Trim();
            int d; if (int.TryParse(txtDays.Text.Trim(), out d)) s.LogDays = d;
            s.Bandwidth = txtBw.Text.Trim();
            s.TcpMux = chkMux.Checked;
        }

        void AddServer()
        {
            SaveSel();
            ServerCfg s = new ServerCfg();
            s.Name = "服务器 " + (cfg.Servers.Count + 1);
            cfg.Servers.Add(s);
            lst.Items.Add(s.Name);
            lst.SelectedIndex = lst.Items.Count - 1;
        }

        void DelServer()
        {
            if (cfg.Servers.Count <= 1) return;
            int i = lst.SelectedIndex;
            if (i < 0) return;
            cfg.Servers.RemoveAt(i);
            lst.Items.RemoveAt(i);
            if (lst.Items.Count > 0) lst.SelectedIndex = 0;
        }
    }

    // ============================ 入口 ============================

    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        static void SaveShot(Form f, string path)
        {
            using (Bitmap b = new Bitmap(Math.Max(1, f.ClientSize.Width), Math.Max(1, f.ClientSize.Height)))
            {
                bool printed = false;
                using (Graphics g = Graphics.FromImage(b))
                {
                    IntPtr hdc = g.GetHdc();
                    try { printed = PrintWindow(f.Handle, hdc, 2); }
                    catch { }
                    finally { g.ReleaseHdc(hdc); }
                }
                if (!printed) f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height));
                b.Save(path);
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Ui.Init();
            int di = Array.IndexOf(args, "-data");
            if (di >= 0 && di + 1 < args.Length) Store.OverrideDir = args[di + 1];
            // 演示模式绝不写真实配置
            if (di < 0 && Array.IndexOf(args, "-demo") >= 0)
                Store.OverrideDir = Path.Combine(Path.GetTempPath(), "P2PTunnel", "demo-data");
            int si = Array.IndexOf(args, "-scale");
            if (si >= 0 && si + 1 < args.Length)
            {
                float v;
                if (float.TryParse(args[si + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v >= 1f && v <= 3f)
                {
                    Ui.Scale = v;
                    Ui.Forced = true;
                }
            }
            if (args.Length > 1 && args[0] == "-dlgshow")
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                AppCfg c = Store.Load();
                DeviceCfg d = c.Devices[0];
                if (args[1] == "s")
                {
                    ServerDlg sd = new ServerDlg(c, c.Servers[0].Name);
                    sd.ShowDialog();
                }
                else
                {
                    Tunnel tv = args[1] == "p" ? new Tunnel() : (d.Visitors.Count > 0 ? d.Visitors[0] : new Tunnel());
                    tv.IsVisitor = args[1] != "p";
                    if (args[1] == "p") { tv.Name = "my-rdp"; tv.TargetPort = 3389; }
                    TunnelDlg td = new TunnelDlg(tv, d, c);
                    td.Shown += delegate { File.WriteAllText(Path.Combine(Path.GetTempPath(), "dlgdim.txt"), td.ClientSize.Width + "x" + td.ClientSize.Height + " dpi=" + td.DeviceDpi + " font=" + td.Font.SizeInPoints.ToString("0.0") + " mode=" + td.AutoScaleMode); };
                    td.ShowDialog();
                }
                return;
            }
            if (args.Length > 1 && args[0] == "-dlgtest")
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                AppCfg c = Store.Load();
                DeviceCfg d = c.Devices[0];
                Tunnel tv = d.Visitors.Count > 0 ? d.Visitors[0] : new Tunnel();
                tv.IsVisitor = true;
                using (TunnelDlg td = new TunnelDlg(tv, d, c))
                {
                    td.Show();
                    Application.DoEvents();
                    SaveShot(td, Path.Combine(args[1], "dlg_tunnel.png"));
                    td.Hide();
                }
                Tunnel tp = new Tunnel();
                tp.IsVisitor = false;
                tp.Name = "my-rdp";
                tp.TargetPort = 3389;
                using (TunnelDlg td2 = new TunnelDlg(tp, d, c))
                {
                    td2.Show();
                    Application.DoEvents();
                    SaveShot(td2, Path.Combine(args[1], "dlg_proxy.png"));
                    td2.Hide();
                }
                using (ServerDlg sd = new ServerDlg(c, c.Servers[0].Name))
                {
                    sd.Show();
                    Application.DoEvents();
                    SaveShot(sd, Path.Combine(args[1], "dlg_server.png"));
                    sd.Hide();
                }
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            MainForm mf = new MainForm();
            bool autoStart = Array.IndexOf(args, "-start") >= 0 || Array.IndexOf(args, "-autostart") >= 0 || Array.IndexOf(args, "/autostart") >= 0;
            bool min = Array.IndexOf(args, "-min") >= 0;
            if (autoStart)
            {
                mf.Shown += delegate
                {
                    try { mf.BeginInvoke((MethodInvoker)delegate { mf.StartAll(); }); }
                    catch { }
                };
            }
            if (min) { mf.WindowState = FormWindowState.Minimized; mf.Hide(); }
            int shi = Array.IndexOf(args, "-shot");
            if (shi >= 0 && shi + 1 < args.Length)
            {
                mf.Show();
                Application.DoEvents();
                System.Threading.Thread.Sleep(400);
                mf.Shot(args[shi + 1]);
                mf.Close();
                return;
            }
            Application.Run(mf);
        }
    }
    // ============================ tcp 中转转发器 ============================

    class TcpForward
    {
        string listenIp, targetHost;
        int listenPort, targetPort;
        System.Net.Sockets.TcpListener listener;
        volatile bool running;
        Thread acceptThread;

        public TcpForward(string lip, string thost, int tport, int lport)
        {
            listenIp = lip; targetHost = thost; targetPort = tport; listenPort = lport;
        }

        public void Start()
        {
            listener = new System.Net.Sockets.TcpListener(IPAddress.Parse(listenIp), listenPort);
            listener.Start();
            running = true;
            acceptThread = new Thread(AcceptLoop);
            acceptThread.IsBackground = true;
            acceptThread.Start();
        }

        void AcceptLoop()
        {
            while (running)
            {
                System.Net.Sockets.TcpClient c = null;
                try { c = listener.AcceptTcpClient(); }
                catch { break; }
                System.Net.Sockets.TcpClient c2 = c;
                ThreadPool.QueueUserWorkItem(delegate { Pipe(c2); });
            }
        }

        void Pipe(System.Net.Sockets.TcpClient c)
        {
            System.Net.Sockets.TcpClient s = null;
            try
            {
                s = new System.Net.Sockets.TcpClient();
                s.Connect(targetHost, targetPort);
                s.NoDelay = true; c.NoDelay = true;
                System.IO.Stream cs = c.GetStream(), ss = s.GetStream();
                Thread t = new Thread(delegate ()
                {
                    try { cs.CopyTo(ss); } catch { }
                    try { s.Close(); } catch { }
                });
                t.IsBackground = true; t.Start();
                try { ss.CopyTo(cs); } catch { }
            }
            catch { }
            finally
            {
                try { if (s != null) s.Close(); } catch { }
                try { c.Close(); } catch { }
            }
        }

        public void Stop()
        {
            running = false;
            try { if (listener != null) listener.Stop(); } catch { }
        }
    }
}



