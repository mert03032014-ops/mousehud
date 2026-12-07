// MouseHUD: ekranın köşesinde fare Hz'i, gecikme, hız, DPI ve basılan tuşları gösteren küçük panel.
// Panel tıklamaları geçirir (oyunda araya girmez). Ayarlar ve fare testi sistem tepsisindeki simgede.
// MouseHUD: a small corner overlay showing mouse polling rate, latency, speed, DPI and pressed keys.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// ===================== yardımcılar =====================
static class U
{
    public static readonly Color BG = Color.FromArgb(14, 14, 18), PANEL = Color.FromArgb(22, 22, 29), ITEM = Color.FromArgb(32, 32, 42),
        HOVER = Color.FromArgb(44, 44, 58), ACC = Color.FromArgb(124, 92, 255), TXT = Color.FromArgb(232, 232, 240), DIM = Color.FromArgb(138, 138, 160);
    public static readonly CultureInfo IC = CultureInfo.InvariantCulture;

    // Windows Türkçeyse Türkçe, değilse İngilizce (MOUSEHUD_LANG=tr|en ile zorlanabilir)
    public static readonly bool TR = (Environment.GetEnvironmentVariable("MOUSEHUD_LANG") ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "tr";
    public static string L(string tr, string en) { return TR ? tr : en; }

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int v);
    public static void InitDpi()
    {
        try { if (SetProcessDpiAwareness(2) == 0) return; } catch { }
        try { SetProcessDPIAware(); } catch { }
    }
    static float scale = 0;
    public static float S { get { if (scale == 0) using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f; return scale; } }
    public static int Px(float v) { return (int)Math.Round(v * S); }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    // mor kare üstünde beyaz fare: uygulama ve tepsi simgesi
    public static Icon AppIcon(int size)
    {
        var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = size / 32f;
            using (var p = Round(new RectangleF(0.5f * s, 0.5f * s, 31 * s, 31 * s), 7 * s)) using (var br = new SolidBrush(ACC)) g.FillPath(br, p);
            var body = new RectangleF(10 * s, 5 * s, 12 * s, 22 * s);
            using (var p = Round(body, 6 * s)) using (var pen = new Pen(Color.White, 2.2f * s)) g.DrawPath(pen, p);
            using (var pen = new Pen(Color.White, 2f * s)) { g.DrawLine(pen, 16 * s, 5.5f * s, 16 * s, 13 * s); }
            using (var br = new SolidBrush(Color.White)) g.FillRectangle(br, 10.5f * s, 12.5f * s, 11 * s, 1.6f * s);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public static void DarkButton(Button b)
    {
        b.FlatStyle = FlatStyle.Flat; b.BackColor = ITEM; b.ForeColor = TXT; b.FlatAppearance.BorderColor = HOVER;
        b.FlatAppearance.MouseOverBackColor = HOVER; b.FlatAppearance.MouseDownBackColor = ACC; b.Cursor = Cursors.Hand;
        b.AutoSize = true; b.Padding = new Padding(Px(10), Px(3), Px(10), Px(3)); b.Font = new Font("Segoe UI", 10f);
    }

    public static double Sec(long ticks) { return ticks / (double)Stopwatch.Frequency; }

    // ölçülen değeri bilinen standart değere yuvarla (998 Hz → 1000 Hz)
    public static int Snap(double v, int[] std, double tol)
    {
        foreach (int s in std) if (Math.Abs(v - s) / s <= tol) return s;
        return (int)Math.Round(v);
    }
    public static readonly int[] HzStd = { 125, 250, 500, 1000, 2000, 4000, 8000 };
    public static readonly int[] DpiStd = { 400, 800, 1000, 1200, 1600, 2000, 2400, 3200, 4000, 6400, 8000, 12000, 16000, 26000 };
}

// ===================== ayarlar =====================
static class Cfg
{
    public static double Dpi;        // 0 = bilinmiyor
    public static int Corner;        // 0 sağ üst, 1 sol üst, 2 sağ alt, 3 sol alt
    public static bool Keys = true;  // tuşları göster
    public static int TestHz;        // son fare testi sonucu
    public static bool FirstRun = true;
    static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MouseHUD"); } }
    static string FilePath { get { return Path.Combine(Dir, "settings.txt"); } }

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            FirstRun = false;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                int i = line.IndexOf('='); if (i < 0) continue;
                string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                if (k == "dpi") double.TryParse(v, NumberStyles.Float, U.IC, out Dpi);
                else if (k == "corner") int.TryParse(v, out Corner);
                else if (k == "keys") Keys = v != "0";
                else if (k == "testhz") int.TryParse(v, out TestHz);
            }
        }
        catch { }
    }
    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, "dpi=" + Dpi.ToString("0.#", U.IC) + "\ncorner=" + Corner + "\nkeys=" + (Keys ? 1 : 0) + "\ntesthz=" + TestHz + "\n");
        }
        catch { }
    }
}

// ===================== ham giriş (Raw Input) =====================
static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTHEADER { public uint Type, Size; public IntPtr Device, WParam; }
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32.dll")] public static extern uint GetRawInputData(IntPtr hRaw, uint cmd, IntPtr data, ref uint size, uint headerSize);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetKeyNameText(int lParam, StringBuilder sb, int size);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT dst, ref SIZE size, IntPtr hdcSrc, ref POINT src, int key, ref BLENDFUNCTION blend, int flags);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
}

