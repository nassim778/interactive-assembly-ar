"""
Procedural modelling of a manual 3-speed gearbox (constant mesh, crabots).
Usage (Blender 5.x):
  blender --background --python modeliser_boite_vitesses.py -- <project_folder> [render]

Units: 1 Blender unit = 1 Unity unit (the Unity scene scales the model by 0.1).
Axes: shafts along X. Blender Z = up (Unity Y), Blender Y = depth (Unity Z).

Produces:
  Blender/BoiteDeVitesses.blend
  Unity_Project/Assets/Models3D/BoiteDeVitesses.fbx
  Documentation/Rendus/*.png   (if "render")
"""
import bpy, bmesh, math, os, sys
from math import pi, cos, sin, tan, acos, radians
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = ARGS[0] if ARGS else os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DO_RENDER = "render" in ARGS

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0

# ============================================================== MATERIALS

def make_material(name, color, metallic, roughness, bump=0.0, bump_scale=300.0):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    m.diffuse_color = (*color, 1.0)
    m.metallic = metallic
    m.roughness = roughness
    nt = m.node_tree
    bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if bsdf is None:
        bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
        out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
        nt.links.new(bsdf.outputs[0], out.inputs[0])
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if bump > 0:  # cast/brushed look (renders only)
        noise = nt.nodes.new('ShaderNodeTexNoise')
        noise.inputs["Scale"].default_value = bump_scale
        b = nt.nodes.new('ShaderNodeBump')
        b.inputs["Strength"].default_value = bump
        b.inputs["Distance"].default_value = 0.002
        nt.links.new(noise.outputs["Fac"], b.inputs["Height"])
        nt.links.new(b.outputs["Normal"], bsdf.inputs["Normal"])
    return m

M = {
    "alu":    make_material("Alu_Fonte",        (0.60, 0.62, 0.64), 1.0, 0.45, bump=0.35),
    "acier":  make_material("Acier",            (0.55, 0.56, 0.57), 1.0, 0.30, bump=0.08, bump_scale=900),
    "poli":   make_material("Acier_Poli",       (0.86, 0.87, 0.88), 1.0, 0.12),
    "laiton": make_material("Laiton",           (0.80, 0.56, 0.22), 1.0, 0.28),
    "bleu":   make_material("Acier_Bleui",      (0.16, 0.28, 0.55), 1.0, 0.32),
    "orange": make_material("Crabot_Orange",    (0.95, 0.40, 0.04), 0.5, 0.35),
    "vert":   make_material("Fourchette_Verte", (0.08, 0.50, 0.22), 0.4, 0.40),
    "caout":  make_material("Caoutchouc",       (0.025, 0.025, 0.03), 0.0, 0.70),
    "bake":   make_material("Bakelite",         (0.015, 0.015, 0.015), 0.0, 0.22),
    "blanc":  make_material("Blanc",            (0.90, 0.90, 0.88), 0.0, 0.45),
    "plaque": make_material("Plaque_Laiton",    (0.85, 0.66, 0.30), 1.0, 0.35),
}

# ============================================================== BMESH HELPERS

ROT_X_TO_Z = Matrix.Rotation(radians(-90), 4, 'Y')   # X axis → Z axis
ROT_X_TO_Y = Matrix.Rotation(radians(90), 4, 'Z')    # X axis → Y axis


def lathe(bm, profile, seg=48, closed=False, axis='X', matrix=None):
    """Solid of revolution around the X axis. profile = [(axial position, radius)]."""
    rings = []
    for x, r in profile:
        if r < 1e-7:
            rings.append([bm.verts.new((x, 0.0, 0.0))])
        else:
            rings.append([bm.verts.new((x, r * cos(2 * pi * i / seg), r * sin(2 * pi * i / seg)))
                          for i in range(seg)])
    n = len(rings)
    for k in range(n if closed else n - 1):
        a, b = rings[k], rings[(k + 1) % n]
        if len(a) == 1 and len(b) == 1:
            continue
        for i in range(seg):
            j = (i + 1) % seg
            if len(a) == 1:
                bm.faces.new((a[0], b[j], b[i]))
            elif len(b) == 1:
                bm.faces.new((a[i], a[j], b[0]))
            else:
                bm.faces.new((a[i], a[j], b[j], b[i]))
    verts = [v for r in rings for v in r]
    _place(bm, verts, axis, matrix)
    return verts


def _place(bm, verts, axis='X', matrix=None):
    if axis == 'Z':
        bmesh.ops.transform(bm, matrix=ROT_X_TO_Z, verts=verts)
    elif axis == 'Y':
        bmesh.ops.transform(bm, matrix=ROT_X_TO_Y, verts=verts)
    if matrix is not None:
        bmesh.ops.transform(bm, matrix=matrix, verts=verts)


