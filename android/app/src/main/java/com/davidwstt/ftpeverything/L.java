package com.davidwstt.ftpeverything;

import java.util.HashMap;
import java.util.Locale;
import java.util.Map;

/** Idiomas. A chave é o próprio texto em português. */
final class L {
    static final String[] CODES = {"pt", "en", "es", "ja", "zh"};
    static final String[] NAMES = {"Português", "English", "Español", "日本語", "中文"};
    static volatile int now = 1;
    private static final Map<String, String[]> M = new HashMap<>();

    static void use(String code) {
        String c = code.isEmpty() ? Locale.getDefault().getLanguage() : code;
        now = 1;
        for (int i = 0; i < CODES.length; i++) if (CODES[i].equals(c)) now = i;
    }
    static String t(String pt) { String[] r = M.get(pt); return now == 0 || r == null ? pt : r[now - 1]; }
    static String f(String pt, Object... a) { return String.format(t(pt), a); }
    private static void a(String pt, String en, String es, String ja, String zh) { M.put(pt, new String[]{en, es, ja, zh}); }

    static {
        a("Servidor desligado", "Server off", "Servidor apagado", "サーバー停止中", "服务器已关闭");
        a("Servidor ligado", "Server on", "Servidor encendido", "サーバー稼働中", "服务器已开启");
        a("Aparelho conectado", "Device connected", "Aparato conectado", "デバイス接続中", "设备已连接");
        a("Enviando: %s/s", "Sending: %s/s", "Enviando: %s/s", "送信中: %s/s", "正在发送：%s/s");
        a("Digite isto no aparelho:", "Type this on the device:", "Escribe esto en el aparato:", "デバイスに入力してください:", "请在设备上输入：");
        a("Endereço", "Address", "Dirección", "アドレス", "地址");
        a("Porta", "Port", "Puerto", "ポート", "端口");
        a("Usuário e senha: deixe em branco", "User and password: leave blank", "Usuario y contraseña: déjalos en blanco", "ユーザー名とパスワード: 空欄のまま", "用户名和密码：留空");
        a("Switch: app Ponte\nPS5: Minion > Files > Network servers > FTP", "Switch: Ponte app\nPS5: Minion > Files > Network servers > FTP", "Switch: app Ponte\nPS5: Minion > Files > Network servers > FTP", "Switch: Ponteアプリ\nPS5: Minion > Files > Network servers > FTP", "Switch：Ponte 应用\nPS5：Minion > Files > Network servers > FTP");
        a("Sem Wi-Fi. Conecte na mesma rede do aparelho.", "No Wi-Fi. Connect to the same network as the device.", "Sin Wi-Fi. Conéctate a la misma red que el aparato.", "Wi-Fiがありません。デバイスと同じネットワークに接続してください。", "没有 Wi-Fi。请连接到与设备相同的网络。");
        a("Ligue o servidor para ver o endereço.", "Turn the server on to see the address.", "Enciende el servidor para ver la dirección.", "サーバーを開始するとアドレスが表示されます。", "开启服务器后会显示地址。");
        a("Mostrar ou esconder o endereço", "Show or hide the address", "Mostrar u ocultar la dirección", "アドレスの表示/非表示", "显示或隐藏地址");
        a("LIGAR", "START", "ENCENDER", "開始", "开启");
        a("DESLIGAR", "STOP", "APAGAR", "停止", "关闭");
        a("Pasta: %s", "Folder: %s", "Carpeta: %s", "フォルダー: %s", "文件夹：%s");
        a("nenhuma", "none", "ninguna", "なし", "无");
        a("Escolher pasta", "Choose folder", "Elegir carpeta", "フォルダーを選択", "选择文件夹");
        a("Usar esta pasta", "Use this folder", "Usar esta carpeta", "このフォルダーを使う", "使用此文件夹");
        a("Cancelar", "Cancel", "Cancelar", "キャンセル", "取消");
        a("Memória do celular", "Phone storage", "Memoria del teléfono", "本体ストレージ", "手机存储");
        a("Cartão SD ou USB: %s", "SD card or USB: %s", "Tarjeta SD o USB: %s", "SDカードまたはUSB: %s", "SD 卡或 USB：%s");
        a("Permitir o aparelho gravar/apagar aqui", "Let the device write/delete here", "Permitir que el aparato escriba/borre aquí", "デバイスの書き込み/削除を許可", "允许设备在此写入/删除");
        a("Não tem senha: use só na rede de casa.", "There is no password: use it only on your home network.", "No tiene contraseña: úsalo solo en la red de casa.", "パスワードはありません。家庭内ネットワークでのみ使ってください。", "没有密码：请仅在家庭网络中使用。");
        a("Arquivos", "Files", "Archivos", "ファイル", "文件");
        a("Nenhum arquivo pedido ainda.", "No file requested yet.", "Todavía no se pidió ningún archivo.", "まだファイルは要求されていません。", "尚未请求任何文件。");
        a("saiu inteiro", "fully sent", "enviado entero", "送信完了", "已全部发送");
        a("parou", "stopped", "detenido", "停止", "已停止");
        a("Precisa de permissão", "Permission needed", "Se necesita permiso", "許可が必要です", "需要权限");
        a("Para enviar zip, nro e nsp, o Android pede o acesso a todos os arquivos.\n\nNa próxima tela, ligue a chave do FTP Everything e volte.\n\nO app só mostra a pasta que você escolher.", "To send zip, nro and nsp files, Android asks for access to all files.\n\nOn the next screen, turn on the FTP Everything switch and come back.\n\nThe app only shares the folder you choose.", "Para enviar zip, nro y nsp, Android pide acceso a todos los archivos.\n\nEn la siguiente pantalla, activa FTP Everything y vuelve.\n\nLa app solo comparte la carpeta que elijas.", "zip、nro、nspを送るには、すべてのファイルへのアクセス許可が必要です。\n\n次の画面でFTP Everythingをオンにして戻ってください。\n\n共有されるのは選んだフォルダーだけです。", "要发送 zip、nro 和 nsp，Android 需要“所有文件访问权限”。\n\n请在下一个界面打开 FTP Everything 的开关，然后返回。\n\n应用只会共享您选择的文件夹。");
        a("Continuar", "Continue", "Continuar", "続ける", "继续");
        a("Não consegui ligar: %s", "Could not start: %s", "No pude encender: %s", "開始できませんでした: %s", "无法开启：%s");
        a("Idioma", "Language", "Idioma", "言語", "语言");
        a("Se inscreva no canal!", "Subscribe to the channel!", "¡Suscríbete al canal!", "チャンネル登録お願いします！", "欢迎订阅频道！");
    }
    private L() { }
}
