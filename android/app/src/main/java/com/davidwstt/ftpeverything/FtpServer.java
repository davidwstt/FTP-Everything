package com.davidwstt.ftpeverything;

import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.text.SimpleDateFormat;
import java.util.*;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.atomic.AtomicInteger;

/** Servidor FTP sem senha, só para a rede local. Não usa nada do Android: é testado no PC. */
public class FtpServer {
    static final int BLOCK = 1 << 20;
    static final int QUIET_MS = 20000;

    public volatile File root;
    public volatile boolean allowWrite;
    public volatile int port;
    public final AtomicInteger sessions = new AtomicInteger();
    private volatile ServerSocket listener;
    private final Set<Socket> open = Collections.newSetFromMap(new ConcurrentHashMap<Socket, Boolean>());
    private final Map<String, Progress> files = new LinkedHashMap<>();

    public FtpServer(File root, int port) { this.root = root; this.port = port; }

    /** Quanto de um arquivo já saiu, sem contar o mesmo pedaço duas vezes. */
    public static class Progress {
        public final String name;
        public long size, last = System.currentTimeMillis();
        public int active;
        public double speed;
        private long markT = last, markB;
        private final List<long[]> parts = new ArrayList<>();
        Progress(String n) { name = n; }
        public long covered() { long n = 0; for (long[] p : parts) n += p[1] - p[0]; return n; }
        public boolean done() { return covered() >= size; }
        public boolean quiet() { return !done() && System.currentTimeMillis() - last > QUIET_MS; }
        void add(long a, long b) {
            long now = System.currentTimeMillis();
            markB += b - a; last = now;
            if (now - markT >= 500) {
                double v = markB * 1000.0 / (now - markT);
                speed = speed == 0 || now - markT > 5000 ? v : speed * 0.6 + v * 0.4; markT = now; markB = 0;
            }
            int i = 0;
            while (i < parts.size() && parts.get(i)[1] < a) i++;
            while (i < parts.size() && parts.get(i)[0] <= b) { long[] p = parts.remove(i); a = Math.min(a, p[0]); b = Math.max(b, p[1]); }
            parts.add(i, new long[]{a, b});
        }
        Progress copy() {
            Progress c = new Progress(name);
            c.size = size; c.last = last; c.active = active; c.speed = speed;
            for (long[] p : parts) c.parts.add(p.clone());
            return c;
        }
    }

    /** Cópia da lista, do mais novo para o mais velho. */
    public List<Progress> progress() {
        List<Progress> l = new ArrayList<>();
        synchronized (files) { for (Progress p : files.values()) l.add(0, p.copy()); }
        return l;
    }

    private Progress begin(String vp, String name, long size, long off) {
        synchronized (files) {
            Progress p = files.remove(vp);
            if (p == null || p.size != size || (off == 0 && p.active == 0 && p.done())) p = new Progress(name);
            p.size = size; p.active++;
            files.put(vp, p);
            while (files.size() > 50) files.remove(files.keySet().iterator().next());
            return p;
        }
    }
    private void sent(Progress p, long a, long b) { synchronized (files) { p.add(a, b); } }
    private void end(Progress p) { synchronized (files) { p.active--; } }

    public void start() throws IOException {
        IOException err = null;
        for (int p = port; p < port + 20; p++) {
            ServerSocket s = new ServerSocket();
            try { s.setReuseAddress(true); s.bind(new InetSocketAddress(p), 50); }
            catch (IOException e) { err = e; s.close(); continue; }
            port = p; listener = s;
            Thread t = new Thread(() -> accept(s), "ftp-accept"); t.setDaemon(true); t.start();
            return;
        }
        throw err;
    }

    public void stop() {
        ServerSocket s = listener; listener = null;
        close(s);
        for (Socket c : open) close(c);
    }

    public boolean running() { return listener != null; }

    static void close(Closeable c) { if (c != null) try { c.close(); } catch (IOException ignored) { } }

