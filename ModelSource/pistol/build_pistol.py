"""Original unbranded prop pistol for AIQuest. Run: blender -b -P build_pistol.py
f = forward (Blender -Y, Unity +Z), u = up, x>0 = shooter's left. Pivot at the grip. Metres."""
import bpy, bmesh, math, os, sys
from mathutils import Vector
OUT = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
P = lambda f, u, x=0.0: Vector((x, -f, u))

def mat(name, col, metal, rough, emit=0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    if emit: b.inputs['Emission Color'].default_value = (*col, 1); b.inputs['Emission Strength'].default_value = emit
    return m
SLIDE = mat('Slide', (.022, .024, .027), .85, .42)
FRAME = mat('Frame', (.0065, .0065, .007), 0, .62)
GRIP = mat('Grip', (.0065, .0065, .007), 0, .72)
STEEL = mat('Steel', (.11, .115, .12), 1, .33)
CTRL = mat('Controls', (.03, .031, .034), .8, .38)
BORE = mat('Bore', (.002, .002, .002), 0, .9)
DOT = mat('SightDot', (.1, .9, .65), 0, .4, 1.5)

def obj(name, bm, m):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o)
    if m: me.materials.append(m)
    return o

def fillet(pts, n=5):
    out = []
    for i, p in enumerate(pts):
        r = p[2] if len(p) > 2 else 0
        c = Vector(p[:2])
        if r <= 0: out.append(c); continue
        a = (Vector(pts[i-1][:2]) - c); b = (Vector(pts[(i+1) % len(pts)][:2]) - c)
        ang = a.angle(b); d = min(r / math.tan(ang/2), a.length*.49, b.length*.49)
        s, e = c + a.normalized()*d, c + b.normalized()*d
        for k in range(n+1):
            t = k/n; out.append(s*(1-t)**2 + c*2*t*(1-t) + e*t*t)
    return out

def prism(name, pts, w, m, x=0.0, n=5):
    bm = bmesh.new(); pts = fillet(pts, n)
    a = [bm.verts.new(P(p[0], p[1], x-w/2)) for p in pts]; b = [bm.verts.new(P(p[0], p[1], x+w/2)) for p in pts]
    bm.faces.new(a); bm.faces.new(b[::-1])
    for i in range(len(pts)):
        j = (i+1) % len(pts); bm.faces.new((a[i], b[i], b[j], a[j]))
    return obj(name, bm, m)

def box(name, f0, f1, u0, u1, x0, x1, m=None, slant=0.0):
    bm = bmesh.new(); vs = [bm.verts.new(P(f + (slant if u == u1 else 0), u, x)) for f in (f0, f1) for u in (u0, u1) for x in (x0, x1)]
    for q in ((0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)): bm.faces.new([vs[i] for i in q])
    return obj(name, bm, m)

def cyl(name, c, axis, r, h, m=None, seg=20, r2=None):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
    o = obj(name, bm, m); o.location = c
    o.rotation_euler = {'f': (math.pi/2, 0, 0), 'x': (0, math.pi/2, 0), 'u': (0, 0, 0)}[axis]
    return o

def apply(o):
    bpy.context.view_layer.objects.active = o
    for ob in scene.objects: ob.select_set(ob is o)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)

def bevel(o, w, seg=2, angle=30):
    md = o.modifiers.new('b', 'BEVEL'); md.width = w; md.segments = seg; md.limit_method = 'ANGLE'
    md.angle_limit = math.radians(angle); md.use_clamp_overlap = True; apply(o); return o

def cut(o, cutters):
    for c in cutters: apply(c)
    bpy.context.view_layer.objects.active = cutters[0]
    for ob in scene.objects: ob.select_set(ob in cutters)
    if len(cutters) > 1: bpy.ops.object.join()
    c = bpy.context.view_layer.objects.active
    md = o.modifiers.new('c', 'BOOLEAN'); md.object = c; md.operation = 'DIFFERENCE'; md.solver = 'EXACT'; md.use_self = True
    apply(o); bpy.data.objects.remove(c)

