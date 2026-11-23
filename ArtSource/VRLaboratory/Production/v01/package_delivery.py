#!/usr/bin/env python3
"""Create portable, verified model and full-source archives from final artifacts."""
import hashlib
import json
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED

BASE=Path(__file__).resolve().parent
LAB=BASE.parents[1]


def archive(name, files, relative_root):
    out=BASE.parent/name
    files=sorted(set(p for p in files if p.suffix!='.blend1'))
    missing=[str(p) for p in files if not p.is_file()]
    assert not missing, 'Required archive files missing: '+', '.join(missing)
    with ZipFile(out,'w',ZIP_DEFLATED,compresslevel=6) as z:
        for p in files:
            z.write(p,p.relative_to(relative_root))
    with ZipFile(out) as z:
        assert z.testzip() is None
        assert len(z.namelist())==len(set(z.namelist()))==len(files)
    return {'file':str(out.relative_to(LAB)),'bytes':out.stat().st_size,
            'sha256':hashlib.sha256(out.read_bytes()).hexdigest(),'entries':len(files),'zip_crc':'PASSED'}


def main():
    m=json.loads((BASE/'manifest.json').read_text())
    v=json.loads((BASE/'audits/delivery-verification.json').read_text())
    assert v['overview']['components']==62 and v['overview']['component_caps']=='PASSED'
    for a in m['assets']:
        p=BASE/a['model']
        assert hashlib.sha256(p.read_bytes()).hexdigest()==a['sha256'],f'Stale final manifest {a["image_id"]}'
    common=[BASE/'README.md',BASE/'manifest.json',BASE/'asset-index.csv',BASE/'audits/delivery-verification.json']
    common += [BASE/a['model'] for a in m['assets']]
    common += [BASE/a['processing_report'] for a in m['assets']]
    compact=archive('vr-laboratory-models-v01.zip',common,BASE)
    source=list(common)
    for a in m['assets']:
        source.extend([BASE/a['blend_source'],BASE/a['preview']])
        if a['raw_meshy_model']:source.append(BASE/a['raw_meshy_model'])
    source+=list(BASE.glob('*.py'))+[BASE/'jobs.json',BASE/'budgets.json']
    source+=list((BASE/'tasks').glob('*.json'))+list((BASE/'audits').glob('*.json'))
    source += [BASE/'audits/assembly_previews'/f'{ident}.png' for ident in ['M01','M03','M04','P13']]
    source+=list((BASE/'processing').rglob('*.json'))
    source+=list((BASE/'textures').rglob('*.png'))
    source+=[BASE/'output/pdf/asset-review-v01.pdf']
    for pattern in ['*.md','*.csv','*.json','*.py','index.html','images/*.png','batches/*.json','refs/*.png']:
        source+=list((LAB/'Inputs/v01').glob(pattern))
    source+=[LAB/'asset-manifest.csv',LAB/'ASSETS.md',LAB/'DESIGN.md',LAB/'REVIEW.md']
    source+=[LAB/'concepts/room-concept-v10.png',LAB/'concepts/geometry-study-v09.png']
    source+=list((LAB/'references').glob('2026-11-10-*.png'))
    full=archive('vr-laboratory-sources-v01.zip',source,LAB.parent)
    result={'schema_version':1,'archives':[compact,full],
            'compact_note':'Prepared GLBs, manifests and processing reports. Raw files, editable Blender sources, approved images and actual renders are in the full source archive.',
            'source_note':'Portable VRLaboratory tree preserving relative input/production paths; excludes temporary renders and historical repair probes.'}
    (BASE/'archives.json').write_text(json.dumps(result,indent=2)+'\n')
    print(json.dumps(result,indent=2))


if __name__=='__main__':main()
