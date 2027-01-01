"""The first rise of the grown kaiju (Runtime/View/Anim/HeavyRise.cs), tried on the model itself: prints how far each fist and foot and the lowest
point of the body are from the ground, and draws the poses. blender -b --factory-startup -P heavy_rise.py -- OUT_FOLDER"""
import bpy, os, sys, math, mathutils
from mathutils import Vector, Matrix, Quaternion
OUT=os.path.join(sys.argv[-1],'')
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','Kaiju','Grown','Kaiju_Grown.fbx'))
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; sc=bpy.context.scene
mesh=bpy.data.objects['Kaiju_Grown_LOD0']
for n in ('Kaiju_Grown_LOD1','Kaiju_Grown_Shadow'): bpy.data.objects[n].hide_render=True
def use(name):
    a=[x for x in bpy.data.actions if x.name=='Rig|'+name][0]
    arm.animation_data_create(); arm.animation_data.action=a; arm.animation_data.action_slot=a.slots[0]; return a
def frame(name,sh):
    a=use(name); f=a.frame_range[0]+(a.frame_range[1]-a.frame_range[0])*sh; sc.frame_set(int(f),subframe=f-int(f)); bpy.context.view_layer.update()
E4=['Foot_L','Foot_R','Fist_L','Fist_R']
LIMB={'Foot_L':('Thigh_L','Shin_L'),'Foot_R':('Thigh_R','Shin_R'),'Fist_L':('Arm_L','Forearm_L'),'Fist_R':('Arm_R','Forearm_R')}
def pos(n): return (arm.matrix_world@arm.pose.bones[n].matrix).translation.copy()
frame('KO',0.56); D={n:pos(n) for n in E4}
frame('KO',0.22); S={n:pos(n) for n in E4}
for nm in ('Idle','WakeIdle','Roar'):
    for sh in (0,0.25,0.5,0.75):
        frame(nm,sh); print('END',nm,sh,' '.join('%s %.3f'%(n,(pos(n)-S[n]).length) for n in E4))
print('D',{n:tuple(round(x,3) for x in D[n]) for n in E4}); print('S',{n:tuple(round(x,3) for x in S[n]) for n in E4})
for nm in ('WakeWalk','WakeWalkHalf','Walk'):
    a=use(nm); print('LEN',nm,(a.frame_range[1]-a.frame_range[0])/30)
c01=lambda v:max(0,min(1,v)); ease=lambda v:(lambda q:q*q*(3-2*q))(c01(v))
UP=1.7
P=dict(sx=0.30,sz=0.05,hr=0,cr=24,lo=0.56)
def low(u):
    if u<=0.12: return 1
    if u<0.62: return 1-0.55*ease((u-0.12)/0.5)
    if u<0.80: return 0.45
    if u<0.98: return 0.45+(P['lo']-0.45)*c01((u-0.80)/0.18)**2
    if u<1.14: return P['lo']
    return P['lo']*(1-ease((u-1.14)/(1.70-1.14)))
def tip(u):
    if u<0.80: return 0
    if u<0.98: return c01((u-0.80)/0.18)**2
    if u<1.12: return 1+0.12*math.sin(math.pi*(u-0.98)/0.14)*(1)-0.15*c01((u-0.98)/0.14)
    return 0.85*(1-ease((u-1.12)/0.5))
def size(u): return 0.42+0.58*ease(u/0.6)
S['Fist_L']=Vector((1.682,-0.684,0.524))
WL=Vector((-0.30,-0.45,0)); CR=Vector((0.42,-0.72,0))   # out, forward (art: -y)
def stepv(a,b,u0,u1,u,lift):
    t=c01((u-u0)/(u1-u0)); e=ease(t); p=a.lerp(b,e); p.z+=lift*math.sin(math.pi*t); return p
def goal(n,u):
    if n=='Fist_L':
        w=D[n]+WL
        return stepv(D[n],w,0.60,0.80,u,0.55) if u<0.9 else stepv(w,S[n],1.14,1.36,u,0.45)
    if n=='Fist_R':
        w=D[n]+CR
        return stepv(D[n],w,0.84,0.98,u,0.5) if u<1.05 else stepv(w,S[n],1.38,1.58,u,0.4)
    if n=='Foot_R': return stepv(D[n],S[n],1.22,1.38,u,0.16)
    return stepv(D[n],S[n],1.48,1.64,u,0.16)
def droop(u): return ease(u/0.3)*(1-ease((u-1.40)/0.4))
def turn(pb,axis,deg,piv=None):
    M=pb.matrix.copy(); t=M.translation.copy(); R=Matrix.Rotation(math.radians(deg),4,axis)
    M=Matrix.Translation(t)@R@Matrix.Translation(-t)@M; pb.matrix=M; bpy.context.view_layer.update()
