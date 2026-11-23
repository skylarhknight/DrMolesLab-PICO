"""Authored laboratory performances in character-local Unity axes.

Paw keys give tip displacement from WorkingRest in centimetres (right, up, forward)
and upward wrist pitch in degrees. Head/spine use (look down, tilt, turn).
Each row is a deliberate pose beat; the rig solves its elbows without stretching.
"""
import math

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector


def pose(phase, head=(0,0,0), left=(0,0,0,0), right=(0,0,0,0),
         spine=(0,0,0), ears=(0,0), tail=0):
    return phase, (*head, *left, *right, *spine, *ears, tail)


# Duration, representative still phase, and interior beats. The first/last
# 0.4 seconds are a matching working pose for prop handoff and crossfades.
MOTIONS = {
    "C01": {
        "RaccoonWeigh": (6, .53, [
            pose(.20,(9,-3,-12),right=(1,5,-2,10),spine=(4,0,-3),tail=-4),
            pose(.38,(16,-6,-16),right=(2.3,4,4,0),spine=(10,0,-4),tail=-6),
            pose(.46,(18,-6,-17),right=(2.3,2.5,4,-5),spine=(10,0,-4),tail=-6),
            pose(.57,(12,-5,-16),right=(2.3,5,4,4),spine=(9,0,-4),tail=-3),
            pose(.67,(17,-4,-13),right=(2.3,2.5,4,-4),spine=(10,0,-4)),
            pose(.80,(-5,4,0),right=(-1,4,-2,10),tail=6)]),
        "RaccoonRecord": (7, .49, [
            pose(.20,(10,3,12),left=(2,7,-1,18),spine=(3,0,4)),
            pose(.33,(18,5,17),left=(2.6,6,3.3,4),spine=(10,0,5),tail=6),
            pose(.42,(17,6,18),left=(4.2,6.2,4,5),spine=(10,0,5),tail=8),
            pose(.49,(19,6,17),left=(2.6,5.9,3.3,1),spine=(10,0,5),tail=6),
            pose(.58,(16,4,16),left=(4.6,6.3,2.8,5),spine=(10,0,5),tail=3),
            pose(.66,(18,5,16),left=(2.9,6,3.3,1),spine=(10,0,5)),
            pose(.81,(-3,-3,-6),left=(1,7,-2,18),spine=(3,0,1),tail=-5)]),
        "RaccoonGoggles": (5, .53, [
            pose(.22,(5,0,0),left=(0,5,-4,12),right=(0,5,-4,12)),
            pose(.43,(18,1,0),left=(-2,18,-9,57),right=(2,18,-9,57),spine=(8,0,0),tail=9),
            pose(.54,(22,-2,0),left=(-2.5,20,-9,70),right=(2.5,20,-9,70),spine=(9,0,0),tail=11),
            pose(.65,(13,0,0),left=(-2,19,-9,62),right=(2,19,-9,62),spine=(7,0,0),tail=7),
            pose(.80,(-5,2,5),left=(0,7,-4,23),right=(0,6,-4,21))]),
        "RaccoonThink": (7, .60, [
            pose(.20,(0,-4,-8),right=(3,6,-4,18),tail=-8),
            pose(.38,(-7,-10,-19),right=(10,13,-6,42),left=(-2,4,-3,12),spine=(-4,-3,-4),tail=-14),
            pose(.58,(-12,-10,-26),right=(11,15,-6,50),left=(-3,4,-4,15),spine=(-5,-3,-4),tail=-7),
            pose(.72,(4,6,12),right=(8,12,-4,37),spine=(1,1,4),tail=13),
            pose(.79,(-4,2,5),right=(4,8,-2,22),tail=7)]),
        "RaccoonCatch": (6, .59, [
            pose(.19,(14,0,0),left=(-3,3,-1,5),right=(3,3,-1,5),spine=(5,0,0)),
            pose(.36,(-16,4,0),left=(3,11,-4,31),right=(-3,10,-4,25),spine=(-5,0,0),tail=-12),
            pose(.51,(-27,1,0),left=(1,17,-6,46),right=(-1,16,-6,46),spine=(-7,0,0),tail=-16),
            pose(.60,(0,0,0),left=(-13,16,-2,36),right=(13,16,-2,36),spine=(8,0,0),tail=16),
            pose(.68,(11,0,0),left=(-13,12,-1,29),right=(13,12,-1,29),spine=(9,0,0),tail=9),
            pose(.80,(17,0,0),left=(-11,5,-1,14),right=(11,5,-1,14),spine=(6,0,0))]),
    },
    "C02": {
        "RabbitPipette": (7, .57, [
            pose(.20,(9,-3,-10),right=(1,6,-2,10),ears=(3,-4)),
            pose(.37,(13,-7,-15),right=(.3,12,4.5,12),spine=(10,0,-3),ears=(-6,7)),
            pose(.50,(18,-6,-13),right=(.3,10,4.5,5),spine=(10,0,-3),ears=(-6,9)),
            pose(.60,(16,-5,-13),right=(.3,11.7,4.5,10),spine=(10,0,-3),ears=(-2,7)),
            pose(.70,(19,-4,-12),right=(.3,10.2,4.5,6),spine=(10,0,-3)),
            pose(.82,(1,4,5),right=(1,7,-1,19),ears=(6,-5))]),
        "RabbitShake": (5, .47, [
            pose(.20,(9,-4,-7),right=(0,7,-3,16)),
            pose(.32,(0,-8,-18),right=(4,17,-6,45),spine=(-3,0,-4),ears=(-6,9)),
            pose(.40,(-5,-5,-18),right=(1,21,-6,63),ears=(6,-10)),
            pose(.47,(5,-7,-14),right=(6,13,-5,19),ears=(-9,12)),
            pose(.54,(-5,-4,-18),right=(1,21,-6,61),ears=(8,-9)),
            pose(.61,(5,-8,-14),right=(6,13,-5,18),ears=(-10,11)),
            pose(.69,(-3,-4,-18),right=(2,18,-6,48),ears=(8,-7)),
            pose(.81,(7,-2,-5),right=(0,5,-2,13))]),
        "RabbitListen": (6, .55, [
            pose(.23,(-4,6,14),left=(0,3,-2,8),ears=(9,-10)),
            pose(.40,(-10,16,27),left=(0,11,-7,40),right=(1,3,-2,8),spine=(-2,3,6),ears=(20,-14)),
            pose(.55,(-9,19,32),left=(-1,17,-7,57),right=(2,4,-3,12),spine=(-3,4,5),ears=(29,-14)),
            pose(.71,(-8,11,18),left=(-1,12,-7,40),ears=(11,-17)),
            pose(.79,(-2,-4,-9),left=(-1,7,-3,20),ears=(-9,10))]),
        "RabbitStretch": (7, .54, [
            pose(.22,(8,0,0),left=(-4,6,-4,18),right=(4,6,-4,18),ears=(4,5)),
            pose(.39,(-14,2,0),left=(6,15,-8,50),right=(-6,15,-8,50),spine=(-6,0,0),ears=(-9,-9)),
            pose(.54,(-24,4,4),left=(8,24,-12,71),right=(-8,23,-12,66),spine=(-8,0,0),ears=(-18,-12)),
            pose(.68,(-17,-3,-4),left=(8,20,-11,61),right=(-8,21,-11,66),spine=(-5,0,0),ears=(-9,-16)),
            pose(.82,(8,0,0),left=(3,6,-3,16),right=(-3,5,-3,14),ears=(8,9))]),
    },
    "C03": {
        "HedgehogStir": (6, .49, [
            pose(.20,(9,-3,-8),right=(.6,10,-2,18)),
            pose(.32,(15,-6,-10),right=(6.4,14.2,3.4,15),spine=(15,0,-1)),
            pose(.40,(17,-6,-11),right=(7.1,14.2,3,14),spine=(15,0,-1)),
            pose(.47,(16,-5,-10),right=(6.4,14.1,2.4,13),spine=(15,0,-1)),
            pose(.54,(17,-6,-12),right=(5.7,14.2,3,14),spine=(15,0,-1)),
            pose(.61,(16,-6,-11),right=(6.4,14.1,3.6,16),spine=(15,0,-1)),
            pose(.69,(15,-4,-10),right=(7.1,14.2,3,15),spine=(15,0,-1)),
            pose(.81,(1,1,3),right=(.8,10,-2,22))]),
        "HedgehogInspect": (7, .55, [
            pose(.20,(9,-4,-8),right=(.5,8,-2,10),left=(-3,4,0,10)),
            pose(.40,(9,-4,-10),right=(5.5,11,1.5,24),left=(-8,5,2.0,8),spine=(9,-2,-2)),
            pose(.55,(8,-6,-10),right=(6.2,14.5,2.7,34),left=(-11,3.4,2.6,7),spine=(11,-3,-2)),
            pose(.66,(6,2,-6),right=(5.0,13,1.6,24),left=(-9,4.5,2.5,10),spine=(8,0,-1)),
            pose(.81,(3,3,4),right=(.5,8,-2,16),left=(-3,3,-1,12))]),
        "HedgehogDrowse": (8, .62, [
            pose(.23,(9,2,1),left=(-1,2,-1,0),right=(1,2,-1,0),spine=(3,0,0)),
            pose(.43,(20,6,4),left=(-3,4,-3,6),right=(3,4,-3,6),spine=(8,1,0)),
            pose(.62,(29,10,5),left=(-5,5,-4,8),right=(5,5,-4,8),spine=(11,2,1)),
            pose(.70,(30,10,5),left=(-5,5,-4,8),right=(5,5,-4,8),spine=(11,2,1)),
            pose(.76,(-11,-5,-7),left=(3,10,-6,25),right=(-3,10,-6,26),spine=(-4,-1,-2)),
            pose(.85,(5,0,0),left=(0,3,-2,6),right=(0,3,-2,6))]),
        "HedgehogScratch": (5, .54, [
            pose(.21,(2,6,8),left=(1,6,-4,22)),
            pose(.37,(2,13,13),left=(-2,13,-8,50),spine=(2,3,3)),
            pose(.45,(4,15,14),left=(-3,16,-9,72),spine=(3,4,3)),
            pose(.54,(0,12,15),left=(-1,14,-8,52),spine=(2,3,4)),
            pose(.61,(5,15,13),left=(-3,16,-9,70),spine=(3,4,3)),
            pose(.70,(0,11,13),left=(-1,13,-8,50),spine=(2,3,3)),
            pose(.81,(-3,2,3),left=(0,5,-3,16))]),
        "HedgehogFoam": (7, .56, [
            pose(.19,(13,-4,-10),right=(1,4,-1,11),spine=(3,0,-2)),
            pose(.36,(10,-4,-12),right=(1,8,-1,22),left=(-3,5,1,12),spine=(7,-2,-2)),
            pose(.49,(-18,5,-17),right=(-3,15,-6,45),left=(3,12,-5,35),spine=(-6,2,0)),
            pose(.57,(-22,-3,-12),right=(-4,16,-8,55),left=(4,15,-7,42),spine=(-8,0,0)),
            pose(.69,(13,-8,-13),right=(1,9,-3,16),left=(-9,6,2,13),spine=(6,-2,-1)),
            pose(.78,(17,-5,-8),right=(.5,7,-2,12),left=(-11,2.8,2.6,8),spine=(10,0,0)),
            pose(.86,(5,2,3),right=(1,3,-1,8),left=(-5,3,1,8))]),
    }
}


