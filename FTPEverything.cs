// FTP Everything - janela do servidor. Abre, liga o servidor e mostra em letras
// grandes o endereço para colocar no aparelho (PS5, Switch e outros).
// Por Davidwstt - https://www.youtube.com/@Davidwstt - GPL-3.0

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("FTP Everything")]
[assembly: AssemblyProduct("FTP Everything")]
[assembly: AssemblyCompany("Davidwstt")]
[assembly: AssemblyCopyright("Davidwstt - youtube.com/@Davidwstt - GPL-3.0")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace FtpEverything
{
    class Config
    {
        public string Folder = "";
        public int Port = 2121;
        public bool AllowWrite = false;
        public bool Hide = false;  // olhinho: esconde o endereço na janela
        public string Lang = "";   // vazio = o idioma do Windows

        public static string Dir
        {
            get
            {
                string e = Environment.GetEnvironmentVariable("FTPEVERYTHING_DIR");
                return !string.IsNullOrEmpty(e) ? e : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FTPEverything");
            }
        }
        static string F { get { return Path.Combine(Dir, "config.txt"); } }

        public static Config Load()
        {
            string file = F;
            // quem usava a versão antiga (PS5 FTP) não precisa escolher a pasta de novo
            if (!File.Exists(file)) file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PS5FTP", "config.txt");
            if (!File.Exists(file)) return null;
            var c = new Config();
            foreach (var line in File.ReadAllLines(file, Encoding.UTF8))
            {
                int i = line.IndexOf('='); if (i <= 0) continue;
                string k = line.Substring(0, i), v = line.Substring(i + 1);
                if (k == "folder") c.Folder = v;
                else if (k == "port") int.TryParse(v, out c.Port);
                else if (k == "write") c.AllowWrite = v == "1";
                else if (k == "hide") c.Hide = v == "1";
                else if (k == "lang") { c.Lang = v; int n = Array.IndexOf(L.Codes, v); if (n >= 0) L.Now = n; }
            }
            return c.Folder == "" ? null : c;
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(F, new[] { "folder=" + Folder, "port=" + Port, "write=" + (AllowWrite ? "1" : "0"), "hide=" + (Hide ? "1" : "0"), "lang=" + Lang }, Encoding.UTF8);
        }
    }

    static class Net
    {
        // IPs do PC na rede de casa (placas ligadas com roteador)
        public static List<KeyValuePair<string, string>> LocalIPv4()
        {
            var l = new List<KeyValuePair<string, string>>();
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var p = n.GetIPProperties();
                    if (p.GatewayAddresses.Count == 0) continue;
                    foreach (var u in p.UnicastAddresses)
                        if (u.Address.AddressFamily == AddressFamily.InterNetwork)
                            l.Add(new KeyValuePair<string, string>(u.Address.ToString(),
                                (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : L.T("cabo")) + ", " + (n.Speed / 1000000) + " Mbps"));
                }
            }
            catch { }
            return l;
        }

        public static void Firewall(string exe)
        {
            try
            {
                Run("netsh", "advfirewall firewall delete rule name=\"FTP Everything\"");
                int code = Run("netsh", "advfirewall firewall add rule name=\"FTP Everything\" dir=in action=allow enable=yes profile=any remoteip=localsubnet program=\"" + exe + "\"");
                if (code == 0) Log.W(Lv.Ok, L.T("Firewall do Windows liberado para o aparelho (só a rede de casa)."));
                else Log.W(Lv.Aviso, L.F("Não consegui liberar o firewall (código {0}). Se o aparelho não conectar, aceite o aviso do Windows.", code));
            }
            catch (Exception ex) { Log.W(Lv.Aviso, "Firewall: " + ex.Message); }
        }

        static int Run(string f, string a)
        {
            var psi = new ProcessStartInfo(f, a) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd(); p.WaitForExit(); return p.ExitCode; }
        }
    }

    class MainForm : Form
    {
        readonly Config cfg;
        FtpServer srv;
        Label lblStatus, lblIp, lblPort, lblFolder, lblSpeed, lblOtherIps;
        Panel statusPanel, credit;
        ListView lv;
        TextBox txtLog;
        CheckBox chkWrite;
        Button eye;
        NotifyIcon tray;
        System.Windows.Forms.Timer timer;
        DateTime lastAlert = DateTime.MinValue;
        readonly List<Action> texts = new List<Action>();   // o que muda quando troca o idioma

        Label Lab(string pt, Label l) { l.Text = Tr(pt, x => l.Text = x); return l; }
        void Col(string pt, int w) { var c = lv.Columns.Add(L.T(pt), w); texts.Add(() => c.Text = L.T(pt)); }
        string Tr(string pt, Action<string> set) { texts.Add(() => set(L.T(pt))); return L.T(pt); }

        // ---- olhinho: na janela, endereços, porta e pasta viram asteriscos. O arquivo de log não muda.
        readonly List<string> rawLog = new List<string>();

        string Mask(string line)
        {
            if (!cfg.Hide) return line;
            line = Regex.Replace(line, @"[A-Za-z]:\\.*?(?= ===|$)|\\\\.*?(?= ===|$)", "********");
            line = Regex.Replace(line, @"\b\d{1,3}(\.\d{1,3}){3}(:\d+)?\b", "********");
            return Regex.Replace(line, @"(?<![\d.,:])" + cfg.Port + @"(?![\d,:])", "****");
        }

        void ShowLog()
        {
            txtLog.Text = string.Join("\r\n", rawLog.Select(Mask)) + "\r\n";
            txtLog.SelectionStart = txtLog.TextLength; txtLog.ScrollToCaret();
        }

        void ToggleHide() { cfg.Hide = !cfg.Hide; cfg.Save(); eye.Invalidate(); ShowAddress(); ShowLog(); }

        void PaintEye(object o, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float w = eye.Width, h = eye.Height, cy = h / 2;
            using (var pen = new Pen(Color.FromArgb(0, 90, 200), h / 14))
            using (var b = new SolidBrush(pen.Color))
            {
                g.DrawClosedCurve(pen, new[] { new PointF(w * .18f, cy), new PointF(w * .5f, h * .28f), new PointF(w * .82f, cy), new PointF(w * .5f, h * .72f) });
                g.FillEllipse(b, w / 2 - h * .11f, cy - h * .11f, h * .22f, h * .22f);
                if (cfg.Hide) g.DrawLine(pen, w * .24f, h * .82f, w * .76f, h * .18f);
            }
        }

        void SetLanguage(int i)
        {
            if (i < 0 || i == L.Now) return;
            L.Now = i; cfg.Lang = L.Codes[i]; cfg.Save();
            foreach (var a in texts) a();
            credit.Invalidate(); ShowAddress();
        }

        public MainForm(Config c)
        {
            cfg = c;
            Text = "FTP Everything";
            Font = new Font("Segoe UI", 10f);
            Width = 960; Height = 760; MinimumSize = new Size(760, 600);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode = AutoScaleMode.Dpi;

            statusPanel = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.FromArgb(90, 90, 90) };
            lblStatus = new Label { Dock = DockStyle.Fill, ForeColor = Color.White, Font = new Font("Segoe UI", 14f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0), Text = L.T("Ligando...") };
            statusPanel.Controls.Add(lblStatus);

            // ---- o cartão grande com o endereço
            var langs = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130, Dock = DockStyle.Right, Font = new Font("Segoe UI", 11f) };
            langs.Items.AddRange(L.Names); langs.SelectedIndex = L.Now;
            langs.SelectedIndexChanged += (s, e) => SetLanguage(langs.SelectedIndex);
            var langBox = new Panel { Dock = DockStyle.Right, Width = 142, Padding = new Padding(0, 10, 12, 0) };
            langBox.Controls.Add(langs); statusPanel.Controls.Add(langBox);

            var card = new Panel { Dock = DockStyle.Top, Height = 285, BackColor = Color.FromArgb(235, 244, 255), Padding = new Padding(20, 12, 20, 8) };
            Label title = null, where = null; Button bFolder = null, bLogs = null;
            title = new Label { Dock = DockStyle.Top, Height = 40, Text = Tr("Digite isto no aparelho:", x => title.Text = x), Font = new Font("Segoe UI", 16f, FontStyle.Bold), ForeColor = Color.FromArgb(20, 60, 120) };
            where = new Label { Dock = DockStyle.Top, Height = 26, Text = Tr("PS5: Minion > Files > Network servers > adicionar > FTP        Switch: app Ponte", x => where.Text = x), Font = new Font("Segoe UI", 11f), ForeColor = Color.FromArgb(60, 60, 60) };
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, Height = 180, ColumnCount = 2, RowCount = 4 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Font big = new Font("Segoe UI", 22f, FontStyle.Bold), lab = new Font("Segoe UI", 14f);
            lblIp = new Label { AutoSize = true, Font = big, ForeColor = Color.FromArgb(0, 90, 200) };
            lblPort = new Label { AutoSize = true, Font = big, ForeColor = Color.FromArgb(0, 90, 200) };
            grid.Controls.Add(Lab("Endereço:", new Label { AutoSize = true, Font = lab, Margin = new Padding(3, 10, 3, 0) }), 0, 0);
            eye = new Button { Width = 52, Height = 40, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Margin = new Padding(10, 2, 0, 0) };
            eye.FlatAppearance.BorderColor = Color.FromArgb(170, 200, 240);
            eye.Paint += PaintEye; eye.Click += (s, e) => ToggleHide();
            var tip = new ToolTip();
            tip.SetToolTip(eye, Tr("Mostrar ou esconder o endereço", x => tip.SetToolTip(eye, x)));
            var ipRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            ipRow.Controls.Add(lblIp); ipRow.Controls.Add(eye); grid.Controls.Add(ipRow, 1, 0);
            grid.Controls.Add(Lab("Porta:", new Label { AutoSize = true, Font = lab, Margin = new Padding(3, 10, 3, 0) }), 0, 1); grid.Controls.Add(lblPort, 1, 1);
            grid.Controls.Add(Lab("Usuário:", new Label { AutoSize = true, Font = lab, Margin = new Padding(3, 4, 3, 0) }), 0, 2);
            grid.Controls.Add(Lab("deixe em branco", new Label { AutoSize = true, Font = lab, ForeColor = Color.DimGray, Margin = new Padding(3, 4, 3, 0) }), 1, 2);
            grid.Controls.Add(Lab("Senha:", new Label { AutoSize = true, Font = lab, Margin = new Padding(3, 4, 3, 0) }), 0, 3);
            grid.Controls.Add(Lab("deixe em branco", new Label { AutoSize = true, Font = lab, ForeColor = Color.DimGray, Margin = new Padding(3, 4, 3, 0) }), 1, 3);
            lblOtherIps = new Label { Dock = DockStyle.Top, Height = 22, ForeColor = Color.DimGray };
            card.Controls.Add(lblOtherIps); card.Controls.Add(grid); card.Controls.Add(where); card.Controls.Add(title);

            // ---- pasta e botões
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(10, 6, 0, 0) };
            lblFolder = new Label { AutoSize = true, Margin = new Padding(3, 8, 12, 0) };
            bFolder = new Button { Text = Tr("Trocar pasta", x => bFolder.Text = x), Width = 140, Height = 32 };
            bLogs = new Button { Text = Tr("Abrir logs", x => bLogs.Text = x), Width = 110, Height = 32 };
            chkWrite = new CheckBox { Text = Tr("Permitir o aparelho gravar/apagar aqui", x => chkWrite.Text = x), AutoSize = true, Checked = cfg.AllowWrite, Margin = new Padding(12, 8, 0, 0) };
            bar.Controls.AddRange(new Control[] { lblFolder, bFolder, bLogs, chkWrite });
            bFolder.Click += (s, e) => ChangeFolder();
            bLogs.Click += (s, e) => { Directory.CreateDirectory(Log.Dir); Process.Start("explorer.exe", Log.Dir); };
            chkWrite.CheckedChanged += (s, e) => { cfg.AllowWrite = chkWrite.Checked; cfg.Save(); if (srv != null) srv.AllowWrite = cfg.AllowWrite; };

            // ---- crédito: o canal do autor
            credit = new Panel { Dock = DockStyle.Bottom, Height = 46, BackColor = Color.FromArgb(20, 20, 20), Cursor = Cursors.Hand };
            credit.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float k = credit.Height / 46f;
                using (var red = new SolidBrush(Color.Red)) g.FillRectangle(red, 14 * k, 10 * k, 38 * k, 26 * k);
                g.FillPolygon(Brushes.White, new[] { new PointF(28 * k, 16 * k), new PointF(28 * k, 30 * k), new PointF(40 * k, 23 * k) });
                using (var f1 = new Font("Segoe UI", 13f, FontStyle.Bold)) using (var f2 = new Font("Segoe UI", 10f))
                {
                    g.DrawString("@Davidwstt", f1, Brushes.White, 60 * k, 9 * k);
                    float x = 60 * k + g.MeasureString("@Davidwstt", f1).Width + 12 * k;
                    using (var c2 = new SolidBrush(Color.FromArgb(255, 110, 110))) g.DrawString(L.T("Se inscreva no canal!") + "    youtube.com/@Davidwstt", f2, c2, x, 13 * k);
                }
            };
            credit.Click += (s, e) => { try { Process.Start("https://www.youtube.com/@Davidwstt"); } catch { } };

            lblSpeed = new Label { Dock = DockStyle.Top, Height = 28, Padding = new Padding(12, 5, 0, 0), Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };

            lv = new ListView { Dock = DockStyle.Top, Height = 140, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            Col("Arquivo", 330); Col("Tamanho", 95); Col("Já foi", 150);
            Col("Velocidade", 100); Col("Tempo", 75); Col("Estado", 140);

            txtLog = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9.5f), BackColor = Color.White };

            Controls.Add(txtLog); Controls.Add(lv); Controls.Add(lblSpeed); Controls.Add(bar); Controls.Add(card); Controls.Add(statusPanel); Controls.Add(credit);

            tray = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath), Text = "FTP Everything", Visible = true };
            // minimizar deixa a janela na barra de tarefas, como qualquer programa (nunca some)
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) BringUp(); };
            var tm = new ContextMenuStrip();
            var tOpen = tm.Items.Add(L.T("Abrir"), null, (s, e) => BringUp());
            var tClose = tm.Items.Add(L.T("Fechar"), null, (s, e) => { BringUp(); Close(); });
            texts.Add(() => { tOpen.Text = L.T("Abrir"); tClose.Text = L.T("Fechar"); });
            tray.ContextMenuStrip = tm;

            Log.Line += OnLog;
            timer = new System.Windows.Forms.Timer { Interval = 500 };
            timer.Tick += (s, e) => Tick();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                string f = Path.Combine(Log.Dir, DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                if (File.Exists(f))
                {
                    var lines = File.ReadAllLines(f, Encoding.UTF8);
                    rawLog.AddRange(lines.Skip(Math.Max(0, lines.Length - 200)));
                    ShowLog();
                }
            }
            catch { }
            Log.W(Lv.Info, L.F("=== Programa aberto. Pasta: {0} ===", cfg.Folder));
            foreach (var ip in Net.LocalIPv4())
            {
                Log.W(Lv.Info, L.F("Rede do PC: {0} ({1})", ip.Key, ip.Value));
                if (ip.Value.StartsWith("Wi-Fi")) Log.W(Lv.Aviso, L.T("O PC está no Wi-Fi. Para arquivos grandes, cabo é bem mais estável."));
            }
            NetworkChange.NetworkAvailabilityChanged += (s, ev) => Log.W(ev.IsAvailable ? Lv.Ok : Lv.Erro, ev.IsAvailable ? L.T("A rede do PC voltou.") : L.T("A REDE DO PC CAIU (cabo solto ou placa desligada)."));
            NetworkChange.NetworkAddressChanged += (s, ev) => { try { BeginInvoke(new Action(ShowAddress)); } catch { } };
            new Thread(() => Net.Firewall(Application.ExecutablePath)) { IsBackground = true }.Start();
            StartServer();
            ShowAddress();
            timer.Start();
        }

        void StartServer()
        {
            for (int p = cfg.Port; p < cfg.Port + 20; p++)
            {
                try
                {
                    srv = new FtpServer { Root = cfg.Folder, AllowWrite = cfg.AllowWrite, Port = p };
                    srv.Start();
                    if (p != cfg.Port) Log.W(Lv.Aviso, L.F("A porta {0} estava ocupada; usando {1}.", cfg.Port, p));
                    cfg.Port = p; cfg.Save();
                    srv.Alert += m => { try { BeginInvoke(new Action(() => DoAlert(m))); } catch { } };
                    Log.W(Lv.Ok, L.F("Servidor FTP ligado na porta {0}.", p));
                    return;
                }
                catch (SocketException) { srv = null; }
            }
            Log.W(Lv.Erro, L.F("Não consegui ligar o servidor (portas {0} a {1} ocupadas).", cfg.Port, cfg.Port + 19));
        }

        void ShowAddress()
        {
            var ips = Net.LocalIPv4();
            // prefere o cabo
            var best = ips.OrderBy(x => x.Value.StartsWith("Wi-Fi") ? 1 : 0).Select(x => x.Key).FirstOrDefault();
            lblIp.Text = best == null ? L.T("(sem rede)") : cfg.Hide ? "***********" : best;
            lblPort.Text = srv == null ? "-" : cfg.Hide ? "****" : srv.Port.ToString();
            lblOtherIps.Text = ips.Count > 1 && !cfg.Hide ? L.F("Outros endereços deste PC: {0}", string.Join("   ", ips.Select(x => x.Key).Where(x => x != best))) : "";
            lblFolder.Text = L.F("Pasta: {0}", cfg.Hide ? "********" : cfg.Folder);
        }

        void ChangeFolder()
        {
            string f = Program.PickFolder(cfg.Folder);
            if (f == null) return;
            cfg.Folder = f; cfg.Save();
            if (srv != null) srv.Root = f;
            Log.W(Lv.Info, L.F("Pasta trocada para: {0}", f));
            ShowAddress();
        }

        void OnLog(Lv lv, string line)
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    rawLog.Add(line);
                    if (rawLog.Count > 2000) { rawLog.RemoveRange(0, 1000); ShowLog(); }
                    else txtLog.AppendText(Mask(line) + "\r\n");
                }));
            }
            catch { }
        }

        public void BringUp()
        {
            Show(); ShowInTaskbar = true;
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        void DoAlert(string m)
        {
            statusPanel.BackColor = Color.FromArgb(190, 30, 30);
            lblStatus.Text = "⚠ " + m;
            lastAlert = DateTime.Now;
            tray.ShowBalloonTip(10000, "FTP Everything - " + L.T("Problema"), m, ToolTipIcon.Error);
            System.Media.SystemSounds.Hand.Play();
            if (!Visible) { Show(); WindowState = FormWindowState.Normal; }
        }

        void Tick()
        {
            if (srv == null) { SetStatus(Color.FromArgb(190, 30, 30), L.T("Servidor desligado (veja o log)")); return; }
            lv.BeginUpdate();
            FileProgress run = null, opened = null; string runText = null;
            lock (srv.Files)
            {
                var list = srv.Files.Values.Where(f => f.Started).OrderByDescending(f => f.Last).Take(12).ToList();
                while (lv.Items.Count > list.Count) lv.Items.RemoveAt(lv.Items.Count - 1);
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i];
                    string state = L.T(f.Complete ? "✓ saiu inteiro" : f.Quiet ? "✗ parou" : "enviando");
                    string[] cols = { f.Name, Fmt.Bytes(f.Size), Fmt.Pct(f.Covered, f.Size) + "  " + Fmt.Bytes(f.Covered),
                        f.Complete || f.Quiet ? "" : Fmt.Bytes(f.Speed) + "/s", Fmt.Dur((f.Complete ? f.Finished : f.Quiet ? f.Last : DateTime.Now) - f.Began), state };
                    ListViewItem it;
                    if (i < lv.Items.Count) it = lv.Items[i];
                    else { it = new ListViewItem(cols[0]); for (int k = 1; k < cols.Length; k++) it.SubItems.Add(""); lv.Items.Add(it); }
                    for (int k = 0; k < cols.Length; k++) if (it.SubItems[k].Text != cols[k]) it.SubItems[k].Text = cols[k];
                    Color c = f.Complete ? Color.FromArgb(220, 245, 220) : f.Quiet ? Color.FromArgb(255, 215, 200) : Color.FromArgb(215, 230, 255);
                    if (it.BackColor != c) it.BackColor = c;
                }
                run = list.FirstOrDefault(f => !f.Complete && !f.Quiet);
                if (run != null)
                {
                    runText = Fmt.Pct(run.Covered, run.Size) + "  " + Fmt.Bytes(run.Speed) + "/s  " + run.Name;
                    double left = run.Speed > 0 ? (run.Size - run.Covered) / run.Speed : 0;
                    lblSpeed.Text = L.F("Já foram {0}", run.Text) + (left > 0 && left < 360000 ? "      " + L.F("Falta: {0}", Fmt.Dur(TimeSpan.FromSeconds(left))) : "");
                }
                else lblSpeed.Text = "";
                opened = srv.Files.Values.FirstOrDefault(f => f.Open > 0 && !f.Started);
            }
            lv.EndUpdate();

            if (run != null) { SetStatus(Color.FromArgb(20, 110, 200), L.F("Enviando {0}", runText)); return; }
            if ((DateTime.Now - lastAlert).TotalSeconds < 60) return;
            if (opened != null) SetStatus(Color.FromArgb(30, 140, 60), L.T("O aparelho está só consultando. A cópia ainda não começou."));
            else if (srv.Sessions > 0) SetStatus(Color.FromArgb(30, 140, 60), L.T("Aparelho conectado. Nenhuma cópia rodando."));
            else SetStatus(Color.FromArgb(30, 140, 60), L.T("Servidor ligado. Nenhuma cópia rodando."));
        }

        public bool Sending { get { if (srv == null) return false; lock (srv.Files) return srv.Files.Values.Any(f => f.Started && !f.Complete && !f.Quiet); } }

        void SetStatus(Color c, string t)
        {
            if (statusPanel.BackColor != c) statusPanel.BackColor = c;
            if (lblStatus.Text != t) lblStatus.Text = t;
            tray.Text = t.Length > 60 ? t.Substring(0, 60) : t;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (Sending && e.CloseReason == CloseReason.UserClosing &&
                MessageBox.Show(this, L.T("O aparelho está puxando um arquivo agora.\n\nSe fechar, o envio para.\n\nFechar mesmo assim?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            { e.Cancel = true; return; }
            Log.W(Lv.Info, L.T("=== Programa fechado ==="));
            Log.Line -= OnLog;
            if (srv != null) srv.Stop();
            tray.Visible = false;
            base.OnFormClosing(e);
        }
    }

    static class Program
    {
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);

        public static string PickFolder(string start)
        {
            using (var d = new FolderBrowserDialog())
            {
                d.Description = L.T("Escolha a pasta com os arquivos para o aparelho:");
                d.ShowNewFolderButton = true;
                if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) d.SelectedPath = start;
                return d.ShowDialog() == DialogResult.OK ? d.SelectedPath : null;
            }
        }

        [STAThread]
        static void Main()
        {
            bool created;
            using (new Mutex(true, "FTPEverything_single", out created))
            {
                bool first;
                var showMe = new EventWaitHandle(false, EventResetMode.AutoReset, "FTPEverything_show", out first);
                if (!created) { showMe.Set(); return; }   // já está aberto: traz a janela para a frente
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Log.Dir = Path.Combine(Config.Dir, "logs");
                Application.ThreadException += (s, e) => Log.W(Lv.Erro, L.F("Erro interno: {0}", e.Exception));
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.W(Lv.Erro, L.F("Erro interno: {0}", e.ExceptionObject));
                SetThreadExecutionState(0x80000000 | 0x1);   // o PC não dorme enquanto o programa está aberto

                var cfg = Config.Load();
                if (cfg == null)
                {
                    MessageBox.Show(L.T("Bem-vindo!\n\nEscolha a pasta com os arquivos que você quer mandar para o aparelho.\nA escolha fica salva."), "FTP Everything", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    string f = PickFolder(null);
                    if (f == null) return;
                    cfg = new Config { Folder = f };
                    cfg.Save();
                }
                var form = new MainForm(cfg);
                form.Shown += (s, e) => new Thread(() =>
                {
                    while (true) { showMe.WaitOne(); try { form.BeginInvoke(new Action(form.BringUp)); } catch { return; } }
                }) { IsBackground = true }.Start();
                Application.Run(form);
                SetThreadExecutionState(0x80000000);
            }
        }
    }
}
