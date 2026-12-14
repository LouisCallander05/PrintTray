import unittest
from pathlib import Path
from xml.etree import ElementTree as ET
from release_identity import validate

class ReleaseIdentityTests(unittest.TestCase):
    def test_inspection_and_signed_expectations(self):
        xml = Path(__file__).with_name('AppxManifest.xml').read_bytes()
        name, version = 'CN=SchoolPrint Pilot', '1.4.1.0'
        self.assertEqual(ET.fromstring(xml).find('{*}Identity').get('Name'), 'PrintTray')
        validate(xml, name, version, False, False)
        with self.assertRaises(ValueError): validate(xml, name, version, True, False)
        with self.assertRaises(ValueError): validate(xml, name, version, False, True)
        for token, replacement in [(b'Name="PrintTray"', b'Name="SchoolPrint.Tray"'), (b'Name="PrintTray"', b'Name="printtray"'), (b'SchoolPrint Pilot', b'Other Pilot'), (version.encode(), b'1.3.0.0'), (b'Id="Tray"', b'Id="Other"'), (b'SchoolPrintTrayStartup', b'OtherStartup'), (b'Enabled="true"', b'Enabled="false"')]:
            with self.subTest(token=token), self.assertRaises(ValueError):
                validate(xml.replace(token, replacement, 1), name, version, False, False)
        signed = xml.replace(name.encode(), b'CN=Staging')
        validate(signed, 'CN=Staging', version, True, True)
if __name__ == '__main__': unittest.main()