def world_delta(bone, quaternion):
    rest = bone.bone.matrix_local.to_quaternion()
    bone.rotation_quaternion = rest.inverted() @ quaternion @ rest


def tilt(values):
    down, roll, turn = values
    return Euler(tuple(map(math.radians, (-down, roll, -turn))), 'XYZ').to_quaternion()


def aim_arm(rig, side, tip_offset, spine_turn):
    upper, fore, hand = [rig.pose.bones[n + "." + side] for n in ("UpperArm", "Forearm", "Hand")]
    dx, up, dz, pitch = tip_offset
    rest = [b.bone for b in (upper, fore, hand)]
    pivot = rig.data.bones['Spine'].head_local
    shoulder = pivot + spine_turn @ (rest[0].head_local - pivot)
    hand_turn = Quaternion((1, 0, 0), math.radians(pitch))
    tip = rest[2].tail_local + Vector((dx, dz, up)) * .01
    wrist = tip - hand_turn @ (rest[2].tail_local-rest[2].head_local)
    to_wrist = wrist - shoulder
    a, b = upper.length, fore.length
    length = min(max(to_wrist.length, abs(a-b)+.001), a+b-.00001)
    forward = to_wrist.normalized()
    wrist = shoulder + forward*length
    elbow_rest = rest[0].tail_local - rest[0].head_local
    rest_line = (rest[1].tail_local-rest[0].head_local).normalized()
    pole = elbow_rest - rest_line*elbow_rest.dot(rest_line)
    # As the elbow folds, carry it out beside the coat. A downward elbow pole
    # would drive the thick cuff into the rear edge of the worktop on forward leans.
    bend = min(1., max(0., (a+b-length-.002)/.022))
    pole.normalize()
    pole.z += bend*1.15
    pole -= forward*pole.dot(forward)
    pole.normalize()
    along = (a*a-b*b+length*length)/(2*length)
    elbow = shoulder + forward*along + pole*math.sqrt(max(0,a*a-along*along))
    upper_turn = elbow_rest.rotation_difference(elbow-shoulder)
    fore_turn = (rest[1].tail_local-rest[1].head_local).rotation_difference(wrist-elbow)
    world_delta(upper, spine_turn.inverted() @ upper_turn)
    world_delta(fore, upper_turn.inverted() @ fore_turn)
    world_delta(hand, fore_turn.inverted() @ hand_turn)