    /** Só aceita quem está na rede local: nunca a internet, mesmo com os dados móveis ligados. */
    static boolean isLocal(InetAddress a) {
        if (a.isLoopbackAddress() || a.isLinkLocalAddress() || a.isSiteLocalAddress()) return true;
        byte[] b = a.getAddress();
        return b.length == 16 && (b[0] & 0xFE) == 0xFC;
    }

    private void accept(ServerSocket s) {
        while (listener == s) {
            try {
                Socket c = s.accept();
                if (!isLocal(c.getInetAddress()) || open.size() > 200) { close(c); continue; }
                open.add(c);
                Thread t = new Thread(new Session(c), "ftp"); t.setDaemon(true); t.start();
            } catch (IOException e) {
                if (listener != s) return;
                try { Thread.sleep(200); } catch (InterruptedException ignored) { return; }
            }
        }
    }

    /** Caminho pedido -> {caminho limpo, arquivo}; nulo se sair da pasta escolhida. */
    private Object[] resolve(String cwd, String arg) {
        String p = arg.isEmpty() ? cwd : arg.startsWith("/") ? arg : cwd + "/" + arg;
        ArrayList<String> parts = new ArrayList<>();
        for (String x : p.replace('\\', '/').split("/")) {
            if (x.isEmpty() || x.equals(".")) continue;
            if (x.equals("..")) { if (!parts.isEmpty()) parts.remove(parts.size() - 1); continue; }
            if (x.indexOf('\0') >= 0) return null;
            parts.add(x);
        }
        StringBuilder v = new StringBuilder();
        for (String x : parts) v.append('/').append(x);
        try {
            File base = root.getCanonicalFile();
            File f = parts.isEmpty() ? base : new File(base, v.substring(1));
            String c = f.getCanonicalPath(), b = base.getPath();
            if (!c.equals(b) && !c.startsWith(b.endsWith(File.separator) ? b : b + File.separator)) return null;
            return new Object[]{parts.isEmpty() ? "/" : v.toString(), f};
        } catch (IOException e) { return null; }
    }

    private class Session implements Runnable {
        final Socket ctl;
        final OutputStream out;
        final InputStream in;
        String cwd = "/";
        long rest;
        private long until = -1;   // RANG: end of the requested piece (exclusive); -1 = to the end of the file
        ServerSocket pasv;
        InetSocketAddress active;
        File renameFrom;
        Thread xfer;
        volatile boolean abort;
        volatile Socket data;

        Session(Socket c) throws IOException {
            ctl = c; out = c.getOutputStream(); in = new BufferedInputStream(c.getInputStream());
        }

        void reply(String s) throws IOException {
            byte[] b = (s + "\r\n").getBytes(StandardCharsets.UTF_8);
            synchronized (out) { out.write(b); out.flush(); }
        }

        String readLine() throws IOException {
            ByteArrayOutputStream b = new ByteArrayOutputStream();
            while (true) {
                int c;
                try { c = in.read(); }
                catch (SocketTimeoutException e) { if (busy()) continue; throw e; }
                if (c < 0) return null;
                if (c == '\n') return new String(b.toByteArray(), StandardCharsets.UTF_8);
                if (c != '\r') b.write(c);
                if (b.size() > 8192) throw new IOException();
            }
        }

        boolean busy() { return xfer != null && xfer.isAlive(); }

        @Override public void run() {
            sessions.incrementAndGet();
            try {
                ctl.setTcpNoDelay(true); ctl.setKeepAlive(true); ctl.setSoTimeout(15 * 60 * 1000);
                reply("220 FTP Everything (Android)");
                String line;
                while ((line = readLine()) != null) {
                    int sp = line.indexOf(' ');
                    String cmd = (sp < 0 ? line : line.substring(0, sp)).toUpperCase(Locale.ROOT);
                    if (!handle(cmd, sp < 0 ? "" : line.substring(sp + 1))) break;
                }
            } catch (IOException | InterruptedException | RuntimeException ignored) {
            } finally {
                abort = true; closeData(); close(pasv); close(ctl); open.remove(ctl);
                sessions.decrementAndGet();
            }
        }

        File find(String arg) { Object[] r = resolve(cwd, arg); return r == null ? null : (File) r[1]; }

