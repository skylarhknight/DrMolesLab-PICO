"""Prepare the approved static VR laboratory sources for the existing Unity FBX path.

Run with installed Blender:
  Blender --background --threads 4 --python-exit-code 1 --python tools/art/vr_lab_unity_export.py

Writes only ArtSource/VRLaboratory/UnityExport/{Models,Textures,Reports,...}.
Characters belong to the independent Critters exporter. No Assets, Editor, package,
production model, Blender source or approval file is changed here.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path
import struct
import sys

import bpy
from mathutils import Matrix, Vector

REPO=Path(__file__).resolve().parents[2]
PRODUCTION=REPO/'ArtSource/VRLaboratory/Production/v01'
OUT=REPO/'ArtSource/VRLaboratory/UnityExport'
CHARACTERS={'C01','C02','C03'}
PROBES=[('Origin',(0.,0.,0.)),('AxisRight',(.1,0.,0.)),
        ('AxisUp',(0.,.1,0.)),('AxisForward',(0.,0.,.1))]
REFLECT_Y=Matrix.Diagonal((1.,-1.,1.,1.))


def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()


def glb(path):
    data=path.read_bytes();magic,version,total=struct.unpack_from('<4sII',data)
    if magic!=b'glTF' or version!=2 or total!=len(data):raise ValueError(f'Invalid GLB: {path}')
    offset=12;document=None;binary=None
    while offset<len(data):
        size,kind=struct.unpack_from('<II',data,offset);chunk=data[offset+8:offset+8+size];offset+=8+size
        if kind==0x4e4f534a:document=json.loads(chunk)
        elif kind==0x004e4942:binary=chunk
    return document,binary


def srgb_to_linear(value):return value/12.92 if value<=.04045 else ((value+.055)/1.055)**2.4


def mesh_objects():return [o for o in bpy.context.scene.objects if o.type=='MESH']


def triangles(objects):
    total=0
    for obj in objects:obj.data.calc_loop_triangles();total+=len(obj.data.loop_triangles)
    return total


def bounds(objects):
    points=[obj.matrix_world@v.co for obj in objects for v in obj.data.vertices]
    return ([min(p[i] for p in points) for i in range(3)],[max(p[i] for p in points) for i in range(3)])


def distinct_colors(objects):
    found=set()
    for obj in objects:
        attr=obj.data.color_attributes.active_color
        if attr is None:raise ValueError(f'{obj.name}: missing exported vertex colors')
        found.update(tuple(round(float(c),7) for c in item.color) for item in attr.data)
    return sorted(found)


def max_difference(a,b):return max(abs(float(x)-float(y)) for x,y in zip(a,b))


def material(name,texture=None):
    mat=bpy.data.materials.new(name);mat.use_nodes=True
    shader=mat.node_tree.nodes.get('Principled BSDF');shader.inputs['Base Color'].default_value=(1,1,1,1)
    shader.inputs['Metallic'].default_value=0;shader.inputs['Roughness'].default_value=.82
    attr=mat.node_tree.nodes.new('ShaderNodeVertexColor');attr.layer_name='Color'
    if texture:
        image=mat.node_tree.nodes.new('ShaderNodeTexImage');image.image=bpy.data.images.load(str(texture),check_existing=False)
        image.image.colorspace_settings.name='sRGB';mat.node_tree.links.new(image.outputs['Color'],shader.inputs['Base Color'])
    else:mat.node_tree.links.new(attr.outputs['Color'],shader.inputs['Base Color'])
    return mat


def texture_colors(obj,document):
    """Decode constant palette texels once; reject patterned/gradient UV faces."""
    primitive=document['meshes'][0]['primitives'][0]
    source_material=document['materials'][primitive['material']]
    pbr=source_material.get('pbrMetallicRoughness',{});factor=pbr.get('baseColorFactor',[1,1,1,1])
    nodes=[n for n in obj.data.materials[0].node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
    if len(nodes)!=1:raise ValueError(f'{obj.name}: expected one base-color image, got {len(nodes)}')
    image=nodes[0].image;w,h=image.size
    if image.colorspace_settings.name!='sRGB':raise ValueError(f'{obj.name}: unexpected palette color space {image.colorspace_settings.name}')
    pixels=list(image.pixels);uv=obj.data.uv_layers.active
    if uv is None:raise ValueError(f'{obj.name}: texture lacks UV0')
    texture=document['textures'][pbr['baseColorTexture']['index']]
    sampler=document.get('samplers',[{}])[texture.get('sampler',0)]
    nearest=sampler.get('magFilter',9729)==9728
    def pixel(x,y):
        # Imported UVs and Blender Image.pixels both use bottom-left origin.
        off=((y%h)*w+(x%w))*4;return pixels[off:off+4]
    def sample(coordinate):
        u,v=coordinate
        if nearest:encoded=pixel(math.floor(u*w),math.floor(v*h))
        else:
            x=u*w-.5;y=v*h-.5;ix,iy=math.floor(x),math.floor(y);tx,ty=x-ix,y-iy
            # Hardware sRGB textures decode before filtering, not after.
            ps=[pixel(ix,iy),pixel(ix+1,iy),pixel(ix,iy+1),pixel(ix+1,iy+1)]
            ps=[[srgb_to_linear(c) if k<3 else c for k,c in enumerate(p)] for p in ps]
            return [factor[k]*((1-ty)*((1-tx)*ps[0][k]+tx*ps[1][k])+ty*((1-tx)*ps[2][k]+tx*ps[3][k])) for k in range(4)]
        return [factor[k]*(srgb_to_linear(c) if k<3 else c) for k,c in enumerate(encoded)]
    colors=[None]*len(obj.data.loops)
    for face in obj.data.polygons:
        coords=[uv.data[i].uv for i in face.loop_indices]
        if any((co-coords[0]).length>1e-6 for co in coords):
            raise ValueError(f'{obj.name}: face {face.index} has nonconstant UVs; retain texture instead of palette conversion')
        color=sample(coords[0])
        for loop in face.loop_indices:colors[loop]=color
    return colors,{'mode':'flat_palette_to_linear_COLOR_0','source_image_size':[w,h],
                   'source_srgb_decode_count':1,'filter':'nearest' if nearest else 'bilinear_linear_space',
                   'constant_uv_faces_verified':len(obj.data.polygons)}


def read_colors(obj,document,is_window):
    if is_window:return [(1,1,1,1)]*len(obj.data.loops),{'mode':'original_srgb_backdrop_plus_white_COLOR_0','source_srgb_decode_count':0}
    attr=obj.data.color_attributes.active_color
    if attr:
        if attr.domain not in {'POINT','CORNER'}:raise ValueError(f'Unsupported color domain {attr.domain}')
        values=[tuple(attr.data[loop.vertex_index if attr.domain=='POINT' else loop.index].color) for loop in obj.data.loops]
        return values,{'mode':'preserved_linear_COLOR_0','source_srgb_decode_count':0,'source_color_domain':attr.domain}
    return texture_colors(obj,document)


def reconstructed_export_copy(source,document,asset_id,is_window,export_material):
    """Copy topology/attributes, reflecting only the coordinate handedness."""
    colors,color_report=read_colors(source,document,is_window)
    source.data.calc_loop_triangles()
    transform=REFLECT_Y@source.matrix_world;normal_matrix=transform.to_3x3().inverted().transposed()
    positions=[tuple(transform@v.co) for v in source.data.vertices]
    faces=[];normal_values=[];color_values=[];uv_values=[];smooth=[]
    uv=source.data.uv_layers.active
    for polygon in source.data.polygons:
        # A reflection reverses handedness; reversing corner order restores winding.
        corners=list(reversed(polygon.loop_indices))
        faces.append(tuple(source.data.loops[i].vertex_index for i in corners));smooth.append(polygon.use_smooth)
        for i in corners:
            normal_values.append(tuple((normal_matrix@source.data.corner_normals[i].vector).normalized()))
            color_values.append(colors[i]);uv_values.append(tuple(uv.data[i].uv) if uv else (0.,0.))
    mesh=bpy.data.meshes.new(asset_id+'_UnityMesh');mesh.from_pydata(positions,[],faces);mesh.update()
    attr=mesh.color_attributes.new(name='Color',type='FLOAT_COLOR',domain='CORNER')
    for i,color in enumerate(color_values):attr.data[i].color=color
    mesh.color_attributes.active_color=attr
    tex=mesh.uv_layers.new(name='UVMap')
    for i,coordinate in enumerate(uv_values):tex.data[i].uv=coordinate
    for polygon,flag in zip(mesh.polygons,smooth):polygon.use_smooth=flag
    mesh.normals_split_custom_set(normal_values)
    obj=bpy.data.objects.new(asset_id+'_Geometry',mesh);bpy.context.collection.objects.link(obj)
    mesh.materials.append(export_material)
    return obj,color_report


def backdrop_file(document,binary):
    image=document['images'][0]
    if image.get('mimeType')!='image/png' or 'bufferView' not in image:raise ValueError('A08 must retain an embedded PNG')
    view=document['bufferViews'][image['bufferView']];start=view.get('byteOffset',0)
    payload=binary[start:start+view['byteLength']]
    path=OUT/'Textures/A08_WindowBackdrop.png';path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(payload)
    return path


def roundtrip(fbx,expected_bounds,expected_colors,expected_triangles):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx),use_custom_normals=True,colors_type='LINEAR',use_image_search=False,use_anim=False)
    objects=mesh_objects();got_bounds=bounds(objects);got_colors=distinct_colors(objects)
    assert triangles(objects)==expected_triangles,(fbx.name,'roundtrip triangles')
    assert all(max_difference(a,b)<1e-5 for a,b in zip(got_bounds,expected_bounds)),(fbx.name,'roundtrip bounds',got_bounds,expected_bounds)
    assert len(got_colors)==len(expected_colors),(fbx.name,'roundtrip distinct color count',len(got_colors),len(expected_colors))
    color_error=max(max_difference(a,b) for a,b in zip(got_colors,expected_colors))
    assert color_error<1e-5,(fbx.name,'roundtrip linear colors',color_error)
    for name,unity in PROBES:
        found=[o for o in bpy.context.scene.objects if o.name==name]
        expected=(unity[0],unity[2],unity[1])
        assert len(found)==1 and max_difference(found[0].matrix_world.translation,expected)<1e-5,(fbx.name,name)
    return {'status':'PASS','triangles':expected_triangles,'bounds_tolerance_m':1e-5,'linear_color_max_error':color_error,
            'distinct_linear_colors':len(got_colors),'axis_probes':'PASS','note':'Blender FBX roundtrip. Actual Unity import and wrapper are validated by the Editor builder.'}


def export(record):
    asset_id=record['image_id'];path=PRODUCTION/record['model'];initial_hash=sha(path)
    if initial_hash!=record['sha256']:raise ValueError(f'{asset_id}: production manifest hash is stale')
    document,binary=glb(path);is_window=asset_id=='A08'
    bpy.ops.wm.read_factory_settings(use_empty=True);scene=bpy.context.scene
    scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    bpy.ops.import_scene.gltf(filepath=str(path));sources=mesh_objects()
    if len(sources)!=1:raise ValueError(f'{asset_id}: expected one source mesh')
    if triangles(sources)!=record['triangles']:raise ValueError(f'{asset_id}: source triangle mismatch')
    texture=backdrop_file(document,binary) if is_window else None
    mat_name='VRLab_WindowBackdrop' if is_window else 'VRLab_Environment'
    obj,color_report=reconstructed_export_copy(sources[0],document,asset_id,is_window,material(mat_name,texture))
    for source in sources:bpy.data.objects.remove(source,do_unlink=True)
    root=bpy.data.objects.new('VRLab_'+asset_id,None);bpy.context.collection.objects.link(root);obj.parent=root
    root['source_id']=record['source_id'];root['image_id']=asset_id;root['source_glb_sha256']=initial_hash
    root['units']='meters';root['production_model_unchanged']=True
    export_objects=[root,obj]
    for name,unity in PROBES:
        marker=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(marker);marker.parent=root
        marker.location=(unity[0],unity[2],unity[1]);marker.empty_display_size=.02;export_objects.append(marker)
    expected_bounds=bounds([obj]);expected_colors=distinct_colors([obj]);actual_triangles=triangles([obj])
    if actual_triangles!=record['triangles']:raise ValueError(f'{asset_id}: export triangle mismatch')
    # Expected Unity points under the repository's 180-degree Y FBX wrapper.
    expected_min=[expected_bounds[0][0],expected_bounds[0][2],expected_bounds[0][1]]
    expected_max=[expected_bounds[1][0],expected_bounds[1][2],expected_bounds[1][1]]
    assert max_difference(expected_min,record['bounds_m']['min'])<1e-5,(asset_id,'production minimum')
    assert max_difference(expected_max,record['bounds_m']['max'])<1e-5,(asset_id,'production maximum')
    fbx=OUT/'Models'/f'{asset_id}.fbx';fbx.parent.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for item in export_objects:item.select_set(True)
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'EMPTY','MESH'},
        axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False,
        colors_type='LINEAR',prioritize_active_color=True,path_mode='RELATIVE',embed_textures=False,use_custom_props=True)
    validation=roundtrip(fbx,expected_bounds,expected_colors,actual_triangles)
    assert sha(path)==initial_hash,(asset_id,'production source changed')
    result={'id':asset_id,'sourceId':record['source_id'],'title':record['title'],
            'modelPath':fbx.relative_to(OUT).as_posix(),'sourcePath':path.relative_to(REPO).as_posix(),
            'sourceSha256':initial_hash,'exportSha256':sha(fbx),'units':'meters','triangles':actual_triangles,
            'boundsMin':expected_min,'boundsMax':expected_max,'materialClass':'window' if is_window else 'environment',
            'materialName':mat_name,'texturePath':texture.relative_to(OUT).as_posix() if texture else '',
            'textureSha256':sha(texture) if texture else '',
            'axisProbes':[{'name':name,'position':list(position)} for name,position in PROBES],
            'unityWrapperEuler':[0,180,0],'expectedDistinctLinearColors':[list(c) for c in expected_colors[:24]],
            'expectedColorSamples':[{'rgba':list(c)} for c in expected_colors[:24]],
            'distinctColorCount':len(expected_colors),'colorConversion':color_report,'roundtripValidation':validation,
            'sourcePreservation':'PASS','character':False,'vertexColorType':'LINEAR FLOAT_COLOR',
            'lightmapUV':'GenerateSecondaryUV in Unity; UV0 preserved, no source UV2 claim.'}
    report=OUT/'Reports'/f'{asset_id}.json';report.parent.mkdir(parents=True,exist_ok=True)
    report.write_text(json.dumps(result,indent=2)+'\n')
    print('VR_UNITY_EXPORT '+json.dumps({'id':asset_id,'triangles':actual_triangles,'colors':len(expected_colors),'roundtrip':'PASS'}),flush=True)
    return result


def main():
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    parser=argparse.ArgumentParser();parser.add_argument('--only',nargs='+');opts=parser.parse_args(args)
    source_manifest=PRODUCTION/'manifest.json';manifest_hash=sha(source_manifest);source=json.loads(source_manifest.read_text())
    records=[r for r in source['assets'] if r['image_id'] not in CHARACTERS]
    if len(records)!=59:raise ValueError(f'Expected59 static components; got{len(records)}')
    if opts.only:
        missing=set(opts.only)-{r['image_id'] for r in records}
        if missing:raise ValueError(f'Unknown/nonstatic IDs: {sorted(missing)}')
        records=[r for r in records if r['image_id'] in opts.only]
    for record in records:export(record)
    assert sha(source_manifest)==manifest_hash,'Production manifest changed'
    models=[]
    for record in source['assets']:
        if record['image_id'] in CHARACTERS:continue
        path=OUT/'Reports'/f"{record['image_id']}.json"
        if path.exists():models.append(json.loads(path.read_text()))
    result={'schemaVersion':1,'productionManifest':source_manifest.relative_to(REPO).as_posix(),'productionManifestSha256':manifest_hash,
            'staticComponentCount':len(models),'expectedStaticComponentCount':59,'models':models,
            'materials':[{'name':'VRLab_Environment','materialClass':'environment','texturePath':'','vertexColorsLinear':True,'baseColor':[1,1,1,1]},
                         {'name':'VRLab_WindowBackdrop','materialClass':'window','texturePath':'Textures/A08_WindowBackdrop.png','textureSRGB':True,'vertexColorsLinear':True,'baseColor':[1,1,1,1]}],
            'colorContract':'Shader multiplies linear COLOR_0 by linear-decoded BaseMap and white BaseColor. FBX colors_type=LINEAR. Do not apply a second sRGB conversion to vertex colors.',
            'axisContract':'Repository FBX path: -Zforward/Yup, meters, FBX_SCALE_UNITS, Unity180degYwrapper. Exportcopy reflects BlenderY/reverses corner winding, preserving production glTFXYZ.',
            'characters':'C01-C03 are independently prepared under Critters/; not written by this script.',
            'validation':{'staticSourceHashesUnchanged':True,'allExportedRoundtripsPassed':all(m['roundtripValidation']['status']=='PASS' for m in models),'unityEditorImport':'NOT_RUN_BY_EXPORTER','headsetPerformance':'NOT_RUN_BY_EXPORTER'}}
    OUT.mkdir(parents=True,exist_ok=True);(OUT/'manifest.json').write_text(json.dumps(result,indent=2)+'\n')
    (OUT/'README.md').write_text('''# Unity laboratory export preparation

This export contains the 59 approved static components. The independent `Critters/`
pipeline owns the three characters. Production GLBs and editable source art remain
unchanged. `manifest.json` maps stable component/source IDs to FBXs and measured bounds.

Use the repository FBX import settings: file units, globalScale 1, imported normals,
no cameras/lights/animation/colliders, and an authored-geometry wrapper rotated 180 degrees
around Unity Y. Validate the four 0.1m probes and manifest bounds after actual Unity import.
Remove probe transforms only after validation. Geometry, triangles and colors passed a
Blender FBX roundtrip; this does not claim Unity or headset validation.

All opaque solids share `VRLab_Environment`, using linear vertex COLOR_0 and white base
color/map. The shader must not decode vertex colors again. The exporter decodes sampled
sRGB palette PNGs once; original glTF vertex colors remain linear. `A08` alone retains its
original sRGB backdrop PNG and uses `VRLab_WindowBackdrop`. No large atlas or per-model
solid material is necessary. Each report includes distinct linear color samples for an
Editor-side import check. Generate UV2 for baked lightmaps in Unity; UV0 is retained.

Reproduce from repository root using installed Blender:
`/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python-exit-code 1 --python tools/art/vr_lab_unity_export.py`
''')
    print('VR_UNITY_EXPORT_COMPLETE '+json.dumps({'components':len(models),'triangles':sum(m['triangles'] for m in models),'production_unchanged':True}),flush=True)


if __name__=='__main__':main()