def box(bm, size, center, rot=None, bev=0.0):
    verts = bmesh.ops.create_cube(bm, size=1.0)['verts']
    bmesh.ops.scale(bm, vec=size, verts=verts)
    if rot is not None:
        bmesh.ops.transform(bm, matrix=rot, verts=verts)
    bmesh.ops.translate(bm, vec=center, verts=verts)
    if bev > 0:  # rounded edges (cast part), done in place
        vs = set(verts)
        edges = list({e for v in vs for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bev, offset_type='OFFSET', profile_type='SUPERELLIPSE',
                        segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
    return verts


def sphere(bm, radius, center, u=16, v=10):
    verts = bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=radius)['verts']
    bmesh.ops.translate(bm, vec=center, verts=verts)
    return verts


def T(x=0.0, y=0.0, z=0.0):
    return Matrix.Translation((x, y, z))


def arc_band(bm, r_in, r_out, a0, a1, half_w, seg=24, cz=0.0, cy=0.0):
    """Ring segment (fork yoke) in the YZ plane, thickness along X."""
    rows = []
    for i in range(seg + 1):
        a = radians(a0 + (a1 - a0) * i / seg)
        ca, sa = cos(a), sin(a)
        rows.append([bm.verts.new((x, cy + r * ca, cz + r * sa))
                     for (x, r) in ((-half_w, r_in), (half_w, r_in), (half_w, r_out), (-half_w, r_out))])
    for i in range(seg):
        a, b = rows[i], rows[i + 1]
        for k in range(4):
            l = (k + 1) % 4
            bm.faces.new((a[k], a[l], b[l], b[k]))
    bm.faces.new(rows[0][::-1])
    bm.faces.new(rows[-1])


# ---------- Gears (involute profile) ----------

def involute_outline(N, m, phase=0.0, pressure=20.0, flank_pts=5):
    r = m * N / 2.0
    ra = r + m
    rf = r - 1.25 * m
    rb = r * cos(radians(pressure))
    inv = lambda a: tan(a) - a
    half = pi / (2 * N) + inv(radians(pressure))

    def th(R):
        return half - inv(acos(min(1.0, rb / R)))

    rs = max(rb, rf)
    radii = [rs + (ra - rs) * t / (flank_pts - 1) for t in range(flank_pts)]
    out = []
    for k in range(N):
        c = phase + 2 * pi * k / N
        if rf < rb:
            out.append((rf, c - th(rb)))
        out += [(R, c - th(R)) for R in radii]
        out += [(R, c + th(R)) for R in reversed(radii)]
        if rf < rb:
            out.append((rf, c + th(rb)))
        out.append((rf, c + pi / N))  # bottom of the tooth gap
    return out, rf


def gear_rim(bm, N, m, width, phase=0.0, inner_r=None, flank_pts=4):
    """Toothed rim along X. inner_r=None → full disc."""
    pts, rf = involute_outline(N, m, phase, flank_pts=flank_pts)
    hw = width / 2.0
    P = lambda R, a, x: bm.verts.new((x, R * cos(a), R * sin(a)))
    top = [P(R, a, hw) for R, a in pts]
    bot = [P(R, a, -hw) for R, a in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    if inner_r is None:
        ct, cb = bm.verts.new((hw, 0, 0)), bm.verts.new((-hw, 0, 0))
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((top[i], top[j], ct))
            bm.faces.new((bot[j], bot[i], cb))
    else:
        it = [P(inner_r, a, hw) for _, a in pts]
        ib = [P(inner_r, a, -hw) for _, a in pts]
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((top[i], top[j], it[j], it[i]))
            bm.faces.new((bot[j], bot[i], ib[i], ib[j]))
            bm.faces.new((it[i], it[j], ib[j], ib[i]))
    return rf


# ============================================================== OBJECTS

def autosmooth(bm, deg=32):
    lim = radians(deg)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) != 2:
            e.smooth = False
        else:
            try:
                e.smooth = e.calc_face_angle(pi) <= lim
            except ValueError:
                e.smooth = False


def make_obj(name, bm, mat, parent=None, loc=(0, 0, 0), smooth=32):
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    autosmooth(bm, smooth)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if mat:
        me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.parent = parent
    ob.location = loc
    return ob


def empty(name, loc, parent=None):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.12
    scene.collection.objects.link(e)
    e.parent = parent
    e.location = loc
    return e


def apply_modifiers(ob):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    me.name = ob.name
    bpy.data.meshes.remove(old)


def boolean(target, cutters, op):
    for c in cutters:
        c.hide_render = True
        c.display_type = 'WIRE'
        c.data.materials.clear()                 # cut faces take the target's material
        for m in target.data.materials:
            c.data.materials.append(m)
        mod = target.modifiers.new("bool", 'BOOLEAN')
        mod.operation = op
        mod.object = c
        mod.solver = 'EXACT'
        mod.use_self = True                      # operands made of several overlapping volumes
        mod.use_hole_tolerant = True
    apply_modifiers(target)
    for c in cutters:
        bpy.data.objects.remove(c, do_unlink=True)


def bevel(ob, width=0.006, segments=2, angle=40):
    mod = ob.modifiers.new("bevel", 'BEVEL')
    mod.width = width
    mod.segments = segments
    mod.limit_method = 'ANGLE'
    mod.angle_limit = radians(angle)
    apply_modifiers(ob)


def resmooth(ob, deg=32):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    autosmooth(bm, deg)
    bm.to_mesh(ob.data)
    bm.free()


def tmp(bm, parent):
    return make_obj("tmp", bm, None, parent)


def text_mesh(name, body, size, parent, loc, mat, extrude=0.0015):
    cu = bpy.data.curves.new(name, 'FONT')
    cu.body = body
    cu.size = size
    cu.extrude = extrude
    cu.align_x = 'CENTER'
    cu.align_y = 'CENTER'
    tob = bpy.data.objects.new(name + "_src", cu)
    scene.collection.objects.link(tob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(tob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tob, do_unlink=True)
    me.materials.clear()
    me.materials.append(mat)
    me.transform(Matrix.Translation(loc))   # offset baked into the mesh: nested objects stay at location 0
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.parent = parent
    return ob


# ============================================================== GEARS

MODULE = 0.02          # center distance 0.4 = m (N1 + N2) / 2  →  N1 + N2 = 40
PAIRS = [(10, 30), (15, 25), (20, 20)]   # ratios 3.00 / 1.67 / 1.00
GEAR_X = [-0.4, 0.0, 0.4]
GEAR_W = 0.06


def make_gear(name, parent, N, x, phase, mat, dog_side=0, hub_r=0.055):
    bm = bmesh.new()
    r = MODULE * N / 2
    rf = r - 1.25 * MODULE
    hw = GEAR_W / 2
    big = r >= 0.15
    if big:
        inner = rf - 0.022
        gear_rim(bm, N, MODULE, GEAR_W, phase, inner_r=inner)
    else:
        gear_rim(bm, N, MODULE, GEAR_W, phase)
    # hub (protrudes on both faces)
    lathe(bm, [(-hw - 0.014, 0), (-hw - 0.014, hub_r - 0.004), (-hw - 0.01, hub_r), (hw + 0.01, hub_r),
               (hw + 0.014, hub_r - 0.004), (hw + 0.014, 0)], seg=48)
    ob = make_obj(name, bm, mat, parent, (x, 0, 0), smooth=40)

    if big:
        # recessed web + lightening holes
        web_w = GEAR_W * 0.45
        wb = bmesh.new()
        lathe(wb, [(-web_w / 2, hub_r - 0.002), (web_w / 2, hub_r - 0.002),
                   (web_w / 2, inner + 0.002), (-web_w / 2, inner + 0.002)], seg=72, closed=True)
        web = make_obj(name + "_voile", wb, mat, parent, (x, 0, 0))
        if r >= 0.2:
            holes = 5 if r < 0.25 else 6
            hr = (inner - hub_r) * 0.32
            rc = (inner + hub_r) / 2
            cutters = []
            for k in range(holes):
                a = 2 * pi * k / holes + pi / holes
                cb = bmesh.new()
                lathe(cb, [(-0.1, 0), (-0.1, hr), (0.1, hr), (0.1, 0)], seg=24,
                      matrix=T(0, rc * cos(a), rc * sin(a)))
                cutters.append(tmp(cb, parent))
                cutters[-1].location = (x, 0, 0)
            boolean(web, cutters, 'DIFFERENCE')
        join_into(ob, web)

    if dog_side != 0:
        # front dog teeth (engagement with the crabot)
        db = bmesh.new()
        face = dog_side * (hw + 0.014)
        lathe(db, [(face, 0.06), (face + dog_side * 0.012, 0.06), (face + dog_side * 0.012, 0.072),
                   (face, 0.072)], seg=48, closed=True)
        for k in range(8):
            a = 2 * pi * k / 8
            box(db, (0.018, 0.018, 0.014),
                (face + dog_side * 0.02, 0.078 * cos(a), 0.078 * sin(a)),
                rot=Matrix.Rotation(a, 4, 'X'))
        dog = make_obj(name + "_crabotage", db, mat, parent, (x, 0, 0))
        join_into(ob, dog)
    bevel(ob, 0.003, 1, 50)
    resmooth(ob, 40)
    return ob


def join_into(target, other):
    """Appends the geometry of 'other' (same parent, same origin) to 'target'."""
    bm = bmesh.new()
    bm.from_mesh(target.data)
    off = Vector(other.location) - Vector(target.location)
    tmp_me = other.data.copy()
    tmp_me.transform(Matrix.Translation(off))
    bm.from_mesh(tmp_me)
    bm.to_mesh(target.data)
    bm.free()
    bpy.data.meshes.remove(tmp_me)
    bpy.data.objects.remove(other, do_unlink=True)


# ============================================================== PARTS

SHAFT_Z = 0.45
PRIM_Y, SEC_Y = -0.2, 0.2
SCREWS = [(x, y) for x in (-0.7, 0.0, 0.7) for y in (-0.58, 0.58)]


def build_housing():
    root = empty("P0_Carter", (0, 0, 0))
    bm = bmesh.new()
    box(bm, (1.7, 1.1, 0.9), (0, 0, 0.45), bev=0.02)
    shell = make_obj("Carter", bm, M["alu"], root)

    adds = []
    bm = bmesh.new()                                   # top flange
    box(bm, (1.86, 1.26, 0.045), (0, 0, 0.8775), bev=0.01)
    adds.append(tmp(bm, root))
    for sx in (-1, 1):                                 # bearing bosses + ribs
        for y in (PRIM_Y, SEC_Y):
            bm = bmesh.new()
            lathe(bm, [(0.0, 0), (0.0, 0.135), (0.065, 0.135), (0.075, 0.125), (0.075, 0)], seg=56,
                  matrix=T(sx * 0.84, y, SHAFT_Z) @ Matrix.Diagonal((sx, 1, 1, 1)))
            box(bm, (0.06, 0.035, 0.32), (sx * 0.875, y, 0.17))
            adds.append(tmp(bm, root))
        bm = bmesh.new()                               # rail boss
        lathe(bm, [(0.0, 0), (0.0, 0.05), (0.05, 0.05), (0.055, 0.045), (0.055, 0)], seg=32,
              matrix=T(sx * 0.84, SEC_Y, 0.78) @ Matrix.Diagonal((sx, 1, 1, 1)))
        adds.append(tmp(bm, root))
    for sy in (-1, 1):                                 # vertical ribs on the long walls
        bm = bmesh.new()
        for x in (-0.42, 0.42):
            box(bm, (0.03, 0.05, 0.78), (x, sy * 0.57, 0.44), bev=0.008)
        adds.append(tmp(bm, root))
    for sx in (-1, 1):                                 # mounting feet
        for sy in (-1, 1):
            bm = bmesh.new()
            box(bm, (0.24, 0.14, 0.06), (sx * 0.62, sy * 0.6, 0.03), bev=0.01)
            adds.append(tmp(bm, root))
    boolean(shell, adds, 'UNION')

    cuts = []
    bm = bmesh.new()                                   # interior cavity
    box(bm, (1.6, 1.0, 1.0), (0, 0, 0.55))
    cuts.append(tmp(bm, root))
    for sx in (-1, 1):
        for y in (PRIM_Y, SEC_Y):                      # bearing bores
            bm = bmesh.new()
            lathe(bm, [(-0.15, 0), (-0.15, 0.09), (0.15, 0.09), (0.15, 0)], seg=56, matrix=T(sx * 0.85, y, SHAFT_Z))
            cuts.append(tmp(bm, root))
    for (x, y) in SCREWS:                              # tapped holes in the flange
        bm = bmesh.new()
        lathe(bm, [(-0.1, 0), (-0.1, 0.018), (0.1, 0.018), (0.1, 0)], seg=20, axis='Z', matrix=T(x, y, 0.88))
        cuts.append(tmp(bm, root))
    for sx in (-1, 1):                                 # holes in the feet
        for sy in (-1, 1):
            bm = bmesh.new()
            lathe(bm, [(-0.1, 0), (-0.1, 0.03), (0.1, 0.03), (0.1, 0)], seg=24, axis='Z',
                  matrix=T(sx * 0.68, sy * 0.62, 0.03))
            cuts.append(tmp(bm, root))
    boolean(shell, cuts, 'DIFFERENCE')
    resmooth(shell, 35)

    # drain / fill plugs (hex)
    def plug(name, loc, rot):
        bm = bmesh.new()
        lathe(bm, [(0, 0), (0, 0.045), (0.008, 0.045), (0.008, 0)], seg=32, matrix=rot)
        lathe(bm, [(0.008, 0), (0.008, 0.034), (0.034, 0.034), (0.04, 0.028), (0.04, 0)], seg=6, matrix=rot)
        make_obj(name, bm, M["acier"], root, loc, smooth=20)
    plug("Bouchon_Vidange", (0.5, -0.55, 0.12), ROT_X_TO_Y @ Matrix.Rotation(pi, 4, 'Z'))
    plug("Bouchon_Remplissage", (-0.5, 0.55, 0.6), ROT_X_TO_Y)
    # centring dowels
    bm = bmesh.new()
    for (x, y) in ((-0.88, -0.58), (0.88, 0.58)):
        lathe(bm, [(0, 0), (0, 0.012), (0.025, 0.012), (0.03, 0.008), (0.03, 0)], seg=16, axis='Z', matrix=T(x, y, 0.9))
    make_obj("Pions_Centrage", bm, M["poli"], root)
    return root


def build_bearings():
    root = empty("P1_Roulements", (0, 0, SHAFT_Z))
    k = 0
    for sx in (-1, 1):
        for y in (PRIM_Y, SEC_Y):
            k += 1
            w = 0.025
            bm = bmesh.new()
            lathe(bm, [(-w, 0.072), (w, 0.072), (w, 0.086), (w - 0.004, 0.09), (-w + 0.004, 0.09), (-w, 0.086)],
                  seg=64, closed=True)
            lathe(bm, [(-w, 0.03), (-w, 0.046), (-w + 0.004, 0.05), (w - 0.004, 0.05), (w, 0.046), (w, 0.03)],
                  seg=48, closed=True)
            rings = make_obj(f"Roulement_{k}", bm, M["poli"], root, (sx * 0.84, y, 0), smooth=40)
            bm = bmesh.new()
            for i in range(10):
                a = 2 * pi * i / 10
                sphere(bm, 0.0105, (0, 0.061 * cos(a), 0.061 * sin(a)), u=12, v=8)
            make_obj(f"Billes_{k}", bm, M["acier"], rings, (0, 0, 0), smooth=80)
    return root


def build_primary():
    root = empty("P2_ArbrePrimaire", (0, PRIM_Y, SHAFT_Z))
    bm = bmesh.new()
    lathe(bm, [(-1.17, 0), (-1.17, 0.018), (-1.16, 0.022), (-0.97, 0.022), (-0.955, 0.03), (-0.8, 0.03),
               (-0.79, 0.04), (0.79, 0.04), (0.8, 0.03), (0.88, 0.03), (0.89, 0.024), (0.89, 0)], seg=40)
    make_obj("Arbre_Primaire", bm, M["acier"], root, smooth=40)
    bm = bmesh.new()                                       # input splines (clutch side)
    gear_rim(bm, 14, 0.0042, 0.17, inner_r=None, flank_pts=3)
    make_obj("Cannelures_Entree", bm, M["acier"], root, (-1.075, 0, 0), smooth=30)
    for i, (n1, _) in enumerate(PAIRS):
        make_gear(f"Pignon_P{i + 1}", root, n1, GEAR_X[i], 0.0, M["laiton"])
    return root


def build_secondary():
    root = empty("P3_ArbreSecondaire", (0, SEC_Y, SHAFT_Z))
    bm = bmesh.new()
    lathe(bm, [(-0.89, 0), (-0.89, 0.024), (-0.88, 0.03), (-0.8, 0.03), (-0.79, 0.042), (0.79, 0.042),
               (0.8, 0.03), (0.92, 0.03), (0.925, 0.036), (0.93, 0.036), (0.93, 0)], seg=40)
    shaft = make_obj("Arbre_Secondaire", bm, M["acier"], root, smooth=40)

    # output flange + 4 bolt holes
    bm = bmesh.new()
    lathe(bm, [(0.93, 0), (0.93, 0.125), (0.935, 0.13), (0.965, 0.13), (0.97, 0.125), (0.97, 0.05),
               (1.0, 0.05), (1.0, 0)], seg=64)
    flange = make_obj("Bride_Sortie", bm, M["acier"], root, smooth=40)
    cutters = []
    for k in range(4):
        a = 2 * pi * k / 4 + pi / 4
        cb = bmesh.new()
        lathe(cb, [(0.9, 0), (0.9, 0.014), (1.0, 0.014), (1.0, 0)], seg=20, matrix=T(0, 0.09 * cos(a), 0.09 * sin(a)))
        cutters.append(tmp(cb, root))
    boolean(flange, cutters, 'DIFFERENCE')
    resmooth(flange, 40)
    bm = bmesh.new()
    lathe(bm, [(1.0, 0), (1.0, 0.045), (1.03, 0.045), (1.035, 0.04), (1.035, 0)], seg=6)
    make_obj("Ecrou_Bride", bm, M["poli"], root, smooth=20)

    # splined hubs (the crabots slide on them)
    for name, x in (("Moyeu_12", -0.2), ("Moyeu_3", 0.56)):
        bm = bmesh.new()
        gear_rim(bm, 18, 0.006, 0.1, inner_r=0.04, flank_pts=3)
        make_obj(name, bm, M["acier"], root, (x, 0, 0), smooth=30)

    # free gears (constant mesh): gap facing the primary
    sides = (1, -1, 1)
    for i, (_, n2) in enumerate(PAIRS):
        make_gear(f"Pignon_S{i + 1}", root, n2, GEAR_X[i], pi + pi / n2, M["bleu"], dog_side=sides[i], hub_r=0.06)
    return root


def crabot_mesh(name, parent, x, sides):
    bm = bmesh.new()
    lathe(bm, [(-0.05, 0.062), (0.05, 0.062), (0.05, 0.083), (0.045, 0.088), (0.018, 0.088), (0.018, 0.074),
               (-0.018, 0.074), (-0.018, 0.088), (-0.045, 0.088), (-0.05, 0.083)], seg=64, closed=True)
    for s in sides:  # engagement teeth
        for k in range(8):
            a = 2 * pi * k / 8 + pi / 8
            box(bm, (0.016, 0.016, 0.014), (s * 0.058, 0.074 * cos(a), 0.074 * sin(a)),
                rot=Matrix.Rotation(a, 4, 'X'))
    ob = make_obj(name, bm, M["orange"], parent, (x, 0, 0), smooth=40)
    bevel(ob, 0.002, 1, 50)
    resmooth(ob, 40)
    return ob


def build_crabots():
    root = empty("P4_Crabots", (0, SEC_Y, SHAFT_Z))
    crabot_mesh("Crabot_12", root, -0.2, (-1, 1))
    crabot_mesh("Crabot_3", root, 0.56, (-1,))
    return root


def fork_mesh(name, parent, x):
    yoke_z = SHAFT_Z - 0.78
    bm = bmesh.new()
    lathe(bm, [(-0.045, 0.022), (0.045, 0.022), (0.045, 0.04), (0.04, 0.046), (-0.04, 0.046), (-0.045, 0.04)],
          seg=32, closed=True)                                   # hub on the rail
    box(bm, (0.03, 0.045, 0.2), (0, 0, -0.135))                  # arm
    box(bm, (0.05, 0.016, 0.045), (0, -0.026, 0.06))             # lever slot (U shape)
    box(bm, (0.05, 0.016, 0.045), (0, 0.026, 0.06))
    box(bm, (0.05, 0.068, 0.014), (0, 0, 0.04))
    arc_band(bm, 0.076, 0.102, -25, 205, 0.014, seg=32, cz=yoke_z)  # yoke in the groove
    ob = make_obj(name, bm, M["vert"], parent, (x, 0, 0), smooth=35)
    bm = bmesh.new()                                             # bronze pads at the fork tips
    for a in (-25, 205):
        ra = radians(a)
        box(bm, (0.03, 0.022, 0.022), (0, 0.089 * cos(ra), yoke_z + 0.089 * sin(ra)))
    make_obj(name + "_Patins", bm, M["laiton"], ob)
    return ob


def build_forks():
    root = empty("P5_Fourchettes", (0, SEC_Y, 0.78))
    bm = bmesh.new()
    pts = [(-0.85, 0), (-0.85, 0.016), (-0.84, 0.02)]
    for gx in (-0.31, -0.2, -0.09, 0.49, 0.56):                  # detent notches
        pts += [(gx - 0.008, 0.02), (gx, 0.016), (gx + 0.008, 0.02)]
    pts += [(0.84, 0.02), (0.85, 0.016), (0.85, 0)]
    lathe(bm, pts, seg=32)
    make_obj("Axe_Fourchettes", bm, M["poli"], root, smooth=50)
    fork_mesh("Fourchette_12", root, -0.2)
    fork_mesh("Fourchette_3", root, 0.56)
    return root


def build_cover():
    root = empty("P6_Couvercle", (0, 0, 0.9))
    bm = bmesh.new()
    box(bm, (1.86, 1.26, 0.05), (0, 0, 0.025), bev=0.012)
    plate = make_obj("Couvercle", bm, M["alu"], root)
    adds = []
    bm = bmesh.new()                                             # stiffening ribs
    for y in (-0.38, 0.42):
        box(bm, (1.3, 0.035, 0.03), (0, y, 0.062), bev=0.006)
    for x in (-0.62, 0.62):
        box(bm, (0.035, 0.8, 0.03), (x, 0.02, 0.062), bev=0.006)
    adds.append(tmp(bm, root))
    bm = bmesh.new()                                             # shift tower
    lathe(bm, [(0.0, 0), (0.0, 0.2), (0.04, 0.19), (0.09, 0.14), (0.125, 0.12), (0.13, 0.115), (0.13, 0)],
          seg=64, axis='Z', matrix=T(0.1, SEC_Y, 0.0))
    adds.append(tmp(bm, root))
    boolean(plate, adds, 'UNION')
    cuts = []
    for (x, y) in SCREWS:
        bm = bmesh.new()
        lathe(bm, [(-0.1, 0), (-0.1, 0.019), (0.2, 0.019), (0.2, 0)], seg=20, axis='Z', matrix=T(x, y, 0.0))
        cuts.append(tmp(bm, root))
    boolean(plate, cuts, 'DIFFERENCE')
    resmooth(plate, 35)

    # nameplate + engraved text
    bm = bmesh.new()
    box(bm, (0.56, 0.24, 0.006), (0, 0, 0), bev=0.002)
    nameplate = make_obj("Plaque_Signaletique", bm, M["plaque"], root, (-0.36, -0.2, 0.053))
    text_mesh("Plaque_Texte", "BOÎTE BV-3  ·  ISG\nRAPPORTS 3.00 / 1.67 / 1.00", 0.045, nameplate, (0, 0, 0.003),
              M["bake"], extrude=0.002)
    bm = bmesh.new()
    for (dx, dy) in ((-0.23, -0.08), (0.23, -0.08), (-0.23, 0.08), (0.23, 0.08)):
        lathe(bm, [(0, 0), (0, 0.009), (0.004, 0.007), (0.004, 0)], seg=12, axis='Z', matrix=T(dx, dy, 0.003))
    make_obj("Rivets", bm, M["poli"], nameplate)
    # breather
    bm = bmesh.new()
    lathe(bm, [(0.05, 0), (0.05, 0.012), (0.08, 0.012), (0.08, 0.03), (0.095, 0.03), (0.1, 0.022), (0.1, 0)],
          seg=24, axis='Z')
    make_obj("Reniflard", bm, M["acier"], root, (0.62, -0.3, 0.0), smooth=40)

    # gear lever (pivot = Unity animation origin)
    pivot = empty("Levier_Pivot", (0.1, SEC_Y, 0.13), root)
    bm = bmesh.new()
    prof = [(0.0, 0)]
    for i in range(41):
        t = i / 40
        prof.append((0.16 * t, 0.105 - 0.07 * t + 0.011 * cos(2 * pi * 4 * t)))
    prof.append((0.16, 0))
    lathe(bm, prof, seg=48, axis='Z')
    make_obj("Soufflet", bm, M["caout"], pivot, smooth=60)
    bm = bmesh.new()
    lathe(bm, [(0.1, 0), (0.1, 0.016), (0.47, 0.016), (0.47, 0)], seg=24, axis='Z')
    lathe(bm, [(0.155, 0), (0.155, 0.03), (0.17, 0.03), (0.175, 0.024), (0.175, 0)], seg=32, axis='Z')
    make_obj("Tige_Levier", bm, M["poli"], pivot, smooth=50)
    bm = bmesh.new()
    lathe(bm, [(0.45, 0), (0.45, 0.02), (0.47, 0.03), (0.5, 0.05), (0.53, 0.062), (0.56, 0.064), (0.585, 0.058),
               (0.6, 0.045), (0.606, 0.03), (0.608, 0)], seg=48, axis='Z')
    make_obj("Pommeau", bm, M["bake"], pivot, smooth=60)
    bm = bmesh.new()                                             # shift pattern on the knob: 1 2 / 3
    box(bm, (0.06, 0.005, 0.002), (0, 0, 0.609))
    box(bm, (0.005, 0.05, 0.002), (-0.03, 0, 0.609))
    box(bm, (0.005, 0.025, 0.002), (0.03, 0.0125, 0.609))
    make_obj("Grille_Vitesses", bm, M["blanc"], pivot)
    return root


def build_screws():
    root = empty("P7_Vis", (0, 0, 0.95))
    for k, (x, y) in enumerate(SCREWS):
        bm = bmesh.new()
        lathe(bm, [(-0.13, 0), (-0.13, 0.013), (-0.12, 0.016), (0.0, 0.016), (0.0, 0)], seg=16, axis='Z')
        lathe(bm, [(0.0, 0), (0.0, 0.036), (0.005, 0.036), (0.005, 0)], seg=32, axis='Z')
        lathe(bm, [(0.005, 0), (0.005, 0.029), (0.028, 0.029), (0.034, 0.022), (0.034, 0)], seg=6, axis='Z')
        make_obj(f"Vis_{k + 1}", bm, M["poli"], root, (x, y, 0), smooth=25)
    return root


# ============================================================== BUILD

PARTS = [build_housing(), build_bearings(), build_primary(), build_secondary(),
         build_crabots(), build_forks(), build_cover(), build_screws()]

# UV unwrap (for the brushed-metal texture in Unity)
for ob in [o for o in scene.objects if o.type == 'MESH']:
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:  # simple box projection
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            co = l.vert.co
            l[uv].uv = (co.y, co.z) if ax == 0 else (co.x, co.z) if ax == 1 else (co.x, co.y)
    bm.to_mesh(ob.data)
    bm.free()

tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in scene.objects if o.type == 'MESH')
print(f"[GEARBOX] {len([o for o in scene.objects if o.type == 'MESH'])} meshes, ~{tris} triangles")

# ============================================================== EXPORT

blend_path = os.path.join(ROOT, "Blender", "BoiteDeVitesses.blend")
fbx_path = os.path.join(ROOT, "Unity_Project", "Assets", "Models3D", "BoiteDeVitesses.fbx")
os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
bpy.ops.export_scene.fbx(filepath=fbx_path, use_selection=False, object_types={'EMPTY', 'MESH'},
                         use_mesh_modifiers=True, mesh_smooth_type='FACE', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         bake_space_transform=True, add_leaf_bones=False, path_mode='STRIP')
print("[GEARBOX] FBX →", fbx_path)

# ============================================================== RENDERS

if DO_RENDER:
    out_dir = os.path.join(ROOT, "Documentation", "Rendus")
    os.makedirs(out_dir, exist_ok=True)
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT', 'CYCLES'):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            continue
    if scene.render.engine == 'CYCLES':
        scene.cycles.samples = 48
        scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = 1600, 1000
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'

    world = bpy.data.worlds.new("Studio")
    scene.world = world
    try:
        world.use_nodes = True
    except Exception:
        pass
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.035, 0.04, 0.05, 1)
    bg.inputs[1].default_value = 0.6

    target = empty("Cible_Camera", (0, 0, 0.4))

    def light(name, loc, energy, size):
        l = bpy.data.lights.new(name, 'AREA')
        l.energy = energy
        l.size = size
        o = bpy.data.objects.new(name, l)
        scene.collection.objects.link(o)
        o.location = loc
        c = o.constraints.new('TRACK_TO')
        c.target = target
        return o

    light("Key", (3.5, -3.0, 4.0), 1500, 2.5)
    light("Fill", (-4.0, -2.0, 2.0), 500, 4.0)
    light("Rim", (0.5, 4.5, 3.0), 1000, 2.0)

    floor_mat = make_material("Sol", (0.05, 0.055, 0.06), 0.0, 0.6)
    bm = bmesh.new()
    box(bm, (30, 30, 0.01), (0, 0, -0.005))
    make_obj("Sol", bm, floor_mat)

    cam_data = bpy.data.cameras.new("Camera")
    cam_data.lens = 55
    cam = bpy.data.objects.new("Camera", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cc = cam.constraints.new('TRACK_TO')
    cc.target = target

    def hide(root, hidden):
        for o in [root] + list(root.children_recursive):
            o.hide_render = hidden

    def shot(name, cam_loc, look_at, lens=55):
        cam.location = cam_loc
        target.location = look_at
        cam_data.lens = lens
        scene.render.filepath = os.path.join(out_dir, name)
        bpy.ops.render.render(write_still=True)
        print("[GEARBOX] render", name)

    housing, bearings, primary, secondary, crabots, forks, cover, screws = PARTS
    shot("01_assemblee.png", (3.7, -4.3, 3.0), (0, 0, 0.62))
    hide(cover, True); hide(screws, True)
    shot("02_interieur.png", (2.0, -2.6, 3.0), (0, 0, 0.4))
    shot("03_engrenages_gros_plan.png", (0.75, -1.3, 1.55), (-0.1, 0, 0.45), lens=60)
    hide(cover, False); hide(screws, False)
    # vertical exploded view (documentation)
    explode = {housing: (0, 0, 0), bearings: (0, 0, 0.0), primary: (0, -0.55, 0.75), secondary: (0, 0.55, 0.75),
               crabots: (0, 0.95, 1.3), forks: (0, 0.95, 1.85), cover: (0, 0, 2.55), screws: (0, 0, 3.15)}
    bearing_objs = [o for o in bearings.children]
    for o in bearing_objs:
        o.location.x *= 1.0
        o.location.x += 0.45 if o.location.x > 0 else -0.45
    for p, off in explode.items():
        p.location = Vector(p.location) + Vector(off)
    shot("04_vue_eclatee.png", (4.6, -5.2, 3.6), (0, 0.15, 1.35), lens=45)