        boolean handle(String cmd, String arg) throws IOException, InterruptedException {
            File f;
            switch (cmd) {
                case "USER": reply("331 Any password"); return true;
                case "PASS": case "ACCT": reply("230 Ok"); return true;
                case "SYST": reply("215 UNIX Type: L8"); return true;
                case "FEAT":
                    reply("211-Features:\r\n UTF8\r\n SIZE\r\n MDTM\r\n REST STREAM\r\n RANG STREAM\r\n MLST type*;size*;modify*;\r\n EPSV\r\n PASV\r\n TVFS\r\n211 End");
                    return true;
                case "OPTS": case "NOOP": case "TYPE": reply("200 Ok"); return true;
                case "HELP": reply("214 Ok"); return true;
                case "ALLO": reply("202 Ok"); return true;
                case "MODE": reply(arg.trim().equalsIgnoreCase("S") ? "200 Ok" : "504 Only S"); return true;
                case "STRU": reply(arg.trim().equalsIgnoreCase("F") ? "200 Ok" : "504 Only F"); return true;
                case "PWD": case "XPWD": reply("257 \"" + cwd.replace("\"", "\"\"") + "\""); return true;
                case "CWD": case "XCWD": case "CDUP": case "XCUP": {
                    Object[] r = resolve(cwd, cmd.endsWith("UP") ? ".." : arg);
                    if (r != null && ((File) r[1]).isDirectory()) { cwd = (String) r[0]; reply("250 Ok"); } else reply("550 No such folder");
                    return true;
                }
                case "REST":
                    try { rest = Long.parseLong(arg.trim()); if (rest < 0) throw new NumberFormatException(); until = -1; reply("350 Restart at " + rest); }
                    catch (NumberFormatException e) { rest = 0; reply("501 Bad number"); }
                    return true;
                case "RANG":
                    try {
                        String[] g = arg.trim().split(" "); long a = Long.parseLong(g[0]), b = Long.parseLong(g[1]);
                        if (g.length != 2 || a < 0 || b < a || b == Long.MAX_VALUE) throw new NumberFormatException();
                        rest = a; until = b + 1; reply("350 Range " + a + "-" + b);
                    } catch (RuntimeException e) { rest = 0; until = -1; reply("501 Bad range"); }
                    return true;
                case "PASV": case "EPSV": passive(cmd.equals("EPSV")); return true;
                case "PORT": case "EPRT": activeMode(cmd.equals("EPRT"), arg); return true;
                case "SIZE": f = find(arg); reply(f != null && f.isFile() ? "213 " + f.length() : "550 No such file"); return true;
                case "MDTM": f = find(arg); reply(f != null && f.isFile() ? "213 " + utc(f) : "550 No such file"); return true;
                case "MLST": {
                    Object[] r = resolve(cwd, arg);
                    if (r == null || !((File) r[1]).exists()) { reply("550 Not found"); return true; }
                    reply("250-Ok\r\n " + facts((File) r[1], (String) r[0]) + "\r\n250 End"); return true;
                }
                case "LIST": case "NLST": case "MLSD":
                    if (busy()) reply("425 Busy"); else list(cmd, arg);
                    return true;
                case "RETR": if (busy()) reply("425 Busy"); else retr(arg); return true;
                case "STOR": case "APPE":
                    if (!allowWrite) { rest = 0; reply("550 Read only"); }
                    else if (busy()) reply("425 Busy"); else stor(arg, cmd.equals("APPE"));
                    return true;
                case "DELE": case "RMD": case "XRMD": case "MKD": case "XMKD": case "RNFR": case "RNTO": write(cmd, arg); return true;
                case "ABOR":
                    if (busy()) { abort = true; closeData(); xfer.join(10000); reply("226 Cancelled"); } else reply("225 Nothing to cancel");
                    return true;
                case "STAT": reply("211 " + (busy() ? "Sending" : "Idle")); return true;
                case "QUIT": if (busy()) xfer.join(); reply("221 Bye"); return false;
                default: reply("502 Not supported"); return true;
            }
        }

