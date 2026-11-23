#!/usr/bin/env python3
"""Reconcile final measured GLBs with approved source budgets and package coverage."""
import csv
import hashlib
import json
from pathlib import Path

BASE = Path(__file__).resolve().parent
LAB = BASE.parents[1]


def read(path):
    return json.loads(path.read_text())


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    records = [r for p in sorted((LAB/'Inputs/v01/batches').glob('*.json')) for r in read(p)]
    sources = {r['id']: r for r in csv.DictReader((LAB/'asset-manifest.csv').open()) if r['new_or_reuse']=='NEW'}
    measured = {r['image_id']:r for r in read(BASE/'audits/all-production.json')['assets']}
    raw = {r['image_id']:r for r in read(BASE/'audits/all-meshy-raw.json')['assets']}
    budgets = read(BASE/'budgets.json')
    jobs = {r['image_id']:r for r in read(BASE/'jobs.json')}
    assert len(records)==62 and len(sources)==49 and len(jobs)==32
    assert set(measured)=={r['image_id'] for r in records}
    components=[]
    for r in records:
        ident=r['image_id']; m=measured[ident]; proc=read(BASE/'processing'/f'{ident}.json')
        route='vr' if r['route']=='MESHY_INPUT' else 'blender'
        model=BASE/'models'/route/f'{ident}.glb'
        for p in [model,BASE/'scenes/blender'/f'{ident}.blend',BASE/'previews'/f'{ident}.png']:
            assert p.is_file() and p.stat().st_size>0, f'Missing {p}'
        assert m['audit_status']=='MEASURED' and sha(model)==m['sha256'], f'Stale audit {ident}'
        cap=budgets['images'][ident]['cap'] if ident in budgets['images'] else proc.get('component_cap',proc.get('triangle_cap'))
        assert isinstance(cap,int), f'Missing cap {ident}'
        assert m['unique_mesh_triangles']<=cap, f'Over cap {ident}'
        assert m['used_material_count']==1 and m['primitive_count']==1, f'Material/submesh split {ident}'
        if ident in jobs:
            assert jobs[ident]['status']=='SUCCEEDED' and jobs[ident]['download_status']=='DOWNLOADED'
            assert sha(BASE/'models/raw'/f'{ident}.glb')==raw[ident]['sha256'], f'Changed raw {ident}'
        components.append({'image_id':ident,'source_id':r['source_id'],'triangles':m['unique_mesh_triangles'],
                           'cap':cap,'cap_status':'PASSED','hash_status':'PASSED',
                           'file_bytes':m['file_bytes'],'material_count':m['used_material_count']})
    by_id={r['image_id']:r for r in components}
    families=[]
    for ident,s in sources.items():
        members={r['image_id']:budgets['images'].get(r['image_id'],{}).get('instances_per_source',1)
                 for r in records if r['source_id']==ident}
        count=int(s['instances'])
        note='Current components multiplied by planned source placements; scene not assembled.'
        if ident=='P03':
            members={'P03-rack':1,'P03-tube':2}
            note='Two occupied tubes in each six-slot rack; five racks, ten tubes total.'
        if ident=='P06':
            members={'P06-bin':4,'P06-organizer':1,'P06-dish':2}
            count=1
            note='Whole-room distribution is four bins, one organizer and two dishes, not seven copies of every variant.'
        if ident=='M03':
            members['P02']=1
            note='Includes one P02-derived receiver, in addition to the eight standalone P02 placements.'
        if ident=='M04':
            members['P14']=1
            note='Includes one P14 beaker, in addition to the three standalone P14 placements.'
        per=sum(by_id[k]['triangles']*n for k,n in members.items())
        actual=per*count; cap=int(s['tri_cap_total'])
        assert actual<=cap, f'Family cap exceeded {ident}: {actual}>{cap}'
        families.append({'source_id':ident,'component_multiplicity':members,'multiplicity_scope':'whole_room' if ident=='P06' else 'per_source_instance',
                         'source_placements':int(s['instances']),'planned_placement_triangles':actual,
                         'source_plan_triangle_target':int(s['tri_target_total']),'source_plan_triangle_cap':cap,
                         'cap_status':'PASSED','note':note})
    images=[i for m in measured.values() for i in m['images']]
    unique_images={i['sha256']:i for i in images}
    overview={'components':len(components),'source_families':len(families),'meshy_jobs_succeeded':len(jobs),
              'unique_component_triangles':sum(r['triangles'] for r in components),
              'planned_placement_triangles':sum(r['planned_placement_triangles'] for r in families),
              'approved_plan_target_triangles':sum(int(s['tri_target_total']) for s in sources.values()),
              'approved_plan_cap_triangles':sum(int(s['tri_cap_total']) for s in sources.values()),
              'component_caps':'PASSED','family_caps':'PASSED','raw_meshy_hashes':'PASSED',
              'one_material_and_primitive_per_glb':'PASSED',
              'final_glb_bytes':sum(r['file_bytes'] for r in components),
              'raw_glb_bytes':sum(r['file_bytes'] for r in raw.values()),
              'embedded_images_count':len(images),'distinct_image_payloads':len(unique_images),
              'rgba8_full_mips_bytes_without_deduplication_estimate':sum(i['rgba8_full_mip_bytes_estimate'] for i in images),
              'rgba8_full_mips_bytes_unique_payload_estimate':sum(i['rgba8_full_mip_bytes_estimate'] for i in unique_images.values()),
              'largest_texture_dimension':max(max(i['width'],i['height']) for i in images),
              'interpretation':'Placement arithmetic uses current models and approved planned multiplicities. It is not an assembled-scene measurement. Excludes R01 existing gameplay assets, liquids, optional later panes/details, runtime chemistry geometry, lightmaps and effects. Texture figures assume RGBA8 and are not measured Unity/device residency.',
              'not_run':['Unity import/scene assembly','character rigging/animation','PICO device performance','Quest device performance']}
    out={'schema_version':1,'overview':overview,'components':components,'families':families}
    (BASE/'audits/delivery-verification.json').write_text(json.dumps(out,indent=2)+'\n')
    print(json.dumps(overview,indent=2))


if __name__=='__main__':
    main()