static class Input
{
    public const int WM_INPUT = 0x00FF;
    static readonly long F = Stopwatch.Frequency;
    static readonly IntPtr buf = Marshal.AllocHGlobal(512);
    static readonly uint HDR = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTHEADER));

    public static IntPtr Home;    // panel penceresi (arka planda dinler)
    public static IntPtr Target;  // şu an girişi alan pencere

    // Windows 11 arka plandaki dinleyicilere fare verisini ~125 Hz'e kısıp birleştiriyor.
    // Test penceresi öndeyken girişi ona yönlendiriyoruz, ölçüm o zaman gerçek oluyor.
    public static void Register(IntPtr hwnd, bool background)
    {
        uint fl = background ? 0x100u : 0u; // RIDEV_INPUTSINK
        var d = new[]
        {
            new Native.RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = fl, Target = hwnd },
            new Native.RAWINPUTDEVICE { UsagePage = 1, Usage = 6, Flags = fl, Target = hwnd }
        };
        if (Native.RegisterRawInputDevices(d, 2, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)))) Target = hwnd;
    }
    public static bool Foreground { get { return Target != Home; } }

    // --- fare hareketleri (halka tampon) ---
    const int N = 65536;
    static readonly long[] mt = new long[N];
    static readonly float[] md = new float[N];
    static int mh, mc;
    public static readonly bool[] Btn = new bool[5]; // sol, sağ, orta, geri, ileri
    public static int WheelDir; public static long WheelAt;
    static readonly Queue<long> clicks = new Queue<long>();
    // DPI ölçümü
    public static bool Cal; public static double CalX, CalY;

    // --- klavye ---
    public static readonly List<int> Held = new List<int>();
    static readonly Dictionary<int, string> names = new Dictionary<int, string>();
    public static string[] LastCombo = new string[0]; public static long LastAt;

    public static void Handle(IntPtr lParam)
    {
        uint size = 512;
        uint r = Native.GetRawInputData(lParam, 0x10000003, buf, ref size, HDR);
        if (r == uint.MaxValue || r == 0) return;
        int type = Marshal.ReadInt32(buf, 0); int o = (int)HDR;
        long now = Stopwatch.GetTimestamp();
        if (type == 0) Mouse(now, o);
        else if (type == 1) Key(now, o);
    }

    static void Mouse(long now, int o)
    {
        int flags = (ushort)Marshal.ReadInt16(buf, o);
        int bf = (ushort)Marshal.ReadInt16(buf, o + 4);
        short bd = Marshal.ReadInt16(buf, o + 6);
        int dx = Marshal.ReadInt32(buf, o + 12), dy = Marshal.ReadInt32(buf, o + 16);
        if ((flags & 1) == 0 && (dx != 0 || dy != 0)) // göreli hareket (tablet/uzak masaüstü değil)
        {
            mt[mh] = now; md[mh] = (float)Math.Sqrt((double)dx * dx + (double)dy * dy);
            mh = (mh + 1) & (N - 1); if (mc < N) mc++;
            if (Cal) { CalX += dx; CalY += dy; }
        }
        for (int i = 0; i < 5; i++)
        {
            if ((bf & (1 << (i * 2))) != 0) { Btn[i] = true; if (i == 0) clicks.Enqueue(now); }
            if ((bf & (2 << (i * 2))) != 0) Btn[i] = false;
        }
        if ((bf & 0x400) != 0 && bd != 0) { WheelDir = bd > 0 ? 1 : -1; WheelAt = now; }
    }

    static void Key(long now, int o)
    {
        int make = (ushort)Marshal.ReadInt16(buf, o), flags = (ushort)Marshal.ReadInt16(buf, o + 2), vk = (ushort)Marshal.ReadInt16(buf, o + 6);
        if (vk == 0 || vk >= 255) return;
        bool up = (flags & 1) != 0, e0 = (flags & 2) != 0;
        if (vk == 0xA0 || vk == 0xA1) vk = 0x10; else if (vk == 0xA2 || vk == 0xA3) vk = 0x11; else if (vk == 0xA4 || vk == 0xA5) vk = 0x12; else if (vk == 0x5C) vk = 0x5B;
        if (up) { Held.Remove(vk); return; }
        if (Held.Contains(vk)) return; // basılı tutunca gelen tekrarlar
        if (!names.ContainsKey(vk)) names[vk] = KeyName(vk, make, e0);
        Held.Add(vk);
        LastCombo = Ordered().Select(k => names[k]).ToArray(); LastAt = now;
    }

    static int Rank(int vk) { return vk == 0x11 ? 0 : vk == 0x10 ? 1 : vk == 0x12 ? 2 : vk == 0x5B ? 3 : 10; }
    public static IEnumerable<int> Ordered() { return Held.Select((k, i) => new { k, i }).OrderBy(x => Rank(x.k) * 1000 + x.i).Select(x => x.k); }
    public static string Name(int vk) { string s; return names.TryGetValue(vk, out s) ? s : "?"; }

    static string KeyName(int vk, int make, bool e0)
    {
        switch (vk)
        {
            case 0x10: return "Shift"; case 0x11: return "Ctrl"; case 0x12: return "Alt"; case 0x5B: return "Win";
            case 0x20: return U.L("Boşluk", "Space"); case 0x0D: return "Enter"; case 0x08: return "Backspace"; case 0x09: return "Tab";
            case 0x1B: return "Esc"; case 0x14: return "Caps"; case 0x25: return "←"; case 0x26: return "↑"; case 0x27: return "→"; case 0x28: return "↓";
            case 0x2E: return "Del"; case 0x2D: return "Ins"; case 0x24: return "Home"; case 0x23: return "End"; case 0x21: return "PgUp"; case 0x22: return "PgDn";
            case 0x2C: return "PrtSc"; case 0x5D: return U.L("Menü", "Menu");
            case 0x90: return "NumLock"; case 0x13: return "Pause"; case 0x91: return "ScrLk";
        }
        if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
        if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
        var sb = new StringBuilder(64);
        if (Native.GetKeyNameText((make << 16) | (e0 ? 1 << 24 : 0), sb, 64) > 0)
        {
            string s = sb.ToString();
            if (s.Length > 1 && s == s.ToUpperInvariant() && s.Any(char.IsLetter)) s = s.Substring(0, 1) + s.Substring(1).ToLowerInvariant();
            if (s.Length == 1) s = s.ToUpper(CultureInfo.CurrentCulture); // i → İ (Türkçe klavye)
            return s;
        }
        return ((Keys)vk).ToString();
    }

    // Kaçan "bırakıldı" olaylarına karşı (ör. UAC ekranı): gerçekten basılı mı diye sor
    public static void Unstick()
    {
        foreach (int vk in Held.ToArray()) if ((Native.GetAsyncKeyState(vk) & 0x8000) == 0) Held.Remove(vk);
        bool swap = Native.GetSystemMetrics(23) != 0;
        int[] map = { swap ? 2 : 1, swap ? 1 : 2, 4, 5, 6 };
        for (int i = 0; i < 5; i++) if (Btn[i] && (Native.GetAsyncKeyState(map[i]) & 0x8000) == 0) Btn[i] = false;
    }

    public static int Cps(long now)
    {
        while (clicks.Count > 0 && now - clicks.Peek() > F) clicks.Dequeue();
        return clicks.Count;
    }

    // Son 250 ms'deki rapor hızı. Fare durmuş ya da takılarak hareket ediyorsa 0 döner.
    // countsPerSec: son 100 ms'deki hareket (sensör sayımı / saniye)
    public static double LiveHz(long now, out double countsPerSec)
    {
        long win = F / 4, spd = F / 10, gapMax = F * 30 / 1000;
        int n = 0; long first = 0, last = 0, prev = 0, maxGap = 0; double sum = 0;
        for (int i = 0; i < mc; i++)
        {
            int k = (mh - 1 - i) & (N - 1); long t = mt[k];
            if (now - t > win) break;
            if (n == 0) last = t; else maxGap = Math.Max(maxGap, prev - t);
            prev = t; first = t; n++;
            if (now - t <= spd) sum += md[k];
        }
        countsPerSec = sum * 10;
        if (n < 6 || now - last > gapMax || maxGap > gapMax || last - first < F * 15 / 100) return 0;
        return (n - 1) / U.Sec(last - first);
    }
}