# ---- slide: lofted sections with chamfered top
bm = bmesh.new(); rings = []
for f, hw, top, bot in ((-.031,.0126,.0492,.0212),(-.029,.0132,.0502,.0205),(.143,.0132,.0502,.0205),(.1545,.0116,.0482,.0218)):
    cs = [(hw,bot),(hw,.0405),(hw-.0016,.0445),(hw-.0052,top),(-(hw-.0052),top),(-(hw-.0016),.0445),(-hw,.0405),(-hw,bot)]
    rings.append([bm.verts.new(P(f, u, x)) for x, u in cs])
for a, b in zip(rings, rings[1:]):
    for i in range(8): bm.faces.new((a[i], a[(i+1)%8], b[(i+1)%8], b[i]))
bm.faces.new(rings[0]); bm.faces.new(rings[-1][::-1])
slide = bevel(obj('Slide', bm, SLIDE), .0007, 2, 25)
cs = []
for s in (1, -1):
    xs = sorted((s*.0123, s*.02))
    for i in range(7): f = -.0245 + i*.0040; cs.append(box('s', f, f+.0019, .0225, .0425, *xs, slant=.004))
    for i in range(5): f = .1125 + i*.0040; cs.append(box('s', f, f+.0019, .0225, .0425, *xs, slant=.004))
    xs = sorted((s*.0126, s*.02)); cs.append(box('p', .012, .102, .0243, .0268, *xs))
cs.append(box('port', .045, .0795, .0345, .07, -.03, .0045))
cs.append(cyl('mz', P(.155, .0362), 'f', .0076, .02)); cs.append(cyl('rod', P(.155, .0258), 'f', .0033, .012, seg=14))
cut(slide, cs)

# ---- barrel, guide rod
barrel = cyl('Barrel', P(.151, .0362), 'f', .0067, .0125, STEEL, 28); bevel(barrel, .0007, 2)
cut(barrel, [cyl('bc', P(.157, .0362), 'f', .0046, .012, seg=24)])
bore = cyl('Bore', P(.1518, .0362), 'f', .0048, .0008, BORE, 20)
rod = bevel(cyl('Rod', P(.1505, .0258), 'f', .0029, .006, CTRL, 14), .0005, 1)
hood = bevel(box('Hood', .0456, .0789, .030, .0489, -.0118, .0038, STEEL), .0016, 3)
cut(hood, [box('hc', .0735, .0765, .0482, .06, -.02, .02)])

# ---- frame
frame = prism('Frame', [(-.031,.0203),(.149,.0203),(.1495,.0125,.002),(.146,.0085,.002),(.082,.0075,.004),(.072,.001,.004),(.02,.000),(-.022,-.004),(-.033,.007,.006),(-.0385,.0140,.002),(-.036,.0180,.002)], .0248, FRAME)
bevel(frame, .0016, 3, 40)
cs = [box('r', .092+i*.0135, .0965+i*.0135, .0, .0102, -.02, .02) for i in range(4)]
for s in (1,-1): cs.append(box('g', .088, .16, .0128, .0148, *sorted((s*.0108, s*.02))))
cut(frame, cs)
# grip: smooth loft of rounded sections (u, front f, back f, half width)
G = [(.014,.0225,-.0290,.0108),(.002,.0215,-.0278,.0116),(-.012,.0190,-.0272,.0133),(-.028,.0152,-.0305,.0147),(-.045,.0104,-.0372,.0151),(-.062,.0056,-.0430,.0150),(-.0785,.0008,-.0476,.0148)]
def cr(t, k):
    i = min(int(t), len(G)-2); q = t-i; g = lambda j: G[max(0, min(len(G)-1, j))][k]
    p0, p1, p2, p3 = g(i-1), g(i), g(i+1), g(i+2)
    return .5*((2*p1)+(-p0+p2)*q+(2*p0-5*p1+4*p2-p3)*q*q+(-p0+3*p1-3*p2+p3)*q**3)
bm = bmesh.new(); rings = []; NL, NS = 18, 28
for l in range(NL+1):
    t = l/NL*(len(G)-1); u, ff, bf, hw = (cr(t, k) for k in range(4)); r = []
    for s in range(NS):
        an = 2*math.pi*s/NS; c, si = math.cos(an), math.sin(an); e = 2/2.9
        fx = math.copysign(abs(c)**e, c); fy = math.copysign(abs(si)**e, si)
        f = (ff+bf)/2 + fx*(ff-bf)/2; tilt = max(0, -(u+.045))*2.6
        r.append(bm.verts.new(P(f, u - (f-(ff+bf)/2)*tilt, fy*hw*(1-.06*fx))))
    rings.append(r)