def apply(rig, actor, values):
    head = values[:3]
    left, right = values[3:7], values[7:11]
    spine_turn = tilt(values[11:14])
    world_delta(rig.pose.bones['Spine'], spine_turn)
    # The hedgehog's broad muzzle extends far beyond the neck. Counterbalance the
    # torso lean to keep eye-line and nose safely above the vessel and tray.
    head_turn = tilt(head)
    if actor == "C03":
        head_turn = spine_turn.inverted() @ head_turn
    world_delta(rig.pose.bones['Head'], head_turn)
    for side, paw in (('L',left), ('R',right)):
        aim_arm(rig, side, paw, spine_turn)
    for i, side in enumerate(('L','R')):
        ear = rig.pose.bones.get('Ear.' + side)
        if ear:
            sign = 1 if side == 'L' else -1
            angle = math.radians(values[14+i])
            world_delta(ear, Euler((angle*.45, angle*sign, 0),'XYZ').to_quaternion())
    tail = rig.pose.bones.get('Tail')
    if tail:
        angle = math.radians(values[16])
        world_delta(tail, Euler((angle*.35, 0, angle),'XYZ').to_quaternion())


def animate(rig, actor):
    scene = bpy.context.scene
    scene.render.fps = 24
    scene.frame_start = 1
    neutral = pose(0)[1]
    keys = list(rig.pose.bones)
    for b in keys:
        b.rotation_quaternion = Quaternion()
        for f in (1,2): b.keyframe_insert(data_path='rotation_quaternion', frame=f)
    clips = [dict(name='WorkingRest', firstFrame=1,lastFrame=2,loop=False,duration=1/24)]
    root = rig.pose.bones["Root"]
    for frame in (1,2):
        root.location = (0,0,0)
        root.keyframe_insert(data_path="location",frame=frame)
    start = 5
    for name, (seconds, hero, authored) in MOTIONS[actor].items():
        end = start+seconds*24
        beats = [(start,neutral), (start+10,neutral)] + [
            (start+round(phase*(end-start)),values) for phase, values in authored] + [(end-10,neutral),(end,neutral)]
        for (begin,a),(finish,b) in zip(beats,beats[1:]):
            for frame in range(begin,finish+1,2):
                t = (frame-begin)/(finish-begin)
                t = t*t*(3-2*t)
                apply(rig,actor,[x+(y-x)*t for x,y in zip(a,b)])
                phase = (frame-start)/(end-start)
                hop = 0.
                if name == "RaccoonCatch" and .465 < phase < .65:
                    hop = .046*math.sin(math.pi*(phase-.465)/.185)**2
                root.location = root.bone.matrix_local.to_quaternion().inverted() @ Vector((0,0,hop))
                root.keyframe_insert(data_path="location",frame=frame)
                for bone in keys: bone.keyframe_insert(data_path='rotation_quaternion',frame=frame)
        # Put the exact neutral bind on both clip boundaries, independent of IK tolerance.
        for frame in (start,start+10,end-10,end):
            for bone in keys:
                bone.rotation_quaternion=Quaternion()
                bone.keyframe_insert(data_path='rotation_quaternion',frame=frame)
        clips.append(dict(name=name,firstFrame=start,lastFrame=end,loop=True,duration=seconds,
                          heroFrame=start+round(hero*(end-start)),reviewPhase=hero))
        start=end+3
    rig.animation_data.action.name=actor+'_ResearcherPerformances'
    scene.frame_end=clips[-1]['lastFrame']
    for clip in clips: scene.timeline_markers.new(clip['name'],frame=clip['firstFrame'])
    scene.frame_set(1)
    return clips


