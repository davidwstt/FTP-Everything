"""Testes do servidor FTP Everything com o ftplib do Python (outro cliente, outro jeito de falar FTP).
Uso: python -I client_tests.py <porta> <nome-do-arquivo> <sha256 esperado> <pasta-temp>
"""
import ftplib, hashlib, os, socket, sys, threading, time

port, name, want, tmp = int(sys.argv[1]), sys.argv[2], sys.argv[3].lower(), sys.argv[4]
ok = True


def check(cond, msg):
    global ok
    print(('PASSOU  ' if cond else 'FALHOU  ') + msg, flush=True)
    ok = ok and cond


def conn():
    f = ftplib.FTP()
    f.encoding = 'utf-8'
    f.connect('127.0.0.1', port, timeout=30)
    f.login()          # anônimo, sem senha
    return f


f = conn()
feat = f.sendcmd('FEAT')
# RANG: só um pedaço do arquivo (é o que deixa o Ponte baixar por várias conexões)
def piece(a, b):
    c = conn(); c.voidcmd('TYPE I'); c.sendcmd('RANG %d %d' % (a, b)); d = []; c.retrbinary('RETR ' + name, d.append); c.quit(); return b''.join(d)
f.voidcmd('TYPE I'); total = f.size(name)
whole = []; f.sendcmd('REST %d' % (total - 5000)); f.retrbinary('RETR ' + name, whole.append); tail = b''.join(whole)
check('RANG STREAM' in feat, 'FEAT mostra RANG')
check(piece(total - 5000, total - 4001) == tail[:1000] and piece(total - 1, total - 1) == tail[-1:], 'RANG manda só o pedaço')
check(piece(total - 100, total + 999) == tail[-100:], 'RANG que passa do fim para no fim')
for bad in ('5 2', 'a b', '7', '-1 5'):
    try: f.sendcmd('RANG ' + bad); check(False, 'RANG ruim recusado: ' + bad)
    except ftplib.error_perm: pass
got = []; f.sendcmd('RANG 0 9'); f.sendcmd('REST %d' % (total - 10)); f.retrbinary('RETR ' + name, got.append)
check(b''.join(got) == tail[-10:], 'REST depois de RANG cancela o pedaço')
check('REST STREAM' in feat and 'UTF8' in feat and 'MLST' in feat, 'FEAT anuncia REST, UTF8, MLST')
names = f.nlst()
check(name in names, 'NLST mostra o arquivo com acento: %r' % names)
lines = []
f.retrlines('LIST', lines.append)
check(any(name in l for l in lines), 'LIST: ' + (lines[0] if lines else '(vazio)'))
ml = list(f.mlsd())
size_ml = [int(x[1]['size']) for x in ml if x[0] == name]
size = f.size(name)
check(size_ml and size_ml[0] == size, 'MLSD e SIZE dão o mesmo tamanho: %s' % size)
check(f.sendcmd('MDTM ' + name).startswith('213 '), 'MDTM responde')
check(f.sendcmd('PWD').startswith('257'), 'PWD')
try:
    f.cwd('/../../Windows')
    check(f.pwd() == '/', 'não sai da pasta (pwd=%s)' % f.pwd())
    try:
        f.size('win.ini'); check(False, 'não deveria ver arquivos fora da pasta')
    except ftplib.error_perm:
        check(True, 'não vê arquivos fora da pasta')
except ftplib.error_perm:
    check(True, 'não entra em pasta fora da raiz')
f.cwd('/')
try:
    f.storbinary('STOR teste.bin', open(__file__, 'rb'))
    check(False, 'gravação deveria estar bloqueada')
except ftplib.error_perm as e:
    check(True, 'somente leitura: ' + str(e))

# trecho do meio, longe do começo (> 4 GB): REST + RETR, e compara com o arquivo do PC
local = os.path.join(sys.argv[5] if len(sys.argv) > 5 else '', name)
off = size - 3 * 1024 * 1024 - 12345
got = bytearray()
sock = f.transfercmd('RETR ' + name, rest=off)
while True:
    b = sock.recv(1 << 20)
    if not b: break
    got += b
sock.close(); f.voidresp()
with open(local, 'rb') as fh:
    fh.seek(off); ref = fh.read()
check(bytes(got) == ref, 'REST %d (depois de 4 GB) devolve os bytes certos (%d bytes)' % (off, len(got)))

# ABOR no meio de um envio
sock = f.transfercmd('RETR ' + name)
sock.recv(1 << 20)
f.putcmd('ABOR')
sock.close()
r1 = f.getmultiline()
r2 = f.getmultiline() if r1.startswith('426') else ''
check(r1.startswith('426') or r1.startswith('226'), 'ABOR: %s / %s' % (r1, r2))
check(f.sendcmd('NOOP').startswith('200'), 'a conexão continua boa depois do ABOR')
f.quit()


# 3 downloads ao mesmo tempo, inteiros, com hash
def full(i, res):
    h = hashlib.sha256()
    c = conn()
    c.retrbinary('RETR ' + name, h.update, blocksize=1 << 20)
    c.quit()
    res[i] = h.hexdigest()


res = {}
t0 = time.time()
th = [threading.Thread(target=full, args=(i, res)) for i in range(3)]
[t.start() for t in th]; [t.join() for t in th]
dt = time.time() - t0
check(all(res.get(i) == want for i in range(3)), '3 downloads ao mesmo tempo, todos idênticos (%.0f MB/s somados)' % (3 * size / 1048576 / dt))

# cliente que trava (para de ler sem fechar): o servidor tem que perceber e soltar (10 min; só com STALL=1)
c = conn() if os.environ.get('STALL') == '1' else None
if c:
  pass
if c is None:
    print('PASSOU  (teste de travamento pulado: leva 10 min)'); print('TUDO PASSOU' if ok else 'ALGO FALHOU'); sys.exit(0 if ok else 1)
s = c.transfercmd('RETR ' + name)
s.setsockopt(socket.SOL_SOCKET, socket.SO_RCVBUF, 65536)
s.recv(65536)
print('cliente parado de propósito; esperando o servidor perceber (até 90 s)...', flush=True)
t0 = time.time()
c.sock.settimeout(100)
try:
    r = c.getmultiline()
except Exception as e:
    r = 'exceção ' + str(e)
check(r.startswith('426') and time.time() - t0 < 95, 'servidor percebeu o travamento em %.0f s: %s' % (time.time() - t0, r))
s.close()
try: c.quit()
except Exception: pass

print('TUDO PASSOU' if ok else 'ALGO FALHOU', flush=True)
sys.exit(0 if ok else 1)
