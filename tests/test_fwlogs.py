import unittest, tempfile, subprocess, sys, pathlib, json, csv, xml.etree.ElementTree as ET
ROOT=pathlib.Path(__file__).resolve().parents[1]
class CollectorTest(unittest.TestCase):
    def test_saved_world(self):
        with tempfile.TemporaryDirectory() as td:
            d=pathlib.Path(td); r=ET.Element('World'); g=ET.SubElement(r,'MyObjectBuilder_EntityBase'); ET.SubElement(g,'DisplayName').text='FW-Miner-Mk4-02'; b=ET.SubElement(ET.SubElement(g,'CubeBlocks'),'Block'); ET.SubElement(b,'CustomName').text='CPU-FWNavigation'; ET.SubElement(b,'EntityId').text='123'; ET.SubElement(b,'Storage').text='FWREC1\nNONE\nON\nE|test event\nS|2026-01-01T00:00:00Z t=1.0 | speed=0.0|mass=1000\n'; ET.ElementTree(r).write(d/'test.sbs')
            subprocess.run([sys.executable,str(ROOT/'tools/fwlogs.py'),str(d/'test.sbs'),'--out',str(d/'out')],check=True,capture_output=True)
            meta=json.loads((d/'out/diagnostics.json').read_text()); self.assertEqual((meta['samples'],meta['events']),(1,1)); self.assertEqual((d/'out/events.log').read_text(),'test event\n')
            with (d/'out/flight.csv').open() as f: self.assertEqual(next(csv.DictReader(f))['speed'],'0.0')
    def test_missing_block(self):
        with tempfile.TemporaryDirectory() as td:
            f=pathlib.Path(td)/'test.sbs'; f.write_text('<World/>'); r=subprocess.run([sys.executable,str(ROOT/'tools/fwlogs.py'),str(f),'--out',td],capture_output=True); self.assertNotEqual(r.returncode,0)
if __name__=='__main__': unittest.main()
