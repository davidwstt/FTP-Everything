// Idiomas do FTP Everything. A chave é o próprio texto em português.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace FtpEverything
{
    static class L
    {
        public static readonly string[] Codes = { "pt", "en", "es", "ja", "zh" };
        public static readonly string[] Names = { "Português", "English", "Español", "日本語", "中文" };
        public static volatile int Now = Detect();

        static int Detect()
        {
            int i = Array.IndexOf(Codes, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
            return i < 0 ? 1 : i;
        }

        public static string T(string pt)
        {
            string[] r;
            return Now != 0 && Map.TryGetValue(pt, out r) ? r[Now - 1] : pt;
        }
        public static string F(string pt, params object[] a) { return string.Format(T(pt), a); }

        // português -> inglês, espanhol, japonês, chinês simplificado
        static readonly Dictionary<string, string[]> Map = new Dictionary<string, string[]>
        {
            // ---- janela
            { "Digite isto no aparelho:", new[] { "Type this on the device:", "Escribe esto en el aparato:", "デバイスに入力してください:", "请在设备上输入：" } },
            { "PS5: Minion > Files > Network servers > adicionar > FTP        Switch: app Ponte", new[] { "PS5: Minion > Files > Network servers > add > FTP        Switch: Ponte app", "PS5: Minion > Files > Network servers > añadir > FTP        Switch: app Ponte", "PS5: Minion > Files > Network servers > 追加 > FTP        Switch: Ponteアプリ", "PS5: Minion > Files > Network servers > 添加 > FTP        Switch: Ponte 应用" } },
            { "Endereço:", new[] { "Address:", "Dirección:", "アドレス:", "地址：" } },
            { "Porta:", new[] { "Port:", "Puerto:", "ポート:", "端口：" } },
            { "Mostrar ou esconder o endereço", new[] { "Show or hide the address", "Mostrar u ocultar la dirección", "アドレスの表示/非表示", "显示或隐藏地址" } },
            { "Usuário:", new[] { "User:", "Usuario:", "ユーザー:", "用户名：" } },
            { "Senha:", new[] { "Password:", "Contraseña:", "パスワード:", "密码：" } },
            { "deixe em branco", new[] { "leave blank", "déjalo en blanco", "空欄のまま", "留空" } },
            { "Trocar pasta", new[] { "Change folder", "Cambiar carpeta", "フォルダー変更", "更改文件夹" } },
            { "Abrir logs", new[] { "Open logs", "Abrir logs", "ログを開く", "打开日志" } },
            { "Permitir o aparelho gravar/apagar aqui", new[] { "Let the device write/delete here", "Permitir que el aparato escriba/borre aquí", "デバイスの書き込み/削除を許可", "允许设备在此写入/删除" } },
            { "Se inscreva no canal!", new[] { "Subscribe to the channel!", "¡Suscríbete al canal!", "チャンネル登録お願いします！", "欢迎订阅频道！" } },
            { "Arquivo", new[] { "File", "Archivo", "ファイル", "文件" } },
            { "Tamanho", new[] { "Size", "Tamaño", "サイズ", "大小" } },
            { "Já foi", new[] { "Sent", "Enviado", "送信済み", "已发送" } },
            { "Velocidade", new[] { "Speed", "Velocidad", "速度", "速度" } },
            { "Tempo", new[] { "Time", "Tiempo", "時間", "时间" } },
            { "Estado", new[] { "Status", "Estado", "状態", "状态" } },
            { "Abrir", new[] { "Open", "Abrir", "開く", "打开" } },
            { "Fechar", new[] { "Close", "Cerrar", "閉じる", "关闭" } },
            { "(sem rede)", new[] { "(no network)", "(sin red)", "(ネットワークなし)", "（无网络）" } },
            { "Outros endereços deste PC: {0}", new[] { "Other addresses of this PC: {0}", "Otras direcciones de este PC: {0}", "このPCの他のアドレス: {0}", "此电脑的其他地址：{0}" } },
            { "Pasta: {0}", new[] { "Folder: {0}", "Carpeta: {0}", "フォルダー: {0}", "文件夹：{0}" } },
            { "Problema", new[] { "Problem", "Problema", "問題", "问题" } },
            { "✓ saiu inteiro", new[] { "✓ fully sent", "✓ enviado entero", "✓ 送信完了", "✓ 已全部发送" } },
            { "✗ parou", new[] { "✗ stopped", "✗ detenido", "✗ 停止", "✗ 已停止" } },
            { "enviando", new[] { "sending", "enviando", "送信中", "发送中" } },
            { "Já foram {0}", new[] { "Sent {0}", "Enviado {0}", "送信済み {0}", "已发送 {0}" } },
            { "Falta: {0}", new[] { "Left: {0}", "Falta: {0}", "残り: {0}", "剩余：{0}" } },
            { "{0} de {1} ({2})", new[] { "{0} of {1} ({2})", "{0} de {1} ({2})", "{0} / {1} ({2})", "{0} / {1} ({2})" } },
            { "Enviando {0}", new[] { "Sending {0}", "Enviando {0}", "送信中 {0}", "正在发送 {0}" } },
            { "Ligando...", new[] { "Starting...", "Iniciando...", "起動中...", "正在启动..." } },
            { "Servidor desligado (veja o log)", new[] { "Server off (see the log)", "Servidor apagado (mira el log)", "サーバー停止中（ログを確認）", "服务器已关闭（请查看日志）" } },
            { "O aparelho está só consultando. A cópia ainda não começou.", new[] { "The device is only looking. The copy has not started yet.", "El aparato solo está consultando. La copia aún no empezó.", "デバイスが確認中です。コピーはまだ始まっていません。", "设备仅在查看，复制尚未开始。" } },
            { "Aparelho conectado. Nenhuma cópia rodando.", new[] { "Device connected. No copy running.", "Aparato conectado. Ninguna copia en curso.", "デバイス接続中。コピーはありません。", "设备已连接，没有正在进行的复制。" } },
            { "Servidor ligado. Nenhuma cópia rodando.", new[] { "Server on. No copy running.", "Servidor encendido. Ninguna copia en curso.", "サーバー稼働中。コピーはありません。", "服务器已开启，没有正在进行的复制。" } },
            { "O aparelho está puxando um arquivo agora.\n\nSe fechar, o envio para.\n\nFechar mesmo assim?", new[] { "The device is copying a file right now.\n\nIf you close, it stops.\n\nClose anyway?", "El aparato está copiando un archivo ahora.\n\nSi cierras, el envío se detiene.\n\n¿Cerrar de todos modos?", "デバイスがファイルをコピー中です。\n\n閉じると送信が止まります。\n\n閉じますか？", "设备正在复制文件。\n\n关闭后将停止发送。\n\n仍要关闭吗？" } },
            { "Escolha a pasta com os arquivos para o aparelho:", new[] { "Choose the folder with the files for the device:", "Elige la carpeta con los archivos para el aparato:", "デバイスに送るファイルのフォルダーを選んでください:", "请选择要发送到设备的文件所在的文件夹：" } },
            { "Bem-vindo!\n\nEscolha a pasta com os arquivos que você quer mandar para o aparelho.\nA escolha fica salva.", new[] { "Welcome!\n\nChoose the folder with the files you want to send to the device.\nYour choice is saved.", "¡Bienvenido!\n\nElige la carpeta con los archivos que quieres enviar al aparato.\nTu elección queda guardada.", "ようこそ！\n\nデバイスに送りたいファイルのフォルダーを選んでください。\n選択は保存されます。", "欢迎！\n\n请选择要发送到设备的文件所在的文件夹。\n您的选择会被保存。" } },
            // ---- log da janela
            { "cabo", new[] { "cable", "cable", "有線", "网线" } },
            { "Firewall do Windows liberado para o aparelho (só a rede de casa).", new[] { "Windows firewall opened for the device (home network only).", "Firewall de Windows abierto para el aparato (solo la red de casa).", "Windowsファイアウォールで許可しました（家庭内ネットワークのみ）。", "已在 Windows 防火墙中放行（仅限家庭网络）。" } },
            { "Não consegui liberar o firewall (código {0}). Se o aparelho não conectar, aceite o aviso do Windows.", new[] { "Could not open the firewall (code {0}). If the device does not connect, accept the Windows prompt.", "No pude abrir el firewall (código {0}). Si el aparato no conecta, acepta el aviso de Windows.", "ファイアウォールを設定できませんでした（コード {0}）。接続できない場合はWindowsの確認を許可してください。", "无法设置防火墙（代码 {0}）。如果设备无法连接，请接受 Windows 的提示。" } },
            { "=== Programa aberto. Pasta: {0} ===", new[] { "=== Program opened. Folder: {0} ===", "=== Programa abierto. Carpeta: {0} ===", "=== 起動しました。フォルダー: {0} ===", "=== 程序已打开。文件夹：{0} ===" } },
            { "=== Programa fechado ===", new[] { "=== Program closed ===", "=== Programa cerrado ===", "=== 終了しました ===", "=== 程序已关闭 ===" } },
            { "Rede do PC: {0} ({1})", new[] { "PC network: {0} ({1})", "Red del PC: {0} ({1})", "PCのネットワーク: {0} ({1})", "电脑网络：{0} ({1})" } },
            { "O PC está no Wi-Fi. Para arquivos grandes, cabo é bem mais estável.", new[] { "The PC is on Wi-Fi. For large files, a cable is much more stable.", "El PC está en Wi-Fi. Para archivos grandes, el cable es mucho más estable.", "PCはWi-Fi接続です。大きなファイルには有線の方が安定します。", "电脑正在使用 Wi-Fi。传输大文件时使用网线更稳定。" } },
            { "A rede do PC voltou.", new[] { "The PC network is back.", "Volvió la red del PC.", "PCのネットワークが復旧しました。", "电脑网络已恢复。" } },
            { "A REDE DO PC CAIU (cabo solto ou placa desligada).", new[] { "THE PC NETWORK DROPPED (loose cable or adapter off).", "SE CAYÓ LA RED DEL PC (cable suelto o adaptador apagado).", "PCのネットワークが切れました（ケーブルかアダプターを確認）。", "电脑网络已断开（网线松动或网卡关闭）。" } },
            { "A porta {0} estava ocupada; usando {1}.", new[] { "Port {0} was busy; using {1}.", "El puerto {0} estaba ocupado; usando {1}.", "ポート {0} は使用中のため {1} を使います。", "端口 {0} 被占用，改用 {1}。" } },
            { "Servidor FTP ligado na porta {0}.", new[] { "FTP server on, port {0}.", "Servidor FTP encendido en el puerto {0}.", "FTPサーバーをポート {0} で開始しました。", "FTP 服务器已在端口 {0} 上启动。" } },
            { "Não consegui ligar o servidor (portas {0} a {1} ocupadas).", new[] { "Could not start the server (ports {0} to {1} are busy).", "No pude iniciar el servidor (puertos {0} a {1} ocupados).", "サーバーを開始できません（ポート {0}～{1} が使用中）。", "无法启动服务器（端口 {0} 到 {1} 均被占用）。" } },
            { "Pasta trocada para: {0}", new[] { "Folder changed to: {0}", "Carpeta cambiada a: {0}", "フォルダーを変更しました: {0}", "文件夹已更改为：{0}" } },
            { "Erro interno: {0}", new[] { "Internal error: {0}", "Error interno: {0}", "内部エラー: {0}", "内部错误：{0}" } },
            // ---- log dos envios
            { "{0} começou a gravar {1}", new[] { "{0} started writing {1}", "{0} empezó a escribir {1}", "{0} が {1} の書き込みを開始", "{0} 开始写入 {1}" } },
            { "O aparelho recomeçou {0} do ZERO (já tinham ido {1}).", new[] { "The device restarted {0} from ZERO ({1} had been sent).", "El aparato reinició {0} desde CERO (ya se habían enviado {1}).", "デバイスが {0} を最初からやり直しました（{1} 送信済みでした）。", "设备从头重新开始 {0}（此前已发送 {1}）。" } },
            { "CÓPIA COMEÇOU: {0} ({1})", new[] { "COPY STARTED: {0} ({1})", "COPIA INICIADA: {0} ({1})", "コピー開始: {0} ({1})", "复制开始：{0} ({1})" } },
            { "O aparelho voltou a puxar {0}, já foram {1}.", new[] { "The device resumed {0}, {1} sent.", "El aparato retomó {0}, ya se enviaron {1}.", "デバイスが {0} を再開しました。{1} 送信済み。", "设备继续复制 {0}，已发送 {1}。" } },
            { "GRAVADO: {0} ({1})", new[] { "WRITTEN: {0} ({1})", "ESCRITO: {0} ({1})", "書き込み完了: {0} ({1})", "写入完成：{0} ({1})" } },
            { "GRAVAÇÃO PAROU: {0} ({1}): {2}", new[] { "WRITING STOPPED: {0} ({1}): {2}", "ESCRITURA DETENIDA: {0} ({1}): {2}", "書き込み停止: {0} ({1}): {2}", "写入停止：{0} ({1})：{2}" } },
            { "SAIU INTEIRO DO PC: {0} ({1}) em {2}. Confira no aparelho se terminou.", new[] { "FULLY SENT FROM THE PC: {0} ({1}) in {2}. Check on the device that it finished.", "ENVIADO ENTERO DESDE EL PC: {0} ({1}) en {2}. Comprueba en el aparato si terminó.", "PCから送信完了: {0} ({1}) 所要時間 {2}。デバイス側で完了を確認してください。", "已从电脑全部发送：{0} ({1})，用时 {2}。请在设备上确认是否完成。" } },
            { "A REDE CAIU: {0}, já tinham ido {1}: {2}.", new[] { "THE NETWORK DROPPED: {0}, {1} had been sent: {2}.", "SE CAYÓ LA RED: {0}, ya se habían enviado {1}: {2}.", "ネットワーク切断: {0}、{1} 送信済み: {2}。", "网络断开：{0}，已发送 {1}：{2}。" } },
            { "A rede caiu: {0}", new[] { "The network dropped: {0}", "Se cayó la red: {0}", "ネットワーク切断: {0}", "网络断开：{0}" } },
            { "A CÓPIA PAROU: {0}, foram {1}. O aparelho não pede mais nada há {2} s.", new[] { "THE COPY STOPPED: {0}, {1} sent. The device has asked for nothing for {2} s.", "LA COPIA SE DETUVO: {0}, se enviaron {1}. El aparato no pide nada desde hace {2} s.", "コピー停止: {0}、{1} 送信済み。{2} 秒間デバイスからの要求がありません。", "复制停止：{0}，已发送 {1}。设备已 {2} 秒没有请求数据。" } },
            { "A cópia parou: {0} em {1}", new[] { "The copy stopped: {0} at {1}", "La copia se detuvo: {0} en {1}", "コピー停止: {0} ({1})", "复制停止：{0}（{1}）" } },
            { "O aparelho só consultou {0} (leu {1}). Nenhuma cópia começou.", new[] { "The device only looked at {0} (read {1}). No copy started.", "El aparato solo consultó {0} (leyó {1}). No empezó ninguna copia.", "デバイスは {0} を確認しただけです（{1} 読み取り）。コピーは始まっていません。", "设备仅查看了 {0}（读取 {1}），没有开始复制。" } },
            { "{0} arquivos", new[] { "{0} files", "{0} archivos", "{0} 個のファイル", "{0} 个文件" } },
            { "{0} apagou {1}", new[] { "{0} deleted {1}", "{0} borró {1}", "{0} が {1} を削除", "{0} 删除了 {1}" } },
            { "o arquivo no PC terminou antes do esperado", new[] { "the file on the PC ended earlier than expected", "el archivo en el PC terminó antes de lo esperado", "PCのファイルが予定より早く終わりました", "电脑上的文件提前结束" } },
            { "o aparelho não abriu a conexão de dados", new[] { "the device did not open the data connection", "el aparato no abrió la conexión de datos", "デバイスがデータ接続を開きませんでした", "设备没有打开数据连接" } },
            { "não conectou no aparelho (modo ativo)", new[] { "could not connect to the device (active mode)", "no se pudo conectar al aparato (modo activo)", "デバイスに接続できませんでした（アクティブモード）", "无法连接设备（主动模式）" } },
            { "o aparelho fechou a conexão", new[] { "the device closed the connection", "el aparato cerró la conexión", "デバイスが接続を閉じました", "设备关闭了连接" } },
            { "cancelado pelo aparelho", new[] { "cancelled by the device", "cancelado por el aparato", "デバイスがキャンセルしました", "已被设备取消" } },
            { "cancelado", new[] { "cancelled", "cancelado", "キャンセル", "已取消" } },
            { "o aparelho ficou 10 minutos sem receber nada", new[] { "the device received nothing for 10 minutes", "el aparato pasó 10 minutos sin recibir nada", "デバイスが10分間何も受信しませんでした", "设备 10 分钟没有接收数据" } },
            { "a conexão foi cortada (rede caiu ou o aparelho sumiu)", new[] { "the connection was cut (network dropped or the device is gone)", "se cortó la conexión (cayó la red o el aparato desapareció)", "接続が切れました（ネットワーク切断かデバイスの応答なし）", "连接被切断（网络断开或设备消失）" } },
            { "a rede caiu", new[] { "the network dropped", "se cayó la red", "ネットワークが切れました", "网络断开" } },
        };
        public static ICollection<string> Keys { get { return Map.Keys; } }
        public static IEnumerable<string[]> Rows { get { foreach (var p in Map) yield return new[] { p.Key, p.Value[0], p.Value[1], p.Value[2], p.Value[3] }; } }
    }
}
