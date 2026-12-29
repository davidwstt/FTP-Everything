// FTP Everything - servidor FTP para puxar arquivos grandes do PC (PS5, Switch e
// outros aparelhos). Feito para 20-100+ GB: leitura com antecipação, retomada (REST)
// em qualquer ponto, keepalive para notar quedas, ABOR durante o envio, vários envios
// ao mesmo tempo, e um registro de cada envio.
// Por Davidwstt - https://www.youtube.com/@Davidwstt - GPL-3.0
// C# 5 / .NET Framework 4.x.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FtpEverything
{
    enum Lv { Info, Ok, Aviso, Erro }

    static class Log
    {
        static readonly object Lock = new object();
        public static event Action<Lv, string> Line;
        public static string Dir;   // pasta dos logs; null = só na tela

        public static void W(Lv lv, string msg)
        {
            string tag = lv == Lv.Erro ? "ERRO " : lv == Lv.Aviso ? "AVISO" : lv == Lv.Ok ? "OK   " : "INFO ";
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + tag + "  " + msg;
            lock (Lock)
            {
                if (Dir != null)
                    try
                    {
                        Directory.CreateDirectory(Dir);
                        File.AppendAllText(Path.Combine(Dir, DateTime.Now.ToString("yyyy-MM-dd") + ".log"), line + "\r\n", Encoding.UTF8);
                    }
                    catch { }
            }
            var h = Line;
            if (h != null) h(lv, line);
        }
    }

    static class Fmt
    {
        public static string Bytes(double b)
        {
            if (b < 0) b = 0;
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (b >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
            return b.ToString(i >= 3 ? "0.00" : "0.0") + " " + u[i];
        }
        public static string Dur(TimeSpan t)
        {
            return t.TotalHours >= 1 ? ((int)t.TotalHours) + "h" + t.Minutes.ToString("00") + "m"
                                     : t.Minutes + "m" + t.Seconds.ToString("00") + "s";
        }
        public static string Pct(long a, long b) { return (b > 0 ? 100.0 * a / b : 100).ToString("0.0") + "%"; }
    }

    // um envio (RETR) ou recebimento (STOR)
    class Transfer
    {
        public string Client, Name, VPath;
        public long Size, Start, Done;      // Done = bytes passados nesta conexão
        public double Speed;
        public DateTime Began = DateTime.Now, Ended;
        public string State = "enviando";   // enviando, ok, caiu, cancelado
        public bool Upload;
        public FileProgress File;
        public bool Again;
        public volatile bool ClientClosed;  // o aparelho fechou a conexão (não foi a rede)
        public DateTime LastProgress = DateTime.Now;
        public long Position { get { return Start + Done; } }
    }

    // quanto de um arquivo já saiu do PC, sem contar o mesmo pedaço duas vezes
    class FileProgress
    {
        public string Name, VPath;
        public long Size, Moved;
        public double Speed;
        public int Open;
        public bool Started, Complete, Quiet;
        public DateTime Began, Last, Finished;
        readonly List<long[]> parts = new List<long[]>();   // trechos [de, até), em ordem

        public long Covered { get { long n = 0; foreach (var p in parts) n += p[1] - p[0]; return n; } }
        public string Text { get { return L.F("{0} de {1} ({2})", Fmt.Bytes(Covered), Fmt.Bytes(Size), Fmt.Pct(Covered, Size)); } }
        public bool Has(long a, long b) { return parts.Any(p => p[0] <= a && p[1] >= Math.Min(b, Size)); }
        public void Reset() { parts.Clear(); Started = Complete = Quiet = false; }
        public void Add(long a, long b)
        {
            if (b <= a) return;
            int i = 0;
            while (i < parts.Count && parts[i][1] < a) i++;
            while (i < parts.Count && parts[i][0] <= b)
            {
                a = Math.Min(a, parts[i][0]); b = Math.Max(b, parts[i][1]); parts.RemoveAt(i);
            }
            parts.Insert(i, new[] { a, b });
        }
    }

    class FtpServer
    {
        public string Root;
        public bool AllowWrite;
        public int Port;
        TcpListener listener;
        volatile bool stopping;
        public event Action<string> Alert;
        int sessions;
        public int Sessions { get { return sessions; } }

        public void Start()
        {
            listener = new TcpListener(IPAddress.Any, Port);
            listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, true);
            listener.Start(64);
            new Thread(AcceptLoop) { IsBackground = true, Name = "ftp-accept" }.Start();
        }

        public void Stop()
        {
            stopping = true;
            try { listener.Stop(); } catch { }
        }

        void AcceptLoop()
        {
            while (!stopping)
            {
                Socket s;
                try { s = listener.AcceptSocket(); }
                catch { if (stopping) return; Thread.Sleep(200); continue; }
                var sess = new Session(this, s);
                new Thread(sess.Run) { IsBackground = true, Name = "ftp-session" }.Start();
            }
        }

        internal void SessionCount(int d) { Interlocked.Add(ref sessions, d); }

        internal void Fire(string m) { var a = Alert; if (a != null) a(m); }

        // Progresso por ARQUIVO, contando cada byte uma vez só. O aparelho abre o mesmo
        // arquivo várias vezes e em pontos diferentes (lê o final primeiro), então a
        // posição de uma conexão não diz quanto já passou.
        public const long StartBytes = 64L << 20;   // abaixo disso é só consulta (lista de jogos)
        public const int QuietSecs = 30;
        public readonly Dictionary<string, FileProgress> Files = new Dictionary<string, FileProgress>(StringComparer.OrdinalIgnoreCase);
        Timer watch;
        DateTime lastPeek = DateTime.MinValue;
        readonly HashSet<string> peeked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long peekBytes;

        internal void Began(Transfer t)
        {
            if (t.Upload) { Log.W(Lv.Info, L.F("{0} começou a gravar {1}", t.Client, t.Name)); return; }
            lock (Files)
            {
                FileProgress f;
                if (!Files.TryGetValue(t.VPath, out f) || f.Size != t.Size)
                    Files[t.VPath] = f = new FileProgress { Name = t.Name, VPath = t.VPath, Size = t.Size };
                f.Open++; f.Last = DateTime.Now;
                t.File = f;
                t.Again = t.Start == 0 && f.Has(0, StartBytes);
                if (watch == null) watch = new Timer(_ => Watch(), null, 1000, 1000);
            }
        }

        // um bloco saiu do PC
        internal void Sent(Transfer t, long from, long to)
        {
            lock (Files)
            {
                var f = t.File;
                f.Last = DateTime.Now;
                if (t.Again && t.Done >= StartBytes)
                {
                    // o aparelho está puxando de novo desde o começo: a conta recomeça
                    t.Again = false;
                    if (!f.Complete) Log.W(Lv.Aviso, L.F("O aparelho recomeçou {0} do ZERO (já tinham ido {1}).", f.Name, Fmt.Bytes(f.Covered)));
                    f.Reset(); f.Add(0, from);
                }
                f.Add(from, to);
                f.Moved += to - from;
                if (!f.Started && f.Covered >= Math.Min(StartBytes, f.Size) && f.Size >= (16L << 20))
                {
                    f.Started = true; f.Began = DateTime.Now;
                    Log.W(Lv.Info, L.F("CÓPIA COMEÇOU: {0} ({1})", f.Name, Fmt.Bytes(f.Size)));
                }
                if (f.Quiet) { f.Quiet = false; Log.W(Lv.Ok, L.F("O aparelho voltou a puxar {0}, já foram {1}.", f.Name, f.Text)); }
            }
        }

        internal void Ended(Transfer t, string why)
        {
            t.Ended = DateTime.Now;
            if (t.Upload)
            {
                Log.W(t.State == "ok" ? Lv.Ok : Lv.Erro, t.State == "ok" ? L.F("GRAVADO: {0} ({1})", t.Name, Fmt.Bytes(t.Position)) : L.F("GRAVAÇÃO PAROU: {0} ({1}): {2}", t.Name, Fmt.Bytes(t.Position), why));
                return;
            }
            lock (Files)
            {
                var f = t.File;
                f.Open--; f.Last = DateTime.Now;
                if (!f.Started) { peeked.Add(f.VPath); peekBytes += t.Done; lastPeek = DateTime.Now; }
                if (f.Started && !f.Complete && f.Covered >= f.Size)
                {
                    f.Complete = true; f.Finished = DateTime.Now;
                    Log.W(Lv.Ok, L.F("SAIU INTEIRO DO PC: {0} ({1}) em {2}. Confira no aparelho se terminou.", f.Name, Fmt.Bytes(f.Size), Fmt.Dur(f.Finished - f.Began)));
                }
                if (t.State == "caiu" && !t.ClientClosed)
                {
                    Log.W(Lv.Erro, L.F("A REDE CAIU: {0}, já tinham ido {1}: {2}.", f.Name, f.Text, why));
                    if (f.Started) Fire(L.F("A rede caiu: {0}", f.Name));
                }
            }
        }

        void Watch()
        {
            try
            {
                lock (Files)
                {
                    foreach (var f in Files.Values)
                    {
                        f.Speed = f.Speed * 0.6 + 0.4 * f.Moved; f.Moved = 0;
                        if (f.Speed < 1024) f.Speed = 0;
                        if (f.Started && !f.Complete && !f.Quiet && (DateTime.Now - f.Last).TotalSeconds >= QuietSecs)
                        {
                            f.Quiet = true;
                            Log.W(Lv.Erro, L.F("A CÓPIA PAROU: {0}, foram {1}. O aparelho não pede mais nada há {2} s.", f.Name, f.Text, QuietSecs));
                            Fire(L.F("A cópia parou: {0} em {1}", f.Name, Fmt.Pct(f.Covered, f.Size)));
                        }
                    }
                    if (peeked.RemoveWhere(v => Files[v].Started) > 0 && peeked.Count == 0) peekBytes = 0;
                    if (peeked.Count > 0 && (DateTime.Now - lastPeek).TotalSeconds >= 4)
                    {
                        Log.W(Lv.Info, L.F("O aparelho só consultou {0} (leu {1}). Nenhuma cópia começou.", peeked.Count == 1 ? Files[peeked.First()].Name : L.F("{0} arquivos", peeked.Count), Fmt.Bytes(peekBytes)));
                        peeked.Clear(); peekBytes = 0;
                    }
                }
            }
            catch (Exception ex) { Log.W(Lv.Aviso, "Vigia: " + ex.Message); }
        }

        // ---------------------------------------------------- caminhos
        internal string ToLocal(string cwd, string arg, out string vpath)
        {
            string p = string.IsNullOrEmpty(arg) ? cwd : (arg.StartsWith("/") ? arg : cwd.TrimEnd('/') + "/" + arg);
            var parts = new List<string>();
            foreach (var x in p.Replace('\\', '/').Split('/'))
            {
                if (x == "" || x == ".") continue;
                if (x == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); continue; }
                if (x.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { vpath = null; return null; }
                parts.Add(x);
            }
            vpath = "/" + string.Join("/", parts);
            string root = Path.GetFullPath(Root).TrimEnd('\\');
            string local = parts.Count == 0 ? root : Path.GetFullPath(Path.Combine(root, string.Join("\\", parts)));
            if (!(local + "\\").StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) { vpath = null; return null; }
            return local;
        }
    }

    class Session
    {
        readonly FtpServer srv;
        readonly Socket ctl;
        readonly NetworkStream ns;
        readonly object wlock = new object();
        readonly string client;
        string cwd = "/";
        long rest;
        long until = -1;         // RANG: fim do pedaço pedido (não incluído); -1 = até o fim do arquivo
        Socket pasv;
        IPEndPoint active;
        string renameFrom;
        Thread xfer;
        volatile bool abort;
        volatile bool gone;      // a conexão de comandos acabou (não foi um ABOR)
        volatile Socket data;
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        const int Block = 4 << 20;

        public Session(FtpServer s, Socket c)
        {
            srv = s; ctl = c;
            ns = new NetworkStream(c, true);
            var ep = c.RemoteEndPoint as IPEndPoint;
            client = ep == null ? "?" : (ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address).ToString();
        }

        static void KeepAlive(Socket s)
        {
            try
            {
                s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                // liga keepalive: primeiro teste depois de 20 s parado, depois a cada 5 s
                byte[] v = new byte[12];
                BitConverter.GetBytes(1).CopyTo(v, 0);
                BitConverter.GetBytes(20000).CopyTo(v, 4);
                BitConverter.GetBytes(5000).CopyTo(v, 8);
                s.IOControl(IOControlCode.KeepAliveValues, v, null);
            }
            catch { }
        }

        void Reply(string s)
        {
            byte[] b = Utf8.GetBytes(s + "\r\n");
            lock (wlock) ns.Write(b, 0, b.Length);
        }

        string ReadLine()
        {
            var buf = new List<byte>(256);
            while (true)
            {
                int c = ns.ReadByte();
                if (c < 0) return buf.Count > 0 ? Utf8.GetString(buf.ToArray()) : null;
                if (c == '\n') break;
                if (c != '\r') buf.Add((byte)c);
                if (buf.Count > 8192) throw new IOException("linha grande demais");
            }
            return Utf8.GetString(buf.ToArray());
        }

        public void Run()
        {
            srv.SessionCount(1);
            try
            {
                ctl.NoDelay = true;
                KeepAlive(ctl);
                ctl.ReceiveTimeout = 0;
                Reply("220 FTP Everything pronto");
                while (true)
                {
                    // sem envio rodando: 15 min parado fecha a sessão
                    ctl.ReceiveTimeout = (xfer != null && xfer.IsAlive) ? 0 : 15 * 60 * 1000;
                    string line;
                    try { line = ReadLine(); } catch (IOException) { break; }
                    if (line == null) break;
                    int sp = line.IndexOf(' ');
                    string cmd = (sp < 0 ? line : line.Substring(0, sp)).ToUpperInvariant();
                    string arg = sp < 0 ? "" : line.Substring(sp + 1);
                    if (!Handle(cmd, arg)) break;
                }
            }
            catch (Exception) { }
            finally
            {
                gone = true; abort = true;
                CloseData();
                if (xfer != null) xfer.Join(5000);
                try { if (pasv != null) pasv.Close(); } catch { }
                try { ctl.Close(); } catch { }
                srv.SessionCount(-1);
            }
        }

        bool Busy { get { return xfer != null && xfer.IsAlive; } }

        bool Handle(string cmd, string arg)
        {
            string vp, local;
            switch (cmd)
            {
                case "USER": Reply("331 Qualquer senha serve"); return true;
                case "PASS": Reply("230 Entrou"); return true;
                case "ACCT": Reply("230 Ok"); return true;
                case "SYST": Reply("215 UNIX Type: L8"); return true;
                case "FEAT":
                    Reply("211-Recursos:"); Reply(" UTF8"); Reply(" SIZE"); Reply(" MDTM"); Reply(" REST STREAM"); Reply(" RANG STREAM");
                    Reply(" MLST type*;size*;modify*;"); Reply(" EPSV"); Reply(" PASV"); Reply(" TVFS"); Reply("211 Fim");
                    return true;
                case "OPTS": Reply("200 Ok"); return true;
                case "NOOP": Reply("200 Ok"); return true;
                case "HELP": Reply("214 Ok"); return true;
                case "ALLO": Reply("202 Não precisa"); return true;
                case "MODE": Reply(arg.Trim().ToUpperInvariant() == "S" ? "200 Ok" : "504 Só modo S"); return true;
                case "STRU": Reply(arg.Trim().ToUpperInvariant() == "F" ? "200 Ok" : "504 Só F"); return true;
                case "TYPE": Reply("200 Tipo " + arg); return true;
                case "PWD": case "XPWD": Reply("257 \"" + cwd.Replace("\"", "\"\"") + "\""); return true;
                case "CWD": case "XCWD":
                    local = srv.ToLocal(cwd, arg, out vp);
                    if (local != null && Directory.Exists(local)) { cwd = vp; Reply("250 Ok"); } else Reply("550 Pasta não existe");
                    return true;
                case "CDUP": case "XCUP":
                    local = srv.ToLocal(cwd, "..", out vp); cwd = vp ?? "/"; Reply("250 Ok"); return true;
                case "REST":
                    long r;
                    if (long.TryParse(arg.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out r)) { rest = r; until = -1; Reply("350 Continua de " + r); }
                    else Reply("501 Número inválido");
                    return true;
                case "RANG":                             // só um pedaço: RANG primeiro-byte último-byte
                {
                    var g = arg.Trim().Split(' '); long r1, r2;
                    if (g.Length == 2 && long.TryParse(g[0], NumberStyles.None, CultureInfo.InvariantCulture, out r1) && long.TryParse(g[1], NumberStyles.None, CultureInfo.InvariantCulture, out r2) && r2 >= r1 && r2 < long.MaxValue)
                    { rest = r1; until = r2 + 1; Reply("350 Pedaço de " + r1 + " a " + r2); }
                    else { rest = 0; until = -1; Reply("501 Pedaço inválido"); }
                    return true;
                }
                case "PASV": return Pasv(false);
                case "EPSV": return Pasv(true);
                case "PORT": return Port(arg);
                case "EPRT": return Eprt(arg);
                case "SIZE":
                    local = srv.ToLocal(cwd, arg, out vp);
                    if (local != null && File.Exists(local)) Reply("213 " + new FileInfo(local).Length); else Reply("550 Arquivo não existe");
                    return true;
                case "MDTM":
                    local = srv.ToLocal(cwd, arg, out vp);
                    if (local != null && File.Exists(local)) Reply("213 " + File.GetLastWriteTimeUtc(local).ToString("yyyyMMddHHmmss")); else Reply("550 Arquivo não existe");
                    return true;
                case "MLST":
                    local = srv.ToLocal(cwd, arg, out vp);
                    if (local == null || (!File.Exists(local) && !Directory.Exists(local))) { Reply("550 Não existe"); return true; }
                    Reply("250-Ok"); Reply(" " + Facts(local, vp)); Reply("250 Fim");
                    return true;
                case "LIST": case "NLST": case "MLSD":
                    if (Busy) { Reply("425 Já tem um envio nesta conexão"); return true; }
                    StartListing(cmd, arg); return true;
                case "RETR":
                    if (Busy) { Reply("425 Já tem um envio nesta conexão"); return true; }
                    StartRetr(arg); return true;
                case "STOR": case "APPE":
                    if (!srv.AllowWrite) { Reply("550 Somente leitura (ligue 'Permitir gravar' no programa)"); rest = 0; return true; }
                    if (Busy) { Reply("425 Já tem um envio nesta conexão"); return true; }
                    StartStor(arg, cmd == "APPE"); return true;
                case "DELE": case "RMD": case "XRMD": case "MKD": case "XMKD": case "RNFR": case "RNTO":
                    return WriteCmd(cmd, arg);
                case "ABOR":
                    if (Busy)
                    {
                        abort = true; CloseData(); xfer.Join(10000);
                        Reply("226 Cancelado");
                    }
                    else Reply("225 Nada para cancelar");
                    return true;
                case "STAT":
                    Reply("211 " + (Busy ? "Enviando" : "Parado")); return true;
                case "QUIT":
                    if (Busy) xfer.Join();    // deixa terminar o que está passando
                    Reply("221 Tchau"); return false;
                default:
                    Reply("502 Comando não suportado"); return true;
            }
        }

        bool WriteCmd(string cmd, string arg)
        {
            if (!srv.AllowWrite) { Reply("550 Somente leitura (ligue 'Permitir gravar' no programa)"); return true; }
            string vp, local = srv.ToLocal(cwd, arg, out vp);
            if (local == null) { Reply("550 Caminho inválido"); return true; }
            try
            {
                switch (cmd)
                {
                    case "DELE": File.Delete(local); Log.W(Lv.Info, L.F("{0} apagou {1}", client, vp)); Reply("250 Apagado"); break;
                    case "RMD": case "XRMD": Directory.Delete(local, false); Reply("250 Apagada"); break;
                    case "MKD": case "XMKD": Directory.CreateDirectory(local); Reply("257 \"" + vp + "\" criada"); break;
                    case "RNFR":
                        if (File.Exists(local) || Directory.Exists(local)) { renameFrom = local; Reply("350 Ok, mande RNTO"); } else Reply("550 Não existe");
                        break;
                    case "RNTO":
                        if (renameFrom == null) { Reply("503 Mande RNFR antes"); break; }
                        if (Directory.Exists(renameFrom)) Directory.Move(renameFrom, local); else File.Move(renameFrom, local);
                        renameFrom = null; Reply("250 Renomeado"); break;
                }
            }
            catch (Exception ex) { Reply("550 " + ex.Message.Replace("\r", " ").Replace("\n", " ")); }
            return true;
        }

        // ---------------------------------------------------- conexão de dados
        bool Pasv(bool ext)
        {
            try { if (pasv != null) pasv.Close(); } catch { }
            active = null;
            var lep = (IPEndPoint)ctl.LocalEndPoint;
            IPAddress ip = lep.Address.IsIPv4MappedToIPv6 ? lep.Address.MapToIPv4() : lep.Address;
            pasv = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            pasv.Bind(new IPEndPoint(ip, 0));
            pasv.Listen(4);
            int port = ((IPEndPoint)pasv.LocalEndPoint).Port;
            if (ext) Reply("229 Modo passivo estendido (|||" + port + "|)");
            else
            {
                var b = ip.GetAddressBytes();
                Reply("227 Modo passivo (" + b[0] + "," + b[1] + "," + b[2] + "," + b[3] + "," + (port >> 8) + "," + (port & 255) + ")");
            }
            return true;
        }

        bool Port(string arg)
        {
            var p = arg.Split(',');
            if (p.Length != 6) { Reply("501 PORT inválido"); return true; }
            try
            {
                var ip = IPAddress.Parse(p[0] + "." + p[1] + "." + p[2] + "." + p[3]);
                active = new IPEndPoint(ip, int.Parse(p[4]) * 256 + int.Parse(p[5]));
                try { if (pasv != null) pasv.Close(); } catch { }
                pasv = null;
                Reply("200 Ok");
            }
            catch { Reply("501 PORT inválido"); }
            return true;
        }

        bool Eprt(string arg)
        {
            try
            {
                char d = arg[0];
                var p = arg.Split(d);
                active = new IPEndPoint(IPAddress.Parse(p[2]), int.Parse(p[3]));
                try { if (pasv != null) pasv.Close(); } catch { }
                pasv = null;
                Reply("200 Ok");
            }
            catch { Reply("501 EPRT inválido"); }
            return true;
        }

        Socket OpenData()
        {
            Socket s;
            if (pasv != null)
            {
                var l = pasv; pasv = null;
                if (!l.Poll(20 * 1000 * 1000, SelectMode.SelectRead)) { l.Close(); throw new IOException(L.T("o aparelho não abriu a conexão de dados")); }
                s = l.Accept(); l.Close();
            }
            else if (active != null)
            {
                s = new Socket(active.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                var ar = s.BeginConnect(active, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(20000)) { s.Close(); throw new IOException(L.T("não conectou no aparelho (modo ativo)")); }
                s.EndConnect(ar);
            }
            else throw new IOException("mande PASV ou PORT antes");
            s.NoDelay = true;
            s.SendTimeout = 600000; s.ReceiveTimeout = 600000;   // 10 min: o aparelho pode pausar para gravar ou instalar
            KeepAlive(s);
            data = s;
            return s;
        }

        void CloseData()
        {
            var d = data; data = null;
            if (d != null) try { d.Close(); } catch { }
        }

        void Run(ThreadStart body)
        {
            abort = false;
            xfer = new Thread(body) { IsBackground = true, Name = "ftp-data" };
            xfer.Start();
        }

        // ---------------------------------------------------- listagens
        static string Facts(string local, string vp)
        {
            string name = vp == "/" ? "/" : vp.Substring(vp.LastIndexOf('/') + 1);
            if (Directory.Exists(local))
                return "type=dir;modify=" + Directory.GetLastWriteTimeUtc(local).ToString("yyyyMMddHHmmss") + "; " + name;
            var fi = new FileInfo(local);
            return "type=file;size=" + fi.Length + ";modify=" + fi.LastWriteTimeUtc.ToString("yyyyMMddHHmmss") + "; " + name;
        }

        static string LsLine(FileSystemInfo i)
        {
            bool dir = (i.Attributes & FileAttributes.Directory) != 0;
            long size = dir ? 0 : ((FileInfo)i).Length;
            DateTime t = i.LastWriteTime;
            string date = (DateTime.Now - t).TotalDays > 180 ? t.ToString("MMM dd  yyyy", CultureInfo.InvariantCulture) : t.ToString("MMM dd HH:mm", CultureInfo.InvariantCulture);
            return (dir ? "drwxr-xr-x" : "-rw-r--r--") + " 1 pc pc " + size.ToString().PadLeft(14) + " " + date + " " + i.Name;
        }

        void StartListing(string cmd, string arg)
        {
            // tira opções tipo "-la"
            string a = arg.Trim();
            while (a.StartsWith("-")) { int s = a.IndexOf(' '); a = s < 0 ? "" : a.Substring(s + 1).Trim(); }
            string vp, local = srv.ToLocal(cwd, a, out vp);
            if (local == null || (!Directory.Exists(local) && !File.Exists(local))) { Reply("550 Não existe"); return; }
            Reply("150 Mandando a lista");
            Run(() =>
            {
                try
                {
                    var sb = new StringBuilder();
                    IEnumerable<FileSystemInfo> items = Directory.Exists(local)
                        ? new DirectoryInfo(local).EnumerateFileSystemInfos().Where(i => (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                        : new FileSystemInfo[] { new FileInfo(local) };
                    foreach (var i in items)
                    {
                        if (cmd == "NLST") sb.Append(i.Name);
                        else if (cmd == "MLSD") sb.Append(Facts(i.FullName, vp.TrimEnd('/') + "/" + i.Name));
                        else sb.Append(LsLine(i));
                        sb.Append("\r\n");
                    }
                    using (var s = OpenData())
                    {
                        byte[] b = Utf8.GetBytes(sb.ToString());
                        s.Send(b);
                        s.Shutdown(SocketShutdown.Send);
                    }
                    data = null;
                    Reply("226 Lista enviada");
                }
                catch (Exception ex) { data = null; try { Reply("426 " + Clean(ex.Message)); } catch { } }
            });
        }

        static string Clean(string m) { return (m ?? "").Replace("\r", " ").Replace("\n", " "); }

        // ---------------------------------------------------- envio (o aparelho puxa)
        void StartRetr(string arg)
        {
            long off = rest, stop = until; rest = 0; until = -1;
            string vp, local = srv.ToLocal(cwd, arg, out vp);
            if (local == null || !File.Exists(local)) { Reply("550 Arquivo não existe"); return; }
            FileStream fs;
            try { fs = new FileStream(local, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan | FileOptions.Asynchronous); }
            catch (Exception ex) { Reply("550 Não consegui abrir: " + Clean(ex.Message)); return; }
            long size = fs.Length;
            if (off > size) { fs.Close(); Reply("554 REST depois do fim do arquivo"); return; }
            if (stop < 0 || stop > size) stop = size;
            var t = new Transfer { Client = client, Name = Path.GetFileName(local), VPath = vp, Size = size, Start = off };
            Reply("150 Abrindo conexão de dados para " + t.Name + " (" + (stop - off) + " bytes)");
            Run(() =>
            {
                string why = null;
                Socket s = null;
                try
                {
                    s = OpenData();
                    srv.Began(t);
                    fs.Seek(off, SeekOrigin.Begin);
                    byte[] a = new byte[Block], b = new byte[Block];
                    long left = stop - off;
                    int n = left > 0 ? fs.Read(a, 0, (int)Math.Min(Block, left)) : 0;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    double lastT = 0; long lastB = 0;
                    while (n > 0)
                    {
                        if (abort) throw new OperationCanceledException();
                        left -= n;
                        Task<int> next = left > 0 ? fs.ReadAsync(b, 0, (int)Math.Min(Block, left)) : null;
                        int sent = 0;
                        while (sent < n) sent += s.Send(a, sent, n - sent, SocketFlags.None);
                        t.Done += n; t.LastProgress = DateTime.Now;
                        srv.Sent(t, t.Position - n, t.Position);
                        double now = sw.Elapsed.TotalSeconds;
                        if (now - lastT >= 0.5) { t.Speed = t.Speed * 0.5 + 0.5 * (t.Done - lastB) / (now - lastT); lastT = now; lastB = t.Done; }
                        n = next == null ? 0 : next.Result;
                        if (next != null && n == 0) throw new IOException(L.T("o arquivo no PC terminou antes do esperado"));
                        var tmp = a; a = b; b = tmp;
                    }
                    s.Shutdown(SocketShutdown.Send);
                    s.Close(); data = null;
                    t.State = "ok"; t.Speed = 0;
                    Reply("226 Enviado");
                }
                catch (Exception ex)
                {
                    t.Speed = 0;
                    if (gone) { t.State = "caiu"; t.ClientClosed = true; why = L.T("o aparelho fechou a conexão"); }
                    else if (abort || ex is OperationCanceledException) { t.State = "cancelado"; why = L.T("cancelado pelo aparelho"); }
                    else if (t.Done == 0 && s == null) { t.State = "cancelado"; why = Clean(ex.Message); }
                    else
                    {
                        var se = ex as SocketException;
                        t.ClientClosed = se != null && se.SocketErrorCode == SocketError.ConnectionReset;
                        t.State = "caiu"; why = Explain(ex);
                    }
                    CloseData();
                    try { Reply("426 Conexão de dados fechada: " + why); } catch { }
                }
                finally
                {
                    fs.Close();
                    if (s != null) srv.Ended(t, why);
                }
            });
        }

        static string Explain(Exception ex)
        {
            var se = ex as SocketException ?? (ex.InnerException as SocketException);
            if (se == null && ex is AggregateException) se = ex.InnerException as SocketException;
            if (se != null)
            {
                switch (se.SocketErrorCode)
                {
                    case SocketError.TimedOut: return L.T("o aparelho ficou 10 minutos sem receber nada");
                    case SocketError.ConnectionReset: return L.T("o aparelho fechou a conexão");
                    case SocketError.ConnectionAborted: return L.T("a conexão foi cortada (rede caiu ou o aparelho sumiu)");
                    case SocketError.HostUnreachable: case SocketError.NetworkUnreachable: case SocketError.NetworkDown: return L.T("a rede caiu");
                }
                return se.SocketErrorCode + ": " + Clean(se.Message);
            }
            return Clean(ex.Message);
        }

        // ---------------------------------------------------- recebimento (o aparelho grava aqui)
        void StartStor(string arg, bool append)
        {
            long off = rest; rest = 0;
            string vp, local = srv.ToLocal(cwd, arg, out vp);
            if (local == null) { Reply("553 Caminho inválido"); return; }
            FileStream fs;
            try
            {
                fs = new FileStream(local, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read, 1 << 20);
                if (append) off = fs.Length;
                else if (off == 0) fs.SetLength(0);
                fs.Seek(off, SeekOrigin.Begin);
            }
            catch (Exception ex) { Reply("550 Não consegui gravar: " + Clean(ex.Message)); return; }
            var t = new Transfer { Client = client, Name = Path.GetFileName(local), VPath = vp, Start = off, Upload = true };
            Reply("150 Pode mandar");
            Run(() =>
            {
                string why = null; Socket s = null;
                try
                {
                    s = OpenData();
                    srv.Began(t);
                    byte[] buf = new byte[1 << 20];
                    int n;
                    while ((n = s.Receive(buf)) > 0) { if (abort) throw new OperationCanceledException(); fs.Write(buf, 0, n); t.Done += n; }
                    fs.Flush(true);
                    s.Close(); data = null;
                    t.Size = t.Position; t.State = "ok";
                    Reply("226 Gravado");
                }
                catch (Exception ex)
                {
                    t.Size = t.Position;
                    t.State = abort ? "cancelado" : "caiu"; why = abort ? L.T("cancelado") : Explain(ex);
                    CloseData();
                    try { Reply("426 " + why); } catch { }
                }
                finally { fs.Close(); if (s != null) srv.Ended(t, why); }
            });
        }
    }
}