// ===================== köşedeki panel =====================
class Hud : Form
{
    readonly NotifyIcon tray = new NotifyIcon();
    readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 33 };
    TestForm test; DpiForm dpiForm;
    ToolStripMenuItem hideItem, keysItem; ToolStripMenuItem[] cornerItems;
    bool hidden;
    string lastSig = "";
    long lastTop, lastUnstick;
    // gösterilen değerler
    readonly Queue<KeyValuePair<long, double>> hzHist = new Queue<KeyValuePair<long, double>>();
    double peak; long peakAt; Native.POINT lastCur; long lastCurAt;
    double pxSpeed;

    public Hud()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true;
        Text = "MouseHUD"; Size = new Size(U.Px(240), U.Px(120)); Location = new Point(-32000, -32000);
        tray.Icon = U.AppIcon(U.Px(16) * 2); tray.Text = "MouseHUD"; tray.Visible = true; tray.ContextMenuStrip = BuildMenu();
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenTest(); };
        tick.Tick += (s, e) => Tick();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8000000 | 0x8; // katmanlı, tıklama geçirir, araç penceresi, odak almaz, en üstte
            return cp;
        }
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Input.Home = Handle; Input.Register(Handle, true);
        Native.RegisterHotKey(Handle, 1, 0x1 | 0x2 | 0x4000, (uint)'H'); // Ctrl+Alt+H
        tick.Start();
        if (Cfg.FirstRun)
        {
            Cfg.Save();
            tray.ShowBalloonTip(6000, "MouseHUD", U.L("Çalışıyor. Ayarlar, DPI ölçümü ve fare testi sağ alttaki bu simgede (sağ tık).\nGizle/göster: Ctrl+Alt+H",
                "Running. Settings, DPI measurement and mouse test are in this tray icon (right-click).\nHide/show: Ctrl+Alt+H"), ToolTipIcon.Info);
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Input.WM_INPUT) { Input.Handle(m.LParam); base.WndProc(ref m); return; }
        if (m.Msg == 0x0312 && m.WParam == (IntPtr)1) { ToggleHide(); return; }
        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Native.UnregisterHotKey(Handle, 1); tray.Visible = false; tray.Dispose(); base.OnFormClosed(e);
    }

    // ---------- menü ----------
    ContextMenuStrip BuildMenu()
    {
        var m = new ContextMenuStrip { Renderer = new DarkRenderer(), ShowImageMargin = false, ShowCheckMargin = true, Font = new Font("Segoe UI", 10f) };
        m.Items.Add(Item(U.L("Fare testi (Hz, gecikme)", "Mouse test (Hz, latency)"), (s, e) => OpenTest()));
        m.Items.Add(Item(U.L("DPI ölç…", "Measure DPI…"), (s, e) => OpenDpi()));
        m.Items.Add(new ToolStripSeparator());
        var corner = Item(U.L("Köşe", "Corner"), null);
        string[] cn = { U.L("Sağ üst", "Top right"), U.L("Sol üst", "Top left"), U.L("Sağ alt", "Bottom right"), U.L("Sol alt", "Bottom left") };
        cornerItems = new ToolStripMenuItem[4];
        for (int i = 0; i < 4; i++)
        {
            int c = i;
            cornerItems[i] = Item(cn[i], (s, e) => { Cfg.Corner = c; Cfg.Save(); UpdateCornerChecks(); lastSig = ""; });
            corner.DropDownItems.Add(cornerItems[i]);
        }
        corner.DropDown.BackColor = U.ITEM; ((ToolStripDropDownMenu)corner.DropDown).ShowImageMargin = false; ((ToolStripDropDownMenu)corner.DropDown).ShowCheckMargin = true;
        UpdateCornerChecks();
        m.Items.Add(corner);
        keysItem = Item(U.L("Tuşları göster", "Show keys"), (s, e) => { Cfg.Keys = !Cfg.Keys; keysItem.Checked = Cfg.Keys; Cfg.Save(); lastSig = ""; });
        keysItem.Checked = Cfg.Keys; m.Items.Add(keysItem);
        hideItem = Item(U.L("Gizle", "Hide") + "   Ctrl+Alt+H", (s, e) => ToggleHide()); m.Items.Add(hideItem);
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(Item(U.L("Çıkış", "Exit"), (s, e) => Close()));
        return m;
    }
    static ToolStripMenuItem Item(string t, EventHandler click)
    {
        var i = new ToolStripMenuItem(t) { ForeColor = U.TXT, Padding = new Padding(0, U.Px(3), 0, U.Px(3)) };
        if (click != null) i.Click += click;
        return i;
    }
    void UpdateCornerChecks() { for (int i = 0; i < 4; i++) cornerItems[i].Checked = Cfg.Corner == i; }

    void ToggleHide()
    {
        hidden = !hidden;
        hideItem.Text = (hidden ? U.L("Göster", "Show") : U.L("Gizle", "Hide")) + "   Ctrl+Alt+H";
        if (hidden) Hide(); else { Show(); lastSig = ""; }
    }
    void OpenTest()
    {
        if (test == null || test.IsDisposed) test = new TestForm();
        test.Show(); test.Activate();
    }
    void OpenDpi()
    {
        if (dpiForm == null || dpiForm.IsDisposed) dpiForm = new DpiForm();
        dpiForm.Show(); dpiForm.Activate();
    }

    // ---------- her karede ----------
    void Tick()
    {
        long now = Stopwatch.GetTimestamp(), F = Stopwatch.Frequency;
        if (now - lastUnstick > F / 2) { lastUnstick = now; Input.Unstick(); }
        if (now - lastTop > F * 2 && !hidden) { lastTop = now; Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
        if (hidden) return;

        double cps; double hz = Input.LiveHz(now, out cps);
        if (hz > 0) hzHist.Enqueue(new KeyValuePair<long, double>(now, hz));
        while (hzHist.Count > 0 && now - hzHist.Peek().Key > F * 3 / 2) hzHist.Dequeue();
        double recent = hzHist.Count > 0 ? hzHist.Max(x => x.Value) : 0;

        // imleç hızı (DPI bilinmiyorsa onu gösteririz)
        Native.POINT cur; Native.GetCursorPos(out cur);
        if (lastCurAt != 0)
        {
            double dt = U.Sec(now - lastCurAt);
            double v = Math.Sqrt(Math.Pow(cur.X - lastCur.X, 2) + Math.Pow(cur.Y - lastCur.Y, 2)) / Math.Max(dt, 0.001);
            pxSpeed = pxSpeed * 0.6 + v * 0.4; if (pxSpeed < 1) pxSpeed = 0;
        }
        lastCur = cur; lastCurAt = now;

        // --- Hz satırı ---
        string hzTxt, msTxt; bool sure;
        int shown;
        if (Input.Foreground && recent > 0) { shown = U.Snap(recent, U.HzStd, 0.08); sure = true; }
        else if (Cfg.TestHz > 0) { shown = recent > Cfg.TestHz * 1.25 ? U.Snap(recent, U.HzStd, 0.08) : Cfg.TestHz; sure = true; }
        else { shown = recent > 0 ? U.Snap(recent, U.HzStd, 0.08) : 0; sure = recent > 160; }
        if (shown > 0) { hzTxt = shown + " Hz" + (sure ? "" : "?"); msTxt = (1000.0 / shown).ToString(shown >= 1000 ? "0.00" : "0.0", U.IC) + " ms"; }
        else { hzTxt = "— Hz"; msTxt = U.L("fareyi oynat", "move mouse"); }

        // --- hız satırı ---
        double speed; string unit;
        if (Cfg.Dpi > 0) { speed = cps / Cfg.Dpi * 2.54; unit = "cm/s"; } else { speed = pxSpeed; unit = "px/s"; }
        if (speed > peak || now - peakAt > F * 2) { peak = speed; peakAt = now; }
        string fmt = unit == "cm/s" && speed < 10 ? "0.0" : "0";
        string spTxt = speed.ToString(fmt, U.IC) + " " + unit, pkTxt = "max " + peak.ToString(unit == "cm/s" && peak < 10 ? "0.0" : "0", U.IC);

        string dpiTxt = Cfg.Dpi > 0 ? ((int)Math.Round(Cfg.Dpi)).ToString() + " DPI" : U.L("DPI ?", "DPI ?");
        string cpsTxt = "CPS " + Input.Cps(now);

        // --- tuşlar ---
        string[] keys; bool live;
        if (Input.Held.Count > 0) { keys = Input.Ordered().Select(Input.Name).ToArray(); live = true; }
        else if (U.Sec(now - Input.LastAt) < 1.2) { keys = Input.LastCombo; live = false; }
        else { keys = new string[0]; live = false; }
        bool wheel = U.Sec(now - Input.WheelAt) < 0.18;
        var b = Input.Btn;

        string sig = string.Join("|", hzTxt, msTxt, spTxt, pkTxt, dpiTxt, cpsTxt, string.Join("+", keys), live, wheel, Input.WheelDir,
            b[0], b[1], b[2], b[3], b[4], Cfg.Keys, Cfg.Corner, sure);
        if (sig == lastSig) return;
        lastSig = sig;
        Render(hzTxt, msTxt, sure, spTxt, pkTxt, dpiTxt, cpsTxt, keys, live, wheel);
    }

    void Render(string hzTxt, string msTxt, bool sure, string spTxt, string pkTxt, string dpiTxt, string cpsTxt, string[] keys, bool live, bool wheel)
    {
        using (var bmp = Compose(hzTxt, msTxt, sure, spTxt, pkTxt, dpiTxt, cpsTxt, keys, live, wheel)) Apply(bmp);
    }

    Bitmap Compose(string hzTxt, string msTxt, bool sure, string spTxt, string pkTxt, string dpiTxt, string cpsTxt, string[] keys, bool live, bool wheel)
    {
        int W = U.Px(240), H = U.Px(Cfg.Keys ? 122 : 90);
        var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                using (var p = U.Round(new RectangleF(0.5f, 0.5f, W - 1.5f, H - 1.5f), U.Px(12)))
                {
                    using (var br = new SolidBrush(Color.FromArgb(232, 16, 16, 22))) g.FillPath(br, p);
                    using (var pen = new Pen(Color.FromArgb(90, U.ACC), Math.Max(1, U.S))) g.DrawPath(pen, p);
                }
                DrawMouse(g, new RectangleF(U.Px(18), U.Px(14), U.Px(38), U.Px(62)), wheel);

                float x = U.Px(72), r = W - U.Px(14);
                using (var big = new Font("Segoe UI Semibold", U.Px(18), GraphicsUnit.Pixel))
                using (var mid = new Font("Segoe UI Semibold", U.Px(14), GraphicsUnit.Pixel))
                using (var small = new Font("Segoe UI", U.Px(11.5f), GraphicsUnit.Pixel))
                using (var txt = new SolidBrush(U.TXT)) using (var dim = new SolidBrush(U.DIM)) using (var acc = new SolidBrush(Color.FromArgb(170, 150, 255)))
                {
                    var right = new StringFormat { Alignment = StringAlignment.Far };
                    g.DrawString(hzTxt, big, sure ? txt : dim, x, U.Px(8));
                    g.DrawString(msTxt, small, acc, new RectangleF(x, U.Px(15), r - x, U.Px(18)), right);
                    g.DrawString(spTxt, mid, txt, x, U.Px(36));
                    g.DrawString(pkTxt, small, dim, new RectangleF(x, U.Px(39), r - x, U.Px(18)), right);
                    g.DrawString(dpiTxt, mid, Cfg.Dpi > 0 ? txt : dim, x, U.Px(58));
                    g.DrawString(cpsTxt, small, dim, new RectangleF(x, U.Px(61), r - x, U.Px(18)), right);
                }
                if (Cfg.Keys) DrawKeys(g, new RectangleF(U.Px(12), U.Px(88), W - U.Px(24), U.Px(24)), keys, live);
            }
        }
        return bmp;
    }

    void DrawMouse(Graphics g, RectangleF r, bool wheel)
    {
        var b = Input.Btn;
        Color off = Color.FromArgb(70, 70, 90), line = Color.FromArgb(105, 105, 130);
        float split = r.Y + r.Height * 0.42f, cx = r.X + r.Width / 2;
        // yan tuşlar (geri / ileri)
        float sw = U.Px(4), sh = r.Height * 0.14f;
        using (var br = new SolidBrush(b[4] ? U.ACC : off)) using (var p = U.Round(new RectangleF(r.X - sw - U.Px(2), r.Y + r.Height * 0.46f, sw, sh), sw / 2)) g.FillPath(br, p);
        using (var br = new SolidBrush(b[3] ? U.ACC : off)) using (var p = U.Round(new RectangleF(r.X - sw - U.Px(2), r.Y + r.Height * 0.64f, sw, sh), sw / 2)) g.FillPath(br, p);
        using (var body = U.Round(r, r.Width * 0.48f))
        {
            using (var br = new SolidBrush(U.ITEM)) g.FillPath(br, body);
            var st = g.Save(); g.SetClip(body);
            using (var br = new SolidBrush(U.ACC))
            {
                if (b[0]) g.FillRectangle(br, r.X, r.Y, r.Width / 2, split - r.Y);
                if (b[1]) g.FillRectangle(br, cx, r.Y, r.Width / 2, split - r.Y);
            }
            using (var pen = new Pen(line, Math.Max(1f, U.S))) { g.DrawLine(pen, cx, r.Y, cx, split); g.DrawLine(pen, r.X, split, r.Right, split); }
            g.Restore(st);
            using (var pen = new Pen(line, Math.Max(1.2f, 1.4f * U.S))) g.DrawPath(pen, body);
        }
        // tekerlek
        float ww = r.Width * 0.2f, wh = r.Height * 0.2f; var wr = new RectangleF(cx - ww / 2, r.Y + r.Height * 0.11f, ww, wh);
        using (var p = U.Round(wr, ww / 2))
        {
            using (var br = new SolidBrush(b[2] || wheel ? U.ACC : Color.FromArgb(48, 48, 62))) g.FillPath(br, p);
            using (var pen = new Pen(line, Math.Max(1f, U.S))) g.DrawPath(pen, p);
        }
        if (wheel)
        {
            float a = U.Px(4); bool upDir = Input.WheelDir > 0;
            float ty = upDir ? wr.Y - U.Px(2) : wr.Bottom + U.Px(2);
            var tri = upDir ? new[] { new PointF(cx - a, ty), new PointF(cx + a, ty), new PointF(cx, ty - a) }
                            : new[] { new PointF(cx - a, ty), new PointF(cx + a, ty), new PointF(cx, ty + a) };
            using (var br = new SolidBrush(Color.White)) g.FillPolygon(br, tri);
        }
    }

    void DrawKeys(Graphics g, RectangleF r, string[] keys, bool live)
    {
        using (var f = new Font("Segoe UI Semibold", U.Px(12), GraphicsUnit.Pixel))
        {
            if (keys.Length == 0)
            {
                using (var br = new SolidBrush(Color.FromArgb(80, 80, 100))) g.DrawString(U.L("tuşa bas", "press a key"), f, br, r.X + U.Px(2), r.Y + U.Px(4));
                return;
            }
            var sf = StringFormat.GenericTypographic;
            float pad = U.Px(8), gap = U.Px(5), plus = U.Px(10);
            var widths = keys.Select(k => g.MeasureString(k, f, PointF.Empty, sf).Width + pad * 2).ToArray();
            // sığmazsa baştakileri at
            int start = 0; float total = widths.Sum() + (keys.Length - 1) * (gap * 2 + plus);
            while (total > r.Width && start < keys.Length - 1) { total -= widths[start] + gap * 2 + plus; start++; }
            float x = r.X;
            for (int i = start; i < keys.Length; i++)
            {
                var cr = new RectangleF(x, r.Y, widths[i], r.Height);
                using (var p = U.Round(cr, U.Px(6)))
                using (var br = new SolidBrush(live ? U.ACC : U.ITEM)) g.FillPath(br, p);
                using (var br = new SolidBrush(live ? Color.White : U.DIM))
                {
                    var c = new StringFormat(sf) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(keys[i], f, br, cr, c);
                }
                x += widths[i];
                if (i < keys.Length - 1)
                {
                    using (var br = new SolidBrush(U.DIM))
                        g.DrawString("+", f, br, new RectangleF(x + gap, r.Y, plus, r.Height), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                    x += gap * 2 + plus;
                }
            }
        }
    }

    // yarı saydam, kenarları yumuşak pencere
    void Apply(Bitmap bmp)
    {
        var wa = Screen.PrimaryScreen.WorkingArea; int m = U.Px(14);
        int x = Cfg.Corner == 0 || Cfg.Corner == 2 ? wa.Right - bmp.Width - m : wa.Left + m;
        int y = Cfg.Corner < 2 ? wa.Top + m : wa.Bottom - bmp.Height - m;
        IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen), hb = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            hb = bmp.GetHbitmap(Color.FromArgb(0)); old = Native.SelectObject(mem, hb);
            var size = new Native.SIZE(bmp.Width, bmp.Height); var src = new Native.POINT(0, 0); var pos = new Native.POINT(x, y);
            var blend = new Native.BLENDFUNCTION { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
            Native.UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref blend, 2);
        }
        finally
        {
            Native.ReleaseDC(IntPtr.Zero, screen);
            if (hb != IntPtr.Zero) { Native.SelectObject(mem, old); Native.DeleteObject(hb); }
            Native.DeleteDC(mem);
        }
    }
}

