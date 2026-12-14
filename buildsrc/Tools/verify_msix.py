"""Read-only check of the files & block map in the pilot MSIX. Not signature or Windows validation."""
import base64
import hashlib
import struct
import sys
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path


def verify(path):
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None, 'ZIP CRC error'
        names = z.namelist()
        assert len({s.casefold() for s in names}) == len(names), 'duplicate entry'
        manifest = ET.fromstring(z.read('AppxManifest.xml'))
        apps = manifest.findall('.//{*}Application')
        assert len(apps) == 1
        exe = apps[0].attrib['Executable'].replace('\\','/')
        assert exe == 'SchoolPrint.Tray.exe', exe
        pe = z.read(exe); off = struct.unpack_from('<I',pe,0x3c)[0]
        assert pe[:2] == b'MZ' and pe[off:off+4] == b'PE\0\0'
        assert struct.unpack_from('<H',pe,off+4)[0] == 0x8664, 'not Windows x64'
        assert any('StartupTask' in n.tag for n in manifest.iter()), 'startup registration missing'
        bm=ET.fromstring(z.read('AppxBlockMap.xml'))
        assert bm.attrib['HashMethod'].endswith('#sha256')
        seen=set();blocks=0
        for file in bm:
            name=file.attrib['Name'].replace('\\','/');seen.add(name);data=z.read(name)
            assert len(data)==int(file.attrib['Size']),name
            expected=[base64.b64encode(hashlib.sha256(data[i:i+65536]).digest()).decode() for i in range(0,len(data),65536)]
            assert expected==[b.attrib['Hash'] for b in file],name
            blocks+=len(expected)
        exempt={'AppxBlockMap.xml','[Content_Types].xml','AppxSignature.p7x'}
        assert set(names)-exempt<=seen, set(names)-exempt-seen
        print(f'{Path(path).name}: Windows x64 PE; startup task; {len(seen)} mapped files, {blocks} SHA-256 blocks verified. Signature and installation NOT tested.')

if __name__ == '__main__': verify(sys.argv[1])
