//------------------------------------------------------------------------------
// qc-price-app.cs - Quadrillion Carrots sell-price patcher (WinForms GUI)
//
// Build it with the C# compiler that ships with every Windows - nothing to
// install. Double-click "Build Patcher Exe.bat" (same folder), or run:
//
//   %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo
//     /target:winexe /out:"Quadrillion Carrots Patcher.exe"
//     /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll
//     qc-price-app.cs
//
// Plain C# 5 on purpose (the in-box compiler is not Roslyn). Keep it that
// way: no string interpolation, no ?. operator, no expression bodies.
//
// How the patch works (two sites in GameAssembly.dll, verified Dec 2026 build):
//   1. Base price (WorldService ctor, file offset 5492555): the constructor
//      stores a float constant 0.25 - we replace it with 0.25 * scale.
//   2. Upgrade hook (CarrotPriceUpgrade.OnApply, file offset 4451152): on
//      startup the upgrade framework writes its price into the game state
//      (this used to overwrite site 1). We replace a redundant 59-byte
//      class-init block with: movd eax,xmm6; add eax,(k shl 23); movd xmm6,eax
//      - which multiplies any price it writes by scale (2^k).
// All patch bytes are generated from k; a .bak backup is created on the first
// patch and never overwritten.
//------------------------------------------------------------------------------

using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

static class Native
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
}

static class Patcher
{
    public const int ExpectedSize = 59939328;
    public const long CtorOffset  = 5492555;   // movss [rdi+0x1AC], 0.25f
    public const long ApplyOffset = 4451152;   // 59-byte class-init block

    public static readonly byte[] CtorOriginal = new byte[] { 0x00, 0x00, 0x80, 0x3E }; // 0.25f

    public static readonly byte[] ApplyOriginal = new byte[] {
        0x48, 0x8B, 0x05, 0x99, 0xF6, 0xED, 0x02, 0x80, 0x3D, 0xF0,
        0x7F, 0x17, 0x03, 0x00, 0x75, 0x1A, 0x48, 0x8D, 0x0D, 0x89,
        0xF6, 0xED, 0x02, 0xE8, 0x34, 0x49, 0xEE, 0xFF, 0x48, 0x8B,
        0x05, 0x7D, 0xF6, 0xED, 0x02, 0xC6, 0x05, 0xD4, 0x7F, 0x17,
        0x03, 0x01, 0x83, 0xB8, 0xDC, 0x00, 0x00, 0x00, 0x00, 0x75,
        0x0F, 0x48, 0x8B, 0xC8, 0xE8, 0x85, 0x4F, 0xEE, 0xFF,
    };

    // Structure shared by every scale patch at the apply site:
    // 8x NOP, movd eax,xmm6, add eax,imm32, movd xmm6,eax, 38x NOP.
    private static readonly byte[] ApplyPrefix = new byte[] {
        0x90, 0x90, 0x90, 0x90, 0x90, 0x90, 0x90, 0x90,
        0x66, 0x0F, 0x7E, 0xF0, 0x05,
    };
    private static readonly byte[] ApplySuffix = new byte[] { 0x66, 0x0F, 0x6E, 0xF0 };

    public static bool BytesEqual(byte[] all, long offset, byte[] pattern)
    {
        if (all.Length < offset + pattern.Length) return false;
        for (int i = 0; i < pattern.Length; i++)
        {
            if (all[offset + i] != pattern[i]) return false;
        }
        return true;
    }

    // Returns k (scale = 2^k) installed at the ctor site, or -1.
    public static int GetCtorScale(byte[] all)
    {
        byte[] f = new byte[4];
        Array.Copy(all, CtorOffset, f, 0, 4);
        float v = BitConverter.ToSingle(f, 0);
        if (v <= 0f) return -1;
        double k = Math.Log(v / 0.25, 2);
        int r = (int)Math.Round(k);
        if (Math.Abs(k - r) >= 0.0001) return -1;
        if (r < 0 || r > 12) return -1;
        return r;
    }

    // Returns k installed at the apply site, or -1 if the site is not ours.
    public static int GetApplyScale(byte[] all)
    {
        if (!BytesEqual(all, ApplyOffset, ApplyPrefix)) return -1;
        if (!BytesEqual(all, ApplyOffset + 17, ApplySuffix)) return -1;
        for (int i = 21; i < 59; i++)
        {
            if (all[ApplyOffset + i] != 0x90) return -1;
        }
        int imm = BitConverter.ToInt32(all, (int)ApplyOffset + 13);
        if (imm <= 0 || (imm % 0x00800000) != 0 || imm > (12 << 23)) return -1;
        return imm / 0x00800000;
    }

    // Float constant 0.25 * 2^k, little-endian (4 bytes).
    public static byte[] ScaleCtorBytes(int k)
    {
        return BitConverter.GetBytes((float)(0.25 * Math.Pow(2.0, k)));
    }

