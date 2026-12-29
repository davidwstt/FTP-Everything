package com.davidwstt.ftpeverything;

import android.app.*;
import android.content.*;
import android.content.pm.ServiceInfo;
import android.net.wifi.WifiManager;
import android.os.*;
import java.io.File;
import java.io.IOException;

/** Mantém o servidor ligado com a tela apagada. */
public class FtpService extends Service {
    static final String STOP = "stop", PREFS = "config";
    static volatile FtpServer server;
    static volatile String error;
    private PowerManager.WakeLock cpu;
    private WifiManager.WifiLock wifi;

    @Override public IBinder onBind(Intent i) { return null; }

    @SuppressWarnings("deprecation")
    @Override public int onStartCommand(Intent i, int flags, int id) {
        if (i == null || STOP.equals(i.getAction())) { stopSelf(); return START_NOT_STICKY; }
        SharedPreferences p = getSharedPreferences(PREFS, MODE_PRIVATE);
        L.use(p.getString("lang", ""));
        Notification n = note();
        if (Build.VERSION.SDK_INT >= 29) startForeground(1, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_DATA_SYNC); else startForeground(1, n);
        if (server != null) return START_NOT_STICKY;
        try {
            FtpServer s = new FtpServer(new File(p.getString("folder", "")), 2121);
            s.allowWrite = p.getBoolean("write", false);
            s.start(); server = s; error = null;
        } catch (IOException e) { error = String.valueOf(e.getMessage()); stopSelf(); return START_NOT_STICKY; }
        cpu = ((PowerManager) getSystemService(POWER_SERVICE)).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "FTPEverything:cpu");
        cpu.acquire();
        wifi = ((WifiManager) getApplicationContext().getSystemService(WIFI_SERVICE)).createWifiLock(WifiManager.WIFI_MODE_FULL_HIGH_PERF, "FTPEverything:wifi");
        wifi.acquire();
        return START_NOT_STICKY;
    }

    private Notification note() {
        NotificationManager m = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
        Notification.Builder b;
        if (Build.VERSION.SDK_INT >= 26) {
            m.createNotificationChannel(new NotificationChannel("ftp", "FTP Everything", NotificationManager.IMPORTANCE_LOW));
            b = new Notification.Builder(this, "ftp");
        } else b = new Notification.Builder(this);
        PendingIntent show = PendingIntent.getActivity(this, 0, new Intent(this, MainActivity.class), PendingIntent.FLAG_IMMUTABLE);
        PendingIntent stop = PendingIntent.getService(this, 1, new Intent(this, FtpService.class).setAction(STOP), PendingIntent.FLAG_IMMUTABLE);
        return b.setSmallIcon(R.drawable.ic_note).setContentTitle("FTP Everything").setContentText(L.t("Servidor ligado"))
                .setContentIntent(show).setOngoing(true)
                .addAction(new Notification.Action.Builder(null, L.t("DESLIGAR"), stop).build()).build();
    }

    @Override public void onDestroy() {
        FtpServer s = server; server = null;
        if (s != null) s.stop();
        if (cpu != null && cpu.isHeld()) cpu.release();
        if (wifi != null && wifi.isHeld()) wifi.release();
        super.onDestroy();
    }
}
