"""Read-only MSI inspection and byte comparison to the published payload."""
import csv,hashlib,re,struct,subprocess,sys,tempfile
from pathlib import Path
from io import StringIO
msi,exe=map(lambda x:Path(x).resolve(),sys.argv[1:]); check=subprocess.check_output
assert sys.flags.optimize==0
info=lambda *cmd:check(['msiinfo',cmd[0],msi,*cmd[1:]],text=True)
def rows(table):
    raw=list(csv.reader(StringIO(info('export',table)),delimiter='\t'));return [dict(zip(raw[0],r)) for r in raw[3:]]
props={r['Property']:r['Value'] for r in rows('Property')};summary=info('suminfo');print(summary)
assert 'Template: x64;1033' in summary and int(re.search(r'Source: (\d+)',summary)[1])&10==10
family='{F0E2D91C-38D1-4C73-BFA5-E3AF30A82F90}'
assert props['UpgradeCode']==family and props['ProductVersion']=='1.4.1' and props['ProductCode']=='{DF71F235-B59D-4CF1-9795-226DC9E74A87}' and 'ALLUSERS' not in props
assert all(not rows(t) for t in ['CustomAction','ServiceInstall','ServiceControl','Environment','IniFile','RemoveIniFile','Binary']);assert len(rows('RemoveFile'))==1 and not rows('RemoveFile')[0]['FileName'] and rows('RemoveFile')[0]['DirProperty']=='INSTALLDIR'
assert {r['Condition'] for r in rows('LaunchCondition')}=={'Installed OR NOT BLOCKPRODUCTS','Installed OR (VersionNT64 AND NOT ALLUSERS)'}
assert {(r['UpgradeCode'],r['ActionProperty'],r['VersionMin'],r['VersionMax'],r['Attributes']) for r in rows('Upgrade')}=={(family,'OLDERPRODUCTS','0.0.0','1.4.1','256'),(family,'BLOCKPRODUCTS','1.4.1','','258')}
seq={r['Action']:int(r['Sequence']) for r in rows('InstallExecuteSequence')};assert seq['FindRelatedProducts']<seq['LaunchConditions']<seq['InstallInitialize']<seq['RemoveExistingProducts']<seq['ProcessComponents']
assert all(r['Root']=='1' and r['Key']=='Software\\PrintTray\\LocalLabMSI' for r in rows('Registry')) and len(rows('Registry'))==2
assert {r['Attributes'] for r in rows('Component')}=={'260'} and len(rows('Component'))==2
s,=rows('Shortcut');assert (s['Directory_'],s['Name'],s['Target'],s['Arguments'],s['WkDir'])==('ProgramMenuFolder','PrintTray Local Lab','[#LabExe]','','INSTALLDIR')
d={r['Directory']:(r['Directory_Parent'],r['DefaultDir']) for r in rows('Directory')};assert d['INSTALLDIR']==('ProgramsDir','PrintTray Local Lab') and d['ProgramsDir']==('LocalAppDataFolder','Programs')
f,=rows('File');assert f['File']=='LabExe' and int(f['FileSize'])==exe.stat().st_size and f['FileName']==exe.name
assert rows('Media')[0]['Cabinet']=='#payload.cab' and 'payload.cab' in info('streams').splitlines();print('PASS: per-user x64 database, HKCU, Start shortcut, major-upgrade ordering and no printer/launch actions')
sha=lambda p:hashlib.file_digest(p.open('rb'),'sha256').hexdigest()
with tempfile.TemporaryDirectory() as tmp:
    subprocess.run(['msiextract','-C',tmp,msi],check=True); extracted=[p for p in Path(tmp).rglob('*') if p.is_file()];assert len(extracted)==1 and extracted[0].name==exe.name and sha(extracted[0])==sha(exe)
b=exe.read_bytes();pe=struct.unpack_from('<I',b,60)[0]; assert b[pe:pe+6]==b'PE\0\0\x64\x86' and struct.unpack_from('<H',b,pe+24+68)[0]==2
assert struct.pack('<6I',0xfeef04bd,65536,65540,65536,65540,65536) in b
sig=bytes.fromhex('8b1202b96a612038727b930214d7a03213f5b9e6efae3318ee3b2dce24b36aae');i=b.index(sig);off=struct.unpack_from('<Q',b,i-8)[0];assert 0<off<len(b);major,minor,n=struct.unpack_from('<IIi',b,off);assert n>20 and major>=6
for name in [b'SchoolPrint.LocalLab.dll',b'System.Private.CoreLib.dll',b'System.Windows.Forms.dll',b'Core.dll']:assert bytes([len(name)])+name in b[off:]
print(f'PASS: single embedded file; x64 Windows GUI, 1.4.1.0 version resource, .NET bundle ({n} entries); extracted EXE SHA-256 {sha(exe)}');print('MSI SHA-256',sha(msi))
