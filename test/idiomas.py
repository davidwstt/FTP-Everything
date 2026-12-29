# confere as traduções: todo L.T / L.F existe na tabela e os {0} batem em todos os idiomas
import re,os,sys
os.chdir(os.path.dirname(os.path.abspath(__file__))+'/..'); S=r'"((?:[^"\\]|\\.)*)"'; bad=0
t=open('Idiomas.cs',encoding='utf-8').read(); rows=[[m[0]]+re.findall(S,m[1]) for m in re.findall(r'\{ '+S+r', new\[\] \{(.*?)\} \},',t)]
for r in rows:
    if len(r)!=5 or any(sorted(re.findall(r'\{\d\}',x))!=sorted(re.findall(r'\{\d\}',r[0])) for x in r): print('formato',r); bad+=1
src=''.join(open(p,encoding='utf-8-sig').read() for p in('FTPEverything.cs','FtpServer.cs'))
used=set(re.findall(r'\b(?:L\.[TF]|Tr|Lab|Col)\('+S,src)); keys={r[0] for r in rows}
for u in used-keys: print('falta',u); bad+=1
print(len(rows),len(used),'OK' if not bad else 'FALHA'); sys.exit(bad>0)
