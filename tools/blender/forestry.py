"""Forestry machines -> assets/models/harvester.glb and assets/models/forwarder.glb

    blender --background --factory-startup --python tools/blender/forestry.py -- [--only harvester|forwarder] [--preview DIR]

Generic eight- and six-wheeled cut-to-length machines, no brands. Sizes and pivots are game coordinates (kit.py),
the same numbers as FMDEF in index.html: x is the driver's left, y up, z forward, origin on the ground between
the axles. Both machines bend in the middle; the crane is modelled straight out (boom and stick level, ahead),
which is the game's rest pose for it.
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(__file__))
import common as C  # noqa: E402
import kit as K  # noqa: E402
from kit import G, box, cyl, tube, merge, beam  # noqa: E402

opt = C.args()
OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "assets", "models"))


def materials(paint_hex, paint_dark_hex, seed):
    m = {}
    m["paint"] = K.mat("paint", rough=0.42, metal=0.05, image=K.grime_image(f"grime_paint_{seed}", paint_hex, 0.75, seed=seed))
    m["paintD"] = K.mat("paint_dark", rough=0.5, metal=0.05, image=K.grime_image(f"grime_paintd_{seed}", paint_dark_hex, 0.9, seed=seed + 1))
    m["frame"] = K.mat("frame", rough=0.55, metal=0.3, image=K.grime_image(f"grime_frame_{seed}", 0x26272a, 1.0, seed=seed + 2))
    m["black"] = K.mat("black_plastic", 0x161616, rough=0.55)
    m["rubber"] = K.mat("tyre_rubber", 0x1a1a1a, rough=0.92)
    m["rim"] = K.mat("rim", rough=0.45, metal=0.3, image=K.grime_image(f"grime_rim_{seed}", 0xf2c40f, 0.9, seed=seed + 3))
    m["crane"] = K.mat("crane", rough=0.5, metal=0.25, image=K.grime_image(f"grime_crane_{seed}", 0x2d2f32, 0.8, seed=seed + 4))
    m["yellow"] = K.mat("head_yellow", rough=0.45, metal=0.1, image=K.grime_image(f"grime_yellow_{seed}", 0xf0c419, 1.0, seed=seed + 5))
    m["hoseG"] = K.mat("hose_green", 0x2f6b2a, rough=0.6)
    m["chrome"] = K.mat("chrome", 0xdadcdf, rough=0.15, metal=1.0)
    m["steel"] = K.mat("steel_worn", 0x8a8880, rough=0.35, metal=0.9)
    m["iron"] = K.mat("iron", 0x2c2c2e, rough=0.5, metal=0.6)
    m["hose"] = K.mat("hose", 0x111111, rough=0.7)
    m["glass"] = K.mat("glass", 0x2a3a40, rough=0.04, metal=0.1, alpha=0.32)
    m["lensF"] = K.mat("light_front", 0xfff4dc, rough=0.05, emit=0xfff0d0, emit_strength=2.0)
    m["lensR"] = K.mat("light_rear", 0x9c1c14, rough=0.1, emit=0xb0170f, emit_strength=1.0)
    m["amber"] = K.mat("light_marker", 0xffa21a, rough=0.1, emit=0xff9010, emit_strength=0.6)
    m["seat"] = K.mat("seat", 0x24272a, rough=0.8)
    m["roller"] = K.mat("feed_roller", 0x3a3d40, rough=0.6, metal=0.4)
    return m


# ---------------------------------------------------------------- shared pieces
def wheel(parent, name, M, x, z, R, W):
    """A forestry tyre on a dished rim, its pivot on the hub."""
    w = K.Part(name, (x, R, z), parent)
    car, lugs = K.earthmover_tyre(R, W, (x, R, z), lugs=22)
    w.add(M["rubber"], car)
    w.add(M["rubber"], lugs)
    rim, hub = K.dished_rim(R, W, (x, R, z), out_sign=1 if x > 0 else -1)
    w.add(M["rim"], rim)
    w.add(M["iron"], hub)
    return w


def bogie(part, M, x, z0, z1, y):
    """A bogie beam inboard of a pair of wheels, with its pivot boss in the middle."""
    s = 1 if x > 0 else -1
    part.add(M["frame"], box(0.24, 0.42, abs(z0 - z1) + 0.5, (x, y, (z0 + z1) / 2), r=0.06))
    part.add(M["iron"], cyl(0.2, 0.3, (x - s * 0.18, y + 0.05, (z0 + z1) / 2), axis="x", seg=20, bevel=0.02))
    for z in (z0, z1):
        part.add(M["iron"], cyl(0.14, 0.12, (x + s * 0.12, y, z), axis="x", seg=18))


def mudguard(part, M, x, z, R, W, a0=15, a1=165):
    part.add(M["paintD"], K.arc_shell(R + 0.1, W + 0.1, math.radians(a0), math.radians(a1), 0.035, (x, R, z)))


def cab(part, M, cab_d, glass_parts, light_bar=True):
    """A forestry cab: a dark floor tub, slim pillars, glass all round, a rounded roof with work lights."""
    x0, x1 = -cab_d["half"], cab_d["half"]
    zB, zF, fl, rf = cab_d["zB"], cab_d["zF"], cab_d["floor"], cab_d["roof"]
    cz, W, D = (zF + zB) / 2, x1 - x0, zF - zB
    part.add(M["paintD"], box(W + 0.04, 0.42, D + 0.04, (0, fl - 0.05, cz), r=0.06))                  # floor tub
    part.add(M["frame"], box(W - 0.3, 0.3, D - 0.3, (0, fl - 0.38, cz), r=0.04))                       # levelling base
    for sx in (-1, 1):
        for sz, wdt in ((zF - 0.04, 0.1), (zB + 0.05, 0.12), (cz - 0.15, 0.07)):
            part.add(M["black"], box(0.08, rf - fl - 0.1, wdt, (sx * (W / 2 - 0.03), (rf + fl) / 2 + 0.05, sz), r=0.025))
        part.add(M["black"], box(0.06, 0.06, D, (sx * (W / 2 - 0.03), fl + 0.18, cz), r=0.02))           # window sill
    part.add(M["black"], box(W, 0.07, 0.07, (0, fl + 0.18, zF - 0.03), r=0.02))
    part.add(M["black"], box(W, 0.07, 0.07, (0, rf - 0.06, zF - 0.03), r=0.02))
    # glass: windscreen raked a little, side windows front and rear of the B-pillar, rear window
    glass_parts.add(M["glass"], box(W - 0.12, rf - fl - 0.3, 0.012, (0, (rf + fl) / 2 + 0.05, zF - 0.02), rot=K.rot_game(rx=-0.06)))
    for sx in (-1, 1):
        glass_parts.add(M["glass"], box(0.012, rf - fl - 0.32, cz - 0.15 - zB - 0.12, (sx * (W / 2 - 0.02), (rf + fl) / 2 + 0.06, (zB + cz - 0.15) / 2 + 0.03)))
        glass_parts.add(M["glass"], box(0.012, rf - fl - 0.32, zF - cz + 0.08, (sx * (W / 2 - 0.02), (rf + fl) / 2 + 0.06, (zF + cz - 0.15) / 2)))
    glass_parts.add(M["glass"], box(W - 0.14, rf - fl - 0.36, 0.012, (0, (rf + fl) / 2 + 0.08, zB + 0.03)))
    # roof: a rounded cap overhanging all round, a visor, and the light bar
    part.add(M["paint"], box(W + 0.24, 0.16, D + 0.3, (0, rf + 0.04, cz + 0.05), r=0.07, seg=4))
    part.add(M["paintD"], box(W + 0.1, 0.06, D + 0.14, (0, rf + 0.14, cz + 0.05), r=0.03))
    if light_bar:
        for k in range(6):
            x = -0.75 + k * 0.3
            part.add(M["iron"], box(0.18, 0.12, 0.12, (x, rf + 0.15, zF + 0.15), r=0.02))
            part.add(M["lensF"], box(0.14, 0.08, 0.02, (x, rf + 0.15, zF + 0.215), r=0.01))
        for sx in (-1, 1):
            for z in (zB + 0.3, cz, zF - 0.2):
                part.add(M["iron"], box(0.1, 0.12, 0.16, (sx * (W / 2 + 0.1), rf + 0.12, z), r=0.02))
                part.add(M["lensF"], box(0.02, 0.08, 0.12, (sx * (W / 2 + 0.155), rf + 0.12, z), r=0.01))
    # door handle and steps up the driver's (left, +x) side, a grab rail, mirrors
    part.add(M["chrome"], box(0.03, 0.03, 0.16, (W / 2 + 0.02, fl + 0.5, zB + 0.35), r=0.01))
    part.add(M["iron"], tube([(W / 2 + 0.05, fl + 0.25, zB + 0.12), (W / 2 + 0.07, fl + 1.1, zB + 0.12)], 0.02))
    for k in range(3):
        part.add(M["iron"], box(0.34, 0.035, 0.26, (W / 2 + 0.12, fl - 0.45 - k * 0.38, zB + 0.35), r=0.01))
    for sx in (-1, 1):
        part.add(M["iron"], tube([(sx * (W / 2), rf - 0.2, zF - 0.08), (sx * (W / 2 + 0.28), rf - 0.25, zF + 0.05)], 0.014))
        part.add(M["black"], box(0.05, 0.28, 0.18, (sx * (W / 2 + 0.32), rf - 0.38, zF + 0.06), r=0.02))
    # inside, seen through the glass: a seat, armrest control boxes, a dash
    part.add(M["seat"], box(0.52, 0.12, 0.5, (0.05, fl + 0.48, cz - 0.15), r=0.04))
    part.add(M["seat"], box(0.52, 0.7, 0.12, (0.05, fl + 0.88, cz - 0.42), r=0.04, rot=K.rot_game(rx=-0.15)))
    for sx in (0.42, -0.32):
        part.add(M["seat"], box(0.14, 0.12, 0.42, (sx, fl + 0.64, cz - 0.05), r=0.03))
    part.add(M["black"], box(W - 0.3, 0.3, 0.22, (0, fl + 0.32, zF - 0.2), r=0.04))


def crane(column_pos, L1, L2, M, frame_part, tip_name):
    """Pillar, boom, stick, telescope and the tip part, straight out ahead (the game's rest pose for modelling).
    Dark grey like a modern forestry crane, with its rams and hoses."""
    cx, cy, cz = column_pos
    col = K.Part("crane_column", (cx, cy, cz), frame_part)
    by = cy + 0.95                                                                       # the boom's pin above the pillar base
    col.add(M["frame"], cyl(0.62, 0.34, (cx, cy + 0.08, cz), seg=36, bevel=0.03))         # slewing housing
    col.add(M["crane"], box(0.72, 0.75, 0.66, (cx, cy + 0.55, cz), r=0.08))                # pillar
    for sx in (-1, 1):
        col.add(M["crane"], box(0.09, 0.62, 0.62, (cx + sx * 0.3, by - 0.02, cz + 0.02), r=0.03))   # fork cheeks
        col.add(M["iron"], cyl(0.12, 0.08, (cx + sx * 0.36, by, cz), axis="x", seg=16))
    col.add(M["steel"], cyl(0.08, 0.8, (cx, by, cz), axis="x", seg=14))                   # boom pin
    col.add(M["crane"], box(0.36, 0.3, 0.3, (cx, cy + 0.3, cz + 0.36), r=0.04))           # lug for the lift ram
    col.add(M["iron"], box(0.34, 0.3, 0.34, (cx, cy + 0.35, cz - 0.48), r=0.05))          # slewing motor
    boom = K.Part("crane_boom", (cx, by, cz), col)
    zb = cz + L1
    prof = [(cz - 0.32, by - 0.24), (cz - 0.32, by + 0.26), (cz + 0.5, by + 0.3), (zb - 0.9, by + 0.24), (zb - 0.2, by + 0.62),
            (zb + 0.28, by + 0.6), (zb + 0.32, by + 0.2), (zb + 0.25, by - 0.22), (cz + 2.0, by - 0.3), (cz + 0.6, by - 0.36)]
    boom.add(M["crane"], K.plate(prof, 0.44, cx, r=0.04, seg=2))
    boom.add(M["crane"], box(0.3, 0.2, 0.4, (cx, by - 0.38, cz + 1.6), r=0.04))           # lug for the lift ram
    boom.add(M["steel"], cyl(0.07, 0.56, (cx, by, zb), axis="x", seg=14))
    # the stick ram along the top of the boom, to the lever at the knuckle
    boom.add(M["iron"], cyl(0.11, 2.0, (cx, by + 0.46, cz + 1.6), axis="z", seg=16))
    boom.add(M["chrome"], cyl(0.06, 1.7, (cx, by + 0.5, cz + 3.3), axis="z", seg=12, rot=K.rot_game(rx=-0.05)))
    for sx in (-0.13, 0.13):
        boom.add(M["hose"], tube([(cx + sx, by + 0.1, cz + 0.2), (cx + sx, by + 0.3, cz + 1.2), (cx + sx, by + 0.3, zb - 1.2), (cx + sx, by + 0.5, zb - 0.3), (cx + sx, by + 0.35, zb + 0.35)], 0.026))
        boom.add(M["crane"], box(0.05, 0.36, 0.5, (cx + sx * 2.1, by + 0.25, zb + 0.05), r=0.02))   # link plates at the knuckle
    stick = K.Part("crane_stick", (cx, by, zb), boom)
    zs = zb + L2
    stick.add(M["crane"], K.plate([(zb - 0.3, by + 0.2), (zb - 0.3, by + 0.7), (zb + 0.2, by + 0.72), (zb + 0.9, by + 0.24), (zb + L2 * 0.6, by + 0.2),
                                   (zb + L2 * 0.6, by - 0.22), (zb + 0.3, by - 0.26), (zb - 0.1, by - 0.1)], 0.38, cx, r=0.035, seg=2))
    stick.add(M["crane"], box(0.44, 0.5, 0.2, (cx, by, zb + L2 * 0.6), r=0.04))            # collar the telescope slides in
    for sx in (-0.09, 0.09):
        stick.add(M["hose"], tube([(cx + sx, by + 0.6, zb - 0.1), (cx + sx, by + 0.3, zb + 0.8), (cx + sx, by + 0.24, zb + L2 * 0.45), (cx + sx, by + 0.3, zb + L2 * 0.58)], 0.022))
    # the telescope: slides along the stick (the game moves this part's origin back for short reaches)
    tele = K.Part("crane_tele", (cx, by, zb), stick)
    tele.add(M["crane"], beam((cx, by - 0.01, zb + L2 * 0.25), (cx, by - 0.01, zs - 0.15), 0.28, 0.32, r=0.03))
    tele.add(M["crane"], box(0.32, 0.3, 0.3, (cx, by - 0.05, zs - 0.1), r=0.05))
    for sx in (-0.07, 0.07):
        tele.add(M["hose"], tube([(cx + sx, by + 0.19, zs - 2.0), (cx + sx, by + 0.19, zs - 0.6), (cx + sx, by + 0.12, zs - 0.15)], 0.02))
    tip = K.Part(tip_name, (cx, by, zs), tele)
    tip.add(M["iron"], cyl(0.07, 0.3, (cx, by - 0.15, zs), seg=12))                          # link under the tip
    tip.add(M["frame"], cyl(0.17, 0.25, (cx, by - 0.42, zs), seg=20, bevel=0.02))           # rotator
    return col, boom, stick, tele, tip, by, zs


# ---------------------------------------------------------------- harvester
def harvester(preview_dir=None):
    C.reset()
    D = dict(wheels=[(2.95, 0), (1.4, 0), (-2.2, 1), (-3.75, 1)], wx=1.2, wr=0.74, ww=0.6, joint=-0.45,
             cab=dict(half=0.95, zF=1.7, zB=0.0, floor=1.95, roof=3.65), crane=(0, 1.9, 2.75), L1=4.6, L2=6.4)
    M = materials(0x3b7a2a, 0x2e5f22, 41)
    front = K.Part("frame_front")
    rear = K.Part("frame_rear", (0, 0, D["joint"]), front)
    glassP = K.Part("cab_glass", (0, 0, 0), front)
    cb = D["cab"]
    mount = bpy.data.objects.new("mount_beacon", None)
    mount.location = G(0, cb["roof"] + 0.24, (cb["zF"] + cb["zB"]) / 2)
    bpy.context.collection.objects.link(mount)
    mount.parent = front.empty
    # front frame: chassis on two bogies, the crane platform over them, a bumper with lights; no mudguards
    front.add(M["frame"], box(1.1, 0.55, 4.3, (0, 1.1, 1.75), r=0.06))
    front.add(M["frame"], box(1.55, 0.36, 1.5, (0, 1.62, 2.75), r=0.06))                  # crane platform
    front.add(M["paint"], box(1.6, 0.12, 1.55, (0, 1.82, 2.75), r=0.03))
    front.add(M["frame"], box(2.0, 0.42, 0.3, (0, 1.05, 4.0), r=0.05))                    # bumper
    for sx in (-1, 1):
        bogie(front, M, sx * 0.82, 2.95, 1.4, D["wr"])
        front.add(M["iron"], box(0.2, 0.12, 0.08, (sx * 0.72, 1.3, 4.1), r=0.02))
        front.add(M["lensF"], box(0.16, 0.08, 0.02, (sx * 0.72, 1.3, 4.145), r=0.01))
        front.add(M["amber"], box(0.08, 0.08, 0.03, (sx * 0.92, 1.12, 4.16), r=0.02))
    front.add(M["iron"], cyl(0.22, 0.55, (0, 1.05, D["joint"] + 0.15), seg=24))          # articulation pins
    front.add(M["steel"], cyl(0.08, 0.75, (0, 1.05, D["joint"] + 0.15), seg=14))
    front.add(M["paint"], box(1.6, 0.4, 1.6, (0, 1.65, 0.85), r=0.06))                    # cab base
    cab(front, M, cb, glassP)
    # rear frame: chassis on two bogies, a long engine hood with grilles, rails on top, exhaust, rear lights
    rear.add(M["frame"], box(1.2, 0.55, 4.0, (0, 1.1, -2.7), r=0.06))
    prof = [(-0.75, 1.55), (-0.75, 2.45), (-1.05, 2.68), (-4.05, 2.68), (-4.55, 2.4), (-4.62, 1.55)]
    rear.add(M["paint"], K.plate(prof, 2.25, 0, r=0.06, seg=3))
    rear.add(M["paintD"], box(2.0, 0.08, 3.0, (0, 2.71, -2.55), r=0.03))                  # roof panel
    for sx in (-1, 1):
        bogie(rear, M, sx * 0.82, -2.2, -3.75, D["wr"])
        for k in range(10):
            rear.add(M["black"], box(0.02, 0.05, 1.3, (sx * 1.13, 1.78 + k * 0.08, -2.9), r=0.01))      # side grille
        rear.add(M["black"], box(0.02, 0.6, 0.02, (sx * 1.13, 2.05, -1.6), r=0.005))                     # door seam
        rear.add(M["iron"], tube([(sx * 1.0, 2.7, -1.05), (sx * 1.02, 3.05, -1.2), (sx * 1.02, 3.05, -4.0), (sx * 1.0, 2.7, -4.2)], 0.025))   # rails
        rear.add(M["iron"], box(0.3, 0.16, 0.08, (sx * 0.8, 1.35, -4.66), r=0.02))
        rear.add(M["lensR"], box(0.26, 0.12, 0.02, (sx * 0.8, 1.35, -4.705), r=0.01))
        rear.add(M["amber"], box(0.1, 0.1, 0.03, (sx * 1.0, 2.4, -4.6), r=0.02))
        rear.add(M["iron"], box(0.12, 0.12, 0.2, (sx * 0.95, 2.78, -1.3), r=0.02))                      # work lights
        rear.add(M["lensF"], box(0.1, 0.08, 0.02, (sx * 0.95, 2.78, -1.19), r=0.01))
    for k in range(8):
        rear.add(M["black"], box(1.7, 0.05, 0.02, (0, 1.7 + k * 0.09, -4.63), r=0.01))     # rear grille
    rear.add(M["frame"], box(2.2, 0.4, 0.3, (0, 1.0, -4.75), r=0.05))                        # bumper
    rear.add(M["chrome"], cyl(0.08, 0.9, (-0.62, 3.1, -1.35), seg=16))                       # exhaust
    rear.add(M["iron"], cyl(0.11, 0.14, (-0.62, 3.58, -1.35), seg=16))
    rear.add(M["black"], box(0.7, 0.14, 0.6, (0.5, 2.77, -2.0), r=0.03))                     # air intake
    # wheels: yellow rims, no guards
    wheels = []
    for k, (z, on_rear) in enumerate(D["wheels"]):
        for x in (D["wx"], -D["wx"]):
            wheels.append(wheel(rear if on_rear else front, f"wheel_{k + 1}_{'left' if x > 0 else 'right'}", M, x, z, D["wr"], D["ww"]))
    # crane and the felling head, hanging below the rotator
    col, boom, stick, tele, tip, by, zs = crane(D["crane"], D["L1"], D["L2"], M, front, "head")
    Y, Hc = M["yellow"], by - 1.55                                                           # the head body's centre
    tip.add(Y, box(0.72, 0.12, 0.32, (0, by - 0.6, zs), r=0.03))                             # tilt bracket
    for sx in (-1, 1):
        tip.add(Y, box(0.07, 0.55, 0.36, (sx * 0.34, by - 0.85, zs), r=0.02))
    tip.add(M["steel"], cyl(0.06, 0.8, (0, by - 1.02, zs), axis="x", seg=12))                # tilt pin
    tip.add(Y, box(0.52, 1.35, 0.45, (0, Hc, zs - 0.05), r=0.06))                             # head frame
    tip.add(Y, box(0.54, 0.12, 0.42, (0, by - 0.95, zs + 0.24), r=0.03))                      # top knife plate
    tip.add(M["iron"], box(0.42, 0.45, 0.26, (0, by - 1.15, zs - 0.36), r=0.04))              # valve block
    for sx in (-1, 1):
        # feed rollers on swing arms, with their motors and studs
        tip.add(Y, box(0.1, 0.55, 0.46, (sx * 0.3, Hc, zs + 0.18), r=0.03))
        tip.add(M["roller"], cyl(0.32, 0.3, (sx * 0.46, Hc, zs + 0.4), seg=22, bevel=0.02))
        tip.add(M["iron"], cyl(0.13, 0.16, (sx * 0.46, Hc + 0.22, zs + 0.4), seg=16))
        for k in range(12):
            a = 2 * math.pi * k / 12
            tip.add(M["iron"], box(0.05, 0.28, 0.05, (sx * 0.46 + math.cos(a) * 0.32, Hc, zs + 0.4 + math.sin(a) * 0.32), r=0.01))
        # delimbing knives curving round the front, upper and lower
        for ky in (by - 1.0, by - 2.02):
            tip.add(Y, tube([(sx * 0.18, ky, zs + 0.12), (sx * 0.5, ky, zs + 0.34), (sx * 0.44, ky, zs + 0.66), (sx * 0.12, ky, zs + 0.78)], 0.05, seg=8))
            tip.add(M["iron"], cyl(0.05, 0.3, (sx * 0.2, ky + 0.05, zs - 0.12), axis="x", seg=10))
    tip.add(M["iron"], box(0.62, 0.3, 0.52, (0, by - 2.19, zs), r=0.05))                    # saw box
    tip.add(M["steel"], box(0.95, 0.03, 0.15, (0.32, by - 2.3, zs + 0.12), r=0.01))          # saw bar
    tip.add(M["roller"], cyl(0.1, 0.07, (0.3, by - 1.85, zs - 0.3), axis="x", seg=16))        # measuring wheel
    # green hoses looping down from the rotator to the head
    for sx in (-0.08, 0.08):
        tip.add(M["hoseG"], tube([(sx, by - 0.05, zs - 0.15), (sx + 0.15, by - 0.25, zs - 0.6), (sx + 0.12, by - 0.8, zs - 0.62), (sx, by - 1.05, zs - 0.42)], 0.035, seg=10))
    objs = []
    for part in (front, rear, glassP, *wheels, col, boom, stick, tele, tip):
        objs += part.build()
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
    out = os.path.join(OUT, "harvester.glb")
    C.export_glb(out)
    print(f"harvester: about {tris} triangles, {os.path.getsize(out) // 1024} KB -> {out}")
    if preview_dir:
        # posed like the reference photo: boom up, stick out and down, the head hanging plumb
        def pose():
            boom.empty.rotation_euler = (math.radians(-60), 0, 0)
            stick.empty.rotation_euler = (math.radians(104), 0, 0)
            tip.empty.rotation_euler = (math.radians(-44), 0, 0)
        pose()
        for name, az, el, dist in (("side", 80, 8, 22), ("front", 35, 14, 21), ("rear", 215, 16, 17)):
            C.preview(os.path.join(preview_dir, f"harvester_{name}.png"), target=(0, -3.0, 3.0), dist=dist, az=az, el=el, size=(1100, 700), samples=32)
        C.preview(os.path.join(preview_dir, "harvester_head.png"), target=(0, -8.9, 2.0), dist=4.8, az=30, el=8, size=(900, 700), samples=32)


# ---------------------------------------------------------------- forwarder
def forwarder(preview_dir=None):
    C.reset()
    D = dict(wheels=[(3.2, 0), (1.9, 0), (-2.5, 1), (-3.8, 1)], wx=1.25, wr=0.7, ww=0.62, joint=-0.35,
             cab=dict(half=0.95, zF=2.45, zB=0.85, floor=1.7, roof=3.25), crane=(0, 2.45, 0.25), L1=4.9, L2=4.6, bunk=(0, 1.5, -3.1))
    M = materials(0x3b7a2a, 0x2e5f22, 61)
    front = K.Part("frame_front")
    rear = K.Part("frame_rear", (0, 0, D["joint"]), front)
    glassP = K.Part("cab_glass", (0, 0, 0), front)
    mount = bpy.data.objects.new("mount_beacon", None)
    mount.location = G(0, D["cab"]["roof"] + 0.24, (D["cab"]["zF"] + D["cab"]["zB"]) / 2)
    bpy.context.collection.objects.link(mount)
    mount.parent = front.empty
    # front frame: chassis, engine hood with grille and lights, bogies, mudguards, cab, crane pedestal
    front.add(M["frame"], box(1.15, 0.55, 4.6, (0, 1.05, 2.0), r=0.06))
    prof = [(2.55, 1.3), (2.55, 2.32), (2.8, 2.52), (4.05, 2.45), (4.45, 2.12), (4.45, 1.3)]
    front.add(M["paint"], K.plate(prof, 2.2, 0, r=0.05, seg=3))
    for k in range(8):
        front.add(M["black"], box(1.7, 0.05, 0.02, (0, 1.45 + k * 0.09, 4.46), r=0.01))               # grille
    for sx in (-1, 1):
        front.add(M["iron"], box(0.26, 0.16, 0.06, (sx * 0.78, 2.18, 4.38), r=0.02))
        front.add(M["lensF"], box(0.22, 0.12, 0.02, (sx * 0.78, 2.18, 4.42), r=0.01))
        for k in range(8):
            front.add(M["black"], box(0.02, 0.05, 1.0, (sx * 1.105, 1.55 + k * 0.08, 3.5), r=0.01))
        bogie(front, M, sx * 0.84, 3.2, 1.9, D["wr"])
        mudguard(front, M, sx * D["wx"], 3.2, D["wr"], D["ww"], 20, 125)
        mudguard(front, M, sx * D["wx"], 1.9, D["wr"], D["ww"], 55, 160)
    front.add(M["frame"], box(2.3, 0.35, 0.3, (0, 0.98, 4.62), r=0.05))                                # bumper
    front.add(M["chrome"], cyl(0.075, 0.9, (0.75, 2.95, 2.62), seg=16))                                # exhaust
    front.add(M["iron"], cyl(0.11, 0.12, (0.75, 3.42, 2.62), seg=16))
    front.add(M["paint"], box(1.3, 1.25, 1.0, (0, 1.85, 0.25), r=0.08))                                 # crane pedestal, high so the boom clears the cab
    for sx in (-1, 1):
        front.add(M["frame"], beam((sx * 0.5, 1.3, 0.7), (sx * 0.5, 2.3, 0.45), 0.12, 0.12))
    front.add(M["iron"], cyl(0.22, 0.55, (0, 1.0, D["joint"] - 0.1), seg=24))                          # articulation pins
    cab(front, M, D["cab"], glassP)
    # rear frame: chassis, bogies, the bunk with four pairs of stakes and the load gate behind the crane
    rear.add(M["frame"], box(1.1, 0.5, 5.0, (0, 1.05, -2.95), r=0.06))
    for sx in (-1, 1):
        bogie(rear, M, sx * 0.84, -2.5, -3.8, D["wr"])
        mudguard(rear, M, sx * D["wx"], -2.5, D["wr"], D["ww"], 20, 120)
        mudguard(rear, M, sx * D["wx"], -3.8, D["wr"], D["ww"], 60, 160)
        rear.add(M["iron"], box(0.3, 0.14, 0.08, (sx * 0.62, 1.15, -5.47), r=0.02))
        rear.add(M["lensR"], box(0.26, 0.1, 0.02, (sx * 0.62, 1.15, -5.51), r=0.01))
    bx, by, bz = D["bunk"]
    for z in (bz + 1.95, bz + 0.65, bz - 0.65, bz - 1.95):
        rear.add(M["frame"], box(2.6, 0.18, 0.22, (0, by + 0.05, z), r=0.03))                          # bunk beams
        for sx in (-1, 1):
            rear.add(M["paint"], beam((sx * 1.2, by + 0.1, z), (sx * 1.34, by + 1.9, z), 0.13, 0.13, r=0.02))   # stakes, leaning out
            rear.add(M["iron"], box(0.16, 0.06, 0.16, (sx * 1.34, by + 1.92, z), r=0.02))
    for sx in (-1, 1):
        rear.add(M["frame"], box(0.14, 0.14, 4.4, (sx * 0.55, by - 0.02, bz), r=0.02))                 # bunk rails
    gz = bz + 2.35                                                                                      # load gate
    for sx in (-1.25, -0.42, 0.42, 1.25):
        rear.add(M["frame"], box(0.1, 1.95, 0.1, (sx, by + 0.95, gz), r=0.02))
    for k in range(5):
        rear.add(M["frame"], box(2.6, 0.07, 0.08, (0, by + 0.25 + k * 0.42, gz), r=0.015))
    rear.add(M["paint"], box(2.7, 0.12, 0.16, (0, by + 1.95, gz), r=0.03))
    rear.add(M["frame"], box(2.0, 0.35, 0.25, (0, 0.98, -5.45), r=0.05))                                # rear bumper
    # wheels
    wheels = []
    for k, (z, on_rear) in enumerate(D["wheels"]):
        for x in (D["wx"], -D["wx"]):
            wheels.append(wheel(rear if on_rear else front, f"wheel_{k + 1}_{'left' if x > 0 else 'right'}", M, x, z, D["wr"], D["ww"]))
    # crane and the grapple
    col, boom, stick, tele, tip, by_, zs = crane(D["crane"], D["L1"], D["L2"], M, front, "grapple")
    gy = by_ - 0.45
    tip.add(M["frame"], box(0.4, 0.2, 0.3, (0, gy + 0.05, zs), r=0.04))                                # grapple head
    tip.add(M["paint"], box(0.5, 0.28, 0.4, (0, gy - 0.12, zs), r=0.05))
    claw_out = [(0.08, 0.0), (0.38, -0.12), (0.6, -0.45), (0.62, -0.8), (0.45, -1.05), (0.22, -1.12), (0.22, -1.02), (0.4, -0.92), (0.5, -0.72), (0.46, -0.45), (0.3, -0.24), (0.08, -0.16)]
    for sx in (-1, 1):
        pts = [(sx * x, gy - 0.18 + y) for x, y in claw_out]
        if sx < 0:
            pts = pts[::-1]
        for dz in (-0.14, 0.14):
            tip.add(M["paintD"], K.slab_xy(pts, 0.06, zs + dz - 0.03, r=0.01))
        tip.add(M["iron"], box(0.1, 0.06, 0.34, (sx * 0.22, gy - 1.27, zs), r=0.02))
    objs = []
    for part in (front, rear, glassP, *wheels, col, boom, stick, tele, tip):
        objs += part.build()
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
    out = os.path.join(OUT, "forwarder.glb")
    C.export_glb(out)
    print(f"forwarder: about {tris} triangles, {os.path.getsize(out) // 1024} KB -> {out}")
    if preview_dir:
        for name, az, el, dist in (("front", 35, 16, 17), ("rear", 215, 18, 16), ("side", 95, 6, 17)):
            C.preview(os.path.join(preview_dir, f"forwarder_{name}.png"), target=(0, -2.5, 1.8), dist=dist, az=az, el=el, size=(1100, 700), samples=32)


only = opt.get("only")
if only in (None, True, "harvester"):
    harvester(opt.get("preview"))
if only in (None, True, "forwarder"):
    forwarder(opt.get("preview"))
