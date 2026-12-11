#!/usr/bin/env python3
"""Package current PB sources, without modifying them."""
import json, zipfile, pathlib, argparse
ROOT=pathlib.Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser(); p.add_argument('--out',type=pathlib.Path,default=ROOT/'dist'); a=p.parse_args()
a.out.mkdir(parents=True,exist_ok=True)
for name,meta in json.loads((ROOT/'versions.json').read_text()).items():
    folder=ROOT/'scripts'/name
    assert (folder/'Script.cs').is_file(), name
    label=f"{name}-v{meta['version']}"
    with zipfile.ZipFile(a.out/(label+'.zip'),'w',zipfile.ZIP_DEFLATED) as z:
        for f in sorted(folder.iterdir()):
            if f.is_file(): z.write(f,f'{label}/{f.name}')
    print(a.out/(label+'.zip'))