class DarkRenderer : ToolStripProfessionalRenderer
{
    public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = U.TXT; base.OnRenderItemText(e); }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = U.DIM; base.OnRenderArrow(e); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(U.ACC, Math.Max(2f, 2f * U.S)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            e.Graphics.DrawLines(pen, new[] { new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.52f), new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.72f), new PointF(r.X + r.Width * 0.8f, r.Y + r.Height * 0.3f) });
    }
}
class DarkColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return U.ITEM; } }
    public override Color ImageMarginGradientBegin { get { return U.ITEM; } }
    public override Color ImageMarginGradientMiddle { get { return U.ITEM; } }
    public override Color ImageMarginGradientEnd { get { return U.ITEM; } }
    public override Color MenuItemSelected { get { return U.HOVER; } }
    public override Color MenuItemBorder { get { return U.HOVER; } }
    public override Color MenuBorder { get { return U.HOVER; } }
    public override Color SeparatorDark { get { return U.HOVER; } }
    public override Color SeparatorLight { get { return U.ITEM; } }
    public override Color CheckBackground { get { return U.ITEM; } }
    public override Color CheckSelectedBackground { get { return U.HOVER; } }
    public override Color CheckPressedBackground { get { return U.HOVER; } }
}

// ===================== araç pencereleri (öndeyken girişi kendisi alır) =====================
class ToolForm : Form
{
    protected readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 33 };
    public ToolForm()
    {
        BackColor = U.BG; ForeColor = U.TXT; Font = new Font("Segoe UI", 10f); Icon = U.AppIcon(64);
        StartPosition = FormStartPosition.CenterScreen; DoubleBuffered = true; KeyPreview = true;
        Activated += (s, e) => Input.Register(Handle, false);
        Deactivate += (s, e) => Input.Register(Input.Home, true);
        FormClosed += (s, e) => { timer.Stop(); Input.Register(Input.Home, true); };
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Input.WM_INPUT) { Input.Handle(m.LParam); base.WndProc(ref m); return; }
        base.WndProc(ref m);
    }
}

