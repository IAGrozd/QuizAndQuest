"""Run in Blender 5.1 with Boss_CursedLibrarian_VFX.blend open.
Pass the Unity project directory after -- on Blender's command line."""
import bpy, sys, struct, pathlib
from mathutils import Matrix

root = pathlib.Path(sys.argv[sys.argv.index('--')+1])
out = (root/'Assets/Animations/Bosses/Resources/Librarian.bytes').open('wb')
def write(fmt,*args):
    out.write(struct.pack('<'+fmt,*args))
def name(n):
    v=n.encode()
    write('B',len(v))
    out.write(v)
def xyz(v):
    return -v.x,v.z,-v.y
def pose(m):
    p,q,k=m.decompose()
    write('10f',*xyz(p),q.x,-q.z,q.y,q.w,k.x,k.z,k.y)

s=bpy.context.scene
rig=bpy.data.objects['Armature']
body=next(o for o in s.objects if o.name.startswith('tripo'))
bones=[b for b in rig.data.bones if b.name.startswith('mixamorig:')]
index={b.name:i for i,b in enumerate(bones)}
parts=['Grimoire','Cover','Leaf1','Leaf2','Leaf3']+sorted(o.name for o in bpy.data.collections['Grimoire • Spells'].objects)
name('CL1')
write('i',len(bones))
for b in bones:
    pose(b.matrix_local)
write('i',len(parts))
deps=bpy.context.evaluated_depsgraph_get()
for n in [body.name]+parts:
    name(n)
    ob=bpy.data.objects[n]
    if ob.type=='LIGHT':
        write('i',0)
        continue
    ev=ob.evaluated_get(deps)
    m=ob.data if ob.type=='MESH' else ev.to_mesh()
    m.calc_loop_triangles()
    skin=ob==body
    # Keep UV seams without duplicating every triangle.
    ids={}
    groups={}
    for tri in m.loop_triangles:
        dst=groups.setdefault(tri.material_index,[])
        for j in reversed(tri.loops):
            v=m.loops[j].vertex_index
            uv=tuple(m.uv_layers.active.data[j].uv) if skin else ()
            dst.append(ids.setdefault((v,uv),len(ids)))
    write('i',len(ids))
    for i,uv in ids:
        v=m.vertices[i]
        write('6f',*xyz(v.co),*xyz(v.normal))
        if skin:
            write('2f',*uv)
            weights=sorted([(g.weight,index[ob.vertex_groups[g.group].name]) for g in v.groups if ob.vertex_groups[g.group].name in index],reverse=True)[:4]
            total=sum(w for w,_ in weights)
            assert total>0
            for w,j in weights+[(0,0)]*(4-len(weights)):
                write('if',j,w/total)
    write('i',len(groups))
    for j,tris in groups.items():
        ma=m.materials[j]
        name(ma.name)
        write('3f',*ma.diffuse_color[:3])
        write('i',len(tris))
        write(str(len(tris))+'i',*tris)
    if ob.type!='MESH':ev.to_mesh_clear()

for a in sorted((a for a in bpy.data.actions if a.name.startswith('CL_')),key=lambda a:a.name):
    rig.animation_data.action=a
    rig.animation_data.action_slot=a.slots[0]
    count=int(a.frame_range.y)
    print(a.name,count)
    name(a.name)
    write('i',count)
    for f in range(1,count+1):
        s.frame_set(f)
        for b in bones:pose(rig.pose.bones[b.name].matrix)
        for i,n in enumerate(parts):
            b=rig.pose.bones[n if i<5 else 'FX_'+n]
            if i>=5 and b.scale.length<.00001:
                write('B',0)
            else:
                write('B',1)
                pose(b.matrix)
out.close()
print(out.name, 'done')

