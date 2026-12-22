"""Bakes one 2K texture set for the pistol and exports the FBX. Run: blender -b pistol_model.blend -P bake.py"""
import bpy, os, math, numpy as np
from mathutils import Vector
D = os.path.dirname(os.path.abspath(__file__)); R = 2048
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 12
sc.render.threads_mode = 'FIXED'; sc.render.threads = 6; sc.render.bake.margin = 8
o = bpy.data.objects['Pistol']; bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.003); bpy.ops.object.mode_set(mode='OBJECT')
out = {}
WEAR = {'Slide': .5, 'Controls': .7, 'Frame': .12, 'Grip': .08, 'Steel': .2}
for m in o.data.materials:
    nt = m.node_tree; N = nt.nodes; L = nt.links.new; b = N['Principled BSDF']; outn = [n for n in N if n.type == 'OUTPUT_MATERIAL'][0]
    col = tuple(b.inputs['Base Color'].default_value)[:3]; met = b.inputs['Metallic'].default_value; ro = b.inputs['Roughness'].default_value
    geo = N.new('ShaderNodeNewGeometry'); tc = N.new('ShaderNodeTexCoord')
    def math_(op, a, c=None, cl=False):
        n = N.new('ShaderNodeMath'); n.operation = op; n.use_clamp = cl
        for i, v in enumerate((a, c)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[i].default_value = v
            else: L(v, n.inputs[i])
        return n.outputs[0]
    bev = N.new('ShaderNodeBevel'); bev.inputs['Radius'].default_value = .0005; bev.samples = 8
    bw = N.new('ShaderNodeBevel'); bw.inputs['Radius'].default_value = .0007; bw.samples = 8
    dot = N.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'; L(bw.outputs[0], dot.inputs[0]); L(geo.outputs['True Normal'], dot.inputs[1])
    edge = math_('MULTIPLY', math_('SUBTRACT', 1.0, dot.outputs['Value']), 9.0, True)
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 160; nz.inputs['Detail'].default_value = 5; L(tc.outputs['Object'], nz.inputs['Vector'])
    brk = math_('MULTIPLY', math_('SUBTRACT', nz.outputs['Fac'], .42, True), 4.0, True)
    wear = math_('MULTIPLY', math_('MULTIPLY', edge, brk), WEAR.get(m.name, 0))
    mix = N.new('ShaderNodeMix'); mix.data_type = 'RGBA'; L(wear, mix.inputs['Factor'])
    mix.inputs[6].default_value = (*col, 1); mix.inputs[7].default_value = (.17,.175,.18,1) if met > .5 else (.03,.03,.032,1)
    big = N.new('ShaderNodeTexNoise'); big.inputs['Scale'].default_value = 45; big.inputs['Detail'].default_value = 4; L(tc.outputs['Object'], big.inputs['Vector'])
    rough = math_('ADD', math_('SUBTRACT', ro, math_('MULTIPLY', wear, .12)), math_('MULTIPLY', math_('SUBTRACT', big.outputs['Fac'], .5), .16), True)
    # fine surface grain; the grip gets a raised stipple on its sides
    fine = N.new('ShaderNodeTexNoise'); fine.inputs['Scale'].default_value = 2600; L(tc.outputs['Object'], fine.inputs['Vector'])
    bump = N.new('ShaderNodeBump'); bump.inputs['Distance'].default_value = .00004 if met > .5 else .00009; bump.inputs['Strength'].default_value = .35
    h = fine.outputs['Fac']
    if m.name == 'Grip':
        sep = N.new('ShaderNodeSeparateXYZ'); L(tc.outputs['Object'], sep.inputs[0]); X, Y, Z = sep.outputs
        v = N.new('ShaderNodeTexVoronoi'); v.inputs['Scale'].default_value = 620; v.inputs['Randomness'].default_value = .25
        L(tc.outputs['Object'], v.inputs['Vector'])
        f = math_('MULTIPLY', Y, -1.0); axis = math_('ADD', math_('MULTIPLY', Z, .325), .0014)   # grip centre line leans back
        def soft(a, w): return math_('DIVIDE', a, w, True)
        side = soft(math_('SUBTRACT', .0168, math_('ABSOLUTE', math_('SUBTRACT', f, axis))), .0004)
        zone = math_('MULTIPLY', math_('MULTIPLY', soft(math_('SUBTRACT', -.017, Z), .0004), soft(math_('ADD', Z, .070), .0004)), side)
        h = math_('MULTIPLY', math_('SUBTRACT', 1.0, v.outputs['Distance']), zone)
        bump.inputs['Distance'].default_value = .00045; bump.inputs['Strength'].default_value = .8
        rough = math_('ADD', rough, math_('MULTIPLY', zone, .08), True)
    L(h, bump.inputs['Height']); L(bev.outputs[0], bump.inputs['Normal'])
    em = N.new('ShaderNodeEmission'); img = N.new('ShaderNodeTexImage'); N.active = img
    out[m.name] = dict(m=m, L=L, b=b, outn=outn, em=em, img=img, bump=bump, col=mix.outputs[2], rough=rough, met=met)
def bake(name, kind, noncol=True):
    im = bpy.data.images.new(name, R, R, float_buffer=False); im.colorspace_settings.name = 'Non-Color' if noncol else 'sRGB'
    for d in out.values():
        d['img'].image = im; L = d['L']
        if kind == 'NORMAL': L(d['bump'].outputs[0], d['b'].inputs['Normal'])
        if kind in ('NORMAL', 'AO'): L(d['b'].outputs[0], d['outn'].inputs[0])
        else:
            L(d['em'].outputs[0], d['outn'].inputs[0]); e = d['em'].inputs['Color']
            for l in list(e.links): d['m'].node_tree.links.remove(l)
            if kind == 'met': e.default_value = (d['met'],)*3 + (1,)
            else: L(d[kind], e)
    bpy.ops.object.bake(type=kind if kind in ('NORMAL', 'AO') else 'EMIT'); return im
def px(im): a = np.empty(R*R*4, np.float32); im.pixels.foreach_get(a); return a.reshape(-1, 4)
def save(im, a, fn):
    im.pixels.foreach_set(a.ravel()); im.filepath_raw = os.path.join(D, fn); im.file_format = 'PNG'; im.save()
sc.cycles.samples = 24; ao = px(bake('ao', 'AO'))[:, 0].copy(); sc.cycles.samples = 12
c = bake('PistolBaseColor', 'col', False); a = px(c); a[:, :3] *= (.55+.45*ao)[:, None]; a[:, 3] = 1; save(c, a, 'Pistol_BaseColor.png')
r = px(bake('ro', 'rough'))[:, 0].copy(); mt = px(bake('mt', 'met'))[:, 0].copy()
ms = bpy.data.images.new('PistolMask', R, R, alpha=True); ms.alpha_mode = 'CHANNEL_PACKED'; ms.colorspace_settings.name = 'Non-Color'
a = np.stack([mt, ao, np.zeros_like(ao), 1-r], 1).astype(np.float32); save(ms, a, 'Pistol_MetalAOSmooth.png')
n = bake('PistolNormal', 'NORMAL'); a = px(n); a[:, 3] = 1; save(n, a, 'Pistol_Normal.png')
# two final materials: baked body, glowing sight dots
body = bpy.data.materials.new('Pistol_Body'); body.use_nodes = True; N = body.node_tree.nodes; L = body.node_tree.links.new; b = N['Principled BSDF']
def tex(im): t = N.new('ShaderNodeTexImage'); t.image = im; return t
L(tex(c).outputs[0], b.inputs['Base Color']); t = tex(ms); s = N.new('ShaderNodeSeparateColor'); L(t.outputs[0], s.inputs[0]); L(s.outputs[0], b.inputs['Metallic'])
iv = N.new('ShaderNodeMath'); iv.operation = 'SUBTRACT'; iv.inputs[0].default_value = 1; L(t.outputs[1], iv.inputs[1]); L(iv.outputs[0], b.inputs['Roughness'])
nm = N.new('ShaderNodeNormalMap'); L(tex(n).outputs[0], nm.inputs['Color']); L(nm.outputs[0], b.inputs['Normal'])
dots = bpy.data.materials.new('Pistol_SightDot'); dots.use_nodes = True; p = dots.node_tree.nodes['Principled BSDF']
p.inputs['Base Color'].default_value = (.1,.9,.65,1); p.inputs['Emission Color'].default_value = (.1,.9,.65,1); p.inputs['Emission Strength'].default_value = 1.5
di = [i for i, m in enumerate(o.data.materials) if m.name == 'SightDot'][0]; idx = [int(q.material_index == di) for q in o.data.polygons]
o.data.materials.clear(); o.data.materials.append(body); o.data.materials.append(dots); o.data.polygons.foreach_set('material_index', idx); o.data.update()
mz = bpy.data.objects.new('Muzzle', None); mz.empty_display_size = .01; sc.collection.objects.link(mz); mz.location = (0, -.1575, .0362); mz.parent = o
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(D, 'pistol_final.blend'))
for ob in sc.objects: ob.select_set(ob in (o, mz))
bpy.ops.export_scene.fbx(filepath=os.path.join(D, 'Pistol.fbx'), use_selection=True, object_types={'MESH','EMPTY'}, apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, axis_forward='-Z', axis_up='Y', use_tspace=True, mesh_smooth_type='OFF', bake_anim=False)
print('DONE verts', len(o.data.vertices), 'tris', sum(len(q.vertices)-2 for q in o.data.polygons))