class TestForm : ToolForm
{
    readonly List<double> graph = new List<double>();
    double best; int bestSnap;
    readonly Button reset = new Button(), close = new Button();

    public TestForm()
    {
        Text = U.L("MouseHUD: Fare testi", "MouseHUD: Mouse test");
        ClientSize = new Size(U.Px(560), U.Px(480)); MinimumSize = new Size(U.Px(460), U.Px(420));
        reset.Text = U.L("Sıfırla", "Reset"); close.Text = U.L("Kapat", "Close");
        U.DarkButton(reset); U.DarkButton(close);
        reset.Click += (s, e) => { best = 0; bestSnap = 0; graph.Clear(); Invalidate(); };
        close.Click += (s, e) => Close();
        var row = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = U.Px(52), FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(U.Px(12)), BackColor = U.PANEL };
        row.Controls.Add(close); row.Controls.Add(reset);
        Controls.Add(row);
        timer.Tick += (s, e) => Step(); timer.Start();
        Resize += (s, e) => Invalidate();
    }

    void Step()
    {
        double cps; double hz = Input.LiveHz(Stopwatch.GetTimestamp(), out cps);
        graph.Add(hz); if (graph.Count > 180) graph.RemoveAt(0);
        if (hz > best) { best = hz; bestSnap = U.Snap(best, U.HzStd, 0.08); Cfg.TestHz = bestSnap; Cfg.Save(); }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        int W = ClientSize.Width, pad = U.Px(22);
        double live = graph.Count > 0 ? graph[graph.Count - 1] : 0;
        using (var huge = new Font("Segoe UI Semibold", 30f)) using (var mid = new Font("Segoe UI Semibold", 13f)) using (var small = new Font("Segoe UI", 10f))
        using (var txt = new SolidBrush(U.TXT)) using (var dim = new SolidBrush(U.DIM)) using (var acc = new SolidBrush(Color.FromArgb(170, 150, 255)))
        {
            g.DrawString(U.L("Fareyi bu pencerenin üstünde hızlı hızlı daire çizer gibi oynat.", "Move the mouse fast in circles over this window."), small, dim, pad, pad - U.Px(6));
            string res = bestSnap > 0 ? bestSnap + " Hz" : "— Hz";
            g.DrawString(res, huge, txt, pad, pad + U.Px(16));
            string ms = bestSnap > 0 ? U.L("Rapor aralığı (fare gecikmesi): ", "Report interval (mouse latency): ") + (1000.0 / bestSnap).ToString(bestSnap >= 1000 ? "0.00" : "0.0", U.IC) + " ms" : U.L("Ölçüm bekleniyor…", "Waiting for movement…");
            g.DrawString(ms, mid, acc, pad, pad + U.Px(74));
            g.DrawString(U.L("Şu an: ", "Now: ") + (live > 0 ? Math.Round(live).ToString() + " Hz" : "—") + U.L("     En yüksek ölçüm: ", "     Highest measured: ") + (best > 0 ? Math.Round(best).ToString() + " Hz" : "—"), small, dim, pad, pad + U.Px(102));

            // grafik
            g.DrawString(U.L("Bu pencere öndeyken Windows ölçümü kısıtlamaz. Sonuç köşedeki panele kaydedilir.", "While this window is in front Windows doesn't throttle the measurement. The result is saved to the overlay."),
                small, dim, new RectangleF(pad, pad + U.Px(124), W - pad * 2, U.Px(40)));
            float gy = pad + U.Px(178);
            var gr = new RectangleF(pad, gy, W - pad * 2, ClientSize.Height - U.Px(52) - gy - pad);
            if (gr.Height > U.Px(40))
            {
                using (var p = U.Round(gr, U.Px(8))) using (var br = new SolidBrush(U.PANEL)) g.FillPath(br, p);
                double top = 250; foreach (int s in new[] { 250, 500, 1000, 2000, 4000, 8000 }) { top = s; if (s >= best * 1.05) break; }
                using (var pen = new Pen(Color.FromArgb(40, 40, 54)) { DashStyle = DashStyle.Dash })
                    for (int i = 1; i <= 3; i++)
                    {
                        float yy = gr.Bottom - gr.Height * i / 4f;
                        g.DrawLine(pen, gr.X + U.Px(6), yy, gr.Right - U.Px(6), yy);
                        g.DrawString(((int)(top * i / 4)).ToString(), small, dim, gr.X + U.Px(6), yy - U.Px(18));
                    }
                if (graph.Count > 1)
                {
                    var pts = new PointF[graph.Count];
                    for (int i = 0; i < graph.Count; i++)
                        pts[i] = new PointF(gr.Right - (graph.Count - 1 - i) * gr.Width / 179f, gr.Bottom - (float)(Math.Min(graph[i], top) / top) * (gr.Height - U.Px(4)) - U.Px(2));
                    using (var pen = new Pen(U.ACC, 2f * U.S) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts);
                }
            }
        }
    }
}