        void write(String cmd, String arg) throws IOException {
            if (!allowWrite) { reply("550 Read only"); return; }
            Object[] r = resolve(cwd, arg);
            if (r == null || r[0].equals("/")) { reply("550 Bad path"); return; }
            File f = (File) r[1];
            boolean ok;
            switch (cmd) {
                case "DELE": ok = f.isFile() && f.delete(); break;
                case "RMD": case "XRMD": ok = f.isDirectory() && f.delete(); break;
                case "MKD": case "XMKD": ok = f.isDirectory() || f.mkdirs(); if (ok) { reply("257 \"" + r[0] + "\""); return; } break;
                case "RNFR": if (f.exists()) { renameFrom = f; reply("350 Send RNTO"); } else reply("550 Not found"); return;
                default: ok = renameFrom != null && !f.exists() && renameFrom.renameTo(f); renameFrom = null;
            }
            reply(ok ? "250 Ok" : "550 Failed");
        }

        void passive(boolean ext) throws IOException {
            close(pasv); active = null;
            InetAddress ip = ctl.getLocalAddress();
            if (!ext && !(ip instanceof Inet4Address)) { reply("522 Use EPSV"); return; }
            pasv = new ServerSocket(0, 4, ip);
            int p = pasv.getLocalPort();
            reply(ext ? "229 Extended passive (|||" + p + "|)"
                    : "227 Passive (" + ip.getHostAddress().replace('.', ',') + "," + (p >> 8) + "," + (p & 255) + ")");
        }

        void activeMode(boolean ext, String arg) throws IOException {
            try {
                String host; int p;
                if (ext) { String[] x = arg.split(java.util.regex.Pattern.quote(arg.substring(0, 1))); host = x[2]; p = Integer.parseInt(x[3]); }
                else { String[] x = arg.trim().split(","); host = x[0] + "." + x[1] + "." + x[2] + "." + x[3]; p = Integer.parseInt(x[4]) * 256 + Integer.parseInt(x[5]); }
                // só liga de volta para quem está conectado
                if (!host.matches("[0-9a-fA-F.:]+") || !InetAddress.getByName(host).equals(ctl.getInetAddress())) throw new IOException();
                active = new InetSocketAddress(ctl.getInetAddress(), p); close(pasv); pasv = null;
                reply("200 Ok");
            } catch (IOException | RuntimeException e) { reply("501 Bad address"); }
        }

        Socket openData() throws IOException {
            Socket s;
            if (pasv != null) {
                ServerSocket l = pasv; pasv = null;
                try {
                    l.setSoTimeout(20000);
                    s = l.accept();
                    if (!s.getInetAddress().equals(ctl.getInetAddress())) { close(s); throw new IOException("wrong address"); }
                } finally { close(l); }
            } else if (active != null) { s = new Socket(); s.connect(active, 20000); }
            else throw new IOException("send PASV or PORT first");
            s.setTcpNoDelay(true); s.setKeepAlive(true); s.setSoTimeout(600000);
            data = s;
            if (abort) { close(s); throw new IOException("cancelled"); }
            return s;
        }

        void closeData() { Socket d = data; data = null; close(d); }

        void run(Body b) {
            abort = false;
            xfer = new Thread(() -> {
                String r;
                try { b.go(); r = "226 Ok"; }
                catch (IOException | RuntimeException e) { r = "426 " + String.valueOf(e.getMessage()).replaceAll("[\r\n]", " "); }
                closeData();
                try { reply(r); } catch (IOException ignored) { }
            }, "ftp-data");
            xfer.setDaemon(true); xfer.start();
        }

