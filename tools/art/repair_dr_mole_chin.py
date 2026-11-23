"""One-time weight repair for the original packed mole source, using Blender's bundled NumPy.

Blender --background --python tools/art/repair_dr_mole_chin.py -- --source ORIGINAL.blend --output REPAIRED.blend --report audit.json
Only the shared Mole_Skin deform weights change. The reference source hash prevents applying the solve twice.
"""
import argparse
import hashlib
import heapq
import json
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler

ORIGINAL = '7b2bf74aa92dd7b0518dc75d52cd3582dd61aa1806c3bb191f00cba69e7f28bb'


def surface_distances(neighbors, seeds):
    distances = np.full(len(neighbors), np.inf)
    queue = [(0., int(i)) for i in seeds]
    for _, i in queue:
        distances[i] = 0.
    heapq.heapify(queue)
    while queue:
        cost, i = heapq.heappop(queue)
        if cost != distances[i]:
            continue
        for j, length in neighbors[i]:
            new = cost + length
            if new < distances[j]:
                distances[j] = new
                heapq.heappush(queue, (new, j))
    return distances


def repair(source, output, report):
    if hashlib.sha256(source.read_bytes()).hexdigest() != ORIGINAL:
        raise ValueError('This one-time repair requires the unmodified original. The corrected file is already editable.')
    bpy.ops.wm.open_mainfile(filepath=str(source))
    skin = bpy.data.objects['Mole_Skin']
    mesh = skin.data
    users = [obj for obj in bpy.data.objects if obj.type == 'MESH' and obj.data == mesh]
    layout = [g.name for g in skin.vertex_groups]
    assert len(users) == 11 and all([g.name for g in obj.vertex_groups] == layout for obj in users)
    raw = np.array([v.co[:] for v in mesh.vertices])
    # Only the analysis graph is welded; the actual UV/normal splits are never edited.
    v, representatives, index = np.unique(np.round(raw, 6), axis=0, return_index=True, return_inverse=True)
    faces = index[np.array([p.vertices[:] for p in mesh.polygons])]
    edge_weights = {}
    for a, b, c in faces:
        for l, r, k in ((a,b,c), (b,c,a), (c,a,b)):
            u, w = v[l]-v[k], v[r]-v[k]
            e = (min(l,r), max(l,r))
            edge_weights[e] = edge_weights.get(e, 0.) + np.dot(u,w)/max(np.linalg.norm(np.cross(u,w)), 1e-10)
    neighbors = [[] for _ in v]
    for l, r in edge_weights:
        length = np.linalg.norm(v[l]-v[r]); neighbors[l].append((r,length)); neighbors[r].append((l,length))
    forward = set(np.where(v[:,1] < -.23)[0]); stack = [int(np.argmin(v[:,1]))]; core = set(stack)
    while stack:
        for k, _ in neighbors[stack.pop()]:
            if k in forward and k not in core:
                stack.append(k); core.add(k)
    core = np.array(sorted(core)); paw_branches = np.array(sorted(forward - set(core)))
    assert len(core) == 475 and np.min(v[core,2]) > .20
    dc = surface_distances(neighbors, core); dp = surface_distances(neighbors, paw_branches)
    before = np.zeros((len(raw),len(layout)))
    for vertex in mesh.vertices:
        for group in vertex.groups:
            before[vertex.index,group.group] = group.weight
    head, nose = layout.index('Head'), layout.index('Nose')
    family = before[representatives,head] + before[representatives,nose]
    paw = before[representatives,layout.index('Paw.L')] + before[representatives,layout.index('Paw.R')]
    anchors = ((dc >= .22) | (v[:,2] <= .13) | ((v[:,1] >= -.06) & (v[:,2] < .315))
               | (dp == 0) | ((dp <= dc) & (np.abs(v[:,0]) > .14) & (paw > .15) & (v[:,2] < .26))
               | (family > .99999))
    anchors[core] = False
    fixed = anchors.copy(); fixed[core] = True
    goal = family.copy(); goal[core] = 1.
    free = np.where(~fixed)[0]; ordinal = {k:i for i,k in enumerate(free)}
    matrix = np.zeros((len(free),len(free))); rhs = np.zeros(len(free))
    for (l,r), cotangent in edge_weights.items():
        conductance = np.clip(cotangent,.015,80.)
        for a,b in ((l,r),(r,l)):
            if a not in ordinal: continue
            i = ordinal[a]; matrix[i,i] += conductance
            if b in ordinal: matrix[i,ordinal[b]] -= conductance
            else: rhs[i] += conductance*goal[b]
    goal[free] = np.linalg.solve(matrix,rhs)
    goal = np.maximum(family,np.minimum(goal,1.))
    # Test the signed area of collar triangles at the actual additive gaze limits.
    # Nudge only free collar weights where a thin throat triangle would fold.
    vicinity = faces[np.any((~fixed)[faces],axis=1)]
    normals = np.cross(v[vicinity[:,1]]-v[vicinity[:,0]],v[vicinity[:,2]]-v[vicinity[:,0]])
    keep = np.linalg.norm(normals,axis=1)>1e-8
    vicinity, normals = vicinity[keep], normals[keep]
    area2 = np.einsum('ij,ij->i', normals, normals)
    pivot = np.array(bpy.data.objects['Mole_Rig'].data.bones['Head'].head_local[:])
    motions = []
    for pitch in (-10.,0.,10.):
        for yaw in (-22.,0.,22.):
            if not pitch and not yaw: continue
            rot = np.array(Euler((np.radians(pitch),0,np.radians(yaw)),'XYZ').to_matrix())
            motions.append((v-pivot)@rot.T+pivot-v)
    for _ in range(160):
        smallest = 1.
        for delta in motions:
            posed = v+goal[:,None]*delta
            e1 = posed[vicinity[:,1]]-posed[vicinity[:,0]]; e2 = posed[vicinity[:,2]]-posed[vicinity[:,0]]
            ratios = np.einsum('ij,ij->i',np.cross(e1,e2),normals)/area2
            smallest = min(smallest,float(ratios.min()))
            for q in np.flatnonzero(ratios < .16):
                a,b,c = vicinity[q]; n = normals[q]/area2[q]
                gradient = np.array([np.dot(np.cross(-delta[a],e2[q])+np.cross(e1[q],-delta[a]),n),
                                     np.dot(np.cross(delta[b],e2[q]),n),np.dot(np.cross(e1[q],delta[c]),n)])
                ids = np.array([a,b,c]); gradient[fixed[ids]] = 0.
                gradient[(goal[ids]<=family[ids]+1e-10)&(gradient<0)] = 0.
                gradient[(goal[ids]>=1.-1e-10)&(gradient>0)] = 0.
                denom = np.dot(gradient,gradient)
                if denom > 1e-12:
                    goal[ids] = np.clip(goal[ids]+.65*(.16-ratios[q])*gradient/denom,family[ids],1.)
        if smallest > .1599: break
    changed = []
    for vertex in mesh.vertices:
        i=vertex.index; k=index[i]; old=before[i]; transfer=max(0.,goal[k]-(old[head]+old[nose]))
        if transfer < 1e-6: continue
        other=sum(old[j] for j in range(len(layout)) if j not in (head,nose))
        if other < 1e-6: continue
        transfer=min(transfer,other); remaining=1.-transfer/other
        skin.vertex_groups[head].add([i],old[head]+transfer,'REPLACE')
        for j,weight in enumerate(old):
            if j in (head,nose) or weight <= 0: continue
            if weight*remaining < 1e-8: skin.vertex_groups[j].remove([i])
            else: skin.vertex_groups[j].add([i],weight*remaining,'REPLACE')
        changed.append(i)
    assert not np.any(np.isin(index[changed],paw_branches))
    measured=[]
    for label,W in [('before',family),('after',goal)]:
        ratios=[]; err=[]
        for delta in motions:
            posed = v+W[:,None]*delta
            e1=posed[vicinity[:,1]]-posed[vicinity[:,0]]; e2=posed[vicinity[:,2]]-posed[vicinity[:,0]]
            ratios.extend((np.einsum('ij,ij->i',np.cross(e1,e2),normals)/area2).tolist())
            err.extend(np.linalg.norm((1.-W[core,None])*delta[core],axis=1).tolist())
        measured.append(dict(state=label,coreMaxSlipMeters=max(err),maxCollarInversionsAcrossAllPoses=sum(n<0 for n in ratios),minimumSignedCollarAreaRatio=min(ratios)))
    assert measured[1]['coreMaxSlipMeters']<1e-6 and measured[1]['minimumSignedCollarAreaRatio']>0, measured
    before_nose=before[:,nose];after_nose=np.array([next((g.weight for g in vert.groups if g.group==nose),0.) for vert in mesh.vertices])
    assert np.array_equal(before_nose,after_nose)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(output),check_existing=False,relative_remap=False)
    report.write_text(json.dumps(dict(originalSHA256=ORIGINAL,outputSHA256=hashlib.sha256(output.read_bytes()).hexdigest(),sharedSkinObjects=len(users),sourceVertices=len(raw),corePositions=len(core),changedSplitVertices=len(changed),unchangedSplitVertices=len(raw)-len(changed),noseWeightsUnchanged=True,protectedPawPositions=len(paw_branches),gazeLimitsDegrees=dict(yaw=22,pitch=10),measurements=measured),indent=2)+'\n')
    print('CHIN_REPAIR',report.read_text(),flush=True)


if __name__=='__main__':
    args=argparse.ArgumentParser();args.add_argument('--source',type=Path,required=True);args.add_argument('--output',type=Path,required=True);args.add_argument('--report',type=Path,required=True)
    opts=args.parse_args(sys.argv[sys.argv.index('--')+1:]);repair(opts.source.resolve(),opts.output.resolve(),opts.report.resolve())
