import argparse, csv, hashlib, subprocess, collections
from pathlib import Path
parser=argparse.ArgumentParser(description="Compare a physical package with a Git commit")
parser.add_argument("--source", type=Path, required=True)
parser.add_argument("--repo", type=Path, required=True)
parser.add_argument("--ref", required=True)
parser.add_argument("--audit", type=Path, required=True)
parser.add_argument("--output", type=Path, required=True)
args=parser.parse_args()
src,repo,out=args.source,args.repo,args.output
for root in (src.resolve(), repo.resolve()):
 if out.resolve()==root or root in out.resolve().parents:
  parser.error("Output must be outside source and repository")
def git(*a):
 return subprocess.check_output(['git','-C',str(repo),*a])
def blob(b):
 return hashlib.sha1(b'blob '+str(len(b)).encode()+b'\0'+b).hexdigest()
tree={}
for rec in git('ls-tree','-rz',args.ref).split(b'\0'):
 if rec:
  h,p=rec.split(b'\t',1)
  if h.split()[1]==b'blob': tree[p.decode('utf-8')]=h.split()[2].decode()
previous={r['package_path']:r for r in csv.DictReader(args.audit.open(encoding='utf-8-sig'))}
files={p.relative_to(src).as_posix():p for p in src.rglob('*') if p.is_file() and '.git' not in p.parts}
rows=[]
for p in sorted(set(tree)|set(files)):
 target=tree.get(p,''); actual=''; normalized=''
 if p in files:
  b=files[p].read_bytes(); actual=blob(b)
  if b'\0' not in b[:8000]: normalized=blob(b.replace(b'\r\n',b'\n'))
 if target and target in (actual,normalized): continue
 prior=previous.get(p,{})
 if not target: kind='local-only'
 elif not actual: kind='missing-local'
 elif prior.get('working_blob')==actual and prior.get('published_blob')==target and p.endswith(('.anim','.asset','.unity','.prefab')): kind='previous-serialization-candidate'
 elif prior.get('working_blob')==actual and p.endswith(('.anim','.asset','.unity','.prefab')): kind='serialization-candidate-review-changed'
 else: kind='different'
 rows.append([p,kind,target,actual,normalized,prior.get('published_blob','')])
with out.open('x',encoding='utf-8',newline='') as f:
 w=csv.writer(f);w.writerow(['path','classification','review_blob','local_blob','lf_blob','audit_review_blob']);w.writerows(rows)
print('REF',git('rev-parse',args.ref).decode().strip(),'FILES',len(files),'TREE',len(tree),'DIFF',len(rows),collections.Counter(r[1] for r in rows))
