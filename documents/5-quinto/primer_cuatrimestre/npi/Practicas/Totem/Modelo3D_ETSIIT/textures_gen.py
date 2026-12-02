"""
Generador mejorado de texturas PBR procedurales (512x512) con relieve simulado,
ruido multi-octava (value noise suavizado), juntas biseladas con sombra/luz,
variación tonal natural y micro-grano arquitectónico para evitar superficies planas.
"""

import math
import os
import struct
import zlib


def clamp(v, lo=0, hi=255):
    return lo if v < lo else (hi if v > hi else int(v))


def save_png_rgb(path, w, h, rgb_bytes):
    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xffffffff)
    raw = bytearray()
    stride = w * 3
    for y in range(h):
        raw.append(0)
        raw.extend(rgb_bytes[y * stride:(y + 1) * stride])
    ihdr = struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0)
    png = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', ihdr) + chunk(b'IDAT', zlib.compress(bytes(raw), 6)) + chunk(b'IEND', b'')
    with open(path, 'wb') as f:
        f.write(png)
    return png


def _h2(x, y):
    n = (x * 374761393 + y * 668265263) & 0xffffffff
    n = ((n ^ (n >> 13)) * 1274126177) & 0xffffffff
    return ((n ^ (n >> 16)) & 0xffffff) * (1.0 / 16777215.0)


def _make_smooth_grid(size, cells, seed=0):
    """Precalcula un mapa de ruido suave tileable (periódico) de size x size con resolución cells."""
    g = [[_h2((cx + seed * 17) % cells, (cy + seed * 31) % cells) for cx in range(cells)] for cy in range(cells)]
    out = [0.0] * (size * size)
    inv_step = cells / float(size)
    for y in range(size):
        fy = y * inv_step
        y0 = int(fy) % cells
        y1 = (y0 + 1) % cells
        ty = fy - int(fy)
        sy = ty * ty * (3.0 - 2.0 * ty)
        row0, row1 = g[y0], g[y1]
        base = y * size
        for x in range(size):
            fx = x * inv_step
            x0 = int(fx) % cells
            x1 = (x0 + 1) % cells
            tx = fx - int(fx)
            sx = tx * tx * (3.0 - 2.0 * tx)
            a = row0[x0] + (row0[x1] - row0[x0]) * sx
            b = row1[x0] + (row1[x1] - row1[x0]) * sx
            out[base + x] = a + (b - a) * sy
    return out


def _fbm_map(size, seed=1):
    """Mapa FBM tileable de 3 octavas (suave, medio, fino) en [0..1], rapidísimo de reutilizar."""
    n1 = _make_smooth_grid(size, 8, seed)
    n2 = _make_smooth_grid(size, 24, seed + 13)
    n3 = _make_smooth_grid(size, 64, seed + 29)
    return [0.55 * n1[i] + 0.30 * n2[i] + 0.15 * n3[i] for i in range(size * size)]


