# blender -b --python build_infiltrator.py -- rigged.fbx [moves.fbx]
# Repaints the eyes, writes three 2K textures, sets the size (1.8 m) and direction, exports Infiltrator.fbx
# and, when a file with moves is given, InfiltratorMoves.fbx (skeleton and clips only).
import bpy, sys, os, math, numpy as np
from mathutils import Matrix
args=[os.path.abspath(a) for a in sys.argv[sys.argv.index('--')+1:]]; os.makedirs('game',exist_ok=True); SIZE=1.8
def load(f):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); bpy.context.view_layer.update()
    return next(o for o in bpy.context.scene.objects if o.type=='ARMATURE'), next(o for o in bpy.context.scene.objects if o.type=='MESH')
def resize(arm,me):
    T=Matrix.Scale(SIZE,4)@Matrix.Rotation(-math.pi/2,4,'Z')
    for o in (arm,me): o.parent=None if o is arm else o.parent
    bpy.ops.object.select_all(action='DESELECT'); mw=me.matrix_world.copy(); me.parent=None; me.matrix_world=mw
    arm.matrix_world=T@arm.matrix_world; me.matrix_world=T@me.matrix_world
    for o in (arm,me): o.select_set(True)
    bpy.context.view_layer.objects.active=arm; bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    me.parent=arm; me.matrix_parent_inverse=Matrix(); arm.name='Armature'; me.name='Infiltrator'; me.data.name='Infiltrator'
def export(path,objs,anim):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]
    bpy.ops.export_scene.fbx(filepath=path,use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,apply_scale_options='FBX_SCALE_UNITS',
        bake_anim=anim,bake_anim_use_nla_strips=anim,bake_anim_use_all_actions=False,bake_anim_simplify_factor=.2,path_mode='STRIP',mesh_smooth_type='OFF',use_tspace=False)

arm,me=load(args[0])
img={}
for i in bpy.data.images:
    k=next((k for k in ('basecolor','metallic','normal','roughness') if k in i.name.lower()),None)
    if k:
        w,h=i.size; a=np.empty(w*h*4,np.float32); i.pixels.foreach_get(a); a=a.reshape(h,w,4)
        if w==2048: a=a.repeat(2,0).repeat(2,1)
        img[k]=a
N=4096; uv=me.data.uv_layers.active.data; V=[me.matrix_world@v.co for v in me.data.vertices]
me.data.calc_loop_triangles(); smooth=lambda e0,e1,x: (lambda t:t*t*(3-2*t))(np.clip((x-e0)/(e1-e0),0,1)); n=0
for t in me.data.loop_triangles:
    p=np.array([V[i] for i in t.vertices])
    if p[:,0].min()<.03 or p[:,2].min()<.898 or p[:,2].max()>.95: continue
    q=np.array([uv[l].uv for l in t.loops])*N-.5; lo=np.floor(q.min(0)-2).astype(int); hi=np.ceil(q.max(0)+2).astype(int)
    X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1)); d=(q[1,1]-q[2,1])*(q[0,0]-q[2,0])+(q[2,0]-q[1,0])*(q[0,1]-q[2,1])
    if abs(d)<1e-6: continue
    a=((q[1,1]-q[2,1])*(X-q[2,0])+(q[2,0]-q[1,0])*(Y-q[2,1]))/d; b=((q[2,1]-q[0,1])*(X-q[2,0])+(q[0,0]-q[2,0])*(Y-q[2,1]))/d; c=1-a-b
    m=(a>-.02)&(b>-.02)&(c>-.02)
    if not m.any(): continue
    X,Y=X[m]%N,Y[m]%N; P=a[m][:,None]*p[0]+b[m][:,None]*p[1]+c[m][:,None]*p[2]
    px=(P[:,1]-.002)*9000+10; py=(.927-P[:,2])*9000+250                       # front view, 9000 px per unit, 0 = middle of the face
    s=np.sign(px); x=np.abs(px)-200; y=py-322-x*-.05                            # x grows outward from each opening's centre
    r=np.sqrt((x/132)**2+(y/66)**2); near=(np.abs(x)<215)&(np.abs(y)<115)
    if not near.any(): continue
    col=img['basecolor'][Y,X,:3].copy(); lum=col.max(1); odd=near&((lum>.17)|(r<1.0)); new=col.copy()
    knit=np.array([.115,.12,.125]); new[odd]=knit*(1+.10*np.sin(px[odd]*.55)[:,None])
    skin=np.array([.56,.40,.31])[None]*(1-.42*smooth(.55,1.0,r))[:,None]*(1-.20*smooth(10,-60,y))[:,None]   # shaded toward the mask and under the brow
    ex=x+16; hh=np.where(y<0,31,25)*np.sqrt(np.clip(1-(ex/80)**2,0,1)); lid=np.abs(y)-hh                       # almond eye opening
    crease=np.exp(-((y+46+(ex/80)**2*-14)/5)**2)*(np.abs(ex)<88); skin*=1-.35*crease[:,None]
    white=np.array([.66,.61,.57])[None]*(1-.35*smooth(40,80,np.abs(ex)))[:,None]
    ir=np.sqrt((ex-0)**2+(y+3)**2); iris=np.array([.17,.095,.05])[None]*(1+.5*smooth(10,24,ir)-.7*smooth(25,31,ir))[:,None]
    eye=np.where((ir<30)[:,None],iris,white); eye=np.where((ir<12)[:,None],.015,eye); eye*=(1-.55*smooth(-6,-30,y))[:,None]
    hl=np.sqrt((px-s*184+9)**2+(y+13)**2); eye=np.where((hl<5)[:,None],.85,eye)
    k=smooth(3,-3,lid)[:,None]; face=skin*(1-k)+eye*k
    line=np.exp(-(lid/np.where(y<0,6,3.5))**2)*(np.abs(ex)<86)*np.where(y<0,.88,.45); face=face*(1-line[:,None])+np.array([.05,.035,.03])*line[:,None]
    o=smooth(1.02,.94,r)[:,None]; new=np.where(near[:,None],new*(1-o)+face*o,new); img['basecolor'][Y,X,:3]=new
    e=near&(r<1.05)|odd; o=o[:,0]; rough=.9*(1-o)+o*(.55*(1-k[:,0])+.16*k[:,0]); img['roughness'][Y[e],X[e],:3]=rough[e][:,None]
    img['metallic'][Y[e],X[e],:3]=0; img['normal'][Y[e],X[e],:3]=(.5,.5,1); n+=int(e.sum())
