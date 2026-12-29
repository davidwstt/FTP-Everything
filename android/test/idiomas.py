# confere as traduções do app: tudo que é usado existe, e os %s batem nos 5 idiomas
import re,os,sys
os.chdir(os.path.dirname(os.path.abspath(__file__))+'/../app/src/main/java/com/davidwstt/ftpeverything'); S=r'"((?:[^"\\]|\\.)*)"'; bad=0
rd=lambda p:open(p,encoding='utf-8').read()
rows=[re.findall(S,l) for l in rd('L.java').splitlines() if l.strip().startswith('a("')]
for r in rows:
    if len(r)!=5 or any(x.count('%s')!=r[0].count('%s') or x.count('%')!=x.count('%s') for x in r): print('formato',r); bad+=1
src=rd('MainActivity.java')+rd('FtpService.java'); keys={r[0] for r in rows}
used=set(re.findall(r'\bL\.[tf]\('+S,src))|{'Aparelho conectado','Servidor ligado'}
for u in used-keys: print('falta',u); bad+=1
for u in keys-used: print('sobra',u)
print(len(rows),len(used),'OK' if not bad else 'FALHA'); sys.exit(bad>0)