    // Full 59-byte replacement for the apply site at scale 2^k.
    public static byte[] ScaleApplyBytes(int k)
    {
        byte[] b = new byte[59];
        for (int i = 0; i < 8; i++) b[i] = 0x90;
        int p = 8;
        b[p++] = 0x66; b[p++] = 0x0F; b[p++] = 0x7E; b[p++] = 0xF0; b[p++] = 0x05; // movd eax,xmm6 ; add eax,imm32
        int imm = k << 23;
        foreach (byte ib in BitConverter.GetBytes(imm)) b[p++] = ib;
        b[p++] = 0x66; b[p++] = 0x0F; b[p++] = 0x6E; b[p++] = 0xF0; // movd xmm6,eax
        while (p < 59) b[p++] = 0x90;
        return b;
    }

    public static bool GameRunning(string dll)
    {
        try
        {
            Stream s = File.Open(dll, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            s.Dispose();
            return false;
        }
        catch { return true; }
    }
}

class MainForm : Form
{
    private readonly string _dll;
    private readonly string _bak;

    private Label _lblCurrent;
    private Label _lblSites;
    private Label _lblDll;
    private Label _lblBackup;
    private Label _lblGame;
    private ComboBox _combo;
    private Button _btnApply;
    private Button _btnUndo;
    private Button _btnRefresh;
    private Label _lblMsg;
    private Label _lblHint;

    public MainForm()
    {
        string dir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
        if (string.IsNullOrEmpty(dir)) dir = Environment.CurrentDirectory;
        _dll = Path.Combine(dir, "GameAssembly.dll");
        _bak = _dll + ".bak";

        Text = "Quadrillion Carrots - Price Patcher";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(470, 500);
        Font = new Font("Segoe UI", 9F);

        try
        {
            using (System.IO.Stream icoStream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("carrot.ico"))
            {
                if (icoStream != null) Icon = new Icon(icoStream);
            }
        }
        catch { }
        if (Icon == null)
        {
            string icoPath = Path.Combine(dir, "carrot.ico");
            if (File.Exists(icoPath))
            {
                try { Icon = new Icon(icoPath); } catch { }
            }
        }

        Label lblTitle = new Label();
        lblTitle.Text = "Quadrillion Carrots";
        lblTitle.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
        lblTitle.ForeColor = Color.FromArgb(232, 93, 4);
        lblTitle.Location = new Point(14, 12);
        lblTitle.AutoSize = true;
        Controls.Add(lblTitle);

        Label lblSub = new Label();
        lblSub.Text = "Sell-price patcher - pick how much every carrot sale pays";
        lblSub.ForeColor = Color.FromArgb(102, 102, 102);
        lblSub.Location = new Point(14, 40);
        lblSub.AutoSize = true;
        Controls.Add(lblSub);

        GroupBox gbState = new GroupBox();
        gbState.Text = " Current state ";
        gbState.Location = new Point(10, 66);
        gbState.Size = new Size(450, 148);
        Controls.Add(gbState);

        _lblCurrent = MkLabel(gbState, new Point(10, 24), new Font("Segoe UI", 11F, FontStyle.Bold));
        _lblSites   = MkLabel(gbState, new Point(10, 52), null);
        _lblDll     = MkLabel(gbState, new Point(10, 72), null);
        _lblBackup  = MkLabel(gbState, new Point(10, 92), null);
        _lblGame    = MkLabel(gbState, new Point(10, 112), null);

        GroupBox gbScale = new GroupBox();
        gbScale.Text = " Choose a scale ";
        gbScale.Location = new Point(10, 222);
        gbScale.Size = new Size(450, 104);
        Controls.Add(gbScale);

        _combo = new ComboBox();
        _combo.DropDownStyle = ComboBoxStyle.DropDownList;
        _combo.Font = new Font("Segoe UI", 11F);
        _combo.Location = new Point(10, 26);
        _combo.Size = new Size(120, 26);
        _combo.Items.AddRange(new object[] { "x2", "x4", "x8", "x16", "x32", "x64", "x128" });
        gbScale.Controls.Add(_combo);

        Label lblExplain = new Label();
        lblExplain.Text = "Every carrot sale is multiplied by this. The in-game price upgrade keeps working - each of its levels also pays x this scale.";
        lblExplain.ForeColor = Color.FromArgb(102, 102, 102);
        lblExplain.Location = new Point(10, 60);
        lblExplain.MaximumSize = new Size(430, 0);
        lblExplain.AutoSize = true;
        gbScale.Controls.Add(lblExplain);

        _btnApply = new Button();
        _btnApply.Text = "Apply";
        _btnApply.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _btnApply.BackColor = Color.FromArgb(46, 125, 50);
        _btnApply.ForeColor = Color.White;
        _btnApply.FlatStyle = FlatStyle.Flat;
        _btnApply.Location = new Point(10, 340);
        _btnApply.Size = new Size(110, 34);
        _btnApply.Click += new EventHandler(OnApply);
        Controls.Add(_btnApply);

        _btnUndo = new Button();
        _btnUndo.Text = "Undo (restore original)";
        _btnUndo.Location = new Point(126, 340);
        _btnUndo.Size = new Size(170, 34);
        _btnUndo.Click += new EventHandler(OnUndo);
        Controls.Add(_btnUndo);

        _btnRefresh = new Button();
        _btnRefresh.Text = "Refresh";
        _btnRefresh.Location = new Point(302, 340);
        _btnRefresh.Size = new Size(110, 34);
        _btnRefresh.Click += new EventHandler(OnRefresh);
        Controls.Add(_btnRefresh);

        _lblMsg = new Label();
        _lblMsg.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _lblMsg.Location = new Point(10, 388);
        _lblMsg.MaximumSize = new Size(450, 0);
        _lblMsg.AutoSize = true;
        Controls.Add(_lblMsg);

        _lblHint = new Label();
        _lblHint.ForeColor = Color.FromArgb(85, 85, 85);
        _lblHint.Location = new Point(10, 416);
        _lblHint.MaximumSize = new Size(450, 0);
        _lblHint.AutoSize = true;
        Controls.Add(_lblHint);

        Label lblFooter = new Label();
        lblFooter.Text = "Keep this tool in the game folder. Close the game before clicking Apply or Undo. Undo restores the original GameAssembly.dll from the .bak backup.";
        lblFooter.ForeColor = Color.FromArgb(153, 153, 153);
        lblFooter.Font = new Font("Segoe UI", 8F);
        lblFooter.Location = new Point(10, 448);
        lblFooter.MaximumSize = new Size(450, 0);
        lblFooter.AutoSize = true;
        Controls.Add(lblFooter);

        UpdateStatus();
    }

