"""Blender 5.1: blender -b -Y -P Tools/BakeEmperor.py -- <guard directory> <output directory>.

The combined .blend contains evaluated FK keys, not live IK. Keep the nine
source scenes for editing. Copy EmperorMotion.bytes into Assets/Animations/Bosses/Resources.
"""
import bpy
import io
from pathlib import Path
import struct
import sys
from mathutils import Matrix

source, output = map(Path, sys.argv[sys.argv.index('--')+1:])
clips = [('Idle',120), ('Walking',40), ('Edict',46), ('Reap',45),
         ('Phalanx',66), ('Judgment',55), ('Hit',23), ('Counter',36), ('Death',81)]
data = io.BytesIO()
data.write(b'IE01')
timeline = []
markers = []
names = None

def write_pose(matrix):
    # Same basis as ExportImmortalEmperor.py and the CL1 bind poses.
    p,q,s = matrix.decompose()
    data.write(struct.pack('<10f',-p.x,p.z,-p.y,q.x,-q.z,q.y,q.w,s.x,s.z,s.y))

for label, count in clips:
    path = source / ('ImmortalEmperor_IK_'+label+'.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path),load_ui=False,use_scripts=False)
    scene = bpy.context.scene
    rig = bpy.data.objects['Armature']
    weapon = bpy.data.objects['Halberd']
    bones = [b for b in rig.pose.bones if b.name.startswith('mixamorig:')]
    if names is None:
        names = [b.name for b in bones]
        assert len(names)==41
        data.write(struct.pack('<ii',len(names),len(clips)))
    assert names == [b.name for b in bones]
    assert scene.frame_start==1 and scene.frame_end==count and scene.render.fps==30
    markers.append((label,len(timeline)+1))
    data.write(struct.pack('<B',len(label))+label.encode()+struct.pack('<i',count))
    for f in range(1,count+1):
        scene.frame_set(f)
        row = []
        for bone in bones:
            write_pose(bone.matrix)
            row.append(rig.convert_space(pose_bone=bone,matrix=bone.matrix.copy(),
                                         from_space='POSE',to_space='LOCAL'))
        write_pose(weapon.matrix_world)
        row.append(weapon.matrix_world.copy())
        timeline.append(row)

# Reuse the last scene's textured geometry, discarding its controllers in memory.
for obj in list(scene.objects):
    obj.animation_data_clear()
    if obj.type=='EMPTY':
        bpy.data.objects.remove(obj,do_unlink=True)
weapon.parent = None
weapon.matrix_parent_inverse = Matrix.Identity(4)
for bone in rig.pose.bones:
    for constraint in list(bone.constraints):
        bone.constraints.remove(constraint)
for action in list(bpy.data.actions):
    bpy.data.actions.remove(action)
scene.timeline_markers.clear()
for label,start in markers:
    scene.timeline_markers.new(label,frame=start)
scene.frame_end=len(timeline)
for i,obj in enumerate(bones+[weapon]):
    obj.rotation_mode='QUATERNION'
    previous=None
    for frame,row in enumerate(timeline,1):
        p,q,s=row[i].decompose()
        if previous is not None and q.dot(previous)<0:
            q.negate()
        previous=q
        obj.location=p
        obj.rotation_quaternion=q
        obj.scale=s
        for prop in ('location','rotation_quaternion','scale'):
            obj.keyframe_insert(data_path=prop,frame=frame)
rig.animation_data.action.name='Emperor | Body'
weapon.animation_data.action.name='Emperor | Halberd'
scene.frame_set(1)
scene.camera.data.ortho_scale=2.1
scene.camera.location=(0,-3,.97)
from mathutils import Vector
scene.camera.rotation_euler=(Vector((0,-.15,.62))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
# Verify the baked playback, including wrist orientations and the death release.
raw=data.getvalue()
offset=12
error=0
for (label,count),(_,start) in zip(clips,markers):
    offset+=5+len(label)
    for frame in range(start,start+count):
        scene.frame_set(frame)
        for obj in bones+[weapon]:
            p,q,s=(obj.matrix_world if obj==weapon else obj.matrix).decompose()
            ref=struct.unpack_from('<10f',raw,offset)
            offset+=40
            sign=1 if ref[6]*q.w+ref[3]*q.x-ref[4]*q.z+ref[5]*q.y>=0 else -1
            actual=(-p.x,p.z,-p.y,sign*q.x,-sign*q.z,sign*q.y,sign*q.w,s.x,s.z,s.y)
            error=max(error,max(abs(a-b) for a,b in zip(actual,ref)))
print('BAKE',markers,len(timeline),error,flush=True)
assert offset==len(raw) and error<.0001
scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=str(output/'ImmortalEmperor_Combined.blend'),compress=True)
(output/'EmperorMotion.bytes').write_bytes(raw)