class DpiForm : ToolForm
{
    readonly NumericUpDown cm = new NumericUpDown(), manual = new NumericUpDown();
    readonly Button go = new Button(), saveMeasured = new Button(), saveManual = new Button();
    readonly Label live = new Label(), result = new Label(), cur = new Label();
    double measured;

    public DpiForm()
    {
        Text = U.L("MouseHUD: DPI ölç", "MouseHUD: Measure DPI");
        ClientSize = new Size(U.Px(540), U.Px(580)); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(U.Px(20)), AutoScroll = true };
        int tw = U.Px(470);
        Func<string, Font, Color, Label> lbl = (t, f, c) => new Label { Text = t, Font = f, ForeColor = c, AutoSize = true, MaximumSize = new Size(tw, 0), Margin = new Padding(0, 0, 0, U.Px(8)) };
        var head = new Font("Segoe UI Semibold", 12f); var body = new Font("Segoe UI", 10f);

        cur.Font = body; cur.ForeColor = U.DIM; cur.AutoSize = true; cur.Margin = new Padding(0, 0, 0, U.Px(12));
        flow.Controls.Add(cur);
        flow.Controls.Add(lbl(U.L("Ölçerek bul", "Measure it"), head, U.TXT));
        flow.Controls.Add(lbl(U.L("1. Masaya bir cetvel koy (yoksa kredi kartının uzun kenarı: 8.56 cm).\n2. Başla'ya bas, fareyi masada düz bir çizgide tam bu kadar kaydır.\n3. Bitince Enter'a bas. (İmleç ekranın kenarına dayansa da sorun değil.)",
            "1. Put a ruler on the desk (or use a credit card's long edge: 8.56 cm).\n2. Press Start, then slide the mouse exactly this far in a straight line.\n3. Press Enter when done. (It's fine if the cursor hits the screen edge.)"), body, U.DIM));
        var r1 = Row();
        cm.DecimalPlaces = 2; cm.Minimum = 2; cm.Maximum = 60; cm.Value = 10; cm.Increment = 0.5m; Dark(cm);
        r1.Controls.Add(cm); r1.Controls.Add(Unit(lbl("cm", body, U.DIM)));
        go.Text = U.L("Başla", "Start"); U.DarkButton(go); go.Click += (s, e) => Toggle(); r1.Controls.Add(go);
        flow.Controls.Add(r1);
        live.Font = body; live.ForeColor = Color.FromArgb(170, 150, 255); live.AutoSize = true; flow.Controls.Add(live);
        var r2 = Row();
        result.Font = new Font("Segoe UI Semibold", 16f); result.ForeColor = U.TXT; result.AutoSize = true; result.Text = "—";
        saveMeasured.Text = U.L("Bunu kullan", "Use this"); U.DarkButton(saveMeasured); saveMeasured.Enabled = false;
        saveMeasured.Click += (s, e) => { Cfg.Dpi = U.Snap(measured, U.DpiStd, 0.04); Cfg.Save(); ShowCurrent(); };
        r2.Controls.Add(result); r2.Controls.Add(saveMeasured);
        flow.Controls.Add(r2);