    private static Label MkLabel(Control parent, Point loc, Font font)
    {
        Label l = new Label();
        l.Location = loc;
        l.AutoSize = true;
        l.MaximumSize = new Size(430, 0);
        if (font != null) l.Font = font;
        parent.Controls.Add(l);
        return l;
    }

    private void Msg(string text, Color color)
    {
        _lblMsg.Text = text;
        _lblMsg.ForeColor = color;
    }

    private void UpdateStatus()
    {
        if (!File.Exists(_dll))
        {
            _lblCurrent.Text = "GameAssembly.dll not found";
            _lblCurrent.ForeColor = Color.Red;
            _lblSites.Text = "Put this tool in the game folder (next to Quadrillion_Carrots.exe).";
            _lblDll.Text = "";
            _lblBackup.Text = "";
            _lblGame.Text = "";
            _lblHint.Text = "";
            _btnApply.Enabled = false;
            _btnUndo.Enabled = false;
            return;
        }

        byte[] bytes = File.ReadAllBytes(_dll);
        bool sizeOk = (bytes.Length == Patcher.ExpectedSize);

        int ctorK = -1, applyK = -1;
        if (!Patcher.BytesEqual(bytes, Patcher.CtorOffset, Patcher.CtorOriginal)) ctorK = Patcher.GetCtorScale(bytes);
        if (!Patcher.BytesEqual(bytes, Patcher.ApplyOffset, Patcher.ApplyOriginal)) applyK = Patcher.GetApplyScale(bytes);

        if (ctorK >= 0 && ctorK == applyK)
        {
            double scale = Math.Pow(2.0, ctorK);
            _lblCurrent.Text = string.Format("Current scale: x{0}  (base price {1:0.00} per carrot)", scale, 0.25 * scale);
            _lblCurrent.ForeColor = Color.Green;
            _lblHint.Text = string.Format("Example: 5 carrots sell for {0:0.00}.", 1.25 * scale);
            if (ctorK >= 1 && ctorK <= 7) _combo.SelectedIndex = ctorK - 1;
        }
        else if (ctorK < 0 && applyK < 0)
        {
            _lblCurrent.Text = "Current scale: none (original game)";
            _lblCurrent.ForeColor = Color.Orange;
            _lblHint.Text = "Example: 5 carrots sell for 1.25.";
        }
        else
        {
            _lblCurrent.Text = "Current scale: inconsistent sites";
            _lblCurrent.ForeColor = Color.Red;
            _lblHint.Text = "Click Apply to fix both sites.";
        }

        _lblSites.Text = string.Format("Patch sites: base price {0}, upgrade hook {1}",
            ctorK < 0 ? "unpatched" : string.Format("x{0}", Math.Pow(2.0, ctorK)),
            applyK < 0 ? "unpatched" : string.Format("x{0}", Math.Pow(2.0, applyK)));

        if (sizeOk)
        {
            _lblDll.Text = "GameAssembly.dll: matches verified build";
            _lblDll.ForeColor = Color.FromArgb(68, 68, 68);
        }
        else
        {
            _lblDll.Text = string.Format("GameAssembly.dll: UNEXPECTED SIZE ({0:N0} bytes) - game updated, do not patch", bytes.Length);
            _lblDll.ForeColor = Color.Red;
        }

        _lblBackup.Text = File.Exists(_bak)
            ? "Backup: present (original kept)"
            : "Backup: none yet (created on first patch)";

        if (Patcher.GameRunning(_dll))
        {
            _lblGame.Text = "Game is RUNNING - close it before patching";
            _lblGame.ForeColor = Color.Red;
            _btnApply.Enabled = false;
            _btnUndo.Enabled = false;
        }
        else
        {
            _lblGame.Text = "Game: closed";
            _lblGame.ForeColor = Color.Green;
            _btnApply.Enabled = sizeOk;
            _btnUndo.Enabled = File.Exists(_bak);
        }
    }

