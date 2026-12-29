package com.davidwstt.ftpeverything;

import android.Manifest;
import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import android.view.*;
import android.widget.*;
import java.io.File;
import java.net.*;
import java.util.*;

public class MainActivity extends Activity {
    static final int BLUE = 0xFF0A66C2, GREEN = 0xFF1E7B34, GRAY = 0xFF5A5A5A, DARK = 0xFF141414;
    private SharedPreferences prefs;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private TextView status, ip, portText, hint, folder;
    private Button power;
    private LinearLayout files;
    private boolean hide, wantStart;
    private String shown = "";

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        prefs = getSharedPreferences(FtpService.PREFS, MODE_PRIVATE);
        hide = prefs.getBoolean("hide", false);
        L.use(prefs.getString("lang", ""));
        build();
    }

    @Override protected void onResume() {
        super.onResume();
        ui.post(tick);
        if (wantStart && canRead()) powerOn();   // voltou da tela de permissão
    }
    @Override protected void onPause() { super.onPause(); ui.removeCallbacks(tick); }

    private final Runnable tick = new Runnable() {
        @Override public void run() { refresh(); ui.removeCallbacks(this); ui.postDelayed(this, 700); }
    };

    // ---------------------------------------------------------------- tela
    private int dp(float v) { return Math.round(v * getResources().getDisplayMetrics().density); }
    private TextView text(String s, float size, int color, boolean bold) {
        TextView t = new TextView(this);
        t.setText(s); t.setTextSize(size); t.setTextColor(color);
        if (bold) t.setTypeface(Typeface.DEFAULT_BOLD);
        return t;
    }
    private LinearLayout.LayoutParams lp(int w, int h, float weight, int top) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(w, h, weight); p.topMargin = dp(top); return p;
    }
    private static final int M = ViewGroup.LayoutParams.MATCH_PARENT, W = ViewGroup.LayoutParams.WRAP_CONTENT;

    private void build() {
        LinearLayout root = new LinearLayout(this); root.setOrientation(LinearLayout.VERTICAL);
        root.setFitsSystemWindows(true); root.setBackgroundColor(DARK);

        LinearLayout top = new LinearLayout(this); top.setGravity(Gravity.CENTER_VERTICAL); top.setPadding(dp(16), dp(6), dp(8), dp(6));
        top.addView(text("FTP Everything", 20, Color.WHITE, true), new LinearLayout.LayoutParams(0, W, 1));
        Button lang = new Button(this, null, android.R.attr.borderlessButtonStyle);
        lang.setText("🌐 " + L.NAMES[L.now]); lang.setTextColor(Color.WHITE); lang.setAllCaps(false); lang.setTextSize(16);
        lang.setContentDescription(L.t("Idioma") + ": " + L.NAMES[L.now]);
        lang.setOnClickListener(v -> new AlertDialog.Builder(this).setTitle(L.t("Idioma")).setItems(L.NAMES, (d, i) -> {
            prefs.edit().putString("lang", L.CODES[i]).apply(); L.use(L.CODES[i]); build(); refresh();
        }).show());
        top.addView(lang); root.addView(top);

        status = text("", 18, Color.WHITE, true); status.setPadding(dp(16), dp(14), dp(16), dp(14)); root.addView(status);

        ScrollView sc = new ScrollView(this); sc.setBackgroundColor(Color.WHITE); sc.setFillViewport(true);
        LinearLayout body = new LinearLayout(this); body.setOrientation(LinearLayout.VERTICAL); body.setPadding(dp(16), dp(14), dp(16), dp(20));
        sc.addView(body); root.addView(sc, new LinearLayout.LayoutParams(M, 0, 1));

        LinearLayout card = new LinearLayout(this); card.setOrientation(LinearLayout.VERTICAL); card.setPadding(dp(16), dp(14), dp(16), dp(14));
        android.graphics.drawable.GradientDrawable bg = new android.graphics.drawable.GradientDrawable(); bg.setColor(0xFFEBF4FF); bg.setCornerRadius(dp(14)); card.setBackground(bg);
        card.addView(text(L.t("Digite isto no aparelho:"), 18, 0xFF143C78, true));
        card.addView(text(L.t("Endereço"), 15, GRAY, false), lp(W, W, 0, 10));
        LinearLayout row = new LinearLayout(this); row.setGravity(Gravity.CENTER_VERTICAL);
        ip = text("", 30, BLUE, true); row.addView(ip, new LinearLayout.LayoutParams(0, W, 1));
        Eye eye = new Eye(this); eye.setContentDescription(L.t("Mostrar ou esconder o endereço"));
        eye.setOnClickListener(v -> { hide = !hide; prefs.edit().putBoolean("hide", hide).apply(); v.invalidate(); refresh(); });
        row.addView(eye, new LinearLayout.LayoutParams(dp(56), dp(48))); card.addView(row);
        card.addView(text(L.t("Porta"), 15, GRAY, false), lp(W, W, 0, 6));
        portText = text("", 30, BLUE, true); card.addView(portText);
        hint = text("", 15, 0xFF9A4A00, true); card.addView(hint, lp(M, W, 0, 4));
        card.addView(text(L.t("Usuário e senha: deixe em branco"), 15, GRAY, false), lp(M, W, 0, 6));
        card.addView(text(L.t("Switch: app Ponte\nPS5: Minion > Files > Network servers > FTP"), 14, GRAY, false), lp(M, W, 0, 6));
        body.addView(card);

        power = new Button(this); power.setTextColor(Color.WHITE); power.setTextSize(20); power.setTypeface(Typeface.DEFAULT_BOLD);
        power.setOnClickListener(v -> { if (FtpService.server != null) stopService(new Intent(this, FtpService.class)); else powerOn(); ui.postDelayed(this::refresh, 250); });
        body.addView(power, lp(M, dp(60), 0, 14));

        folder = text("", 16, Color.BLACK, false); body.addView(folder, lp(M, W, 0, 12));
        Button pick = new Button(this); pick.setText("📁 " + L.t("Escolher pasta")); pick.setAllCaps(false); pick.setTextSize(17);
        pick.setOnClickListener(v -> { if (canRead()) pickFolder(null, false); else askPermission(false); });
        body.addView(pick, lp(M, dp(54), 0, 4));
        CheckBox wr = new CheckBox(this); wr.setText(L.t("Permitir o aparelho gravar/apagar aqui")); wr.setTextSize(16); wr.setMinHeight(dp(48)); wr.setChecked(prefs.getBoolean("write", false));
        wr.setOnCheckedChangeListener((c, on) -> { prefs.edit().putBoolean("write", on).apply(); FtpServer s = FtpService.server; if (s != null) s.allowWrite = on; });
        body.addView(wr, lp(M, W, 0, 6));
        body.addView(text(L.t("Não tem senha: use só na rede de casa."), 15, 0xFF9A4A00, true), lp(M, W, 0, 4));
        body.addView(text(L.t("Arquivos"), 18, 0xFF143C78, true), lp(M, W, 0, 16));
        files = new LinearLayout(this); files.setOrientation(LinearLayout.VERTICAL); body.addView(files);

        LinearLayout credit = new LinearLayout(this); credit.setGravity(Gravity.CENTER_VERTICAL); credit.setPadding(dp(16), dp(10), dp(16), dp(10)); credit.setBackgroundColor(DARK);
        TextView play = text("▶", 16, Color.WHITE, true); play.setBackgroundColor(Color.RED); play.setGravity(Gravity.CENTER); credit.addView(play, new LinearLayout.LayoutParams(dp(42), dp(29)));
        LinearLayout ct = new LinearLayout(this); ct.setOrientation(LinearLayout.VERTICAL); ct.setPadding(dp(12), 0, 0, 0);
        ct.addView(text("@Davidwstt", 17, Color.WHITE, true)); ct.addView(text(L.t("Se inscreva no canal!"), 14, 0xFFFF6E6E, false)); credit.addView(ct);
        credit.setOnClickListener(v -> { try { startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse("https://www.youtube.com/@Davidwstt"))); } catch (ActivityNotFoundException ignored) { } });
        root.addView(credit);
        shown = ""; setContentView(root);
    }

    /** O olhinho, igual ao do programa do PC. */
    private class Eye extends View {
        private final Paint p = new Paint(Paint.ANTI_ALIAS_FLAG);
        Eye(Context c) { super(c); setClickable(true); setFocusable(true); }
        @Override public CharSequence getAccessibilityClassName() { return Button.class.getName(); }
        @Override protected void onDraw(Canvas c) {
            float w = getWidth(), h = getHeight(), cx = w / 2, cy = h / 2, r = h * .42f;
            p.setColor(BLUE); p.setStyle(Paint.Style.STROKE); p.setStrokeWidth(h / 15); p.setStrokeCap(Paint.Cap.ROUND);
            Path e = new Path(); e.moveTo(cx - r, cy); e.quadTo(cx, cy - r * 1.25f, cx + r, cy); e.quadTo(cx, cy + r * 1.25f, cx - r, cy); e.close();
            c.drawPath(e, p);
            if (hide) c.drawLine(cx - r * .75f, cy + r * .75f, cx + r * .75f, cy - r * .75f, p);
            p.setStyle(Paint.Style.FILL); c.drawCircle(cx, cy, r * .28f, p);
        }
    }

    /** Só mexe no texto quando ele muda: a tela fica quieta e gasta menos bateria. */
    private static void set(TextView v, String t) { if (!t.contentEquals(v.getText())) v.setText(t); }

    private void refresh() {
        FtpServer s = FtpService.server;
        boolean on = s != null;
        String addr = on ? address() : null;
        set(ip, !on || addr == null ? "—" : hide ? "***********" : addr);
        set(portText, !on ? "—" : hide ? "****" : String.valueOf(s.port));
        String h = FtpService.error != null && !on ? L.f("Não consegui ligar: %s", FtpService.error)
                : !on ? L.t("Ligue o servidor para ver o endereço.") : addr == null ? L.t("Sem Wi-Fi. Conecte na mesma rede do aparelho.") : "";
        set(hint, h); if ((hint.getVisibility() == View.GONE) != h.isEmpty()) hint.setVisibility(h.isEmpty() ? View.GONE : View.VISIBLE);
        set(power, on ? L.t("DESLIGAR") : L.t("LIGAR"));
        if (power.getTag() == null || (boolean) power.getTag() != on) power.setBackgroundTintList(android.content.res.ColorStateList.valueOf(on ? 0xFFB3261E : GREEN));
        power.setTag(on);
        String f = prefs.getString("folder", "");
        set(folder, L.f("Pasta: %s", f.isEmpty() ? L.t("nenhuma") : hide ? "********" : f));

        List<FtpServer.Progress> l = on ? s.progress() : new ArrayList<>();
        double speed = 0; StringBuilder key = new StringBuilder().append(on);
        for (FtpServer.Progress p : l) {
            if (p.active > 0 && !p.quiet()) speed += p.speed;
            key.append(p.name).append(p.covered()).append(p.quiet());
        }
        set(status, !on ? L.t("Servidor desligado") : speed > 0 ? L.f("Enviando: %s/s", bytes(speed)) : L.t(s.sessions.get() > 0 ? "Aparelho conectado" : "Servidor ligado"));
        status.setBackgroundColor(!on ? GRAY : speed > 0 ? BLUE : GREEN);
        if (key.toString().equals(shown)) return;
        shown = key.toString(); files.removeAllViews();
        if (l.isEmpty()) files.addView(text(L.t("Nenhum arquivo pedido ainda."), 15, GRAY, false), lp(M, W, 0, 4));
        for (FtpServer.Progress p : l) {
            files.addView(text(p.name, 16, Color.BLACK, true), lp(M, W, 0, 10));
            ProgressBar bar = new ProgressBar(this, null, android.R.attr.progressBarStyleHorizontal);
            bar.setMax(1000); bar.setProgress(p.size > 0 ? (int) (p.covered() * 1000 / p.size) : 1000); files.addView(bar);
            files.addView(text(bytes(p.covered()) + " / " + bytes(p.size) + "   " + (p.done() ? "✓ " + L.t("saiu inteiro") : p.quiet() ? "✗ " + L.t("parou") : ""), 15, p.quiet() ? 0xFFB3261E : GRAY, false));
        }
    }

    static String bytes(double b) {
        String[] u = {"B", "KB", "MB", "GB", "TB"}; int i = 0;
        while (b >= 1024 && i < 4) { b /= 1024; i++; }
        return String.format(i >= 3 ? "%.2f %s" : i == 0 ? "%.0f %s" : "%.1f %s", b, u[i]);
    }

    /** O endereço na rede local: Wi-Fi, ponto de acesso ou cabo. Nunca o dos dados móveis ou de VPN. */
    static String address() {
        String best = null; int bs = 0;
        try {
            for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                String name = n.getName();
                int score = name.startsWith("wlan") ? 5 : name.startsWith("eth") ? 4 : name.matches("(ap|swlan|softap|wifi).*") ? 3 : name.matches("(rndis|ncm|usb|bt-pan|br).*") ? 2 : 0;
                if (score <= bs || !n.isUp()) continue;
                for (InetAddress a : Collections.list(n.getInetAddresses()))
                    if (a instanceof Inet4Address && !a.isLoopbackAddress() && FtpServer.isLocal(a)) { best = a.getHostAddress(); bs = score; }
            }
        } catch (SocketException | RuntimeException ignored) { }
        return best;
    }

    // ---------------------------------------------------------------- ligar, permissão e pasta
    private void powerOn() {
        wantStart = false; FtpService.error = null;
        if (!canRead()) { askPermission(true); return; }
        String f = prefs.getString("folder", "");
        if (f.isEmpty() || !new File(f).isDirectory()) { pickFolder(null, true); return; }
        if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED && !prefs.getBoolean("asked", false)) {
            prefs.edit().putBoolean("asked", true).apply();
            requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS}, 2);   // o servidor liga com ou sem o aviso
        }
        Intent i = new Intent(this, FtpService.class);
        if (Build.VERSION.SDK_INT >= 26) startForegroundService(i); else startService(i);
        ui.postDelayed(this::refresh, 300);
    }

    private boolean canRead() {
        if (Build.VERSION.SDK_INT >= 30) return Environment.isExternalStorageManager();
        return checkSelfPermission(Manifest.permission.WRITE_EXTERNAL_STORAGE) == PackageManager.PERMISSION_GRANTED;
    }

    private void askPermission(boolean start) {
        wantStart = start;
        if (Build.VERSION.SDK_INT < 30) { requestPermissions(new String[]{Manifest.permission.WRITE_EXTERNAL_STORAGE, Manifest.permission.READ_EXTERNAL_STORAGE}, 1); return; }
        new AlertDialog.Builder(this).setTitle(L.t("Precisa de permissão"))
                .setMessage(L.t("Para enviar zip, nro e nsp, o Android pede o acesso a todos os arquivos.\n\nNa próxima tela, ligue a chave do FTP Everything e volte.\n\nO app só mostra a pasta que você escolher."))
                .setNegativeButton(L.t("Cancelar"), (d, w) -> wantStart = false)
                .setPositiveButton(L.t("Continuar"), (d, w) -> {
                    try { startActivity(new Intent(Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION, Uri.parse("package:" + getPackageName()))); }
                    catch (ActivityNotFoundException e) { startActivity(new Intent(Settings.ACTION_MANAGE_ALL_FILES_ACCESS_PERMISSION)); }
                }).show();
    }

    @Override public void onRequestPermissionsResult(int code, String[] p, int[] r) {
        if (code != 1) return;
        boolean go = wantStart; wantStart = false;
        if (canRead()) { if (go) powerOn(); else pickFolder(null, false); }
    }

    private List<File> volumes() {
        List<File> l = new ArrayList<>();
        for (File f : getExternalFilesDirs(null)) {
            if (f == null) continue;
            int i = f.getPath().indexOf("/Android/data/");
            if (i > 0) l.add(new File(f.getPath().substring(0, i)));
        }
        if (l.isEmpty()) l.add(Environment.getExternalStorageDirectory());
        return l;
    }

    private void pickFolder(File at, boolean start) {
        List<File> vols = volumes(), dirs = new ArrayList<>();
        List<String> names = new ArrayList<>();
        if (at == null && vols.size() == 1) at = vols.get(0);
        final File here = at;
        if (here == null) for (File v : vols) { dirs.add(v); names.add(v.equals(vols.get(0)) ? "📱 " + L.t("Memória do celular") : "💾 " + L.f("Cartão SD ou USB: %s", v.getName())); }
        else {
            if (!vols.contains(here)) { dirs.add(here.getParentFile()); names.add("⬅ .."); }
            else if (vols.size() > 1) { dirs.add(null); names.add("⬅ .."); }
            File[] all = here.listFiles(); if (all == null) all = new File[0];
            Arrays.sort(all, (a, b) -> a.isDirectory() != b.isDirectory() ? (a.isDirectory() ? -1 : 1) : a.getName().compareToIgnoreCase(b.getName()));
            for (File f : all) if (!f.getName().startsWith(".")) { dirs.add(f); names.add((f.isDirectory() ? "📁 " : "📄 ") + f.getName()); }
        }
        ArrayAdapter<String> ad = new ArrayAdapter<String>(this, android.R.layout.simple_list_item_1, names) {
            @Override public boolean areAllItemsEnabled() { return false; }
            @Override public boolean isEnabled(int i) { return dirs.get(i) == null || dirs.get(i).isDirectory(); }
        };
        AlertDialog.Builder b = new AlertDialog.Builder(this)
                .setTitle(here == null ? L.t("Escolher pasta") : vols.contains(here) ? (here.equals(vols.get(0)) ? L.t("Memória do celular") : here.getName()) : here.getName())
                .setAdapter(ad, (d, i) -> pickFolder(dirs.get(i), start)).setNegativeButton(L.t("Cancelar"), null);
        if (here != null) b.setPositiveButton(L.t("Usar esta pasta"), (d, w) -> {
            prefs.edit().putString("folder", here.getPath()).apply();
            FtpServer s = FtpService.server; if (s != null) s.root = here;
            refresh(); if (start) powerOn();
        });
        b.show();
    }
}