        flow.Controls.Add(lbl(U.L("Ya da biliyorsan yaz", "Or type it if you know it"), head, U.TXT));
        var r3 = Row();
        manual.Minimum = 50; manual.Maximum = 50000; manual.Increment = 50; manual.Value = Cfg.Dpi > 0 ? (decimal)Math.Round(Cfg.Dpi) : 800; Dark(manual);
        saveManual.Text = U.L("Kaydet", "Save"); U.DarkButton(saveManual);
        saveManual.Click += (s, e) => { Cfg.Dpi = (double)manual.Value; Cfg.Save(); ShowCurrent(); };
        r3.Controls.Add(manual); r3.Controls.Add(Unit(lbl("DPI", body, U.DIM))); r3.Controls.Add(saveManual);
        flow.Controls.Add(r3);
        Controls.Add(flow);

        timer.Tick += (s, e) => { if (Input.Cal) live.Text = U.L("Sayılan: ", "Counted: ") + ((int)Math.Sqrt(Input.CalX * Input.CalX + Input.CalY * Input.CalY)) + U.L("  (Enter = bitti)", "  (Enter = done)"); };
        timer.Start();
        KeyDown += (s, e) => { if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && Input.Cal) { Toggle(); e.Handled = e.SuppressKeyPress = true; } };
        FormClosed += (s, e) => Input.Cal = false;
        ShowCurrent();
    }
    static Label Unit(Label l) { l.Margin = new Padding(0, U.Px(6), U.Px(10), 0); return l; }
    static FlowLayoutPanel Row() { return new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 0, 0, U.Px(10)) }; }
    static void Dark(NumericUpDown n) { n.BackColor = U.ITEM; n.ForeColor = U.TXT; n.BorderStyle = BorderStyle.FixedSingle; n.Width = U.Px(90); n.Font = new Font("Segoe UI", 11f); n.Margin = new Padding(0, U.Px(3), U.Px(6), 0); }
    void ShowCurrent() { cur.Text = U.L("Kayıtlı DPI: ", "Saved DPI: ") + (Cfg.Dpi > 0 ? ((int)Math.Round(Cfg.Dpi)).ToString() : U.L("yok", "none")); }

    void Toggle()
    {
        if (!Input.Cal)
        {
            Input.CalX = Input.CalY = 0; Input.Cal = true;
            go.Text = U.L("Bitti", "Done"); live.Text = U.L("Şimdi fareyi kaydır…", "Now slide the mouse…"); saveMeasured.Enabled = false; result.Text = "…";
            Activate();
        }
        else
        {
            Input.Cal = false; go.Text = U.L("Tekrar", "Again");
            double counts = Math.Sqrt(Input.CalX * Input.CalX + Input.CalY * Input.CalY);
            measured = counts / ((double)cm.Value / 2.54);
            if (counts < 50) { result.Text = U.L("Hareket yok, tekrar dene", "No movement, try again"); return; }
            int snap = U.Snap(measured, U.DpiStd, 0.04);
            result.Text = "≈ " + Math.Round(measured) + " DPI" + (snap != (int)Math.Round(measured) ? U.L("  (muhtemelen ", "  (probably ") + snap + ")" : "");
            saveMeasured.Enabled = true;
        }
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        bool created;
        using (var mx = new Mutex(true, "MouseHUD_tek_kopya", out created))
        {
            if (!created) return;
            U.InitDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Cfg.Load();
            Application.Run(new Hud());
        }
    }
}
