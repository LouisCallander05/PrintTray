"""Build/verify only; never installs software or touches printer connections."""
import argparse, hashlib, os, shutil, struct, subprocess, sys, tempfile, zipfile
from pathlib import Path

lab=Path(__file__).resolve().parent
root=lab.parent
core=root/'buildsrc/Core'
brand_asset=root/'buildsrc/Brand/PrintTray.ico'
sha=lambda b: hashlib.sha256(b).hexdigest()
def files():
    return {p.name:p.read_bytes() for p in sorted(core.iterdir()) if p.is_file() and p.suffix in ('.cs','.csproj','.props','.targets')}
def verify_production(a,b):
    with zipfile.ZipFile(a) as x, zipfile.ZipFile(b) as y:
        records={s:n for s,n in (k.split('  ',1) for k in x.read('CORE-SHA256.txt').decode().splitlines())}
        for digest,name in records.items():
            matches=[k for k in y.namelist() if k==f'Core/{name}' or k.endswith(f'/Core/{name}')]
            if len(matches)!=1 or sha(y.read(matches[0]))!=digest or sha(x.read('source/buildsrc/Core/'+name))!=digest: raise SystemExit('Core mismatch: '+name)
        prod={n.rsplit('/',1)[-1] for n in y.namelist() if '/Core/' in '/'+n and Path(n).suffix in ('.cs','.csproj','.props','.targets')}
        if prod!=set(records.values()):raise SystemExit('Production core file list differs')
    print('Verified identical production/lab core: '+', '.join(records.values()))

def build(out):
    out=Path(out).resolve();out.parent.mkdir(parents=True,exist_ok=True)
    if out.suffix.lower()!='.zip': raise SystemExit('Expected a ZIP output')
    dot=os.getenv('DOTNET') or shutil.which('dotnet') or str(root/'sdk/dotnet'); original=files()
    brand_bytes=brand_asset.read_bytes()
    with tempfile.TemporaryDirectory(dir=out.parent) as td:
        d=Path(td); pub=d/'publish'; options=['-c','Release','--artifacts-path',str(d/'artifacts'),'-p:NuGetAudit=false']
        for proj in [root/'buildsrc/Tests/Tests.csproj',lab/'Checks/Checks.csproj']:
            subprocess.run([dot,'run','--project',str(proj),*options],check=True)
        subprocess.run([dot,'publish',str(lab/'Tray/Tray.csproj'),*options,'-r','win-x64','--self-contained','true','-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:DebugType=None','-o',str(pub)],check=True)
        exe=pub/'SchoolPrint.LocalLab.exe'; binary=exe.read_bytes(); pe=struct.unpack_from('<I',binary,60)[0]
        if binary[pe:pe+6]!=b'PE\0\0\x64\x86' or any(f!=exe and f.suffix!='.pdb' for f in pub.iterdir()):raise SystemExit('Not a single-file x64 Windows publish')
        if original!=files():raise SystemExit('Production core changed during build; rerun.')
        content={'SchoolPrint.LocalLab.exe':binary,'CORE-SHA256.txt':''.join(f'{sha(data)}  {k}\n' for k,data in original.items()).encode()}
        if brand_asset.read_bytes()!=brand_bytes:raise SystemExit('Brand icon changed during build; rerun.')
        content['source/buildsrc/Brand/PrintTray.ico']=brand_bytes
        for k in ('README.md','lab-printers.txt'):
            f=lab/k if (lab/k).is_file() else root.parent/k; content[k]=f.read_bytes()
        for k,data in original.items():content['source/buildsrc/Core/'+k]=data
        for folder in [lab/'Tray',lab/'Checks',root/'buildsrc/Tests']:
            for f in sorted(folder.iterdir()):
                if f.is_file() and f.suffix in ('.cs','.csproj','.manifest','.py'):content['source/'+f.relative_to(root).as_posix()]=f.read_bytes()
        content['source/local-lab/package_lab.py']=Path(__file__).read_bytes()
        tmp=d/'archive.zip'
        with zipfile.ZipFile(tmp,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
            for n,data in sorted(content.items()):z.writestr(n,data)
        with zipfile.ZipFile(tmp) as z:
            if z.testzip() or set(z.namelist())!=set(content) or any(sha(z.read(n))!=sha(data) for n,data in content.items()):raise SystemExit('Archive verification failed')
        os.replace(tmp,out);print(sha(out.read_bytes()),out)
if __name__=='__main__':
    if len(sys.argv)==4 and sys.argv[1]=='--verify-production':verify_production(*sys.argv[2:])
    elif len(sys.argv)==2:build(sys.argv[1])
    else:sys.exit('Usage: package_lab.py OUTPUT.zip | --verify-production LAB.zip PRODUCTION-SOURCE.zip')
