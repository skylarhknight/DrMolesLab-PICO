#!/usr/bin/env python3
"""Package measured source assets and an actual-render review PDF; no model mutation."""
import csv
import hashlib
import json
from pathlib import Path

BASE = Path(__file__).resolve().parent
LAB = BASE.parents[1]
INPUT = LAB / 'Inputs/v01'


def load_assets():
    records = [r for b in sorted((INPUT / 'batches').glob('*.json')) for r in json.loads(b.read_text())]
    with (LAB / 'asset-manifest.csv').open(newline='') as f:
        sources = {r['id']: r for r in csv.DictReader(f)}
    return records, sources


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def make_pdf(records, source_rows, measured):
    from reportlab.pdfgen import canvas
    from reportlab.lib.pagesizes import landscape, A4
    from reportlab.lib.colors import HexColor
    from reportlab.lib.utils import ImageReader
    out = BASE / 'output/pdf/asset-review-v01.pdf'
    out.parent.mkdir(parents=True, exist_ok=True)
    c = canvas.Canvas(str(out), pagesize=landscape(A4))
    c.setTitle("Dr. Mole's Laboratory - actual 3D asset review v01")
    c.setAuthor("Dr. Mole's Laboratory production")
    w, h = landscape(A4)
    group = {'C': 0, 'F': 1, 'L': 2, 'M': 3, 'P': 4, 'A': 5, 'E': 6}
    records = sorted(records, key=lambda r: (group[r['image_id'][0]], r['image_id']))
    pages = (len(records) + 5) // 6
    for page in range(pages):
        c.setFillColor(HexColor('#F2F5F4')); c.rect(0, 0, w, h, fill=1, stroke=0)
        c.setFillColor(HexColor('#344D5A')); c.setFont('Helvetica-Bold', 22)
        c.drawString(30, h-35, "The laboratory, in 3D")
        c.setFont('Helvetica', 10)
        c.drawString(30, h-53, 'Actual model renders | Approved design pack v01 | 62 components / 49 source families')
        c.setFont('Helvetica', 9)
        c.drawRightString(w-30, h-35, f'{page+1:02d} / {pages:02d}')
        gap, cols, row_h = 14, 3, 235
        card_w = (w-60-gap*(cols-1))/cols
        for slot, rec in enumerate(records[page*6:(page+1)*6]):
            row, col = divmod(slot, cols)
            x, top = 30+col*(card_w+gap), h-72-row*(row_h+10)
            y = top-row_h
            c.setFillColor(HexColor('#FFFFFF')); c.roundRect(x,y,card_w,row_h,7,fill=1,stroke=0)
            image_path = BASE / 'previews' / (rec['image_id']+'.png')
            c.drawImage(ImageReader(str(image_path)),x+8,y+49,width=card_w-16,height=row_h-57,preserveAspectRatio=True,anchor='c',mask='auto')
            c.setFillColor(HexColor('#344D5A')); c.setFont('Helvetica-Bold',10)
            title = rec['image_id']+'  '+rec['title']
            while c.stringWidth(title,'Helvetica-Bold',10)>card_w-20:
                title=title[:-4]+'...'
            c.drawString(x+10,y+33,title)
            c.setFont('Helvetica',8)
            m=measured[rec['image_id']]
            route='Meshy + Blender' if rec['route']=='MESHY_INPUT' else ('Flat window insert' if rec['route']=='BACKDROP_REFERENCE' else 'Blender construction')
            c.drawString(x+10,y+19,f"{m['unique_mesh_triangles']:,} triangles | {route}")
        c.setFillColor(HexColor('#647780'));c.setFont('Helvetica',8)
        c.drawString(30,15,'Source assets. Final fit, rigs, Unity materials/assembly and PICO/Quest profiling remain separate work.')
        c.showPage()
    c.save()
    return out


def main():
    records, sources = load_assets()
    assert len(records)==62 and len({r['source_id'] for r in records})==49
    missing=[]
    for r in records:
        ident=r['image_id']; route='vr' if r['route']=='MESHY_INPUT' else 'blender'
        for rel in [f'models/{route}/{ident}.glb',f'scenes/blender/{ident}.blend',f'previews/{ident}.png',f'processing/{ident}.json']:
            if not (BASE/rel).is_file():missing.append(rel)
    if missing:
        raise SystemExit('Incomplete source pack; missing '+', '.join(missing))
    # The audit CLI writes independently measured facts; this pack consumes its output.
    audit_file=BASE/'audits/all-production.json'
    if not audit_file.is_file():raise SystemExit('Run the audit CLI for all final GLBs to audits/all-production.json first.')
    measured={r['image_id']:r for r in json.loads(audit_file.read_text())['assets']}
    assert set(measured)=={r['image_id'] for r in records},'Final audit coverage differs from image pack'
    assets=[]
    for r in records:
        ident=r['image_id'];route='vr' if r['route']=='MESHY_INPUT' else 'blender'
        model=f'models/{route}/{ident}.glb'; m=measured[ident]
        assert m['sha256']==sha(BASE/model),f'Stale model audit: {ident}'
        proc=json.loads((BASE/'processing'/f'{ident}.json').read_text())
        assets.append({
            'image_id':ident,'source_id':r['source_id'],'title':r['title'],'route':r['route'],
            'model':model,'blend_source':f'scenes/blender/{ident}.blend','preview':f'previews/{ident}.png',
            'approved_image':str((INPUT/r['file']).relative_to(LAB)),
            'raw_meshy_model':f'models/raw/{ident}.glb' if r['route']=='MESHY_INPUT' else None,
            'sha256':m['sha256'],'triangles':m['unique_mesh_triangles'],'materials':m['used_material_count'],
            'bounds_m':m['base_geometry_scene_bounds_m'],'texture_images':m['images'],
            'texture_rgba8_mips_estimate':m['all_images_rgba8_full_mip_bytes_estimate'],
            'source_dimensions_m':sources[r['source_id']]['dimensions_m'],
            'source_family_triangle_cap':int(sources[r['source_id']]['tri_cap_per_instance']),
            'processing_report':f'processing/{ident}.json',
            'approval_status':'APPROVED_FOR_3D','production_stage':'SOURCE_ASSET_PREPARED',
            'rigged':m['skin_count']>0,'device_validation':'NOT_RUN'
        })
    overview={'components':len(assets),'source_families':len({a['source_id'] for a in assets}),
              'mesh_triangle_sum_unique_components':sum(a['triangles'] for a in assets),
              'all_single_material':all(a['materials']==1 for a in assets),
              'note':'Component sum is not an assembled-scene draw or triangle count; repeated instances and shared receivers are accounted separately.'}
    (BASE/'manifest.json').write_text(json.dumps({'schema_version':1,'approval_record':'../../Inputs/v01/APPROVAL.md','approved_image_path_base':'VRLaboratory root; other asset paths relative to Production/v01','overview':overview,'assets':assets},indent=2)+'\n')
    with (BASE/'asset-index.csv').open('w',newline='') as f:
        fields=['image_id','source_id','title','route','model','blend_source','preview','triangles','materials','source_dimensions_m','rigged','device_validation']
        writer=csv.DictWriter(f,fields,extrasaction='ignore');writer.writeheader();writer.writerows(assets)
    pdf=make_pdf(records,sources,measured)
    print(json.dumps({'overview':overview,'pdf':str(pdf)},indent=2))


if __name__=='__main__':main()