for a_, b_ in zip(rings, rings[1:]):
    for i in range(NS): bm.faces.new((a_[i], a_[(i+1)%NS], b_[(i+1)%NS], b_[i]))
bm.faces.new(rings[0]); bm.faces.new(rings[-1][::-1])
grip = obj('Grip', bm, GRIP)
guard = prism('Guard', [(.010,.010),(.0785,.010),(.0745,-.0085,.006),(.0625,-.0215,.012),(.010,-.0215)], .0126, FRAME, n=7)
cut(guard, [prism('gc', [(.0222,.0062,.003),(.0705,.0062,.003),(.0685,-.0065,.006),(.0590,-.0168,.010),(.0205,-.0168,.007)], .05, None, n=7)])
bevel(guard, .0018, 2, 50)
trig = bevel(prism('Trigger', [(.037,.010),(.0455,.010),(.0432,.0025,.02),(.0438,-.0045,.02),(.0487,-.0125,.001),(.0452,-.0138,.001),(.0385,-.005,.02)], .0062, CTRL), .001, 2, 50)
base = bevel(prism('MagBase', [(.0016,-.0790,.001),(-.0484,-.0748,.001),(-.0497,-.0808,.002),(.0030,-.0858,.003)], .0306, FRAME), .0024, 3, 40)

# ---- controls and pins
parts = [slide, barrel, bore, rod, hood, frame, grip, guard, trig, base]
stop = prism('SlideStop', [(.004,.0195),(.034,.0195),(.037,.0165,.001),(.034,.0135,.002),(.016,.0150,.002),(.004,.0160,.001)], .0024, CTRL, x=.0132)
parts.append(bevel(stop, .0006, 2, 40))
parts.append(bevel(prism('Takedown', [(.058,.0185,.002),(.070,.0185,.002),(.070,.0135,.002),(.058,.0135,.002)], .0022, CTRL, x=.0130), .0006, 2, 40))
parts.append(bevel(cyl('MagRelease', P(.0125, -.0085, .0128), 'x', .0043, .003, CTRL, 20), .0006, 2))
for f, u in ((.030,.0085), (-.0225,.0085), (.0535,.0085)):
    parts.append(bevel(cyl('Pin', P(f, u), 'x', .0019, .0256, CTRL, 12), .0003, 1))

# ---- sights
rear = bevel(prism('RearSight', [(-.0265,.0495),(-.0120,.0495),(-.0150,.0560,.001),(-.0250,.0570,.001)], .0205, CTRL), .0006, 2, 40)
cut(rear, [box('n', -.04, .0, .0532, .07, -.0017, .0017)])
front = bevel(prism('FrontSight', [(.1315,.0495),(.1420,.0495),(.1395,.0560,.001),(.1345,.0565,.001)], .0034, CTRL), .0004, 2, 40)
parts += [rear, front]
for x in (-.0058, .0058): parts.append(cyl('Dot', P(-.0257, .0538, x), 'f', .00115, .0010, DOT, 12))
parts.append(cyl('Dot', P(.1335, .0540), 'f', .0010, .0012, DOT, 12))

for o in parts:
    apply(o)
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(o.data); bm.free()
    for p in o.data.polygons: p.use_smooth = True
    o.data.set_sharp_from_angle(angle=math.radians(35))
for o in scene.objects: o.select_set(o in parts)
bpy.context.view_layer.objects.active = slide; bpy.ops.object.join()
slide.name = slide.data.name = 'Pistol'
md = slide.modifiers.new('wn', 'WEIGHTED_NORMAL'); md.keep_sharp = True; apply(slide)
tris = sum(len(p.vertices)-2 for p in slide.data.polygons)
bb = [Vector(c) for c in slide.bound_box]
print('PISTOL tris', tris, 'dims', [round(d, 4) for d in slide.dimensions], 'min', [round(min(b[i] for b in bb), 4) for i in range(3)])
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'pistol_model.blend'))