    // Applies scale 2^k. Returns true if bytes were written.
    private bool ApplyScale(int k)
    {
        if (Patcher.GameRunning(_dll))
            throw new Exception("GameAssembly.dll is in use - close the game first.");

        byte[] bytes = File.ReadAllBytes(_dll);
        if (bytes.Length != Patcher.ExpectedSize)
            throw new Exception(string.Format(
                "Unexpected DLL size: {0:N0} bytes (expected {1:N0}). The game updated - offsets are stale.",
                bytes.Length, Patcher.ExpectedSize));

        byte[] ctorBytes = Patcher.ScaleCtorBytes(k);
        byte[] applyBytes = Patcher.ScaleApplyBytes(k);
        bool changed = false;

        // Base price site: patch if original or a scale of ours is installed.
        if (Patcher.BytesEqual(bytes, Patcher.CtorOffset, ctorBytes)) { }
        else if (Patcher.BytesEqual(bytes, Patcher.CtorOffset, Patcher.CtorOriginal) || Patcher.GetCtorScale(bytes) >= 0)
        {
            Array.Copy(ctorBytes, 0, bytes, Patcher.CtorOffset, 4);
            changed = true;
        }
        else throw new Exception("Base price site has unknown bytes - not patching.");

        // Upgrade hook site: patch if original or a scale of ours is installed.
        if (Patcher.BytesEqual(bytes, Patcher.ApplyOffset, applyBytes)) { }
        else if (Patcher.BytesEqual(bytes, Patcher.ApplyOffset, Patcher.ApplyOriginal) || Patcher.GetApplyScale(bytes) >= 0)
        {
            Array.Copy(applyBytes, 0, bytes, Patcher.ApplyOffset, 59);
            changed = true;
        }
        else throw new Exception("Upgrade hook site has unknown bytes - not patching.");

        if (!changed) return false;

        if (!File.Exists(_bak)) File.Copy(_dll, _bak); // pristine backup, created once
        File.WriteAllBytes(_dll, bytes);
        return true;
    }

    private void OnApply(object sender, EventArgs e)
    {
        int k = _combo.SelectedIndex + 1; // x2 -> 1 ... x128 -> 7
        if (k < 1)
        {
            Msg("Pick a scale first.", Color.Red);
            return;
        }
        double scale = Math.Pow(2.0, k);
        Cursor = Cursors.WaitCursor;
        try
        {
            bool changed = ApplyScale(k);
            if (changed)
                Msg(string.Format("Done: scale x{0:0} installed. Start the game and sell 5 carrots for {1:0.00}.", scale, 1.25 * scale), Color.Green);
            else
                Msg(string.Format("Nothing to do - x{0:0} is already installed.", scale), Color.Black);
        }
        catch (Exception ex)
        {
            Msg("Error: " + ex.Message, Color.Red);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
        UpdateStatus();
    }

    private void OnUndo(object sender, EventArgs e)
    {
        if (!File.Exists(_bak))
        {
            Msg("No backup found (.bak missing).", Color.Red);
            return;
        }
        if (Patcher.GameRunning(_dll))
        {
            Msg("GameAssembly.dll is in use - close the game first.", Color.Red);
            return;
        }
        try
        {
            File.Copy(_bak, _dll, true);
            Msg("Original GameAssembly.dll restored - the game is unpatched.", Color.Green);
        }
        catch (Exception ex)
        {
            Msg("Error: " + ex.Message, Color.Red);
        }
        UpdateStatus();
    }

    private void OnRefresh(object sender, EventArgs e)
    {
        UpdateStatus();
        Msg("Refreshed.", Color.Gray);
    }
}