def generate_all_textures(out_dir, size=512):
    """Genera las 17 texturas PBR mejoradas en PNG y devuelve {name: png_bytes}."""
    os.makedirs(out_dir, exist_ok=True)
    result = {}

    # Reutilizar mapas FBM precalculados (veloz y natural!)
    fbm_a = _fbm_map(size, 1)
    fbm_b = _fbm_map(size, 7)
    fbm_c = _fbm_map(size, 19)
    fine = [_h2(i % size, i // size) - 0.5 for i in range(size * size)]

    def emit(name, buf):
        png = save_png_rgb(os.path.join(out_dir, f"{name}.png"), size, size, bytes(buf))
        result[name] = png

    # ------------------------------------------------------------------ 1. BRICK (Ladrillo cara vista con bisel)
    buf = bytearray(size * size * 3)
    row_h = max(8, size // 16)   # 32 px a 512
    bw = max(24, size // 5)      # 102 px
    for y in range(size):
        row = y // row_h
        ly = y % row_h
        shift = (row % 2) * (bw // 2)
        for x in range(size):
            idx = y * size + x
            ox = (x + shift) % size
            col = ox // bw
            lx = ox % bw
            f = fbm_a[idx] - 0.5
            gr = fine[idx] * 14.0
            if ly < 3 or lx < 3:
                # Mortero hundido con sombra superior
                sh = -14.0 if (ly == 0 or lx == 0) else 4.0
                r = 186 + f * 22 + gr * 0.6 + sh
                g = 172 + f * 20 + gr * 0.6 + sh
                b = 158 + f * 18 + gr * 0.6 + sh
            else:
                # Ladrillo con variación cálida entre piezas + bisel luz arriba / sombra abajo
                v = (_h2(col * 17 + 3, row * 31 + 7) - 0.5) * 34.0
                bevel = 10.0 if (ly == 3 or lx == 3) else (-10.0 if (ly == row_h - 1 or lx == bw - 1) else 0.0)
                r = 158 + v + f * 26 + gr + bevel
                g = 80 + v * 0.52 + f * 18 + gr * 0.65 + bevel * 0.7
                b = 64 + v * 0.40 + f * 14 + gr * 0.55 + bevel * 0.6
            o = idx * 3
            buf[o], buf[o+1], buf[o+2] = clamp(r), clamp(g), clamp(b)
    emit("brick", buf)

    # ------------------------------------------------------------------ 2. PLASTER WHITE (Aplacado de piedra/revoco)
    buf = bytearray(size * size * 3)
    ph, pw = size // 2, size // 2
    for y in range(size):
        ly = y % ph
        py_i = y // ph
        for x in range(size):
            idx = y * size + x
            lx = x % pw
            px_i = x // pw
            f = (fbm_b[idx] - 0.5) * 20.0
            gr = fine[idx] * 9.0
            pv = (_h2(px_i * 11 + 2, py_i * 23 + 5) - 0.5) * 10.0
            if ly < 2 or lx < 2:
                base = 194.0
            elif ly == 2 or lx == 2:
                base = 240.0
            else:
                base = 231.0 + pv + f
            o = idx * 3
            buf[o] = clamp(base + gr)
            buf[o+1] = clamp(base - 2.0 + gr)
            buf[o+2] = clamp(base - 8.0 + gr)
    emit("plaster_white", buf)

    # ------------------------------------------------------------------ 3. FACADE BLUE (Gresite / azulejo azul ETSIIT!)
    buf = bytearray(size * size * 3)
    tile = max(8, size // 16)  # cuadrícula nítida de azulejos cuadrados 16x16
    for y in range(size):
        ty = y // tile
        ly = y % tile
        for x in range(size):
            idx = y * size + x
            tx = x // tile
            lx = x % tile
            f = (fbm_c[idx] - 0.5) * 14.0
            gr = fine[idx] * 6.0
            if ly < 2 or lx < 2:
                # Junta clara fina entre azulejos
                r, g, b = 152 + gr, 162 + gr, 178 + gr
            else:
                tv = (_h2(tx * 29 + 5, ty * 43 + 11) - 0.5) * 20.0
                # Brillo cerámico sutil en diagonal dentro de cada azulejo
                glint = 12.0 * max(0.0, 1.0 - abs((lx + ly) / float(tile) - 0.55) * 2.5)
                bevel = 8.0 if (ly == 2 or lx == 2) else (-7.0 if (ly == tile - 1 or lx == tile - 1) else 0.0)
                r = 30 + tv * 0.45 + f * 0.5 + glint + bevel + gr
                g = 58 + tv * 0.65 + f * 0.7 + glint + bevel + gr
                b = 142 + tv * 0.90 + f + glint * 1.1 + bevel + gr
            o = idx * 3
            buf[o], buf[o+1], buf[o+2] = clamp(r), clamp(g), clamp(b)
    emit("facade_blue", buf)

    # ------------------------------------------------------------------ 4. CONCRETE (Hormigón visto encofrado)
    buf = bytearray(size * size * 3)
    cw, ch = size // 4, size // 4
    for y in range(size):
        ly = y % ch
        cy_i = y // ch
        for x in range(size):
            idx = y * size + x
            lx = x % cw
            cx_i = x // cw
            f = (fbm_a[idx] - 0.5) * 26.0
            gr = fine[idx] * 14.0
            pv = (_h2(cx_i * 19, cy_i * 37) - 0.5) * 14.0
            # Agujero de tirante de encofrado con sombra circular
            dx_t = lx - cw * 0.5
            dy_t = ly - ch * 0.5
            d2 = dx_t * dx_t + dy_t * dy_t
            if d2 < 9.0:
                base = 126.0 + d2 * 3.0
            elif d2 < 20.0:
                base = 176.0 + f * 0.5
            elif ly < 2 or lx < 2:
                base = 154.0 + f * 0.4
            elif ly == 2 or lx == 2:
                base = 208.0 + f * 0.5
            else:
                base = 192.0 + pv + f
            o = idx * 3
            buf[o] = clamp(base + gr)
            buf[o+1] = clamp(base - 1.5 + gr)
            buf[o+2] = clamp(base - 4.0 + gr)
    emit("concrete", buf)

    # ------------------------------------------------------------------ 5. INTERIOR WALL (Tabique crema texturizado)
    buf = bytearray(size * size * 3)
    for idx in range(size * size):
        f = (fbm_b[idx] - 0.5) * 18.0
        gr = fine[idx] * 9.0
        o = idx * 3
        buf[o] = clamp(226 + f + gr)
        buf[o+1] = clamp(216 + f * 0.95 + gr)
        buf[o+2] = clamp(180 + f * 0.8 + gr)
    emit("interior_wall", buf)

    # ------------------------------------------------------------------ 6 & 7. FLOOR INTERIOR / CLASSROOM (Terrazo real)
    for fname, base_tone in (("floor_interior", 206.0), ("floor_classroom", 188.0)):
        buf = bytearray(size * size * 3)
        tl = size // 8
        for y in range(size):
            ly = y % tl
            ty = y // tl
            for x in range(size):
                idx = y * size + x
                lx = x % tl
                tx = x // tl
                f = (fbm_c[idx] - 0.5) * 14.0
                tv = (_h2(tx * 13 + 7, ty * 29 + 3) - 0.5) * 12.0
                # Motas de terrazo (piedrecillas claras y oscuras)
                sp = _h2((x // 2) * 31 + 1, (y // 2) * 17 + 9)
                speck = -22.0 if sp < 0.05 else (16.0 if sp > 0.95 else 0.0)
                gr = fine[idx] * 7.0
                if ly < 2 or lx < 2:
                    v = base_tone - 32.0 + gr * 0.5
                else:
                    v = base_tone + tv + f + speck + gr
                o = idx * 3
                buf[o] = clamp(v)
                buf[o+1] = clamp(v + 1.0)
                buf[o+2] = clamp(v + 3.5)
        emit(fname, buf)

    # ------------------------------------------------------------------ 8 & 9. ROOF GRAVEL (Grava arena arquitectónica)
    for rname, col_base in (("roof_grey", (174.0, 154.0, 126.0)), ("roof_edif_a", (166.0, 146.0, 118.0))):
        buf = bytearray(size * size * 3)
        seam_s = size // 4
        for y in range(size):
            ly = y % seam_s
            for x in range(size):
                idx = y * size + x
                lx = x % seam_s
                f = (fbm_a[idx] - 0.5) * 26.0
                pebble = (_h2((x // 2) * 23, (y // 2) * 41) - 0.5) * 28.0
                gr = fine[idx] * 16.0
                k = 0.87 if (ly < 2 or lx < 2) else 1.0
                o = idx * 3
                buf[o] = clamp((col_base[0] + f + pebble + gr) * k)
                buf[o+1] = clamp((col_base[1] + f * 0.9 + pebble * 0.9 + gr) * k)
                buf[o+2] = clamp((col_base[2] + f * 0.8 + pebble * 0.8 + gr) * k)
        emit(rname, buf)

    # ------------------------------------------------------------------ 10. GLASS (Cristal arquitectónico reflectante)
    buf = bytearray(size * size * 3)
    for y in range(size):
        t = y / float(size)
        for x in range(size):
            idx = y * size + x
            f = (fbm_b[idx] - 0.5) * 14.0
            r = 28 + 44 * t + f * 0.5
            g = 46 + 58 * t + f * 0.7
            b = 70 + 72 * t + f
            streak = ((x - y * 0.72) % (size // 3)) / float(size // 3)
            if streak < 0.14:
                k = (1.0 - streak / 0.14) * 0.42
                r += (218 - r) * k
                g += (232 - g) * k
                b += (245 - b) * k
            elif 0.22 < streak < 0.28:
                k = (1.0 - abs(streak - 0.25) / 0.03) * 0.22
                r += (195 - r) * k
                g += (215 - g) * k
                b += (230 - b) * k
            o = idx * 3
            buf[o], buf[o+1], buf[o+2] = clamp(r), clamp(g), clamp(b)
    emit("glass", buf)

    # ------------------------------------------------------------------ 11. RED METAL (Acero lacado burdeos ETSIIT)
    buf = bytearray(size * size * 3)
    for y in range(size):
        row_s = (_h2(y, 99) - 0.5) * 10.0
        for x in range(size):
            idx = y * size + x
            f = (fbm_c[idx] - 0.5) * 16.0
            gr = fine[idx] * 8.0
            o = idx * 3
            buf[o] = clamp(150 + f + row_s + gr)
            buf[o+1] = clamp(34 + f * 0.4 + row_s * 0.3 + gr * 0.5)
            buf[o+2] = clamp(36 + f * 0.4 + row_s * 0.3 + gr * 0.5)
    emit("red_metal", buf)

    # ------------------------------------------------------------------ 12. WOOD (Madera con vetas y tablones)
    buf = bytearray(size * size * 3)
    plank = size // 8
    for y in range(size):
        for x in range(size):
            idx = y * size + x
            px = x % plank
            p_id = x // plank
            pv = (_h2(p_id * 19, 7) - 0.5) * 18.0
            ring = math.sin((x * 0.16 + fbm_a[idx] * 5.0 + p_id * 2.1)) * 14.0
            gr = fine[idx] * 8.0
            seam = -35.0 if px < 2 else 0.0
            o = idx * 3
            buf[o] = clamp(154 + pv + ring + seam + gr)
            buf[o+1] = clamp(98 + pv * 0.7 + ring * 0.7 + seam * 0.8 + gr * 0.8)
            buf[o+2] = clamp(56 + pv * 0.5 + ring * 0.5 + seam * 0.6 + gr * 0.6)
    emit("wood", buf)

    # ------------------------------------------------------------------ 13. PAVING (Losas exteriores con bisel)
    buf = bytearray(size * size * 3)
    tl = size // 8
    for y in range(size):
        ly = y % tl
        ty = y // tl
        for x in range(size):
            idx = y * size + x
            lx = x % tl
            tx = x // tl
            f = (fbm_b[idx] - 0.5) * 20.0
            tv = (_h2(tx * 17 + 1, ty * 23 + 3) - 0.5) * 14.0
            gr = fine[idx] * 10.0
            if ly < 2 or lx < 2:
                v = 166.0 + gr * 0.5
            elif ly == 2 or lx == 2:
                v = 228.0 + f * 0.4
            elif ly == tl - 1 or lx == tl - 1:
                v = 198.0 + f * 0.4
            else:
                v = 214.0 + tv + f + gr
            o = idx * 3
            buf[o], buf[o+1], buf[o+2] = clamp(v), clamp(v - 2.0), clamp(v - 5.0)
    emit("paving", buf)

    # ------------------------------------------------------------------ 14. PLAZA OCHRE (Albero / adoquín ocre cálido)
    buf = bytearray(size * size * 3)
    for y in range(size):
        for x in range(size):
            idx = y * size + x
            f = (fbm_a[idx] - 0.5) * 32.0
            f2 = (fbm_c[idx] - 0.5) * 22.0
            peb = (_h2((x // 2) * 19, (y // 2) * 37) - 0.5) * 24.0
            gr = fine[idx] * 16.0
            o = idx * 3
            buf[o] = clamp(222 + f + f2 * 0.5 + peb * 0.7 + gr)
            buf[o+1] = clamp(156 + f * 0.8 + f2 * 0.4 + peb * 0.6 + gr * 0.8)
            buf[o+2] = clamp(78 + f * 0.5 + f2 * 0.3 + peb * 0.4 + gr * 0.5)
    emit("plaza_ochre", buf)

    # ------------------------------------------------------------------ 15. GRASS (Césped frondoso multi-escala)
    buf = bytearray(size * size * 3)
    for y in range(size):
        for x in range(size):
            idx = y * size + x
            f = fbm_a[idx]
            f2 = fbm_c[idx]
            blade = (_h2(x, y // 2) - 0.5) * 26.0
            o = idx * 3
            buf[o] = clamp(46 + f * 38 + f2 * 16 + blade * 0.6)
            buf[o+1] = clamp(96 + f * 52 + f2 * 24 + blade)
            buf[o+2] = clamp(32 + f * 22 + f2 * 10 + blade * 0.4)
    emit("grass", buf)

    # ------------------------------------------------------------------ 16. PLINTH DARK (Asfalto / zócalo oscuro granulado)
    buf = bytearray(size * size * 3)
    for y in range(size):
        for x in range(size):
            idx = y * size + x
            f = (fbm_b[idx] - 0.5) * 20.0
            gr = fine[idx] * 18.0
            speck = 16.0 if _h2(x * 7, y * 13) > 0.94 else 0.0
            v = 66.0 + f + gr + speck
            o = idx * 3
            buf[o], buf[o+1], buf[o+2] = clamp(v + 2), clamp(v), clamp(v + 3)
    emit("plinth_dark", buf)

    # ------------------------------------------------------------------ 17. FOLIAGE (Copa de árboles texturizada)
    buf = bytearray(size * size * 3)
    for y in range(size):
        for x in range(size):
            idx = y * size + x
            f = fbm_c[idx]
            leaf = (_h2((x // 3) * 13, (y // 3) * 29) - 0.5) * 30.0
            o = idx * 3
            buf[o] = clamp(48 + f * 36 + leaf * 0.7)
            buf[o+1] = clamp(94 + f * 52 + leaf)
            buf[o+2] = clamp(38 + f * 24 + leaf * 0.5)
    emit("foliage", buf)

    return result
