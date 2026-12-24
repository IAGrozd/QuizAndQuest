"""Blender 5.1 background bake: -P Tools/BakeBossGuard.py -- <Enemies> <output> [boss ...].
Uses original VFX scenes, never writes to the input directory. One combined
timeline and a Unity motion overlay per character. Distances are in rig units.
"""
import bpy, pathlib, sys, struct, io, re
from math import sin,cos,pi,radians,sqrt
import numpy as np
from mathutils import Vector as V, Matrix as M, Quaternion as Q
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
I=M.Identity(4)
T=M.Translation
def rot(axis,d):return Q(axis,radians(d))
def R(axis,d):return rot(axis,d).to_matrix().to_4x4()
def around(p,q):return T(p)@q@T(-p)
def clamp(t):return max(0,min(1,t))
def smooth(t):
    x=clamp(t)
    return x*x*(3-2*x)
def write_pose(out,m):
    p,q,s=m.decompose()
    out.write(struct.pack('<10f',-p.x,p.z,-p.y,q.x,-q.z,q.y,q.w,s.x,s.z,s.y))
def string(out,s):
    data=s.encode()
    out.write(bytes([len(data)])+data)
# weapon, stride frames, stride length, torso yaw, lean, knee compression,
# foot spread, lead, airborne height, collapse direction, weapon contact
styles={
'CursedCaptain':('Cutlass',32,.53,34,6,.037,.113,-.092,0,-1,.403),
'ArenaKing':('Hammer',42,.55,-17,13,.052,.17,.075,0,1,.365),
'MutationKing':('Reaper',34,.55,-19,23,.068,.168,.085,0,-1,.295),
'MadPainter':('Brush',34,.48,21,3,.023,.104,-.055,0,1,.375),
'MadAlchemist':('RetortStaff',26,.345,12,16,.035,.126,-.051,0,-1,.302),
'NumberLord':('Compass',38,.43,6,1,.018,.088,-.03,0,1,.32),
'GravityLord':('Staff',48,.78,-8,-6,.021,.116,.026,.13,-1,.56),
'RiddleMaster':('Staff',44,.44,22,5,.026,.083,-.075,0,1,.51)}
def cook(name,root,outdir):
    weapon,period,stride,yaw,lean,drop,width,lead,floatZ,fallSide,contact=styles[name]
    cap,arena,beast,art,chem,num,grav,riddle=[name==k for k in styles]
    path=next(root.rglob('Boss_'+name+'_VFX.blend'))
    bpy.ops.wm.open_mainfile(filepath=str(path),load_ui=False,use_scripts=False)
    sc=bpy.context.scene
    rig=next(o for o in sc.objects if o.type=='ARMATURE')
    body=max(sc.objects,key=lambda o:len(o.vertex_groups))
    props=[bpy.data.objects[weapon]]
    if art:props.append(bpy.data.objects['Palette'])
    bones=[b for b in rig.pose.bones if b.name.startswith('mixamorig:')]
    names=[b.name.split(':')[-1] for b in bones]
    rest={n:b.bone.matrix_local.copy() for n,b in zip(names,bones)}
    pos={n:m.translation.copy() for n,m in rest.items()}
    clips=[('Walking',period)]+[(a.name,int(a.frame_range[1])) for a in sorted(bpy.data.actions,key=lambda a:a.name) if re.match(r'^.._\d\d_',a.name)]
    assert len(clips)==14
    frames=[32,26,51,41,22,53]
    if beast:frames=[25,32,43,28,18,37]
    if chem:frames=[35,43,39,54,23,56]
    if num:frames=[25,37,34,57,26,53]
    impact=dict(zip([4,5,6,7,9,12],frames))
    for ob in list(sc.objects):
        if ob not in [body,rig]+props:
            bpy.data.objects.remove(ob,do_unlink=True)
            continue
        ob.animation_data_clear()
        ob.hide_set(False);ob.hide_render=False;ob.hide_viewport=False
    for ob in props:
        ob.parent=None;ob.constraints.clear()
        ob.matrix_parent_inverse=I
        ob.rotation_mode='QUATERNION'
    for b in rig.pose.bones:
        for c in list(b.constraints):b.constraints.remove(c)
        b.matrix_basis=I;b.rotation_mode='QUATERNION'
    for a in list(bpy.data.actions):bpy.data.actions.remove(a)
    sc.timeline_markers.clear()
    sc.use_preview_range=False;sc.render.fps=30;sc.render.fps_base=1
    hip=pos['Hips']
    floor=min((body.matrix_world@v.co).z for v in body.data.vertices)
    sides=[('Right',-1),('Left',1)]
    lengths={}
    for side,s in sides:
        for a,b,c in [('Arm','ForeArm','Hand'),('UpLeg','Leg','Foot')]:
            A,B,C=[pos[side+n] for n in (a,b,c)]
            lengths[side+a]=((B-A).length,(C-B).length)
    def pose(k,f,count):
        def ramp(a,b):return smooth((f-a)/(b-a))
        def pulse(a,b,c,d):return ramp(a,b)*(1-ramp(c,d))
        u=(f-1)/(count if not k else count-1)
        phase=2*pi*u
        walk=k==0
        death=k==13
        idle=k in (2,11)
        evolved=k==11
        attack=k in impact
        hit=impact.get(k,round(count*.62))
        wind=pulse(max(1,hit-23),hit-10,hit-8,hit) if attack else 0
        drive=pulse(hit-8,hit,hit+1,min(count,hit+12)) if attack else 0
        extend=pulse(hit-6,hit,hit+1,min(count,hit+10)) if attack else 0
        parry=pulse(1,6,8,hit-2) if k==9 else 0
        hurt=pulse(1,4,5,count-4) if k==8 else 0
        magic=pulse(1,count*.41,count*.63,count) if k in (1,3,10) else 0
        bow=ramp(5,count*.49) if death else 0
        release=ramp(count*.38,count*.52) if death else 0
        fall=(clamp((u-.53)/.34)**1.85) if death else 0
        bounce=pulse(count*.87,count*.91,count*.92,count) if death else 0
        breath=sin(phase*(3 if beast and evolved else 2 if beast or chem else 1)) if idle else 0
        sway=sin(phase) if walk else (.26*sin(phase) if idle else 0)
        wave=sin(phase*2)**2 if walk else 0
        # The lead foot advances only on a committed close-range attack.
        close=cap or arena or (beast and k not in (5,6)) or (art and k in (5,7,9))
        lunge=drive if close else 0
        sidestep=(.023 if cap or art else .032)*sway
        dz=(.016*wave if not grav else .017*sin(phase))+.005*breath
        tilt=lean+1.5*breath+6*lunge-10*hurt+16*bow
        twist=yaw+(4 if not grav else 2)*sway+7*hurt
        nod=3*breath+6*hurt+21*bow
        roll=0
        if beast:
            tilt+=9*evolved+8*wind-5*magic
            roll=6+3*sin(phase*4)*(idle or walk)
            nod+=6*sin(phase*5)**7
        if cap:roll=3*sway+3*wind
        if riddle:roll=-5+2*breath
        if chem:roll=5*breath+8*hurt
        if grav:dz+=.044*magic+.04*evolved+.012*breath
        swing=wind-drive
        if close:twist+=(-24 if cap or art else 25)*swing
        if beast and k==5:tilt+=20*drive-12*wind
        if arena and k in (5,7,12):tilt+=18*drive-14*wind
        if (num or grav or riddle or chem) and attack:
            twist+={4:5,5:-21,6:19,7:-12,9:23,12:7}[k]*drive
            tilt+=(6 if k in (4,7,9) else -9)*drive
        if num:twist+=7*wind-4*drive
        if death:
            stagger=sin(pi*bow)
            if cap:tilt-=32*stagger;twist-=29*bow
            if arena:tilt+=20*bow;nod+=16*bow
            if beast:roll+=14*sin(phase*8)*stagger;tilt+=24*bow
            if art:twist+=66*bow;roll+=15*stagger
            if chem:tilt+=26*abs(sin(phase*4))*stagger
            if num:tilt-=22*bow;nod-=25*stagger
            if grav:tilt-=25*stagger;roll-=13*bow
            if riddle:tilt+=18*bow;twist-=26*bow
        base=V((sidestep+fallSide*.035*bow,.024*hurt+.025*wind-.068*lunge,-drop+dz-.017*hurt-.009*wind-.011*lunge-.118*bow))
        h=T(base)@around(hip,R(Z,twist*.59))
        spine=h@around(pos['Spine'],R(Z,twist*.41)@R(X,tilt)@R(Y,roll))
        neck=spine@around(pos['Neck'],R(Z,-.72*(twist))@R(X,nod-tilt*.46))
        delta={'Hips':h,'Spine':spine,'Neck':neck}
        def solve(side,arm,origin,target,pole):
            a,b,c=[side+n for n in (('Arm','ForeArm','Hand') if arm else ('UpLeg','Leg','Foot'))]
            l,m=lengths[a]
            d=target-origin
            distance=max(abs(l-m)+.003,min(d.length,l+m-.0004))
            d.normalize()
            offset=(l*l-m*m+distance*distance)/(2*distance)
            p=V(pole)
            elbow=origin+offset*d+(p-p.dot(d)*d).normalized()*sqrt(max(0,l*l-offset*offset))
            end=origin+distance*d
            for key,point,old,new in [(a,origin,pos[b]-pos[a],elbow-origin),(b,elbow,pos[c]-pos[b],end-elbow)]:
                delta[key]=T(point)@old.rotation_difference(new).to_matrix().to_4x4()@T(-pos[key])
            return end
        for side,s in sides:
            foot=side+'Foot'
            step=(u+(0 if s==1 else .5))%1
            arc=clamp((step-.575)/.425)
            travel=stride*(step-.2875-smooth(arc)) if walk and not grav else -lead*s
            lift=(.055 if arena or beast else .042)*sin(pi*arc)**1.65 if walk and not grav else 0
            if grav:travel+=.038*sway+.072*walk
            if s*lead>0 and close:travel-=.064*lunge
            goal=V((s*width,travel+pos[foot].y,pos[foot].z+lift+.055*bow))
            ankle=solve(side,False,h@pos[side+'UpLeg'],goal,(s*.35,-1,-.12))
            delta[foot]=T(ankle)@R(Z,6*s+yaw*.25)@R(X,(-13 if grav else -90*lift)+26*bow)@T(-pos[foot])
        # Each weapon is driven by grip centre and shaft direction in body space.
        shoulder={s:spine@pos[side+'Arm'] for side,s in sides}
        center=(shoulder[1]+shoulder[-1])*.5
        grip=V((-.14,-.18,-.086))
        axis=V((.15,-.15,1))
        free=V((.12,-.123,-.13))
        radius=.013
        axial=0
        paired=arena or beast
        sep=.181 if arena else .143
        spin=0
        trace=sin(pi*clamp((f-hit+14)/14)) if attack else 0
        if cap:
            grip=V((-.095,-.222,-.084+.016*breath))
            axis=V((.34+.09*breath,-.72,.69))
            free=V((.137,.006,-.179))
            if walk:axis=V((-.37,-.69,-.61));free.y-=.06*sway
            if k in (4,9,12):
                grip+=V((-.078*wind+.088*drive,.091*wind-.103*drive,.105*parry+.078*drive))
                axis=axis.lerp(V((-.08,-.14,1)),parry).lerp(V((0,-1,.025)),extend)
                if k==12:
                    axis.x+=.85*(pulse(3,10,11,19)-pulse(17,25,26,35))
                    grip.x+=.12*sin(phase*3)*pulse(2,7,29,39)
            else:
                axis=axis.lerp(V((-.84,-.3,1)),wind).lerp(V((.16,-1,-.19)),drive)
                grip.x+=.2*drive-.084*wind
                grip.z+=.16*wind-.021*drive+.12*magic
                free+=V((.037,-.204,.16))*(drive if k==6 else .45*magic)
            if k==7:
                axis.x-=.67*drive
                grip.x-=.19*drive
                grip.z+=.146*drive
            if k==6:axis.z+=.56*drive
            if idle:axis.z+=.16*breath
        elif arena or beast:
            grip=V((-.095,-.195,-.14 if beast else -.075))
            axis=V((.95,-.22,.1 if beast else .67))
            grip.z+=.012*breath-.024*walk
            if arena:
                if k in (5,7,12):
                    grip+=V((.00,-.025,.246))*wind+V((.015,-.03,-.076))*drive
                    if k==7:grip.z-=.105*drive;grip.x+=.07*wind
                    if k==12:grip.z+=.095*wind;grip.x-=.102*wind
                    axis=axis.lerp(V((.81,-.2,1.3)),wind).lerp(V((.24,-1,-.34)),drive)
                elif k==6:
                    grip.z+=-.117*wind+.158*drive
                    axis=axis.lerp(V((.29,-1,.64)),drive)
                else:
                    grip+=V((-.033*wind,.05*wind-.052*drive,.075*(drive+parry)+.105*magic))
                    axis=axis.lerp(V((.09,-1,.02)),drive)
            elif k in (5,6,10):
                grip.z+=.171*(wind+magic)-.061*drive
                axis.z+=.72*(wind+magic)+.44*drive
            else:
                combo=pulse(5,14,15,22)-pulse(16,24,26,32) if k==12 else 0
                sweep=drive-wind+combo
                grip.x+=.085*sweep
                grip.z+=.13*wind-(.042 if k==7 else .024)*drive+.065*parry
                axis=V((.86-.65*trace,-.31-.82*trace,.16+.9*wind-.35*drive+.33*combo))
                axis=rot(Z,-68*sweep)@axis
                if k==4:axis.z+=.58*wind-.21*drive
                if k==7:axis.x+=.37*wind
                if k==9:grip.z+=.101*parry
            radius=.016
        elif art:
            dab=pulse(12,32,42,61) if idle else 0
            free=V((.119,-.195,-.11+.018*breath))
            grip=V((-.158+.125*dab,-.163-.06*dab,-.054+.024*breath))
            axis=V((.35+.5*dab,-.32,.93-1.42*dab))
            if walk:axis=V((-.29,-.13,-1))
            if k in (5,7,9):
                grip+=V((.17*drive-.074*wind,-.06*drive,.164*swing*(-1 if k==7 else 1)+.09*parry))
                axis=axis.lerp(V((-.64,-.51,1)),wind).lerp(V((.25,-1,.51 if k==7 else -.26)),drive)
            elif attack:
                grip.y-=.115*drive
                grip.z+=.125*wind+.057*drive
                axis=axis.lerp(V((.02,-1,.04)),drive)
                if k==6:grip+=V((.11*sin(phase*4),0,.072*cos(phase*4)))*trace
            grip.z+=.108*magic
        elif chem:
            free=V((.065,-.191,-.033+.085*breath))
            grip=V((-.19,-.107,-.085-.025*breath))
            releaseAt={4:17,5:25,6:20,7:36,9:10,12:40}.get(k,hit)
            toss=pulse(max(1,releaseAt-7),releaseAt,releaseAt+1,releaseAt+9) if attack else 0
            if k==12:toss+=pulse(6,15,16,24)
            if k==5:free.z+=.105*toss;axis.x-=.56*drive
            if k==6:free.x-=.121*toss;grip.z-=.178*drive
            if k==7:free.x+=.056*sin(phase*11)*wind;axis.y+=1.3*drive
            if k==12:axis.x+=.74*drive;free.z+=.122*drive
            free+=V((.106*wind,-.113*toss,.108*wind+.049*toss))
            if k==10:free=free.lerp(V((.016,-.124,.061)),magic)
            axis.y-=1.55*drive
            grip.y-=.13*drive
            grip.z+=.099*drive+.045*magic
        elif num:
            grip=V((-.076,-.182,-.036))
            axial=.044
            free=V((.08,-.15,-.027))
            axis=V((.03,-.33,1))
            if idle:spin=27*breath
            if attack:
                theta=phase*(3 if k==4 else 1)
                grip+=V((.095*cos(theta)*trace,-.079*drive,.068*sin(theta)*trace+.073*wind))
                free+=V((.109*trace,-.126*extend,(.121*swing if k==6 else .099*trace)))
                axis.y-=1.88*drive
                if k==5:grip.x-=.131*drive;free.x+=.117*drive;axis.x-=.65*drive
                if k==6:grip.z+=.146*drive;axis.z+=.62*drive
                if k==7:grip.z-=.119*drive;free.z+=.137*drive
                if k==12:grip.z+=.152*drive;free.z+=.189*drive;axis.y+=1.96*drive
                spin=(78 if k==5 else 55)*trace
            grip.z+=.12*magic
        elif grav:
            grip=V((-.213,-.105,-.054+.032*breath))
            free=V((.109,-.193,-.065+.032*breath))
            if attack or k==10:
                up=drive if k==7 else wind
                free+=V((.094*wind-.063*drive,-.123*drive,.184*up-.073*drive+.105*magic))
                grip.z+=.12*wind-.08*drive+.085*magic
                axis.y-=.72*drive
                if k==5:grip.x+=.19*drive;axis.x+=.88*drive;free.x+=.174*drive
                if k==6:grip.x-=.094*drive;axis.x-=.62*drive;free.z+=.133*drive
                if k==7:grip.z+=.181*drive;axis.y+=.75*drive
                if k==12:grip.z+=.249*drive;free.z+=.258*drive;axis.x+=.53*drive
                if k in (6,12):free.x-=.11*trace;grip.x+=.1*trace
            if walk:axis.y+=.31
        else:
            grip=V((-.162,-.134,-.126+.018*breath))
            axial=.515
            axis=V((.018,-.015,1))
            free=V((.11,.05,-.149))
            ponder=pulse(12,32,46,74) if idle else 0
            free=free.lerp(V((.041,-.122,.044)),ponder+magic)
            if attack:
                free=free.lerp(V((.044,-.232,.057)),trace+drive*(1-trace))
                grip.y-=.105*drive
                grip.z+=.117*wind+.086*drive
                axis.y-=2.2*drive
                spin=85*drive if k==7 else 35*trace
                if k==7:grip.x+=.101*drive;axis.y+=1.45*drive
                if k==12:grip.z+=.095*drive;axis.y+=1.76*drive;free.z+=.136*drive
                if k==5:free.z-=.124*drive;axis.x+=.55*sin(phase*5)*trace
                if k==6:free.x+=.141*drive;axis.x+=.68*sin(phase*2)*trace
            if walk:grip.y-=.062*sway
        grip+=V((.015*hurt,.063*hurt,.042*hurt-.071*bow))
        free+=V((-.068*hurt,.022*hurt,.021*hurt-.076*bow))
        # Meet the knight at chest height (0.44 rig units at battle scale).
        # Continuing past contact keeps the sweep from stopping at the target.
        follow=pulse(hit,hit+4,hit+5,hit+12) if attack else 0
        if cap and attack:
            if k in (4,9,12):
                grip.z-=.104*extend
                axis.z-=.25*extend
            elif k in (5,6):
                axis.x+=-.46*drive+.62*follow
                axis.z-=(.06 if k==5 else .62)*drive
            elif k==7:
                axis.x+=.66*drive-.60*follow
                grip.z-=.151*drive
        if arena and attack:
            if k==6:
                grip.z+=-.188*drive+.142*follow
                axis.z+=-.96*drive+.77*follow
            elif k in (4,9):
                axis.x+=.18*drive
                axis.z-=.36*drive
                grip.z-=.072*drive
            else:
                axis.z+=(.31 if k==7 else .17)*drive-.24*follow
        if beast and k==4:axis.z+=.18*drive
        if art and k in (5,7,9):
            axis.x-=.34*drive
            axis.z+=(.25 if k!=7 else -.72)*drive
            if k==7:grip.z-=.202*drive
            axis.z+=(.53 if k==7 else -.45)*follow
        if paired:grip.x-=.014*bow
        D=axis.normalized()
        # Stable hand frame perpendicular to the shaft, with opposing palms.
        fwd=Z.rotation_difference(D) @ rot(Z,spin) @ (-Y)
        def wrist(s,d,forward):
            palm=s*forward.cross(d)
            mat=M((s*forward,-d,-palm)).transposed().to_4x4()
            span=(pos[('Left' if s==1 else 'Right')+'HandIndex1']-pos[('Left' if s==1 else 'Right')+'Hand']).length
            off=forward*(span*1.04)+palm*(radius+.012)+d*.003
            return mat,off
        right,off=wrist(-1,D,fwd)
        left,aux=wrist(1,D,fwd)
        origin=center+grip
        def reachable(s,p):
            d=p-shoulder[s]
            limit=sum(lengths[('Left' if s==1 else 'Right')+'Arm'])-.001
            return shoulder[s]+d.normalized()*min(limit,d.length)
        # Intersect both reach spheres before solving either elbow.
        for _ in range(12 if paired else 1):
            origin+=reachable(-1,origin-off)-(origin-off)
            if paired:
                target=origin+sep*D-aux
                origin+=reachable(1,target)-target
        targets=[origin-off,origin+sep*D-aux if paired else center+free]
        prop=[]
        for j,(side,s) in enumerate(sides):
            hand=side+'Hand'
            point=solve(side,True,shoulder[s],targets[j],(s*.74,.33,-1))
            held=not j or paired
            orientation=(right if not j else left) if held else R(Y,-15)@R(Z,-78)@R(X,70 if grav or art or chem else -18)
            delta[hand]=T(point)@orientation@T(-pos[hand])
            if not j:
                origin=point+off
                q=Z.rotation_difference(D)@rot(Z,spin)
                prop.append(T(origin-axial*D)@q.to_matrix().to_4x4())
            elif art:prop.append(T(point+V((.022,-.033,.014)))@R(X,14)@R(Z,22))
            for n in names:
                if n.startswith(hand) and n!=hand:
                    parent=rig.pose.bones['mixamorig:'+n].parent.name.split(':')[-1]
                    digit=re.search(r'(\d)$',n)
                    angle=0
                    if digit:
                        index=int(digit.group(1))-1
                        if index<3:
                            if 'Thumb' in n:angle=(18,38,26)[index]
                            elif held:angle=(58,72,48)[index]
                            else:angle=(23,20,11)[index]*(.26 if grav or num else 1)
                    axisLocal=X if 'Thumb' in n else Y
                    delta[n]=delta.get(parent,delta[hand])@around(pos[n],R(axisLocal,(1-release)*s*angle))
        if death:
            if cap:
                # The ship camera looks along the lateral axis. Fall back along
                # the deck so boots and head stay readable after the stumble.
                roll=around(hip+base,R(X,-93*fall+4*bounce)@R(Y,-18*fall))
            else:roll=around(hip+base,R(Y,fallSide*(93*fall-4*bounce))@R(X,(-58 if num or grav else 68 if beast or arena else 24)*fall))
        elif art and k==12:roll=R(Z,360*ramp(7,hit))
        else:roll=I
        world=[]
        for n,b in zip(names,bones):
            if n not in delta:delta[n]=delta[b.parent.name.split(':')[-1]]
            world.append(roll@delta[n]@rest[n])
        # Normalize the lowest weighted body vertex to the ground plane.
        skin=np.array(world)@inverse
        height=(skin[indices,2,:]*points[:,None,:]).sum(2)
        low=(height*weights).sum(1).min()
        correction=-low+.001+floatZ*(1-ramp(count*.38,count*.67) if death else 1)+(.015*bounce)
        if grav and not death:correction+=dz
        for mat in world:mat.translation.z+=correction
        for i,mat in enumerate(prop):
            if art and k==12:mat=prop[i]=roll@mat
            mat.translation.z+=correction
        if riddle:
            # Cane reaches the floor at rest, clears it during the swing.
            m=prop[0]
            m.col[2].xyz*=1.37
            if idle or walk:
                dz=.0882*1.37+(.043*wave if walk else 0)-m.translation.z
                for i,n in enumerate(names):
                    if n.startswith('RightHand'):world[i].translation.z+=dz
                m.translation.z+=dz
        return world,prop
    inverse=np.linalg.inv(np.array([rest[n] for n in names]))
    indices=np.zeros((len(body.data.vertices),4),dtype=int)
    weights=np.zeros(indices.shape)
    points=np.array([[*v.co,1] for v in body.data.vertices])
    index={b.name:i for i,b in enumerate(bones)}
    for vi,v in enumerate(body.data.vertices):
        groups=sorted([(g.weight,index[body.vertex_groups[g.group].name]) for g in v.groups if body.vertex_groups[g.group].name in index],reverse=True)[:4]
        for j,(weight,idx) in enumerate(groups):
            weights[vi,j]=weight
            indices[vi,j]=idx
    weights/=weights.sum(1)[:,None]
    data=io.BytesIO()
    data.write(b'BG01')
    data.write(struct.pack('<iii2f',len(bones),len(props),names.index('LeftHand'),stride*30/period,contact))
    for ob in props:string(data,ob.name)
    starts=[];timeline=[];propFrames=[]
    for k,(label,count) in enumerate(clips):
        starts.append(len(timeline)+1)
        sc.timeline_markers.new(label,frame=starts[-1])
        data.write(struct.pack('<ii',count,impact.get(k,0)))
        for f in range(1,count+1):
            world,objects=pose(k,f,count)
            if k==13:
                if f==int(count*.44):released=objects
                if f>int(count*.44):
                    for j,ob in enumerate(props):
                        t=clamp((f-int(count*.44))/(count*.35))
                        m=released[j]
                        q=m.to_quaternion().slerp(rot(Z,-32)@rot(Y,90) if not j else Q(),smooth(t))
                        p=m.translation+V((-fallSide*.23,-.14,0))*t
                        floor=-min((q@v.co).z for v in ob.data.vertices)+.001
                        p.z=max(floor,p.z-(p.z-floor)*t*t)
                        objects[j]=T(p)@q.to_matrix().to_4x4()
                        if riddle:objects[j].col[2].xyz*=1.37
            for mat in world+objects:write_pose(data,mat)
            timeline.append(world)
            propFrames.append(objects)
    # Convert world transforms to parent-relative channels and bake editable keys.
    def curves(obj,tracks):
        act=bpy.data.actions.new(name+' • '+obj.name)
        obj.animation_data_create().action=act
        slot=act.slots.new('OBJECT',obj.name)
        obj.animation_data.action_slot=slot
        bag=act.layers.new('Motion').strips.new(type='KEYFRAME').channelbags.new(slot)
        for prefix,values in tracks:
            for field,cols in [('location',range(3)),('rotation_quaternion',range(3,7))]:
                for j,col in enumerate(cols):
                    ys=values[:,col]
                    fc=bag.fcurves.new(data_path=prefix+field,index=j)
                    if np.ptp(ys)<1e-6:fc.keyframe_points.insert(1,float(ys[0]));continue
                    fc.keyframe_points.add(len(ys))
                    fc.keyframe_points.foreach_set('co',np.column_stack((np.arange(1,len(ys)+1),ys)).astype('f').ravel())
                    for pt in fc.keyframe_points:pt.interpolation='LINEAR'
                    fc.update()
    def channels(ms):
        prev=None;out=[]
        for m in ms:
            q=m.to_quaternion()
            if prev is not None and q.dot(prev)<0:q.negate()
            prev=q
            out.append((*m.translation,*q))
        return np.array(out)
    tracks=[]
    for j,b in enumerate(bones):
        local=b.bone.matrix_local.inverted()
        if b.parent:
            parent=index[b.parent.name]
            local=local@b.parent.bone.matrix_local
            ms=(local@row[parent].inverted()@row[j] for row in timeline)
        else:ms=(local@row[j] for row in timeline)
        tracks.append((b.path_from_id()+'.',channels(ms)))
    curves(rig,tracks)
    if riddle:props[0].scale.z=1.37
    for j,ob in enumerate(props):curves(ob,[('',channels(row[j] for row in propFrames))])
    sc.frame_start=1;sc.frame_end=len(timeline);sc.frame_set(starts[2])
    rig.hide_set(True)
    sc.render.engine='BLENDER_WORKBENCH'
    sh=sc.display.shading;sh.color_type='TEXTURE';sh.light='STUDIO';sh.show_cavity=True
    for ob in props:
        for mat in ob.data.materials:
            if mat.node_tree:
                for t in mat.node_tree.nodes:
                    if t.type=='BSDF_PRINCIPLED':mat.diffuse_color=t.inputs['Base Color'].default_value
    sc.render.resolution_x=560;sc.render.resolution_y=480;sc.render.resolution_percentage=100
    sc.render.image_settings.media_type='IMAGE';sc.render.image_settings.file_format='PNG'
    cam=bpy.data.objects.new('Review',bpy.data.cameras.new('Review'))
    sc.collection.objects.link(cam);sc.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=2 if grav else 1.74
    cam.location=(.73,-3,1.14);cam.rotation_euler=(V((0,-.045,.56))-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.hide_set(True)
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active;space.overlay.show_overlays=False;space.shading.color_type='TEXTURE'
            r=space.region_3d;r.view_rotation=cam.rotation_euler.to_quaternion();r.view_location=(0,0,.53);r.view_distance=1.53;r.view_perspective='ORTHO'
    error=0
    for j in range(len(timeline)):
        sc.frame_set(j+1)
        for b,expected in zip(bones,timeline[j]):
            error=max(error,(b.matrix.translation-expected.translation).length)
        for ob,expected in zip(props,propFrames[j]):
            error=max(error,(ob.matrix_world.translation-expected.translation).length)
    print('QQ',name,len(timeline),'max error',error,flush=True)
    assert error<.0002
    sc.frame_set(starts[2])
    bpy.ops.wm.save_as_mainfile(filepath=str(outdir/(name+'_Combat.blend')),compress=True)
    (outdir/(name+'.bytes')).write_bytes(data.getvalue())
    for k in (2,4,5,7,13):
        sc.frame_set(starts[k]+impact.get(k,clips[k][1] if k==13 else 1)-1)
        sc.render.filepath=str(outdir/(name+str(k)+'.png'))
        bpy.ops.render.render(write_still=True)
if __name__=='__main__':
    args=sys.argv[sys.argv.index('--')+1:]
    outdir=pathlib.Path(args[1]).resolve();outdir.mkdir(parents=True,exist_ok=True)
    for name in args[2:] or styles:cook(name,pathlib.Path(args[0]),outdir)

