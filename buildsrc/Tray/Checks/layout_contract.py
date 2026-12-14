"""Source guards for scale ownership; not a Windows rendering test."""
from pathlib import Path
import xml.etree.ElementTree as ET

tray = Path(__file__).resolve().parents[1]
source = (tray / 'StatusWindow.cs').read_text()
assert ET.parse(tray / 'Tray.csproj').findtext('.//ApplicationHighDpiMode') == 'PerMonitorV2', 'No per-monitor DPI declaration'
ctor = source[source.index('internal StatusWindow('):source.index('internal void ShowPrinters')]
assert ctor.index('SuspendLayout();') < ctor.index('AutoScaleDimensions') < ctor.index('ResumeLayout('), 'Scale baseline must cover construction'
assert 'SizeType.Absolute,152' not in source, 'Rail width must follow the navigation buttons'
view = source[source.index('private void SelectView'):source.index('private async Task LoadHistoryAsync')]
for mutation in ('Scale(', 'Font =', 'Size =', 'Controls.Add', 'Controls.Clear'):
    assert mutation not in view, f'View switch changes geometry: {mutation}'
assert 'PlaceholderText' in source and 'search.TextChanged' in source, 'Missing interactive search'
assert 'LinkLabel refresh' in source, 'Refresh should be a native link'
host = (tray / 'Program.cs').read_text()
items = [line.strip() for line in host.splitlines() if 'menu.Items.Add(' in line]
assert len(items) == 2 and 'Add(sync)' in items[0] and 'View printers' in items[1], 'Tray should have just Refresh printers, View printers in order'
print('PASS construction baseline, rail sizing, navigation geometry and tray menu guards')
