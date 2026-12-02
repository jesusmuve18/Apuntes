import json
import math
import os
import struct


# Material definitions: (roughness, metallic, base_color_factor, alpha_mode)
MATERIALS = {
    "brick":           (0.88, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "plaster_white":   (0.82, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "facade_blue":     (0.62, 0.1, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "concrete":        (0.86, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "interior_wall":   (0.88, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "floor_interior":  (0.65, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "floor_classroom": (0.72, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "roof_grey":       (0.92, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "roof_edif_a":     (0.90, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "glass":           (0.15, 0.2, [1.0, 1.0, 1.0, 0.72], "BLEND"),
    "red_metal":       (0.42, 0.35, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "wood":            (0.68, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "paving":          (0.82, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "plaza_ochre":     (0.88, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "grass":           (0.95, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "plinth_dark":     (0.90, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
    "foliage":         (0.90, 0.0, [1.0, 1.0, 1.0, 1.0], "OPAQUE"),
}


def v_sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def v_cross(a, b):
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def v_norm(a):
    l = math.sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2])
    return (a[0] / l, a[1] / l, a[2] / l) if l > 1e-9 else (0.0, 0.0, 1.0)


def polygon_area_2d(pts):
    a = 0.0
    n = len(pts)
    for i in range(n):
        x0, y0 = pts[i]
        x1, y1 = pts[(i + 1) % n]
        a += x0 * y1 - x1 * y0
    return 0.5 * a


def _point_in_tri_2d(p, a, b, c):
    def s(p1, p2, p3):
        return (p1[0] - p3[0]) * (p2[1] - p3[1]) - (p2[0] - p3[0]) * (p1[1] - p3[1])
    d1 = s(p, a, b)
    d2 = s(p, b, c)
    d3 = s(p, c, a)
    has_neg = (d1 < -1e-7) or (d2 < -1e-7) or (d3 < -1e-7)
    has_pos = (d1 > 1e-7) or (d2 > 1e-7) or (d3 > 1e-7)
    return not (has_neg and has_pos)


def triangulate_2d(pts):
    """Ear-clipping triangulation of a simple 2D polygon (returns CCW triangles of indices)."""
    n = len(pts)
    if n < 3:
        return []
    # Ensure CCW order
    idxs = list(range(n))
    if polygon_area_2d(pts) < 0:
        idxs.reverse()
    tris = []
    guard = 0
    while len(idxs) > 3 and guard < n * n + 20:
        guard += 1
        clipped = False
        m = len(idxs)
        for i in range(m):
            i0 = idxs[(i - 1) % m]
            i1 = idxs[i]
            i2 = idxs[(i + 1) % m]
            a, b, c = pts[i0], pts[i1], pts[i2]
            cross = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
            if cross <= 1e-7:
                continue
            ok = True
            for j in range(m):
                ij = idxs[j]
                if ij in (i0, i1, i2):
                    continue
                if _point_in_tri_2d(pts[ij], a, b, c):
                    ok = False
                    break
            if ok:
                tris.append((i0, i1, i2))
                idxs.pop(i)
                clipped = True
                break
        if not clipped:
            # Fallback fan for degenerate vertices
            for i in range(1, len(idxs) - 1):
                tris.append((idxs[0], idxs[i], idxs[i + 1]))
            break
    if len(idxs) == 3:
        tris.append((idxs[0], idxs[1], idxs[2]))
    return tris


class SceneBuilder:
    """
    Collects 3D geometry in ETSIIT STL coordinates (right-handed, Z up).
    Groups geometry by (layer_name, material_name) and exports both:
      - glTF 2.0 Binary (.glb) in standard right-handed Y-up (X=x, Y=z, Z=-y)
      - Wavefront .obj + .mtl in standard right-handed Y-up (X=x, Y=z, Z=-y)
    """

    def __init__(self, uv_scale=0.35):
        # layers[layer_name][mat_name] = list of (v0, v1, v2, n, uv0, uv1, uv2)
        self.layers = {}
        self.layer_order = []
        self.uv_scale = uv_scale

    def _bucket(self, layer, mat):
        if layer not in self.layers:
            self.layers[layer] = {}
            self.layer_order.append(layer)
        d = self.layers[layer]
        if mat not in d:
            d[mat] = []
        return d[mat]

    def add_tri(self, layer, mat, v0, v1, v2, uv0=None, uv1=None, uv2=None):
        n = v_norm(v_cross(v_sub(v1, v0), v_sub(v2, v0)))
        if uv0 is None or uv1 is None or uv2 is None:
            uv0, uv1, uv2 = self._box_uv(v0, v1, v2, n)
        self._bucket(layer, mat).append((v0, v1, v2, n, uv0, uv1, uv2))

    def add_quad(self, layer, mat, v0, v1, v2, v3, uv0=None, uv1=None, uv2=None, uv3=None):
        if uv0 is None:
            n = v_norm(v_cross(v_sub(v1, v0), v_sub(v2, v0)))
            uv0, uv1, uv2 = self._box_uv(v0, v1, v2, n)
            _, _, uv3 = self._box_uv(v0, v2, v3, n)
        self.add_tri(layer, mat, v0, v1, v2, uv0, uv1, uv2)
        self.add_tri(layer, mat, v0, v2, v3, uv0, uv2, uv3)

    def _box_uv(self, v0, v1, v2, n):
        s = self.uv_scale
        ax, ay, az = abs(n[0]), abs(n[1]), abs(n[2])
        if az >= ax and az >= ay:
            return ((v0[0] * s, v0[1] * s), (v1[0] * s, v1[1] * s), (v2[0] * s, v2[1] * s))
        elif ax >= ay:
            return ((v0[1] * s, v0[2] * s), (v1[1] * s, v1[2] * s), (v2[1] * s, v2[2] * s))
        else:
            return ((v0[0] * s, v0[2] * s), (v1[0] * s, v1[2] * s), (v2[0] * s, v2[2] * s))

    def add_prism(self, layer, mat, pts_2d, z0, z1, top_mat=None, bottom_mat=None, uv_scale_top=None):
        """Extrudes a 2D polygon from z0 to z1 with crisp outward normals."""
        if len(pts_2d) < 3 or z1 <= z0 + 1e-6:
            return
        pts = list(pts_2d)
        if polygon_area_2d(pts) < 0:
            pts.reverse()
        top_m = top_mat or mat
        bot_m = bottom_mat or mat
        tris = triangulate_2d(pts)
        s_top = uv_scale_top if uv_scale_top is not None else self.uv_scale

        # Top & bottom caps
        for i0, i1, i2 in tris:
            a, b, c = pts[i0], pts[i1], pts[i2]
            self.add_tri(
                layer, top_m,
                (a[0], a[1], z1), (b[0], b[1], z1), (c[0], c[1], z1),
                (a[0] * s_top, a[1] * s_top), (b[0] * s_top, b[1] * s_top), (c[0] * s_top, c[1] * s_top),
            )
            self.add_tri(
                layer, bot_m,
                (a[0], a[1], z0), (c[0], c[1], z0), (b[0], b[1], z0),
                (a[0] * s_top, a[1] * s_top), (c[0] * s_top, c[1] * s_top), (b[0] * s_top, b[1] * s_top),
            )

        # Side walls with continuous perimeter U coordinate
        u_acc = 0.0
        n = len(pts)
        for i in range(n):
            a = pts[i]
            b = pts[(i + 1) % n]
            seg = math.hypot(b[0] - a[0], b[1] - a[1])
            u0 = u_acc * self.uv_scale
            u1 = (u_acc + seg) * self.uv_scale
            v0_uv = z0 * self.uv_scale
            v1_uv = z1 * self.uv_scale
            u_acc += seg
            self.add_quad(
                layer, mat,
                (a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1),
                (u0, v0_uv), (u1, v0_uv), (u1, v1_uv), (u0, v1_uv),
            )

    def add_oriented_box(self, layer, mat, cx, cy, length, width, z0, z1, ux, uy, top_mat=None):
        """Box centered at (cx, cy) along unit vector (ux, uy) with size (length, width)."""
        vx, vy = -uy, ux
        hl, hw = length * 0.5, width * 0.5
        pts = [
            (cx - ux * hl - vx * hw, cy - uy * hl - vy * hw),
            (cx + ux * hl - vx * hw, cy + uy * hl - vy * hw),
            (cx + ux * hl + vx * hw, cy + uy * hl + vy * hw),
            (cx - ux * hl + vx * hw, cy - uy * hl + vy * hw),
        ]
        self.add_prism(layer, mat, pts, z0, z1, top_mat=top_mat)

    def add_wall(self, layer, mat, p0, p1, thickness, z0, z1, openings=None,
                 frame_mat="red_metal", glass_mat="glass", top_mat=None):
        """
        Adds a 3D wall between p0 and p1 with thickness and optional real 3D cutouts!
        openings: list of dicts:
          - {"t0": 0..1, "t1": 0..1, "z0": float, "z1": float, "kind": "window"|"door"|"open", "mullions": int}
        """
        dx = p1[0] - p0[0]
        dy = p1[1] - p0[1]
        L = math.hypot(dx, dy)
        if L < 1e-5 or z1 <= z0 + 1e-5:
            return
        ux, uy = dx / L, dy / L
        nx, ny = -uy, ux  # left normal
        ht = thickness * 0.5

        def rect_slab(s0, s1, za, zb, m=mat, tm=top_mat):
            if s1 - s0 < 1e-4 or zb - za < 1e-4:
                return
            ax, ay = p0[0] + ux * s0, p0[1] + uy * s0
            bx, by = p0[0] + ux * s1, p0[1] + uy * s1
            pts = [
                (ax - nx * ht, ay - ny * ht),
                (bx - nx * ht, by - ny * ht),
                (bx + nx * ht, by + ny * ht),
                (ax + nx * ht, ay + ny * ht),
            ]
            self.add_prism(layer, m, pts, za, zb, top_mat=tm)

        if not openings:
            rect_slab(0.0, L, z0, z1)
            return

        # Sort openings by t0
        ops = sorted(openings, key=lambda o: o["t0"])
        cursor = 0.0
        for op in ops:
            s0 = max(cursor, op["t0"] * L)
            s1 = min(L, op["t1"] * L)
            if s0 > cursor + 1e-4:
                rect_slab(cursor, s0, z0, z1)
            if s1 <= s0 + 1e-4:
                continue
            oz0 = max(z0, op.get("z0", z0))
            oz1 = min(z1, op.get("z1", z1))
            # Sill below opening
            if oz0 > z0 + 1e-4:
                rect_slab(s0, s1, z0, oz0)
            # Header/lintel above opening
            if oz1 < z1 - 1e-4:
                rect_slab(s0, s1, oz1, z1)

            kind = op.get("kind", "window")
            if kind == "window":
                ft = min(0.045, (s1 - s0) * 0.12, (oz1 - oz0) * 0.12)
                f_thick = thickness * 0.65
                # Outer frame (4 bars)
                def frame_bar(a0, a1, za, zb, th=f_thick, fm=frame_mat):
                    ax, ay = p0[0] + ux * a0, p0[1] + uy * a0
                    bx, by = p0[0] + ux * a1, p0[1] + uy * a1
                    hft = th * 0.5
                    pts = [
                        (ax - nx * hft, ay - ny * hft),
                        (bx - nx * hft, by - ny * hft),
                        (bx + nx * hft, by + ny * hft),
                        (ax + nx * hft, ay + ny * hft),
                    ]
                    self.add_prism(layer, fm, pts, za, zb)
                frame_bar(s0, s1, oz0, oz0 + ft)
                frame_bar(s0, s1, oz1 - ft, oz1)
                frame_bar(s0, s0 + ft, oz0 + ft, oz1 - ft)
                frame_bar(s1 - ft, s1, oz0 + ft, oz1 - ft)
                mullions = op.get("mullions", 0)
                for m_i in range(1, mullions + 1):
                    sm = s0 + (s1 - s0) * (m_i / float(mullions + 1))
                    frame_bar(sm - ft * 0.4, sm + ft * 0.4, oz0 + ft, oz1 - ft)
                if op.get("diag_bracing", False):
                    n_bays = max(1, mullions + 1)
                    bay_w = (s1 - s0) / float(n_bays)
                    for bi in range(n_bays):
                        bs0 = s0 + bi * bay_w
                        bs1 = bs0 + bay_w
                        bm = 0.5 * (bs0 + bs1)
                        pa = (p0[0] + ux * bs0, p0[1] + uy * bs0, oz0 + ft)
                        pb = (p0[0] + ux * bm,  p0[1] + uy * bm,  oz1 - ft)
                        pc = (p0[0] + ux * bs1, p0[1] + uy * bs1, oz0 + ft)
                        self._add_beam_3d(layer, frame_mat, pa, pb, 0.028)
                        self._add_beam_3d(layer, frame_mat, pb, pc, 0.028)
                # Glass pane (thin box in center)
                frame_bar(s0 + ft, s1 - ft, oz0 + ft, oz1 - ft, th=0.025, fm=glass_mat)
            elif kind == "door":
                ft = 0.045
                f_thick = thickness * 0.9
                def dbar(a0, a1, za, zb, th=f_thick, fm=frame_mat):
                    ax, ay = p0[0] + ux * a0, p0[1] + uy * a0
                    bx, by = p0[0] + ux * a1, p0[1] + uy * a1
                    hft = th * 0.5
                    pts = [
                        (ax - nx * hft, ay - ny * hft),
                        (bx - nx * hft, by - ny * hft),
                        (bx + nx * hft, by + ny * hft),
                        (ax + nx * hft, ay + ny * hft),
                    ]
                    self.add_prism(layer, fm, pts, za, zb)
                dbar(s0, s0 + ft, oz0, oz1)
                dbar(s1 - ft, s1, oz0, oz1)
                dbar(s0, s1, oz1 - ft, oz1)
                if op.get("leaf", False):
                    dbar(s0 + ft, s1 - ft, oz0, oz1 - ft, th=0.035, fm=op.get("leaf_mat", "wood"))
            cursor = s1
        if cursor < L - 1e-4:
            rect_slab(cursor, L, z0, z1)

    def add_cylinder(self, layer, mat, cx, cy, r, z0, z1, segs=20, top_mat=None):
        pts = [
            (cx + r * math.cos(2 * math.pi * i / segs), cy + r * math.sin(2 * math.pi * i / segs))
            for i in range(segs)
        ]
        self.add_prism(layer, mat, pts, z0, z1, top_mat=top_mat)

    def add_curved_wall(self, layer, mat, cx, cy, r_in, r_out, a0_deg, a1_deg, z0, z1,
                        segs=24, windows=None, frame_mat="red_metal", glass_mat="glass",
                        win_z_frac=(0.48, 0.80)):
        """Curved annular arc wall from a0_deg to a1_deg with optional window slots."""
        if segs < 2:
            segs = 2
        win_set = set(windows or [])
        for i in range(segs):
            t0 = math.radians(a0_deg + (a1_deg - a0_deg) * (i / float(segs)))
            t1 = math.radians(a0_deg + (a1_deg - a0_deg) * ((i + 1) / float(segs)))
            pts = [
                (cx + r_out * math.cos(t0), cy + r_out * math.sin(t0)),
                (cx + r_out * math.cos(t1), cy + r_out * math.sin(t1)),
                (cx + r_in * math.cos(t1), cy + r_in * math.sin(t1)),
                (cx + r_in * math.cos(t0), cy + r_in * math.sin(t0)),
            ]
            if i in win_set:
                h = z1 - z0
                wz0 = z0 + h * win_z_frac[0]
                wz1 = z0 + h * win_z_frac[1]
                self.add_prism(layer, mat, pts, z0, wz0)
                self.add_prism(layer, mat, pts, wz1, z1)
                r_mid = 0.5 * (r_in + r_out)
                gpts = [
                    (cx + (r_mid + 0.02) * math.cos(t0), cy + (r_mid + 0.02) * math.sin(t0)),
                    (cx + (r_mid + 0.02) * math.cos(t1), cy + (r_mid + 0.02) * math.sin(t1)),
                    (cx + (r_mid - 0.02) * math.cos(t1), cy + (r_mid - 0.02) * math.sin(t1)),
                    (cx + (r_mid - 0.02) * math.cos(t0), cy + (r_mid - 0.02) * math.sin(t0)),
                ]
                self.add_prism(layer, frame_mat, gpts, wz0, wz0 + 0.04)
                self.add_prism(layer, frame_mat, gpts, wz1 - 0.04, wz1)
                self.add_prism(layer, glass_mat, gpts, wz0 + 0.04, wz1 - 0.04)
            else:
                self.add_prism(layer, mat, pts, z0, z1)

    def add_stairs(self, layer, mat, p0, p1, width, z0, z1, steps=8, rail_mat=None):
        """Straight staircase ascending from p0 (z0) to p1 (z1) with solid steps."""
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(dx, dy)
        if L < 1e-4 or steps < 1:
            return
        ux, uy = dx / L, dy / L
        nx, ny = -uy, ux
        hw = width * 0.5
        dz = (z1 - z0) / float(steps)
        ds = L / float(steps)
        for i in range(steps):
            s0 = i * ds
            s1 = (i + 1) * ds
            sz0 = z0 + max(0.0, (i - 1) * dz)
            sz1 = z0 + (i + 1) * dz
            ax, ay = p0[0] + ux * s0, p0[1] + uy * s0
            bx, by = p0[0] + ux * s1, p0[1] + uy * s1
            pts = [
                (ax - nx * hw, ay - ny * hw),
                (bx - nx * hw, by - ny * hw),
                (bx + nx * hw, by + ny * hw),
                (ax + nx * hw, ay + ny * hw),
            ]
            self.add_prism(layer, mat, pts, sz0, sz1)
        if rail_mat:
            for side in (-1.0, 1.0):
                rx0, ry0 = p0[0] + nx * hw * side, p0[1] + ny * hw * side
                rx1, ry1 = p1[0] + nx * hw * side, p1[1] + ny * hw * side
                self.add_cylinder(layer, rail_mat, rx0, ry0, 0.03, z0, z0 + 0.45, segs=6)
                self.add_cylinder(layer, rail_mat, rx1, ry1, 0.03, z1, z1 + 0.45, segs=6)
                # Sloped handrail beam
                self._add_beam_3d(layer, rail_mat, (rx0, ry0, z0 + 0.42), (rx1, ry1, z1 + 0.42), 0.045)

    def add_spiral_stairs(self, layer, mat, cx, cy, r_in, r_out, z0, z1, turns=1.0, steps=16,
                          start_deg=0.0, rail_mat="red_metal"):
        """3D helical spiral staircase with central core column, wedge treads, and handrail."""
        self.add_cylinder(layer, mat, cx, cy, r_in, z0, z1 + 0.15, segs=12)
        dz = (z1 - z0) / float(steps)
        da = (360.0 * turns) / float(steps)
        prev_rail = None
        for i in range(steps):
            a0 = math.radians(start_deg + i * da)
            a1 = math.radians(start_deg + (i + 1.05) * da)
            sz0 = z0 + i * dz
            sz1 = sz0 + max(dz * 0.85, 0.08)
            pts = [
                (cx + r_in * math.cos(a0), cy + r_in * math.sin(a0)),
                (cx + r_out * math.cos(a0), cy + r_out * math.sin(a0)),
                (cx + r_out * math.cos(a1), cy + r_out * math.sin(a1)),
                (cx + r_in * math.cos(a1), cy + r_in * math.sin(a1)),
            ]
            self.add_prism(layer, mat, pts, sz0, sz1)
            if rail_mat:
                am = 0.5 * (a0 + a1)
                rx, ry = cx + (r_out - 0.06) * math.cos(am), cy + (r_out - 0.06) * math.sin(am)
                pt = (rx, ry, sz1 + 0.40)
                if i % 2 == 0:
                    self.add_cylinder(layer, rail_mat, rx, ry, 0.022, sz1, sz1 + 0.42, segs=6)
                if prev_rail is not None:
                    self._add_beam_3d(layer, rail_mat, prev_rail, pt, 0.035)
                prev_rail = pt

    def _add_beam_3d(self, layer, mat, p0, p1, r):
        dx, dy, dz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        l = math.sqrt(dx * dx + dy * dy + dz * dz)
        if l < 1e-5:
            return
        d = (dx / l, dy / l, dz / l)
        up = (0.0, 0.0, 1.0) if abs(d[2]) < 0.9 else (1.0, 0.0, 0.0)
        s1 = v_norm(v_cross(d, up))
        s2 = v_norm(v_cross(d, s1))
        offs = [
            (s1[0] * r + s2[0] * r, s1[1] * r + s2[1] * r, s1[2] * r + s2[2] * r),
            (-s1[0] * r + s2[0] * r, -s1[1] * r + s2[1] * r, -s1[2] * r + s2[2] * r),
            (-s1[0] * r - s2[0] * r, -s1[1] * r - s2[1] * r, -s1[2] * r - s2[2] * r),
            (s1[0] * r - s2[0] * r, s1[1] * r - s2[1] * r, s1[2] * r - s2[2] * r),
        ]
        a = [(p0[0] + o[0], p0[1] + o[1], p0[2] + o[2]) for o in offs]
        b = [(p1[0] + o[0], p1[1] + o[1], p1[2] + o[2]) for o in offs]
        for i in range(4):
            j = (i + 1) % 4
            self.add_quad(layer, mat, a[i], a[j], b[j], b[i])

    def add_railing(self, layer, mat, p0, p1, z0, height=0.58, post_spacing=1.2):
        """Architectural steel balcony railing with vertical posts & horizontal bars."""
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(dx, dy)
        if L < 0.05:
            return
        n_posts = max(2, int(round(L / post_spacing)) + 1)
        for i in range(n_posts):
            t = i / float(n_posts - 1)
            px, py = p0[0] + dx * t, p0[1] + dy * t
            self.add_cylinder(layer, mat, px, py, 0.032, z0, z0 + height, segs=6)
        self._add_beam_3d(layer, mat, (p0[0], p0[1], z0 + height), (p1[0], p1[1], z0 + height), 0.035)
        self._add_beam_3d(layer, mat, (p0[0], p0[1], z0 + height * 0.55), (p1[0], p1[1], z0 + height * 0.55), 0.022)
        self._add_beam_3d(layer, mat, (p0[0], p0[1], z0 + 0.08), (p1[0], p1[1], z0 + 0.08), 0.022)

    def add_tree(self, layer, cx, cy, z0, size=1.0):
        """Clean architectural maquette tree."""
        self.add_cylinder(layer, "wood", cx, cy, 0.13 * size, z0, z0 + 0.95 * size, segs=7)
        # Two stacked faceted foliage canopies
        for k, (r, za, zb) in enumerate([(0.85 * size, 0.75 * size, 1.55 * size),
                                         (0.62 * size, 1.35 * size, 2.25 * size)]):
            segs = 8
            zmid = 0.5 * (za + zb)
            ring = [
                (cx + r * math.cos(2 * math.pi * i / segs + k * 0.35),
                 cy + r * math.sin(2 * math.pi * i / segs + k * 0.35),
                 z0 + zmid)
                for i in range(segs)
            ]
            top = (cx, cy, z0 + zb)
            bot = (cx, cy, z0 + za)
            for i in range(segs):
                j = (i + 1) % segs
                self.add_tri(layer, "foliage", ring[i], ring[j], top)
                self.add_tri(layer, "foliage", ring[j], ring[i], bot)

    # ------------------------------------------------------------------ coordinate transform
    @staticmethod
    def to_yup(p):
        """Right-handed Z-up (x, y, z) -> Right-handed Y-up (x, z, -y)."""
        return (p[0], p[2], -p[1])

    # ------------------------------------------------------------------ stats
    def stats(self):
        total = 0
        per_layer = {}
        for lname in self.layer_order:
            c = sum(len(ts) for ts in self.layers[lname].values())
            per_layer[lname] = c
            total += c
        return total, per_layer

    # ------------------------------------------------------------------ OBJ + MTL export
    def export_obj_mtl(self, obj_path, mtl_path, tex_rel_dir="textures"):
        used_mats = set()
        for lname in self.layer_order:
            for m in self.layers[lname]:
                used_mats.add(m)

        # Write MTL
        with open(mtl_path, "w", encoding="utf-8") as fm:
            fm.write("# ETSIIT 3D Detailed Model Materials\n")
            for m in sorted(used_mats):
                rough, metal, col, alpha_mode = MATERIALS[m]
                fm.write(f"\nnewmtl {m}\n")
                fm.write(f"Ka 0.20 0.20 0.20\n")
                fm.write(f"Kd {col[0]:.3f} {col[1]:.3f} {col[2]:.3f}\n")
                spec = max(0.05, 1.0 - rough) * 0.6
                fm.write(f"Ks {spec:.3f} {spec:.3f} {spec:.3f}\n")
                fm.write(f"Ns {int((1.0 - rough) * 180 + 10)}\n")
                fm.write(f"d {col[3]:.3f}\n")
                fm.write(f"illum 2\n")
                fm.write(f"map_Kd {tex_rel_dir}/{m}.png\n")

        mtl_name = os.path.basename(mtl_path)
        with open(obj_path, "w", encoding="utf-8") as fo:
            fo.write(f"# ETSIIT 3D Architectural Model (Y-up right-handed)\n")
            fo.write(f"mtllib {mtl_name}\n")
            v_idx = 1
            for lname in self.layer_order:
                fo.write(f"\no {lname}\n")
                for m, tris in self.layers[lname].items():
                    if not tris:
                        continue
                    fo.write(f"g {lname}_{m}\n")
                    fo.write(f"usemtl {m}\n")
                    for v0, v1, v2, n, uv0, uv1, uv2 in tris:
                        p0, p1, p2 = self.to_yup(v0), self.to_yup(v1), self.to_yup(v2)
                        ny = self.to_yup(n)
                        fo.write(f"v {p0[0]:.4f} {p0[1]:.4f} {p0[2]:.4f}\n")
                        fo.write(f"v {p1[0]:.4f} {p1[1]:.4f} {p1[2]:.4f}\n")
                        fo.write(f"v {p2[0]:.4f} {p2[1]:.4f} {p2[2]:.4f}\n")
                        fo.write(f"vt {uv0[0]:.4f} {uv0[1]:.4f}\n")
                        fo.write(f"vt {uv1[0]:.4f} {uv1[1]:.4f}\n")
                        fo.write(f"vt {uv2[0]:.4f} {uv2[1]:.4f}\n")
                        fo.write(f"vn {ny[0]:.4f} {ny[1]:.4f} {ny[2]:.4f}\n")
                        vn_idx = (v_idx - 1) // 3 + 1
                        fo.write(f"f {v_idx}/{v_idx}/{vn_idx} {v_idx+1}/{v_idx+1}/{vn_idx} {v_idx+2}/{v_idx+2}/{vn_idx}\n")
                        v_idx += 3

    # ------------------------------------------------------------------ GLB (glTF 2.0) export
    def export_glb(self, glb_path, textures_png_map):
        bin_buf = bytearray()

        def pad4(b):
            rem = len(b) % 4
            if rem:
                b.extend(b"\x00" * (4 - rem))

        def add_view(raw_bytes, target=None):
            pad4(bin_buf)
            offset = len(bin_buf)
            bin_buf.extend(raw_bytes)
            bv = {"buffer": 0, "byteOffset": offset, "byteLength": len(raw_bytes)}
            if target is not None:
                bv["target"] = target
            buffer_views.append(bv)
            return len(buffer_views) - 1

        buffer_views = []
        accessors = []
        images = []
        textures = []
        materials = []
        mat_to_idx = {}

        # Used materials in deterministic order
        used_mats = []
        for lname in self.layer_order:
            for m in self.layers[lname]:
                if m not in mat_to_idx and self.layers[lname][m]:
                    mat_to_idx[m] = len(used_mats)
                    used_mats.append(m)

        samplers = [{"magFilter": 9729, "minFilter": 9987, "wrapS": 10497, "wrapT": 10497}]

        for m in used_mats:
            png_bytes = textures_png_map[m]
            bv_img = add_view(png_bytes)
            img_idx = len(images)
            images.append({"bufferView": bv_img, "mimeType": "image/png", "name": m})
            tex_idx = len(textures)
            textures.append({"sampler": 0, "source": img_idx, "name": m})

            rough, metal, col, alpha_mode = MATERIALS[m]
            mat_def = {
                "name": m,
                "pbrMetallicRoughness": {
                    "baseColorTexture": {"index": tex_idx},
                    "baseColorFactor": col,
                    "metallicFactor": metal,
                    "roughnessFactor": rough,
                },
                "doubleSided": True,
            }
            if alpha_mode == "BLEND":
                mat_def["alphaMode"] = "BLEND"
            materials.append(mat_def)

        meshes = []
        nodes = []
        root_children = []

        for lname in self.layer_order:
            prims = []
            for m, tris in self.layers[lname].items():
                if not tris:
                    continue
                pos_bytes = bytearray()
                nrm_bytes = bytearray()
                uv_bytes = bytearray()
                idx_bytes = bytearray()

                pmin = [1e9, 1e9, 1e9]
                pmax = [-1e9, -1e9, -1e9]
                vcount = len(tris) * 3

                vi = 0
                for v0, v1, v2, n, uv0, uv1, uv2 in tris:
                    ny = self.to_yup(n)
                    for vp, uv in ((self.to_yup(v0), uv0), (self.to_yup(v1), uv1), (self.to_yup(v2), uv2)):
                        pos_bytes.extend(struct.pack("<fff", vp[0], vp[1], vp[2]))
                        nrm_bytes.extend(struct.pack("<fff", ny[0], ny[1], ny[2]))
                        uv_bytes.extend(struct.pack("<ff", uv[0], 1.0 - uv[1]))
                        for k in range(3):
                            if vp[k] < pmin[k]:
                                pmin[k] = vp[k]
                            if vp[k] > pmax[k]:
                                pmax[k] = vp[k]
                    idx_bytes.extend(struct.pack("<III", vi, vi + 1, vi + 2))
                    vi += 3

                bv_pos = add_view(pos_bytes, 34962)
                bv_nrm = add_view(nrm_bytes, 34962)
                bv_uv = add_view(uv_bytes, 34962)
                bv_idx = add_view(idx_bytes, 34963)

                acc_pos = len(accessors)
                accessors.append({
                    "bufferView": bv_pos, "componentType": 5126, "count": vcount,
                    "type": "VEC3", "min": pmin, "max": pmax
                })
                acc_nrm = len(accessors)
                accessors.append({
                    "bufferView": bv_nrm, "componentType": 5126, "count": vcount, "type": "VEC3"
                })
                acc_uv = len(accessors)
                accessors.append({
                    "bufferView": bv_uv, "componentType": 5126, "count": vcount, "type": "VEC2"
                })
                acc_idx = len(accessors)
                accessors.append({
                    "bufferView": bv_idx, "componentType": 5125, "count": vcount, "type": "SCALAR"
                })

                prims.append({
                    "attributes": {"POSITION": acc_pos, "NORMAL": acc_nrm, "TEXCOORD_0": acc_uv},
                    "indices": acc_idx,
                    "material": mat_to_idx[m],
                })

            if prims:
                mesh_idx = len(meshes)
                meshes.append({"name": lname, "primitives": prims})
                node_idx = len(nodes)
                nodes.append({"name": lname, "mesh": mesh_idx})
                root_children.append(node_idx)

        root_idx = len(nodes)
        nodes.append({"name": "ETSIIT_Campus", "children": root_children})

        pad4(bin_buf)
        gltf = {
            "asset": {"version": "2.0", "generator": "ETSIIT 3D Architectural Builder"},
            "scene": 0,
            "scenes": [{"name": "ETSIIT", "nodes": [root_idx]}],
            "nodes": nodes,
            "meshes": meshes,
            "materials": materials,
            "textures": textures,
            "images": images,
            "samplers": samplers,
            "accessors": accessors,
            "bufferViews": buffer_views,
            "buffers": [{"byteLength": len(bin_buf)}],
        }
        json_bytes = json.dumps(gltf, separators=(",", ":")).encode("utf-8")
        while len(json_bytes) % 4 != 0:
            json_bytes += b" "

        total_len = 12 + 8 + len(json_bytes) + 8 + len(bin_buf)
        with open(glb_path, "wb") as f:
            f.write(struct.pack("<III", 0x46546C67, 2, total_len))
            f.write(struct.pack("<II", len(json_bytes), 0x4E4F534A))
            f.write(json_bytes)
            f.write(struct.pack("<II", len(bin_buf), 0x004E4942))
            f.write(bin_buf)

    # ------------------------------------------------------------------ Unity runtime bundle (.bytes)
    def export_unity_bundle(self, bundle_path, textures_png_map):
        """
        Exporta un paquete binario compacto (ETSIIT3D v1) listo para cargarse directamente
        en Unity desde Resources/Totem/EtsiitDetailed.bytes:
          - 17 texturas PNG embebidas (con su alpha).
          - 8 capas independientes por planta, con vértices deduplicados en coordenadas STL,
            normales, UVs y sombreado direccional+hemisférico+AO precalculado en color de vértice.
        """
        used_mats = []
        mat_to_idx = {}
        for lname in self.layer_order:
            for m in self.layers[lname]:
                if m not in mat_to_idx and self.layers[lname][m]:
                    mat_to_idx[m] = len(used_mats)
                    used_mats.append(m)

        # Luces arquitectónicas suaves (clave solar + relleno cielo + oclusión por altura)
        l1 = v_norm((0.45, -0.55, 0.72))
        l2 = v_norm((-0.55, 0.42, 0.55))

        out = bytearray()
        out.extend(b"ETSIIT3D")
        out.extend(struct.pack("<III", 1, len(used_mats), len(self.layer_order)))

        # 1) Texturas embebidas
        for m in used_mats:
            nb = m.encode("utf-8")
            png = textures_png_map[m]
            alpha = MATERIALS[m][2][3]
            out.extend(struct.pack("<H", len(nb)))
            out.extend(nb)
            out.extend(struct.pack("<fI", alpha, len(png)))
            out.extend(png)

        # 2) Capas (una malla por planta)
        for lname in self.layer_order:
            lb = lname.encode("utf-8")
            out.extend(struct.pack("<H", len(lb)))
            out.extend(lb)

            v_map = {}
            verts = []
            submeshes = []

            for m, tris in self.layers[lname].items():
                if not tris:
                    continue
                t_idx = mat_to_idx[m]
                indices = []
                for v0, v1, v2, n, uv0, uv1, uv2 in tris:
                    # Sombreado rico en 3D (luz clave + relleno + hemisferio + ligera calidez solar)
                    d1 = max(0.0, n[0] * l1[0] + n[1] * l1[1] + n[2] * l1[2])
                    d2 = max(0.0, n[0] * l2[0] + n[1] * l2[1] + n[2] * l2[2])
                    hemi = 0.42 + 0.14 * n[2]
                    base_sh = hemi + 0.48 * d1 + 0.16 * d2
                    for vp, uv in ((v0, uv0), (v1, uv1), (v2, uv2)):
                        # Ligera oclusión ambiental cerca de cotas de suelo de cada planta
                        z_mod = (vp[2] + 3.405) % 1.7025
                        ao = 0.88 + 0.12 * min(1.0, z_mod / 0.45) if abs(n[2]) < 0.7 else 1.0
                        sh = max(0.32, min(1.08, base_sh * ao))
                        # Calidez solar sutil en caras iluminadas, frescura azulada en sombras
                        cr = int(min(255, max(0, round(sh * (255.0 + 6.0 * d1 - 6.0 * (1.0 - d1))))))
                        cg = int(min(255, max(0, round(sh * 255.0))))
                        cb = int(min(255, max(0, round(sh * (255.0 - 5.0 * d1 + 8.0 * (1.0 - d1))))))

                        key = (
                            round(vp[0], 4), round(vp[1], 4), round(vp[2], 4),
                            round(n[0], 3), round(n[1], 3), round(n[2], 3),
                            round(uv[0], 4), round(uv[1], 4),
                            cr, cg, cb,
                        )
                        vi = v_map.get(key)
                        if vi is None:
                            vi = len(verts)
                            v_map[key] = vi
                            verts.append((vp[0], vp[1], vp[2], n[0], n[1], n[2], uv[0], uv[1], cr, cg, cb, 255))
                        indices.append(vi)
                submeshes.append((t_idx, indices))

            out.extend(struct.pack("<I", len(verts)))
            for vx, vy, vz, nx, ny, nz, u, v, cr, cg, cb, ca in verts:
                out.extend(struct.pack("<ffffffffBBBB", vx, vy, vz, nx, ny, nz, u, v, cr, cg, cb, ca))

            out.extend(struct.pack("<I", len(submeshes)))
            for t_idx, indices in submeshes:
                out.extend(struct.pack("<II", t_idx, len(indices)))
                out.extend(struct.pack(f"<{len(indices)}I", *indices))

        os.makedirs(os.path.dirname(bundle_path), exist_ok=True)
        with open(bundle_path, "wb") as f:
            f.write(out)