print('[G] eye texels',n)
half=lambda a:(a[0::2,0::2]+a[1::2,0::2]+a[0::2,1::2]+a[1::2,1::2])/4
def save(name,a,cs):
    a=np.clip(a,0,1).astype(np.float32); i=bpy.data.images.new(name,2048,2048,alpha=True); i.colorspace_settings.name=cs; i.alpha_mode='CHANNEL_PACKED'
    i.pixels.foreach_set(a.ravel()); i.filepath_raw=os.path.abspath(f'game/{name}.png'); i.file_format='PNG'; i.save(); return i
B=half(img['basecolor']); B[...,3]=1; n3=half(img['normal'])[...,:3]*2-1; n3/=np.linalg.norm(n3,axis=2,keepdims=True)+1e-6; Nn=np.ones((2048,2048,4)); Nn[...,:3]=n3*.5+.5
M=np.ones((2048,2048,4)); M[...,0]=half(img['metallic'])[...,0]; M[...,3]=1-half(img['roughness'])[...,0]; M[...,2]=0
print('[G] mean metal %.3f smooth %.3f'%(M[...,0].mean(),M[...,3].mean()))
tb,tm,tn=save('Infiltrator_BaseColor',B,'sRGB'),save('Infiltrator_MetalAOSmooth',M,'Non-Color'),save('Infiltrator_Normal',Nn,'Non-Color')
mat=bpy.data.materials.new('Infiltrator'); mat.use_nodes=True; nt=mat.node_tree; bs=nt.nodes['Principled BSDF']; L=nt.links.new
def tex(i): x=nt.nodes.new('ShaderNodeTexImage'); x.image=i; return x
L(tex(tb).outputs[0],bs.inputs['Base Color']); x=tex(tm); sp=nt.nodes.new('ShaderNodeSeparateColor'); L(x.outputs[0],sp.inputs[0]); L(sp.outputs[0],bs.inputs['Metallic'])
iv=nt.nodes.new('ShaderNodeInvert'); L(x.outputs[1],iv.inputs[1]); L(iv.outputs[0],bs.inputs['Roughness']); nm=nt.nodes.new('ShaderNodeNormalMap'); L(tex(tn).outputs[0],nm.inputs[1]); L(nm.outputs[0],bs.inputs['Normal'])
me.data.materials.clear(); me.data.materials.append(mat); resize(arm,me)
z=[v.co.z for v in me.data.vertices]; print('[G] height %.3f to %.3f, tris %d, verts %d'%(min(z),max(z),len(me.data.loop_triangles),len(z)))
if arm.animation_data: arm.animation_data_clear()
export(os.path.abspath('game/Infiltrator.fbx'),[arm,me],False)
S=bpy.context.scene; S.render.engine='BLENDER_EEVEE_NEXT'; bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('infiltrator_final.blend'))

if len(args)>1:
    arm,me=load(args[1]); names=[('trained','Crouch'),('hit_to_head','HitHead'),('hit_to_body','HitBody'),('hurt','Hurt'),('idle','Idle'),('walk','Walk'),('run','Run'),('shoot','Shoot'),('box','Punch'),('fall','Fall')]
    arm.animation_data.action=None if arm.animation_data else None
    for p in arm.pose.bones: p.matrix_basis=Matrix()
    resize(arm,me)
    for a in list(bpy.data.actions):
        old=a.name; a.name=next((n for k,n in names if k in old.lower()),old)
        fc=list(a.fcurves); 
        for f in [f for f in fc if 'pose.bones' not in f.data_path]: a.fcurves.remove(f)
        fc=list(a.fcurves)
        for f in fc:
            if f.data_path.endswith('location'):
                for kp in f.keyframe_points: kp.co.y*=SIZE; kp.handle_left.y*=SIZE; kp.handle_right.y*=SIZE
        print('[G] clip',a.name,'from',old[:40],tuple(a.frame_range),'object curves',sum('pose.bones' not in f.data_path for f in fc))
    ad=arm.animation_data_create(); ad.action=None      # one muted track per clip, so each becomes its own take
    for a in list(bpy.data.actions):
        t=ad.nla_tracks.new(); t.name=a.name; st=t.strips.new(a.name,1,a); st.name=a.name
        if len(a.slots): st.action_slot=a.slots[0]
    export(os.path.abspath('game/InfiltratorMoves.fbx'),[arm],True)
