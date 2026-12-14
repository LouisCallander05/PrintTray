"""Check the release identity and signature *presence*, never the trust chain."""
import argparse
import zipfile
from xml.etree import ElementTree as ET

NS = {'p':'http://schemas.microsoft.com/appx/manifest/foundation/windows10',
      'd':'http://schemas.microsoft.com/appx/manifest/desktop/windows10'}

def validate(xml, publisher, version, expect_signature, has_signature):
    manifest = ET.fromstring(xml)
    def one(parent, path, expected):
        nodes = parent.findall(path, NS)
        if len(nodes) != 1 or any(nodes[0].get(k) != v for k, v in expected.items()):
            raise ValueError('Unexpected package declaration: ' + path)
        return nodes[0]
    one(manifest, 'p:Identity', dict(Name='PrintTray', Publisher=publisher,
                                      Version=version, ProcessorArchitecture='x64'))
    entry = dict(Executable='SchoolPrint.Tray.exe', EntryPoint='Windows.FullTrustApplication')
    app = one(manifest, 'p:Applications/p:Application', dict(Id='Tray', **entry))
    ext = one(app, 'p:Extensions/d:Extension', dict(Category='windows.startupTask', **entry))
    one(ext, 'd:StartupTask', dict(TaskId='SchoolPrintTrayStartup', Enabled='true'))
    if expect_signature != has_signature:
        raise ValueError('Signature entry presence differs from expected release mode')

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('msix'); parser.add_argument('--publisher', required=True)
    parser.add_argument('--version', required=True)
    parser.add_argument('--mode', choices=('unsigned', 'signed'), required=True)
    args = parser.parse_args()
    with zipfile.ZipFile(args.msix) as z:
        validate(z.read('AppxManifest.xml'), args.publisher, args.version, args.mode == 'signed',
                 'AppxSignature.p7x' in z.namelist())
    print('Identity, version, startup declaration and signature entry mode match. Trust and startup NOT tested.')
