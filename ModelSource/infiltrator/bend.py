# blender -b --python bend.py -- rigged.fbx out.png yaw : prints the bones, bends the joints and renders
import bpy, sys, math, os
from mathutils import Vector, Matrix, Quaternion
args=sys.argv[sys.argv.index('--')+1:]; src,out=[os.path.abspath(a) for a in args[:2]]; yaw=float(args[2])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src)
S=bpy.context.scene; arm=next(o for o in S.objects if o.type=='ARMATURE'); ms=[o for o in S.objects if o.type=='MESH']
bpy.context.view_layer.update()
print('[B] arm',arm.name,'scale',tuple(arm.scale),'rot',tuple(round(math.degrees(a)) for a in arm.rotation_euler),'actions',[a.name for a in bpy.data.actions])
def tree(b,d=0):
    h=arm.matrix_world@b.head_local; print('[B] '+'  '*d+b.name,tuple(round(x,3) for x in h)); [tree(c,d+1) for c in b.children]
[tree(b) for b in arm.data.bones if not b.parent]
for o in ms:
    print('[B] mesh',o.name,'groups',len(o.vertex_groups),'unweighted',sum(1 for v in o.data.vertices if not v.groups),'max',max(len(v.groups) for v in o.data.vertices),'scale',tuple(o.matrix_world.to_scale()),'mods',[m.type for m in o.modifiers])
pts=[o.matrix_world@v.co for o in ms for v in o.data.vertices]; h=max(p.z for p in pts); z0=min(p.z for p in pts); H=h-z0
if arm.animation_data: arm.animation_data_clear()
F=Vector((math.sin(math.radians(yaw)),-math.cos(math.radians(yaw)),0)); U=Vector((0,0,1)); L=U.cross(F)   # forward, up, own left
P={b.name.split(':')[-1]:b for b in arm.pose.bones}
def rot(n,axis,deg):
    b=P[n]; bpy.context.view_layer.update(); M=arm.matrix_world@b.matrix; p=M.to_translation()
    b.matrix=arm.matrix_world.inverted()@Matrix.Translation(p)@Matrix.Rotation(math.radians(deg),4,axis)@Matrix.Translation(-p)@M
def pose(k):
    for b in arm.pose.bones: b.matrix_basis=Matrix()
    if k==0:   # aim with the right arm, left elbow 90, left hip and knee 90, head turned
        rot('RightArm',U,85); rot('LeftArm',F,65); rot('LeftForeArm',L,-90); rot('LeftUpLeg',L,-90); rot('LeftLeg',L,90); rot('Head',U,45)
    if k==1:   # low crouch, guard up
        for s in ('Left','Right'): rot(s+'UpLeg',L,-95); rot(s+'Leg',L,115); rot(s+'Foot',L,-20)
        rot('Spine',L,30); rot('LeftArm',F,55); rot('RightArm',F,-55); rot('LeftForeArm',L,-100); rot('RightForeArm',L,-100); rot('Neck',L,25)
w=bpy.data.worlds.new('W'); S.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.5,.52,.56,1)
for e,r in ((4,(50,0,yaw-40)),(2,(60,0,yaw+130)),(2,(70,0,yaw+60))):
    l=bpy.data.lights.new('L','SUN'); l.energy=e; o=bpy.data.objects.new('L',l); o.rotation_euler=[math.radians(x) for x in r]; S.collection.objects.link(o)
c=bpy.data.cameras.new('C'); c.type='ORTHO'; c.ortho_scale=H*1.1; c.clip_end=H*20; co=bpy.data.objects.new('C',c); S.collection.objects.link(co); S.camera=co
S.render.engine='BLENDER_EEVEE_NEXT'; S.eevee.taa_render_samples=8; S.render.resolution_x=S.render.resolution_y=640; tiles=[]
for k in (0,1):
    pose(k); bpy.context.view_layer.update()
    for ang in (30,-60,200):
        a=math.radians(ang+yaw); d=Vector((math.sin(a),-math.cos(a),.15)).normalized(); co.location=Vector((0,0,z0+H*.5))+d*H*5; co.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
        S.render.filepath=out+f'.{len(tiles)}.png'; bpy.ops.render.render(write_still=True); tiles.append(S.render.filepath)
import numpy as np
ims=[np.array(bpy.data.images.load(t).pixels[:]).reshape(640,640,4) for t in tiles]
a=np.concatenate([np.concatenate(ims[3:],1),np.concatenate(ims[:3],1)],0); o=bpy.data.images.new('o',a.shape[1],a.shape[0]); o.pixels=a.ravel(); o.filepath_raw=out; o.file_format='PNG'; o.save()
[os.remove(t) for t in tiles]
