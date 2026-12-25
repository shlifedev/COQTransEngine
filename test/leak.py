# test/leak.py 이름 example|ko : 모은 글에서 공식 틀 밖의 영어(예시 언어) 또는 남은 영어(한국어)를 센다
import sys,glob,re,os,collections
n,mode=sys.argv[1:3]; D=os.path.join(os.path.dirname(__file__),'..','run',n,'t'); tot=0; bad=collections.OrderedDict(); per=collections.Counter(); seen=set()
for f in sorted(glob.glob(D+'/s-*.txt')):
    for l in open(f,encoding='utf-8'):
        l=l.rstrip('\n'); path=''
        if 'history' in f:
            c=l.split('\t'); 
            if len(c)<3 or c[1] not in ('gospel','tombInscription'): continue
            l=c[2]
        elif '\t' in l: path,l=l.split('\t',1)
        for s in ([l.replace('\\n',' ')] if path or 'history' in f else [l]):
            s=re.sub(r'\{\{[^|{}]*\||\}\}|[&^][a-zA-Z]|<[^>]*>','',s).strip(); s=re.sub(r'^(이름|짧은 이름|the|설명): ?','',s)
            if not re.search('[A-Za-z]{2}|[가-힣]|▶',s) or s in seen or s.startswith('== '): continue
            seen.add(s); tot+=1
            head=s.split('▶')[0]
            leak=re.search('[A-Za-z]{2}',head) if mode=='example' else re.search(r'[A-Za-z]{3,}',s)
            if leak: bad[s]=(os.path.basename(f)[2:-4],path.split('/')[-1]); per[os.path.basename(f)[2:-4]]+=1
print(n,'서로 다른 줄',tot,'새는 줄',len(bad),f'{len(bad)/max(tot,1):.1%}',dict(per))
for s,(f,p) in list(bad.items())[:int(sys.argv[3]) if len(sys.argv)>3 else 40]: print(f'  [{f}] {s[:150]}')
