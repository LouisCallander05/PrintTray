import unittest
from pathlib import Path

class WindowsSurface(unittest.TestCase):
    def test_primary_actions_and_navigation(self):
        src=(Path(__file__).resolve().parents[1]/'Tray/Program.cs').read_text()
        self.assertLess(src.index('menu.Items.Add("Refresh printers"'),src.index('menu.Items.Add("View printers"'))
        src+=(Path(__file__).resolve().parents[1]/'Tray/LabWindow.cs').read_text()
        for name in ['"My printers"','"Logs"','"Reinstall"','"Installed"','"Install"','"…"']:
            self.assertIn(name,src)

    def test_tray_only_has_everyday_actions(self):
        src=(Path(__file__).resolve().parents[1]/'Tray/Program.cs').read_text()
        self.assertEqual(src.count('menu.Items.Add('),2)

    def test_navigation_does_not_restore_maximized_window(self):
        src=(Path(__file__).resolve().parents[1]/'Tray/Program.cs').read_text()
        self.assertNotIn('window.Show();window.WindowState=FormWindowState.Normal',src)
