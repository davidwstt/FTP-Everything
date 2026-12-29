"""Abre o app num celular simulado, liga o servidor tocando na tela e baixa um arquivo por FTP."""
import ftplib, hashlib, os, re, subprocess, sys, time
PKG = 'com.davidwstt.ftpeverything'
os.makedirs('telas', exist_ok=True)

def adb(*a, check=True):
    return subprocess.run(['adb', *a], check=check, capture_output=True, timeout=90).stdout
def sh(c, check=True): return adb('shell', c, check=check).decode('utf-8', 'replace')
def shot(n): open(f'telas/{n}.png', 'wb').write(adb('exec-out', 'screencap', '-p'))
def nodes():
    for _ in range(8):
        sh('uiautomator dump /data/local/tmp/ui.xml', check=False)
        x = sh('cat /data/local/tmp/ui.xml', check=False)
        if '<node' in x:
            return [(m[1], m[2], tuple(map(int, m.groups()[2:]))) for m in re.finditer(r'<node[^>]* text="([^"]*)"[^>]* content-desc="([^"]*)"[^>]* bounds="\[(\d+),(\d+)\]\[(\d+),(\d+)\]"', x)]
        time.sleep(1)
    raise SystemExit('não li a tela')
def has(t): return any(t in a or t in b for a, b, _ in nodes())
def tap(t, tries=10):
    for _ in range(tries):
        for a, b, (x0, y0, x1, y1) in nodes():
            if t.lower() in a.lower() or t.lower() in b.lower():
                sh(f'input tap {(x0+x1)//2} {(y0+y1)//2}'); time.sleep(1.5); return
        time.sleep(1)
    shot('erro'); raise SystemExit(f'não achei na tela: {t}: {nodes()}')

data = os.urandom(24 << 20); want = hashlib.sha256(data).hexdigest()
open('jogo.zip', 'wb').write(data)
api = int(sh('getprop ro.build.version.sdk'))
adb('install', '-r', sys.argv[1])
sh('mkdir -p /sdcard/AAA_Teste/sub'); adb('push', 'jogo.zip', '/sdcard/AAA_Teste/jogo.zip')
if api >= 30: sh(f'appops set {PKG} MANAGE_EXTERNAL_STORAGE allow')
else: sh(f'pm grant {PKG} android.permission.READ_EXTERNAL_STORAGE'); sh(f'pm grant {PKG} android.permission.WRITE_EXTERNAL_STORAGE')
if api >= 33: sh(f'pm grant {PKG} android.permission.POST_NOTIFICATIONS')
sh('logcat -c', check=False)
sh(f'am start -W -n {PKG}/.MainActivity'); time.sleep(3); shot('1_abriu')
tap('START'); shot('2_pastas'); tap('AAA_Teste'); tap('Use this folder'); time.sleep(2); shot('3_ligado')
assert has('Server on'), nodes()

class F(ftplib.FTP):
    def makepasv(self):
        h, p = super().makepasv(); adb('forward', f'tcp:{p}', f'tcp:{p}'); return '127.0.0.1', p
adb('forward', 'tcp:2121', 'tcp:2121')
f = F(); f.encoding = 'utf-8'; f.connect('127.0.0.1', 2121, timeout=60); f.login()
names = dict(f.mlsd()); assert 'jogo.zip' in names and 'sub' in names, names
h = hashlib.sha256(); t = time.time(); f.retrbinary('RETR jogo.zip', h.update, 1 << 18)
assert h.hexdigest() == want; print('arquivo inteiro igual, %.1fs' % (time.time() - t))
got = bytearray(); f.retrbinary('RETR jogo.zip', got.extend, 1 << 18, rest=20 << 20)
assert bytes(got) == data[20 << 20:]; print('continuar do meio: igual')
for bad in ('SIZE ../../../../system/build.prop', 'DELE jogo.zip', 'SIZE /../AAA_Teste/../../x'):
    try: f.sendcmd(bad); raise SystemExit('deveria recusar: ' + bad)
    except ftplib.error_perm: pass
print('não sai da pasta e não apaga')
time.sleep(2); shot('4_enviou')

# tela apagada: o servidor continua
sh('input keyevent 26'); time.sleep(8); f.voidcmd('NOOP'); assert f.size('jogo.zip') == len(data); print('tela apagada: continua ligado')
sh('input keyevent 224'); sh('wm dismiss-keyguard', check=False); time.sleep(2)
tap('Show or hide'); shot('5_escondido')
txt = ' '.join(a for a, _, _ in nodes()); assert '****' in txt and '2121' not in txt and 'AAA_Teste' not in txt, txt
print('olhinho: escondeu'); tap('Show or hide')
prev = 'Language'
for i, (name, on, lang) in enumerate((('Português', 'Servidor ligado', 'Idioma'), ('Español', 'Servidor encendido', 'Idioma'), ('日本語', 'サーバー稼働中', '言語'), ('中文', '服务器已开启', '语言'), ('English', 'Server on', 'Language'))):
    tap(prev + ': '); tap(name); prev = lang   # o botão se chama "Idioma: nome"
    shot(f'6_{i}'); assert has(on) or has({'Português': 'conectado', 'Español': 'conectado', '日本語': '接続中', '中文': '已连接', 'English': 'connected'}[name]), nodes()
print('cinco idiomas ok')
f.close(); tap('STOP'); time.sleep(1); assert has('Server off'), nodes()
try: g = F(); g.connect('127.0.0.1', 2121, timeout=5); raise SystemExit('ainda ligado')
except (OSError, EOFError): print('desligar: ok')
log = sh('logcat -d -s AndroidRuntime:E'); assert PKG not in log, log
print('TUDO PASSOU na API', api)
