#!/usr/bin/env python3
"""Extract FWREC1 from a local save or a read-only kubectl cat."""
import argparse, csv, json, subprocess, sys, pathlib, xml.etree.ElementTree as ET
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('save',nargs='?',help='Local SBS file; omit to read Kubernetes')
p.add_argument('--grid',default='FW-Miner-Mk4-02')
p.add_argument('--out',default='FW-logs')
p.add_argument('--namespace',default='space-engineers')
p.add_argument('--workload',default='deploy/space-engineers-server')
p.add_argument('--remote',default='/opt/se-instance/Saves/MES/SANDBOX_0_0_0_.sbs')
a=p.parse_args()
try:
 root=ET.parse(a.save).getroot() if a.save else ET.fromstring(subprocess.check_output(['kubectl','-n',a.namespace,'exec',a.workload,'--','cat',a.remote]))
 matches=[b for g in root.iter('MyObjectBuilder_EntityBase') if g.findtext('DisplayName')==a.grid for b in g.findall('./CubeBlocks/*') if b.findtext('CustomName')=='CPU-FWNavigation']
 if len(matches)!=1: raise ValueError(f'Expected one NSS block on {a.grid}, found {len(matches)}')
 b=matches[0]; raw=b.findtext('Storage',''); lines=raw.splitlines()
 if len(lines)<3 or lines[0]!='FWREC1': raise ValueError('Unsupported or absent FWREC1 storage')
 samples=[]; events=[]
 for line in lines[3:]:
  if line.startswith('E|'): events.append(line[2:])
  elif line.startswith('S|'):
   stamp,sep,body=line[2:].partition(' | ')
   utc,_,t=stamp.partition(' t='); row={'utc':utc,'session_s':t}
   for field in body.split('|'):
    k,eq,v=field.partition('=')
    if eq: row[k]=v
   samples.append(row)
 out=pathlib.Path(a.out); out.mkdir(parents=True,exist_ok=True)
 (out/'storage.raw').write_text(raw,encoding='utf-8')
 (out/'events.log').write_text('\n'.join(events)+'\n',encoding='utf-8')
 fields=list(dict.fromkeys(k for r in samples for k in r)) or ['utc','session_s']
 with (out/'flight.csv').open('w',newline='',encoding='utf-8') as f:
  w=csv.DictWriter(f,fieldnames=fields); w.writeheader(); w.writerows(samples)
 meta={'grid':a.grid,'block_id':b.findtext('EntityId'),'recovery':lines[1],'recorder':lines[2],'samples':len(samples),'events':len(events),'first_sample':samples[0]['utc'] if samples else None,'last_sample':samples[-1]['utc'] if samples else None,'source':a.save or a.remote}
 (out/'diagnostics.json').write_text(json.dumps(meta,indent=2),encoding='utf-8')
 print(json.dumps(meta,indent=2)); print('Output:',out)
except (OSError,ET.ParseError,ValueError,subprocess.CalledProcessError) as e:
 sys.exit(f'fwlogs: {e}')