def setrot(pb,q,loc):
    pb.matrix=Matrix.LocRotScale(loc,q,pb.matrix.to_scale()); bpy.context.view_layer.update()
worst={}
SG=1
def bend(n,g):
    up,mid=[arm.pose.bones[x] for x in LIMB[n]]; end=arm.pose.bones[n]
    a,b,c=up.matrix.translation.copy(),mid.matrix.translation.copy(),end.matrix.translation.copy()
    keep=KEEP[n]
    ab,bc=(a-b).length,(b-c).length; want=(a-g).length; r=max(abs(ab-bc)*1.01,min((ab+bc)*0.999,want))
    worst[n]=max(worst.get(n,0),want-(ab+bc)*0.999)
    ax=(a-b).cross(c-b)
    if ax.length>1e-5:
        now=math.degrees((a-b).angle(c-b)); w=math.degrees(math.acos(max(-1,min(1,(ab*ab+bc*bc-r*r)/(2*ab*bc)))))
        turn(mid,ax.normalized(),w-now)
    c=end.matrix.translation.copy(); q=(c-a).rotation_difference(g-a)
    setrot(up,q@up.matrix.to_quaternion(),a)
    setrot(end,keep,end.matrix.translation.copy())
KEEP={}
def pose(u):
    global KEEP
    frame('KO',0.22+(0.56-0.22)*low(u)); act=arm.animation_data.action
    pb=arm.pose.bones
    KEEP={n:pb[n].matrix.to_quaternion() for n in E4}
    k=tip(u)
    h=pb['Hips']; M=h.matrix.copy(); M.translation+=Vector((P['sx']*k,-0.20*k,-P['sz']*k)); h.matrix=M; bpy.context.view_layer.update()
    turn(h,Vector((0,-1,0)),-SG*P['hr']*k)      # left side down
    turn(pb['Chest'],Vector((0,-1,0)),-SG*P['cr']*k); turn(pb['Chest'],Vector((1,0,0)),6*k)
    d=droop(u)
    turn(pb['Neck'],Vector((1,0,0)),14*d); turn(pb['Head'],Vector((1,0,0)),20*d); turn(pb['Head'],Vector((0,-1,0)),-SG*10*k)
    for n in E4: bend(n,goal(n,u))
groups={n:mesh.vertex_groups[n].index for n in E4+['Toes_L','Toes_R']}
def sole():
    dg=bpy.context.evaluated_depsgraph_get(); ev=mesh.evaluated_get(dg); m=ev.to_mesh(); r={}
    for n in E4:
        ids=[groups[n]]+([groups['Toes'+n[4:]]] if n[:4]=='Foot' else [])
        zs=[(ev.matrix_world@m.vertices[v.index].co).z for v in mesh.data.vertices if sum(g.weight for g in v.groups if g.group in ids)>0.9]; r[n]=min(zs)
    low_=min(m.vertices,key=lambda v:(ev.matrix_world@v.co).z); allz=(ev.matrix_world@low_.co).z; print('LOWEST',[mesh.vertex_groups[g.group].name for g in mesh.data.vertices[low_.index].groups]) if allz<-0.02 else None; ev.to_mesh_clear(); return r,allz
if __name__=='__main__' or True:
    bpy.ops.mesh.primitive_plane_add(size=40)
    sc.render.engine='BLENDER_WORKBENCH'; sh=sc.display.shading; sh.light='STUDIO'; sh.color_type='OBJECT'; sh.show_cavity=True; sh.show_shadows=True
    mesh.color=(0.35,0.45,0.6,1); bpy.context.object.color=(0.72,0.6,0.42,1)
    sc.render.resolution_x=400; sc.render.resolution_y=300; sc.world=bpy.data.worlds.new('w')
    cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.angle=math.radians(50)
    views={'front':(Vector((1.0,-8.2,2.6)),Vector((0,0,2.2))),'side':(Vector((8.5,-3.2,2.6)),Vector((0,-0.3,1.9)))}
    times=[0.3,0.6,0.7,0.8,0.9,0.98,1.1,1.25,1.37,1.48,1.58,1.68,1.79]
    pose(0.98); a=pos('Shoulder_L').z; b=pos('Shoulder_R').z; print('U shoulders L %.2f R %.2f'%(a,b))
    for i,u in enumerate(times):
        pose(u); r,a=sole(); print('U %.2f'%u,' '.join('%s %.3f'%(n,r[n]) for n in E4),'all %.3f'%a,'head z %.2f'%pos('Head').z)
        s=size(u)
        arm.animation_data.action=None
        for v,(p,t) in views.items():
            cam.location=p/s; 
            cam.rotation_euler=((t*1.0)-p).to_track_quat('-Z','Y').to_euler(); cam.location=p if s>0.99 else (t+(p-t)/s)
            sc.render.filepath=OUT+'r_%s_%02d.png'%(v,i); bpy.ops.render.render(write_still=True)
    print('REACH',worst)
