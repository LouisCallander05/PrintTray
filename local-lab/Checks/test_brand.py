"""Check that source packages and all GUI surfaces use the shared brand asset."""
import sys
import unittest
from pathlib import Path
from xml.etree import ElementTree as ET

LAB = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(LAB))
import package_lab


class BrandTests(unittest.TestCase):
    def test_application_and_runtime_share_the_packaged_icon(self):
        project = ET.parse(LAB / 'Tray/Tray.csproj')
        asset = LAB.parent / 'buildsrc/Brand/PrintTray.ico'
        app_icon = project.findtext('.//ApplicationIcon')
        self.assertIsNotNone(app_icon)
        self.assertEqual((LAB / 'Tray' / app_icon).resolve(), asset)
        resource = project.find(".//EmbeddedResource[@LogicalName='PrintTray.ico']")
        self.assertIsNotNone(resource)
        self.assertIn(resource.attrib['Include'], [app_icon, '$(ApplicationIcon)'])
        self.assertEqual(package_lab.brand_asset, asset)


if __name__ == '__main__':
    unittest.main()
