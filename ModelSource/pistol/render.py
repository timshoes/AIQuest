import bpy, math, sys, os
from mathutils import Vector
a = sys.argv[sys.argv.index('--')+1:]; out, W, H, S = a[0], int(a[1]), int(a[2]), int(a[3]); views = a[4:]
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = S; sc.cycles.use_denoising = True
sc.render.threads_mode = 'FIXED'; sc.render.threads = 6; sc.render.resolution_x = W; sc.render.resolution_y = H
sc.view_settings.view_transform = 'AgX'; sc.view_settings.exposure = -.9
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.8,.82,.86,1); w.node_tree.nodes['Background'].inputs[1].default_value = .75
T = Vector((0, -.058, -.013))
def area(loc, e, size, col=(1,1,1)):
    l = bpy.data.lights.new('a','AREA'); l.energy = e; l.size = size; l.color = col; o = bpy.data.objects.new('a', l); sc.collection.objects.link(o)
    o.location = loc; o.rotation_euler = (T-Vector(loc)).to_track_quat('-Z','Y').to_euler()
area((.35,-.35,.55), 9, .5); area((-.5,-.2,.35), 7, .35); area((0,.5,.3), 5, .3, (.8,.9,1)); area((0,-.6,.05), 3.5, .3); area((-.6,.25,.0), 4, .15); area((.6,.2,.0), 4, .15)
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 85; cam.data.clip_start = .01
V = {'right': (-.62,-.058,.02), 'left': (.62,-.058,.02), 'hero': (-.40,-.44,.17), 'heroL': (.42,-.40,.15), 'fps': (.13,.42,.16), 'top': (-.08,-.05,.6)}
for v in views:
    cam.location = V[v]; cam.rotation_euler = (T-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath = os.path.join(out, v + '.png'); bpy.ops.render.render(write_still=True)