def measure_motion(mesh, rig, actor, clips, hand_anchors):
    """Measure the deformed skin at every exported frame, in authored metres."""
    import numpy as np
    scene = bpy.context.scene
    allowance = {"C01":.013,"C02":.048,"C03":.020}[actor]
    table_offset = .008 + allowance - hand_anchors["L"]["tip"][1]
    forward_offset = -.17 - (hand_anchors["L"]["tip"][2]+hand_anchors["R"]["tip"][2])*.5
    groups = {g.index:g.name for g in mesh.vertex_groups}
    arm_indices = [v.index for v in mesh.data.vertices if sum(
        w.weight for w in v.groups if groups[w.group].startswith(("Hand.","Forearm.","UpperArm."))) > .5]
    min_bounds = np.full(3, np.inf)
    max_bounds = np.full(3, -np.inf)
    result = {}
    for clip in clips:
        first,last = clip['firstFrame'],clip['lastFrame']
        clearance, max_sole, minimum_frame = float('inf'), 0., first
        track = []
        flask_clearance = float('inf')
        for frame in range(first,last+1):
            scene.frame_set(frame)
            skin = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
            coords = np.empty(len(skin.vertices)*3, dtype=np.float32)
            skin.vertices.foreach_get('co',coords)
            xyz=coords.reshape((-1,3))[:,[0,2,1]]  # Blender -> character-local Unity XYZ
            min_bounds=np.minimum(min_bounds,xyz.min(axis=0))
            max_bounds=np.maximum(max_bounds,xyz.max(axis=0))
            max_sole=max(max_sole,float(xyz[:,1].min()))
            if actor == "C03":
                # P02's five outer profile rings at the fixed researcher station.
                # Circumscribed ring radii conservatively enclose the polygonal glass.
                height=xyz[:,1]+table_offset
                levels=np.array([0,.008,.16,.23,.24])*.49+.0048
                radii=np.array([.058,.065,.024,.024,.028])*.49
                inside=(height>=levels[0]) & (height<=levels[-1])
                radius=np.hypot(xyz[inside,0]+.073,xyz[inside,2]+forward_offset+.140)
                if len(radius):
                    flask_clearance=min(flask_clearance,float((radius-np.interp(height[inside],levels,radii)).min()))
            arm=xyz[arm_indices]
            over=arm[(np.abs(arm[:,0])<.525) & (np.abs(arm[:,2]+forward_offset)<.275)]
            if len(over):
                height=float(over[:,1].min())+table_offset
                if height < clearance:
                    clearance, minimum_frame = height, frame
            def station_tip(side):
                v=rig.pose.bones['Hand.'+side].tail
                return [round(v.x,5),round(v.z+table_offset,5),round(v.y+forward_offset,5)]
            track.append(dict(phase=round((frame-first)/(last-first),5),L=station_tip('L'),R=station_tip('R')))
        result[clip['name']]=dict(seconds=clip['duration'],minimumPawClearanceM=round(clearance,6),
            minimumAtFrame=minimum_frame, maximumSoleLiftM=round(max_sole,6), stationPawTips=track)
        if actor == 'C03':
            result[clip['name']]['minimumFlaskRadialVertexClearanceM'] = round(flask_clearance,6)
    scene.frame_set(1)
    return dict(min=min_bounds.tolist(),max=max_bounds.tolist(),size=(max_bounds-min_bounds).tolist()),result
