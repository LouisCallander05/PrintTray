"""Validate the checked-in package template; optionally compare a packed MSIX to the publish folder."""
import sys, struct, zipfile, hashlib
from pathlib import Path, PureWindowsPath
from xml.etree import ElementTree as ET
root = Path(__file__).resolve().parent
assert (root/'AppxManifest.xml').is_file(), 'Missing package template'
def check(xml, read):
    m = ET.fromstring(xml)
    identity = m.find('{*}Identity')
    assert identity.get('Name') == 'PrintTray' and identity.get('ProcessorArchitecture') == 'x64'
    app = m.find('.//{*}Application'); ext = app.find('.//{*}Extension')
    for node in [app,ext]:
        assert node.get('Executable')=='SchoolPrint.Tray.exe' and node.get('EntryPoint')=='Windows.FullTrustApplication'
    assert ext.get('Category')=='windows.startupTask' and ext.find('{*}StartupTask').get('Enabled')=='true'
    assert any(n.get('Name')=='runFullTrust' for n in m.findall('.//{*}Capability'))
    v = app.find('{*}VisualElements'); logos = [(m.find('{*}Properties/{*}Logo').text,50),(v.get('Square44x44Logo'),44),(v.get('Square150x150Logo'),150)]
    for name,size in logos:
        png = read(PureWindowsPath(name).as_posix()); assert png.startswith(b'\x89PNG\r\n\x1a\n') and struct.unpack('>II',png[16:24])==(size,size)
template = (root/'AppxManifest.xml').read_bytes()
release = ET.fromstring(template).find('{*}Identity').get('Version')
assert release == '1.4.1.0', 'Unexpected pilot template version'
assert f"$Version = '{release}'" in (root/'Build-Msix.ps1').read_text(), 'Signing script default disagrees with template'
check(template,lambda n:(root/n).read_bytes())
if len(sys.argv)>1:
    with zipfile.ZipFile(sys.argv[1]) as z:
        check(z.read('AppxManifest.xml'),z.read)
        assert 'AppxBlockMap.xml' in z.namelist() and '[Content_Types].xml' in z.namelist(); assert z.testzip() is None
        with z.open('SchoolPrint.Tray.exe') as f:
            h=hashlib.sha256(); header=f.read(4096); off=struct.unpack_from('<I',header,60)[0]; assert header[:2]==b'MZ' and header[off:off+6]==b'PE\0\0\x64\x86';h.update(header)
            for chunk in iter(lambda:f.read(1048576),b''): h.update(chunk)
        with open(Path(sys.argv[2])/'SchoolPrint.Tray.exe','rb') as f: assert h.digest()==hashlib.file_digest(f,'sha256').digest()
print('Package layout OK')