        void list(String cmd, String arg) throws IOException {
            String a = arg.trim();
            while (a.startsWith("-")) { int s = a.indexOf(' '); a = s < 0 ? "" : a.substring(s + 1).trim(); }
            Object[] r = resolve(cwd, a);
            if (r == null || !((File) r[1]).exists()) { reply("550 Not found"); return; }
            File f = (File) r[1];
            reply("150 Listing");
            run(() -> {
                StringBuilder sb = new StringBuilder();
                File[] items = f.isDirectory() ? f.listFiles() : new File[]{f};
                if (items == null) throw new IOException("cannot read folder");
                Arrays.sort(items);
                for (File i : items) {
                    if (i.isHidden() || i.getName().startsWith(".")) continue;
                    if (cmd.equals("NLST")) sb.append(i.getName());
                    else if (cmd.equals("MLSD")) sb.append(facts(i, "/" + i.getName()));
                    else sb.append(ls(i));
                    sb.append("\r\n");
                }
                Socket s = openData();
                s.getOutputStream().write(sb.toString().getBytes(StandardCharsets.UTF_8));
                s.shutdownOutput();
            });
        }

        void retr(String arg) throws IOException {
            long off = rest, want = until; rest = 0; until = -1;
            Object[] r = resolve(cwd, arg);
            File f = r == null ? null : (File) r[1];
            if (f == null || !f.isFile()) { reply("550 No such file"); return; }
            RandomAccessFile in;
            try { in = new RandomAccessFile(f, "r"); } catch (IOException e) { reply("550 Cannot open"); return; }
            long size = in.length();
            if (off > size) { close(in); reply("554 REST past the end"); return; }
            long stop = want < 0 || want > size ? size : want;
            reply("150 Sending (" + (stop - off) + " bytes)");
            run(() -> {
                Progress p = null;
                try {
                    Socket s = openData();
                    OutputStream o = s.getOutputStream();
                    p = begin((String) r[0], f.getName(), size, off);
                    in.seek(off);
                    byte[] buf = new byte[BLOCK];
                    for (long pos = off; pos < stop; ) {
                        if (abort) throw new IOException("cancelled");
                        int n = in.read(buf, 0, (int) Math.min(buf.length, stop - pos));
                        if (n <= 0) throw new IOException("file ended early");
                        o.write(buf, 0, n);
                        sent(p, pos, pos + n); pos += n;
                    }
                    s.shutdownOutput();
                } finally { close(in); if (p != null) end(p); }
            });
        }

        void stor(String arg, boolean append) throws IOException {
            long at = rest; rest = 0;
            Object[] r = resolve(cwd, arg);
            if (r == null || r[0].equals("/")) { reply("553 Bad path"); return; }
            RandomAccessFile o;
            try {
                o = new RandomAccessFile((File) r[1], "rw");
                if (append) at = o.length(); else if (at == 0) o.setLength(0);
                o.seek(at);
            } catch (IOException e) { reply("550 Cannot write"); return; }
            reply("150 Send it");
            run(() -> {
                try {
                    InputStream i = openData().getInputStream();
                    byte[] buf = new byte[BLOCK];
                    int n;
                    while ((n = i.read(buf)) > 0) { if (abort) throw new IOException("cancelled"); o.write(buf, 0, n); }
                    o.getFD().sync();
                } finally { close(o); }
            });
        }
    }

    private interface Body { void go() throws IOException; }

    static String utc(File f) {
        SimpleDateFormat d = new SimpleDateFormat("yyyyMMddHHmmss", Locale.ROOT);
        d.setTimeZone(TimeZone.getTimeZone("UTC"));
        return d.format(new Date(f.lastModified()));
    }
    static String facts(File f, String vp) {
        String name = vp.equals("/") ? "/" : vp.substring(vp.lastIndexOf('/') + 1);
        return f.isDirectory() ? "type=dir;modify=" + utc(f) + "; " + name : "type=file;size=" + f.length() + ";modify=" + utc(f) + "; " + name;
    }
    static String ls(File f) {
        boolean old = System.currentTimeMillis() - f.lastModified() > 180L * 86400000;
        String date = new SimpleDateFormat(old ? "MMM dd  yyyy" : "MMM dd HH:mm", Locale.US).format(new Date(f.lastModified()));
        return (f.isDirectory() ? "drwxr-xr-x" : "-rw-r--r--") + String.format(Locale.ROOT, " 1 ftp ftp %14d ", f.isDirectory() ? 0 : f.length()) + date + " " + f.getName();
    }
}
