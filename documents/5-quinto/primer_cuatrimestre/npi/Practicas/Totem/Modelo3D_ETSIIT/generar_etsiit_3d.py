"""
Generador V3 del modelo 3D arquitectónico fiel de la ETSIIT (Universidad de Granada).
Incorpora todas las correcciones verificadas con fotos reales (Google Maps, entrada,
fachada principal y paseo cubierto) y los planos ConSuelo/SinSuelo:

  1. Rotonda cilíndrica única 100% CERRADA en su perímetro (con único acceso desde el
     pasillo interior del Edificio B), muros de fachada y de pasillo detenidos exactamente
     al borde del cilindro (cero cruces), tabiques de aseos ordenados sin solapes y
     escalera de caracol limpia en su semicírculo propio.
  2. Eliminadas las escaleras interiores del fondo del Edificio B; incorporada la
     ESCALERA EXTERIOR METÁLICA ABIERTA en la unión exterior entre el Edificio B y el
     Bloque de Despachos (con rellanos, pilares metálicos y cubierta), junto con los
     pilares de hormigón del paso inferior y el muro de hormigón con rendijas verticales
     y escalera/cancela de la calle trasera.
  3. PASEO CUBIERTO DE CRISTAL real en Planta Baja exterior (pérgola acristalada sobre
     pilares metálicos a lo largo de la terraza frente al Edificio A hasta la entrada del
     Edificio B), con sus escaleras anchas + rampa accesible con barandillas en el acceso
     izquierdo y barandillas metálicas en el borde de la terraza.
  4. Fachada principal (Bloque de Despachos y Edificio A) sin huecos indebidos:
     - Pilares cilíndricos en Planta Baja + portal alto revestido de ladrillo en la esquina.
     - Banda continua blanca en Planta 1 con los 5 huecos profundos cuadrados enrasada con
       las plantas 2-4 superiores (cerrando el hueco abierto que quedaba en V2).
     - Celosía blanca en el balcón del Edificio A azul, óculo redondo y remate metálico en
       el casetón central.
"""

import math
import os
import sys

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from textures_gen import generate_all_textures
from geom_builder import SceneBuilder


# ==============================================================================
#  Elevaciones exactas (unidades del STL original Etsiit.bytes, Z arriba)
# ==============================================================================
H_FLOOR = 1.7025          # 4 plantas Edificio B = 6.81; 5 plantas bloque despachos = 8.5125
Z_M1 = -H_FLOOR           # -1.7025 (Sótano / Planta -1)
Z_P0 = 0.00               #  0.0000 (Planta Baja)
Z_P1 = H_FLOOR            #  1.7025 (Planta 1)
Z_P2 = 2.0 * H_FLOOR      #  3.4050 (Planta 2 / Cubierta Edificio A)
Z_P3 = 3.0 * H_FLOOR      #  5.1075 (Planta 3)
Z_P4 = 4.0 * H_FLOOR      #  6.8100 (Planta 4 / Cubierta Edificio B)
Z_ROOF_D = 5.0 * H_FLOOR  #  8.5125 (Cubierta Bloque Despachos)
Z_TOWER_TOP = 7.96        #  7.9600 (Remate superior de la rotonda única)
Z_CASETON_TOP = 10.76     # 10.7600 (Remate superior del casetón central)
SLAB_T = 0.14
WALL_H = H_FLOOR - SLAB_T - 0.01  # 1.5525


# ==============================================================================
#  Sistemas de coordenadas locales de cada bloque (exactos de Etsiit.bytes)
# ==============================================================================

# 1) Edificio A (cuadrado azul central)
A0 = (-16.93, -4.54)
A1 = (-3.40, -5.63)
A2 = (-2.27, 8.02)
A3 = (-15.80, 9.11)
A_LEN_U = math.hypot(A1[0] - A0[0], A1[1] - A0[1])  # 13.57
A_LEN_V = math.hypot(A3[0] - A0[0], A3[1] - A0[1])  # 13.70
UA = ((A1[0] - A0[0]) / A_LEN_U, (A1[1] - A0[1]) / A_LEN_U)
VA = ((A3[0] - A0[0]) / A_LEN_V, (A3[1] - A0[1]) / A_LEN_V)


def pt_A(u, v):
    return (A0[0] + UA[0] * u + VA[0] * v, A0[1] + UA[1] * u + VA[1] * v)


# 2) Edificio B (ala larga de aulas a la derecha)
B_FL = (-17.70, 14.59)
B_FR = (9.81, 12.15)
B_BR = (13.22, 16.77)
B_BL = (-20.24, 19.76)
B_LEN = math.hypot(B_FR[0] - B_FL[0], B_FR[1] - B_FL[1])  # 27.62
UB = ((B_FR[0] - B_FL[0]) / B_LEN, (B_FR[1] - B_FL[1]) / B_LEN)
VB = (-UB[1], UB[0])  # hacia atrás (pared trasera)
B_DEPTH = 5.40


def pt_B(u, v):
    return (B_FL[0] + UB[0] * u + VB[0] * v, B_FL[1] + UB[1] * u + VB[1] * v)


# ÚNICA Rotonda cilíndrica de hormigón (coordenadas exactas de Etsiit.bytes!)
# En coordenadas locales de Edificio B:
#   ROT_C = (4.24, 13.15) -> proyectado sobre eje B: u_rot ≈ 21.98, v_rot ≈ 0.51
#   Con radio ROT_R = 2.16:
#     - El muro frontal de Edif. B (v = 0.0) intercepta el cilindro en u = 21.98 ± sqrt(2.16^2 - 0.51^2) = 21.98 ± 2.10 -> [19.88, 24.08]
#     - El muro del pasillo (v = 1.48) intercepta el cilindro en u = 21.98 ± sqrt(2.16^2 - 0.97^2) = 21.98 ± 1.93 -> [20.05, 23.91]
#   Por tanto:
#     - Muro frontal Edif. B termina en u = 19.82 y retoma en u = 24.14 (TOCA el cilindro sin cruzarlo!)
#     - Muro interior pasillo (v = 1.48) termina en u = 19.85 y retoma en u = 24.15 (CERO cruces con la escalera!)
ROT_C = (4.24, 13.15)
ROT_R = 2.16
B_FRONT_ROT_L = 19.88
B_FRONT_ROT_R = 24.08


# 3) Bloque de Despachos (barra diagonal superior, Plantas 2-4)
D_P0 = (-2.58, -13.50)
D_P1 = (-14.08, 11.37)
D_LEN = math.hypot(D_P1[0] - D_P0[0], D_P1[1] - D_P0[1])  # 27.40
UD = ((D_P1[0] - D_P0[0]) / D_LEN, (D_P1[1] - D_P0[1]) / D_LEN)
VD = (UD[1], -UD[0])  # hacia el lado delantero-derecho (Edificio A/B)
D_HALF_W = 2.38


def pt_D(u, v):
    return (D_P0[0] + UD[0] * u + VD[0] * v, D_P0[1] + UD[1] * u + VD[1] * v)


# Casetón / núcleo vertical central (coordenadas exactas de Etsiit.bytes!)
CAS_PTS = [
    (-10.64, -4.97),
    (-4.91, -5.51),
    (-4.48, -0.35),
    (-10.23, 0.20),
]


def make_punched_windows(count, z0, z1, sill_frac=0.38, top_frac=0.76, margin=0.06, win_ratio=0.42, mullions=0):
    ops = []
    span = (1.0 - 2.0 * margin) / float(count)
    w = span * win_ratio
    pad = (span - w) * 0.5
    h = z1 - z0
    for i in range(count):
        t0 = margin + i * span + pad
        ops.append({
            "t0": t0, "t1": t0 + w,
            "z0": z0 + h * sill_frac, "z1": z0 + h * top_frac,
            "kind": "window", "mullions": mullions,
        })
    return ops


def make_ribbon_windows(count, z0, z1, sill_frac=0.35, top_frac=0.78, margin=0.05, gap=0.035, mullions=1, diag=False):
    ops = []
    usable = 1.0 - 2.0 * margin - gap * (count - 1)
    w = usable / float(count)
    h = z1 - z0
    for i in range(count):
        t0 = margin + i * (w + gap)
        ops.append({
            "t0": t0, "t1": t0 + w,
            "z0": z0 + h * sill_frac, "z1": z0 + h * top_frac,
            "kind": "window", "mullions": mullions, "diag_bracing": diag,
        })
    return ops


# ==============================================================================
#  1. EXTERIORES, PLAZA OCRE, PASEO CUBIERTO DE CRISTAL, RAMPA Y ESCALERAS
#     (exacto a ConSuelo/terreno.jpg, completa.jpg y las fotos reales 3, 4, 5, 6)
# ==============================================================================

def build_exteriores(sb: SceneBuilder):
    L = "Exteriores_Parcela"

    # Base / asfalto exterior alrededor del recinto
    plot_outer = [
        (-22.5, 22.5),
        (16.5, 19.2),
        (31.0, 16.8),
        (31.5, 13.5),
        (3.8, -24.0),
        (1.6, -24.0),
        (-6.2, -16.8),
        (-14.5, -8.5),
        (-19.5, -1.5),
        (-21.2, 6.5),
        (-22.0, 14.5),
    ]
    sb.add_prism(L, "plinth_dark", plot_outer, -2.55, -1.86, top_mat="plinth_dark")

    # Acera gris perimetral de la calle trasera-izquierda con alcorques verdes
    sidewalk_pts = [
        (-21.5, 21.2),
        (-19.0, 14.5),
        (-18.2, 2.0),
        (-14.5, -6.5),
        (-5.5, -16.0),
        (-7.5, -17.8),
        (-16.5, -8.0),
        (-20.4, 2.5),
        (-21.8, 14.5),
    ]
    sb.add_prism(L, "concrete", sidewalk_pts, -1.86, -1.52, top_mat="paving")
    for (ax, ay) in [(-18.2, 13.5), (-18.5, 9.2), (-18.0, 4.8), (-16.6, 0.4), (-14.2, -3.8), (-11.0, -7.8)]:
        sb.add_oriented_box(L, "grass", ax, ay, 0.85, 0.85, -1.52, -1.46, 0.7, 0.7)

    # Muro bajo de hormigón con rendijas verticales en la acera trasera-oeste + junto al Edificio A azul (fotos 1 y 3!)
    sb.add_wall(
        L, "concrete", (-17.8, 12.0), (-18.8, 2.5), 0.26, -1.52, 0.08,
        openings=make_punched_windows(10, -1.52, 0.08, 0.40, 0.82, 0.04, 0.16, 0),
        frame_mat="concrete", glass_mat="plinth_dark",
    )
    # Muro bajo con rendijas verticales frente al Edificio A azul en la calle principal (foto 1, aparcabicis!)
    sb.add_wall(
        L, "concrete", (-17.2, -4.8), pt_D(9.2, -3.55), 0.26, -1.52, -0.18,
        openings=make_punched_windows(11, -1.52, -0.18, 0.42, 0.84, 0.04, 0.16, 0),
        frame_mat="concrete", glass_mat="plinth_dark",
    )
    # Escalera exterior y cancela metálica en el acceso trasero entre Edif. A y Edif. B (foto 3!)
    sb.add_stairs(L, "concrete", (-19.2, 12.6), (-17.7, 12.6), width=1.6, z0=-1.52, z1=-0.65, steps=5, rail_mat="concrete")
    sb.add_railing(L, "concrete", (-17.7, 11.8), (-17.7, 13.4), -0.65, height=1.25, post_spacing=0.32)

    # Pradera verde continua bajo toda la zona delantera
    lawn_front = [
        (-4.8, -16.2),
        (2.4, -23.6),
        (3.8, -23.6),
        (27.5, 9.5),
        (22.5, 13.8),
        (14.5, 12.2),
        (10.5, 7.2),
        (6.0, -5.5),
        (-2.5, -13.5),
    ]
    sb.add_prism(L, "grass", lawn_front, -1.84, -1.44, top_mat="grass")

    # ---------------- Plaza curva en albero/adoquín ocre cálido
    plaza_c = pt_A(20.6, 7.0)
    base_ang = math.atan2(UA[1], UA[0])
    ochre_poly = [
        pt_D(0.0, 2.3),
        pt_A(15.2, -0.8),
        pt_A(16.6, 14.5),
        pt_B(24.5, -1.0),
        (18.5, 13.5),
        (15.8, 12.2),
        (11.8, 7.6),
        (11.2, 1.0),
        (10.0, -4.2),
        (5.5, -5.8),
        (0.5, -9.8),
        (-2.4, -13.8),
    ]
    sb.add_prism(L, "plaza_ochre", ochre_poly, -1.44, -1.32, top_mat="plaza_ochre")

    path_right = [
        (10.2, 8.8),
        (26.2, 11.4),
        (27.0, 9.6),
        (10.8, 6.8),
    ]
    sb.add_prism(L, "plaza_ochre", path_right, -1.44, -1.31, top_mat="plaza_ochre")

    # 3 anillos semicirculares concéntricos escalonados en la plaza ocre (foto 4 y terreno.jpg!)
    for rad, ztop in [(5.1, -1.26), (4.5, -1.21), (3.9, -1.16)]:
        arc_pts = []
        n_arc = 24
        for i in range(n_arc + 1):
            ang = base_ang - math.pi * 0.56 + (math.pi * 1.12) * (i / float(n_arc))
            arc_pts.append((plaza_c[0] + rad * math.cos(ang), plaza_c[1] + rad * math.sin(ang)))
        arc_pts.append(pt_A(18.8, 7.0 + rad * 0.90))
        arc_pts.append(pt_A(18.8, 7.0 - rad * 0.90))
        sb.add_prism(L, "plaza_ochre", arc_pts, -1.33, ztop, top_mat="plaza_ochre")

    # ---------------- Terraza superior + Escenario rectangular + DOS ESCALERAS LATERALES (foto 4 & terreno.jpg!)
    terrace_pts = [
        pt_A(13.57, -0.4),
        pt_A(16.30, -0.4),
        pt_A(16.30, 14.0),
        pt_A(13.57, 14.0),
    ]
    sb.add_prism(L, "concrete", terrace_pts, -0.22, 0.00, top_mat="paving")
    sb.add_wall(L, "concrete", pt_A(16.2, -0.3), pt_A(16.2, 13.9), 0.24, -1.35, -0.22)
    # Barandilla metálica en el borde exterior de la terraza elevada (exacto a foto 4!)
    sb.add_railing(L, "concrete", pt_A(16.22, 4.4), pt_A(16.22, 9.6), 0.00, height=0.52, post_spacing=1.1)

    stage_u0, stage_u1 = 16.30, 19.45
    stage_v0, stage_v1 = 3.20, 10.90
    stage_z = -0.68
    stage_pts = [
        pt_A(stage_u0, stage_v0),
        pt_A(stage_u1, stage_v0),
        pt_A(stage_u1, stage_v1),
        pt_A(stage_u0, stage_v1),
    ]
    sb.add_prism(L, "concrete", stage_pts, -1.35, stage_z, top_mat="paving")
    sb.add_wall(L, "concrete", pt_A(stage_u0, stage_v0 - 0.35), pt_A(stage_u1 + 0.10, stage_v0 - 0.35), 0.52, -1.35, -0.28, top_mat="paving")
    sb.add_wall(L, "concrete", pt_A(stage_u0, stage_v1 + 0.35), pt_A(stage_u1 + 0.10, stage_v1 + 0.35), 0.52, -1.35, -0.28, top_mat="paving")
    sb.add_wall(L, "concrete", pt_A(stage_u0 + 0.18, stage_v0 + 0.95), pt_A(stage_u0 + 0.18, stage_v1 - 0.95), 0.24, stage_z, 0.10, top_mat="paving")

    # Dos escaleras laterales estrechas + peldaños frontales de esquina
    sb.add_stairs(L, "paving", pt_A(stage_u1 - 0.65, stage_v0 + 0.48), pt_A(stage_u0 + 0.05, stage_v0 + 0.48),
                  width=0.90, z0=stage_z, z1=0.00, steps=6, rail_mat="concrete")
    sb.add_stairs(L, "paving", pt_A(stage_u1 + 0.75, stage_v0 + 0.20), pt_A(stage_u1, stage_v0 + 0.20),
                  width=1.45, z0=-1.16, z1=stage_z, steps=4)
    sb.add_stairs(L, "paving", pt_A(stage_u1 - 0.65, stage_v1 - 0.48), pt_A(stage_u0 + 0.05, stage_v1 - 0.48),
                  width=0.90, z0=stage_z, z1=0.00, steps=6, rail_mat="concrete")
    sb.add_stairs(L, "paving", pt_A(stage_u1 + 0.75, stage_v1 - 0.20), pt_A(stage_u1, stage_v1 - 0.20),
                  width=1.45, z0=-1.16, z1=stage_z, steps=4)

    # ---------------- PASEO CUBIERTO DE CRISTAL + ESCALERAS Y RAMPA DE ENTRADA (fotos 4 y 5!!)
    # Faldón de llegada a la izquierda con escalera ancha + rampa accesible paralela (exacto a foto 5!)
    # Acceso desde la esquina izquierda del pórtico (v=-4.4..0.0) subiendo a la terraza (v=0.0, Z=0.0)
    ramp_base = [
        pt_A(13.57, -4.6),
        pt_A(16.30, -4.6),
        pt_A(16.30, -0.4),
        pt_A(13.57, -0.4),
    ]
    sb.add_prism(L, "concrete", ramp_base, -1.30, -0.72, top_mat="paving")
    # Escalera ancha a la izquierda (lado edificio A: u = 13.7..15.0) subiendo de Z=-0.72 a Z=0.00 (foto 5!)
    sb.add_stairs(L, "paving", pt_A(14.35, -3.4), pt_A(14.35, -0.4), width=1.35, z0=-0.72, z1=0.00, steps=6)
    # Rampa accesible paralela a la derecha (lado plaza: u = 15.1..16.2) subiendo suavemente de Z=-0.72 a Z=0.00 (foto 5!)
    n_ramp = 10
    for ri in range(n_ramp):
        va = -4.2 + 3.8 * (ri / float(n_ramp))
        vb = -4.2 + 3.8 * ((ri + 1) / float(n_ramp))
        zr = -0.72 + 0.72 * ((ri + 1) / float(n_ramp))
        r_pts = [pt_A(15.10, va), pt_A(16.25, va), pt_A(16.25, vb), pt_A(15.10, vb)]
        sb.add_prism(L, "concrete", r_pts, -0.75, zr, top_mat="paving")
    # Barandilla metálica central entre la escalera y la rampa + barandilla exterior de la rampa (foto 5!)
    sb.add_railing(L, "concrete", pt_A(15.08, -4.1), pt_A(15.08, -0.4), -0.35, height=0.58, post_spacing=0.9)
    sb.add_railing(L, "concrete", pt_A(16.22, -4.1), pt_A(16.22, -0.4), -0.35, height=0.58, post_spacing=0.9)

    # PÉRGOLA / CUBIERTA DE CRISTAL DEL PASEO CUBIERTO (exacto a fotos 4 y 5!!)
    # Recorre TODA la terraza desde la entrada izquierda (v = -4.4) junto al muro azul de Edificio A
    # hasta las puertas de cristal del Edificio B (v = 18.2)!
    canopy_u0, canopy_u1 = 13.75, 16.25
    canopy_v0, canopy_v1 = -4.4, 18.0
    canopy_z = 1.48
    # Pilares metálicos esbeltos a ambos lados del paseo cubierto cada ~2.8 unidades (fotos 4 y 5!)
    n_bays = 8
    for i in range(n_bays + 1):
        vv = canopy_v0 + (canopy_v1 - canopy_v0) * (i / float(n_bays))
        zb_post = -0.72 if vv < -1.0 else 0.0
        for uu in (canopy_u0 + 0.08, canopy_u1 - 0.08):
            px, py = pt_A(uu, vv)
            sb.add_cylinder(L, "concrete", px, py, 0.06, zb_post, canopy_z, segs=8)
        # Vigueta transversal del pórtico de cristal
        sb._add_beam_3d(L, "concrete", (*pt_A(canopy_u0, vv), canopy_z), (*pt_A(canopy_u1, vv), canopy_z), 0.045)
    # Dos vigas longitudinales metálicas + panel corrido translúcido de vidrio de la marquesina
    sb._add_beam_3d(L, "concrete", (*pt_A(canopy_u0, canopy_v0), canopy_z), (*pt_A(canopy_u0, canopy_v1), canopy_z), 0.05)
    sb._add_beam_3d(L, "concrete", (*pt_A(canopy_u1, canopy_v0), canopy_z), (*pt_A(canopy_u1, canopy_v1), canopy_z), 0.05)
    sb._add_beam_3d(L, "concrete", (*pt_A(0.5 * (canopy_u0 + canopy_u1), canopy_v0), canopy_z + 0.06),
                    (*pt_A(0.5 * (canopy_u0 + canopy_u1), canopy_v1), canopy_z + 0.06), 0.035)
    canopy_glass = [
        pt_A(canopy_u0, canopy_v0),
        pt_A(canopy_u1, canopy_v0),
        pt_A(canopy_u1, canopy_v1),
        pt_A(canopy_u0, canopy_v1),
    ]
    sb.add_prism(L, "glass", canopy_glass, canopy_z + 0.02, canopy_z + 0.06, top_mat="glass")

    # Acceso lateral curvo a la derecha entre la terraza y la rotonda
    right_apron = [
        pt_A(16.30, 11.4),
        pt_A(18.60, 12.2),
        pt_A(18.00, 15.8),
        pt_A(16.30, 15.4),
    ]
    sb.add_prism(L, "concrete", right_apron, -1.35, -0.92, top_mat="paving")

    # ---------------- Puente elevado entre Edificio A y Edificio B
    bridge_main = [
        pt_A(12.2, 13.7),
        pt_A(16.8, 13.7),
        pt_A(16.8, 18.6),
        pt_A(12.2, 18.6),
    ]
    sb.add_prism(L, "concrete", bridge_main, -0.22, 0.00, top_mat="paving")
    bridge_west = [
        pt_A(1.8, 13.7),
        pt_A(12.3, 13.7),
        pt_A(12.3, 17.6),
        pt_A(1.8, 17.6),
    ]
    sb.add_prism(L, "concrete", bridge_west, -0.22, 0.00, top_mat="paving")
    for u_col in (4.0, 8.0, 12.2, 16.0):
        for v_col in (15.0, 17.2):
            cx, cy = pt_A(u_col, v_col)
            sb.add_oriented_box(L, "concrete", cx, cy, 0.26, 0.26, -1.70, -0.20, UA[0], UA[1])

    # ---------------- ACCESO PRINCIPAL A PIE DESDE LA CALLE BAJO EL BLOQUE DE DESPACHOS (FOTOS 1 y 3!!)
    # Porche inferior totalmente transitable a pie (Z = -0.82) conectado a la acera por una escalera ancha
    # y conectado al paseo cubierto de cristal a través del gran portal abierto de doble altura!
    porch_pts = [
        pt_D(0.0, -2.38),
        pt_D(10.6, -2.38),
        pt_D(10.6, 2.38),
        pt_D(0.0, 2.38),
    ]
    sb.add_prism(L, "concrete", porch_pts, -1.52, -0.82, top_mat="paving")

    # ESCALERA ANCHA ABIERTA DE ENTRADA DESDE LA ACERA (5 peldaños entre la acera Z=-1.52 y el porche Z=-0.82, foto 1!)
    sb.add_stairs(L, "paving", pt_D(5.8, -3.95), pt_D(5.8, -2.38), width=7.2, z0=-1.52, z1=-0.82, steps=5)

    # RAMPA ACCESIBLE INTERIOR CON BARANDILLAS subiendo a lo largo del muro de ladrillo del porche (foto 1!)
    n_pr = 8
    for ri in range(n_pr):
        ua = 2.6 + 6.4 * (ri / float(n_pr))
        ub = 2.6 + 6.4 * ((ri + 1) / float(n_pr))
        zr = -0.82 + 0.82 * ((ri + 1) / float(n_pr))
        sb.add_prism(L, "concrete", [pt_D(ua, -0.45), pt_D(ub, -0.45), pt_D(ub, 0.35), pt_D(ua, 0.35)], -0.85, zr, top_mat="paving")
    sb.add_railing(L, "plinth_dark", pt_D(2.6, -0.45), pt_D(9.0, -0.45), -0.42, height=0.52, post_spacing=1.2)

    # Paso peatonal enrasado conectando el portal abierto (u=1.4..3.5) con el inicio del paseo cubierto (foto 3!)
    portal_walk = [
        pt_D(1.0, 2.38),
        pt_D(4.2, 2.38),
        pt_A(16.25, -4.6),
        pt_A(13.57, -4.6),
    ]
    sb.add_prism(L, "concrete", portal_walk, -1.32, -0.78, top_mat="paving")

    # Muro de ladrillo interior del porche de entrada (visible tras las columnas cilíndricas en foto 1!)
    sb.add_wall(
        L, "brick", pt_D(3.6, 0.45), pt_D(10.6, 0.45), 0.28, -0.82, Z_P2 - SLAB_T,
        openings=[{"t0": 0.64, "t1": 0.90, "z0": -0.82, "z1": 0.65, "kind": "door", "leaf": True, "leaf_mat": "glass"}],
        frame_mat="plinth_dark",
    )
    # Pared de ladrillo en el fondo del gran portal abierto de doble altura (foto 1 derecha!)
    sb.add_wall(L, "brick", pt_D(1.4, -0.2), pt_D(3.6, 0.45), 0.26, -0.82, Z_P2 - SLAB_T)

    # Pilares CILÍNDRICOS de hormigón en la entrada principal calle (3 columnas bajo los 5 huecos, foto 1!)
    for u_p in (3.6, 6.4, 9.2):
        px, py = pt_D(u_p, -2.14)
        sb.add_cylinder(L, "concrete", px, py, 0.26, -1.52, Z_P1 - SLAB_T, segs=14)
    # Pilares cilíndricos en el lado del paseo cubierto / plaza (foto 3 izquierda!)
    for u_p in (3.6, 6.4, 9.2):
        px, py = pt_D(u_p, 2.14)
        sb.add_cylinder(L, "concrete", px, py, 0.26, -1.32, Z_P1 - SLAB_T, segs=14)

    # PILAR / MURO MACIZO BLANCO DE ESQUINA DERECHA EN LA ENTRADA CALLE (u=0.0..1.4, continuo hasta la acera — foto 1!)
    corner_pier = [pt_D(0.0, -2.38), pt_D(1.45, -2.38), pt_D(1.45, -1.95), pt_D(0.0, -1.95)]
    sb.add_prism(L, "plaster_white", corner_pier, -1.30, Z_P2 - SLAB_T, top_mat="plaster_white")
    sb.add_prism(L, "brick", corner_pier, -1.52, -1.30, top_mat="brick")
    # Pilar/muro esquinero en el lado plaza del portal (foto 3 extremo izquierdo!)
    corner_pier_plaza = [pt_D(0.0, 1.95), pt_D(1.20, 1.95), pt_D(1.20, 2.38), pt_D(0.0, 2.38)]
    sb.add_prism(L, "plaster_white", corner_pier_plaza, -1.32, Z_P2 - SLAB_T, top_mat="plaster_white")

    # 3 bancos de madera bajo el paseo cubierto junto a la fachada azul del Edificio A (foto 3!)
    for vb in (6.5, 9.2, 11.8):
        bx, by = pt_A(14.15, vb)
        sb.add_oriented_box(L, "wood", bx, by, 0.36, 1.25, 0.0, 0.34, UA[0], UA[1])

    # Pilares altos en el extremo trasero del Bloque de Despachos junto a la escalera exterior
    for v_p in (-1.9, 1.9):
        px, py = pt_D(D_LEN - 0.5, v_p)
        sb.add_cylinder(L, "concrete", px, py, 0.26, -1.65, Z_P2 - SLAB_T, segs=12)

    # Muros de ladrillo perimetrales exteriores (esquinas calle izquierda y derecha)
    sb.add_wall(L, "brick", (-4.8, -16.2), (-2.0, -21.8), 0.30, -1.52, -0.10, top_mat="concrete")
    sb.add_wall(L, "brick", B_FR, (15.5, 14.2), 0.34, -1.55, 0.15, top_mat="concrete")


def _build_exterior_steel_stair_floor(sb: SceneBuilder, layer: str, z0: float, z1: float,
                                      has_flights=True, is_roof=False):
    """
    Tramo por planta de la ESCALERA METÁLICA EXTERIOR que une el Edificio B y el Bloque de Despachos,
    encajada exactamente en el hueco entre ambas fachadas (sin pasarela cerrada y sin superar la
    altura del edificio — exacto a la captura de Google Maps!).
    Cada planta genera su propio tramo dentro de su capa (Planta_0_Baja .. Planta_4 / Cubiertas)
    para poder separarse por plantas limpiamente.
    """
    # Cuadrilátero exacto del hueco entre Edificio B (v_B = 0.0) y el testero trasero de Despachos:
    #   Lado Edificio B:        pB0 = pt_B(0.35, -0.05), pB1 = pt_B(3.05, -0.05)
    #   Lado Bloque Despachos:  pD0 = pt_D(D_LEN, -D_HALF_W + 0.15), pD1 = pt_D(D_LEN, 0.35)
    #   Distancia entre ambas fachadas en el hueco: ~3.20 unidades; ancho paralelo a fachada: ~2.60 unidades.
    pB0 = pt_B(0.40, -0.08)
    pB1 = pt_B(2.90, -0.08)
    pD0 = pt_D(D_LEN - 0.05, -D_HALF_W + 0.15)
    pD1 = pt_D(D_LEN - 0.05, 0.45)

    def gap_pt(s, t):
        """s in [0,1] de calle (izquierda) a patio (derecha); t in [0,1] de Edif. B a Bloque Despachos."""
        bx = pB0[0] + (pB1[0] - pB0[0]) * s
        by = pB0[1] + (pB1[1] - pB0[1]) * s
        dx = pD0[0] + (pD1[0] - pD0[0]) * s
        dy = pD0[1] + (pD1[1] - pD0[1]) * s
        return (bx + (dx - bx) * t, by + (dy - by) * t)

    if is_roof:
        # Cubierta ligera metálica a cota Z_ROOF_D - 0.12 (NUNCA más alta que el Bloque de Despachos!)
        z_can = Z_ROOF_D - 0.10
        roof_poly = [gap_pt(0.0, 0.0), gap_pt(1.0, 0.0), gap_pt(1.0, 1.0), gap_pt(0.0, 1.0)]
        sb.add_prism(layer, "concrete", roof_poly, z_can - 0.08, z_can, top_mat="roof_grey")
        return

    z_top = min(z1, Z_ROOF_D - 0.12)

    # 4 pilares metálicos verticales solo para esta planta (así se corta limpiamente al cambiar de planta!)
    for (cs, ct) in [(0.04, 0.04), (0.96, 0.04), (0.96, 0.96), (0.04, 0.96)]:
        px, py = gap_pt(cs, ct)
        sb.add_cylinder(layer, "concrete", px, py, 0.065, z0 - 0.08, z_top, segs=8)

    # Rellano de planta uniendo la puerta del Edificio B (t=0) y el Bloque de Despachos (t=1) en el lado calle (s=0..0.38)
    land_poly = [gap_pt(0.0, 0.0), gap_pt(0.38, 0.0), gap_pt(0.38, 1.0), gap_pt(0.0, 1.0)]
    sb.add_prism(layer, "concrete", land_poly, z0 - 0.08, z0, top_mat="concrete")
    # Barandilla exterior lado calle (s=0)
    sb.add_railing(layer, "concrete", gap_pt(0.02, 0.04), gap_pt(0.02, 0.96), z0, height=0.52, post_spacing=0.65)

    if has_flights:
        z_mid = 0.5 * (z0 + z1)
        # Primer tramo subiendo desde el rellano hacia el fondo del hueco (t=0.12 -> t=0.88, lado s=0.56)
        sb.add_stairs(layer, "concrete", gap_pt(0.56, 0.15), gap_pt(0.56, 0.80), width=0.72,
                      z0=z0, z1=z_mid, steps=6, rail_mat="concrete")
        # Rellano intermedio a media altura en el lado Despachos (t=0.80..1.0, s=0.38..1.0)
        land_mid = [gap_pt(0.38, 0.78), gap_pt(1.0, 0.78), gap_pt(1.0, 1.0), gap_pt(0.38, 1.0)]
        sb.add_prism(layer, "concrete", land_mid, z_mid - 0.08, z_mid, top_mat="concrete")
        sb.add_railing(layer, "concrete", gap_pt(0.98, 0.78), gap_pt(0.98, 0.98), z_mid, height=0.50, post_spacing=0.5)
        # Segundo tramo subiendo de vuelta hacia Edificio B (t=0.78 -> t=0.15, lado s=0.84)
        sb.add_stairs(layer, "concrete", gap_pt(0.84, 0.78), gap_pt(0.84, 0.15), width=0.72,
                      z0=z_mid, z1=z1 - 0.06, steps=6, rail_mat="concrete")
    else:
        # Última planta (Planta 4): pasarela superior de desembarco con barandilla hacia patio (sin subir más)
        top_land = [gap_pt(0.0, 0.0), gap_pt(1.0, 0.0), gap_pt(1.0, 1.0), gap_pt(0.0, 1.0)]
        sb.add_prism(layer, "concrete", top_land, z0 - 0.08, z0, top_mat="concrete")
        sb.add_railing(layer, "concrete", gap_pt(0.98, 0.04), gap_pt(0.98, 0.96), z0, height=0.52, post_spacing=0.65)


# ==============================================================================
#  2. PLANTA -1 (SÓTANO — exacto a ConSuelo/sotano.jpg)
# ==============================================================================

def build_planta_m1(sb: SceneBuilder):
    L = "Planta_-1_Sotano"
    z0 = Z_M1
    z_top = z0 + WALL_H

    a_m1_poly = [
        pt_A(-2.0, 2.0),
        pt_A(0.0, -0.4),
        pt_A(13.57, -0.4),
        pt_A(13.57, 13.70),
        pt_A(-1.6, 13.70),
        pt_A(-2.4, 8.0),
    ]
    sb.add_prism(L, "concrete", a_m1_poly, z0 - 0.14, z0, top_mat="floor_interior")

    # Sótano bajo el acceso izquierdo: solo losa inferior subterránea (SIN paredes bloqueando la entrada a pie!)
    m1_left_wing = [pt_D(0.0, -2.3), pt_D(8.8, -2.3), pt_D(8.8, 1.8), pt_D(0.0, 1.8)]
    sb.add_prism(L, "concrete", m1_left_wing, z0 - 0.14, z0, top_mat="floor_interior")

    sb.add_wall(L, "facade_blue", A1, A2, 0.28, z0, z_top,
                openings=make_ribbon_windows(5, z0, z_top, 0.42, 0.86, 0.06, 0.04, 1))
    sb.add_wall(L, "facade_blue", A0, A1, 0.28, z0, z_top,
                openings=make_ribbon_windows(4, z0, z_top, 0.42, 0.86, 0.08, 0.05, 1))
    sb.add_wall(L, "facade_blue", A0, A3, 0.28, z0, z_top)
    sb.add_wall(L, "facade_blue", A3, A2, 0.28, z0, z_top,
                openings=make_ribbon_windows(4, z0, z_top, 0.20, 0.86, 0.08, 0.06, 1))

    sb.add_curved_wall(L, "concrete", -7.8, 2.2, 10.6, 10.95, 118, 224, z0, z_top, segs=20)

    hall_c = pt_A(6.8, 6.8)
    sb.add_curved_wall(L, "concrete", hall_c[0], hall_c[1], 3.10, 3.35, 0, 360, z0, z_top, segs=24)
    sb.add_stairs(L, "paving", pt_A(5.4, 5.2), pt_A(4.4, 4.2), width=2.4, z0=z0, z1=z0 + 0.65, steps=6)
    sb.add_stairs(L, "paving", pt_A(8.2, 8.4), pt_A(9.2, 9.4), width=2.4, z0=z0, z1=z0 + 0.65, steps=6)

    for uc in (2.2, 4.8, 9.2, 11.4):
        for vc in (2.2, 5.0, 9.0, 11.6):
            if math.hypot(uc - 6.8, vc - 6.8) < 3.7:
                continue
            cx, cy = pt_A(uc, vc)
            sb.add_oriented_box(L, "concrete", cx, cy, 0.26, 0.26, z0, z_top, UA[0], UA[1])

    for (u0, v0, u1, v1) in [
        (5.2, 0.4, 8.8, 0.4), (5.2, 0.4, 5.2, 3.2), (8.8, 0.4, 8.8, 3.2),
        (5.2, 2.6, 8.8, 2.6), (7.0, 0.4, 7.0, 2.6),
        (2.4, 9.8, 7.2, 9.8), (2.4, 9.8, 2.4, 13.2), (7.2, 9.8, 7.2, 13.2),
        (4.8, 9.8, 4.8, 13.2),
    ]:
        sb.add_wall(L, "interior_wall", pt_A(u0, v0), pt_A(u1, v1), 0.16, z0, z_top,
                    openings=[{"t0": 0.40, "t1": 0.60, "z0": z0, "z1": z0 + 1.20, "kind": "door", "leaf": False}])

    patio_pts = [pt_A(1.0, 13.7), pt_A(16.8, 13.7), pt_B(B_LEN + 0.5, 0.0), pt_B(0.0, 0.0)]
    sb.add_prism(L, "concrete", patio_pts, z0 - 0.14, z0, top_mat="floor_interior")
    sb.add_prism(L, "concrete", [B_FL, B_FR, B_BR, B_BL], z0 - 0.14, z0, top_mat="floor_interior")

    sb.add_wall(L, "brick", B_FL, pt_B(B_FRONT_ROT_L, 0.0), 0.30, z0, z_top,
                openings=make_ribbon_windows(5, z0, z_top, 0.04, 0.80, 0.05, 0.05, 1))
    sb.add_wall(L, "brick", pt_B(B_FRONT_ROT_R, 0.0), B_FR, 0.30, z0, z_top)
    sb.add_wall(L, "brick", B_FR, B_BR, 0.30, z0, z_top)
    sb.add_wall(L, "brick", B_BL, B_BR, 0.30, z0, z_top)
    sb.add_wall(L, "brick", B_FL, B_BL, 0.30, z0, z_top)

    sb.add_wall(L, "brick", pt_B(0.5, 1.55), pt_B(B_FRONT_ROT_L - 0.1, 1.55), 0.24, z0, z_top,
                openings=[{"t0": 0.10 + i * 0.22, "t1": 0.20 + i * 0.22, "z0": z0, "z1": z0 + 1.25, "kind": "open"} for i in range(4)])
    for i in range(9):
        u = 1.8 + i * 3.15
        for v in (2.5, 4.3):
            px, py = pt_B(u, v)
            sb.add_oriented_box(L, "concrete", px, py, 0.28, 0.28, z0, z_top, UB[0], UB[1])

    _build_single_rotonda_floor(sb, L, z0, Z_P0, is_basement=True)


# ==============================================================================
#  Helper: ÚNICA ROTONDA CILÍNDRICA CERRADA Y LIMPIA (corrección Imagen 1!!)
# ==============================================================================

def _build_single_rotonda_floor(sb: SceneBuilder, layer: str, z0: float, z1: float,
                                is_basement=False, is_top_floor=False, is_roof_drum=False):
    """
    Cilindro único de hormigón visto (ROT_C, ROT_R = 2.16) FIEL a baja.jpg..Cuarta.jpg:
      - El pasillo del Edificio B (v = 0.0..1.48) es 100% TRANSITABLE de lado a lado en cada planta!
      - Arco exterior delantero (-172° a -18°, sobresaliendo hacia la plaza v < 0):
        aloja los ASEOS, cerrados hacia el pasillo por una pared CONTINUA con la fachada
        del resto del pasillo (v = 0.0) con acceso a los baños.
      - Arco interior trasero-derecho (+18° a +118°, v > 1.15):
        muro curvo de hormigón en C envolviendo la ESCALERA DE CARACOL, completamente abierto
        hacia el pasillo para poder entrar/salir y circular sin ningún obstáculo.
      - En Planta 4 (sobre cubierta de Edificio B), el cilindro cierra 360° hasta Z_TOWER_TOP.
    """
    z_top = (Z_TOWER_TOP if is_roof_drum else z0 + WALL_H)

    # Losa circular de la planta
    sb.add_cylinder(layer, "concrete", ROT_C[0], ROT_C[1], ROT_R, z0 - SLAB_T, z0, segs=32,
                    top_mat="floor_interior")

    if is_roof_drum:
        # En Planta 4 (Cuarta.jpg), cilindro único cerrado 360° sobresaliendo de la cubierta
        sb.add_curved_wall(
            layer, "concrete", ROT_C[0], ROT_C[1], ROT_R - 0.22, ROT_R, 0, 360, z0, z_top,
            segs=32, windows=[2, 3, 4, 17, 18, 19, 25], frame_mat="red_metal", glass_mat="glass",
            win_z_frac=(0.45, 0.72),
        )
        sb.add_wall(layer, "interior_wall",
                    (ROT_C[0] - 0.7, ROT_C[1] - 0.9), (ROT_C[0] + 0.7, ROT_C[1] + 0.8),
                    0.14, z0, z_top - 0.15,
                    openings=[{"t0": 0.35, "t1": 0.65, "z0": z0, "z1": z0 + 0.95, "kind": "door", "leaf": False}],
                    frame_mat="red_metal")
        return

    # 1) ARCO EXTERIOR DELANTERO (hacia la plaza, v <= 0.0: de -172° a -18°, tocando la fachada B exacto!)
    #    En P-1..P3 forma el volumen cilíndrico continuo visto desde la plaza, con los 3 ventanucos finos rojos.
    win_slots = None if is_basement else [5, 6, 7]
    sb.add_curved_wall(
        layer, "concrete", ROT_C[0], ROT_C[1],
        ROT_R - 0.22, ROT_R, -172, -18, z0, z_top,
        segs=16, windows=win_slots, frame_mat="red_metal", glass_mat="glass",
        win_z_frac=(0.56, 0.70),
    )

    # 2) PARED DE LOS BAÑOS CONTINUA CON LA FACHADA DEL PASILLO (v = 0.0, de u=19.88 a u=24.08)!
    #    Así el pasillo (v = 0.0..1.48) queda 100% libre y transitable de punta a punta!
    #    Deja una puerta limpia de acceso a los aseos desde el pasillo.
    sb.add_wall(
        layer, "interior_wall", pt_B(B_FRONT_ROT_L, 0.0), pt_B(B_FRONT_ROT_R, 0.0), 0.16, z0, z_top,
        openings=[
            {"t0": 0.62, "t1": 0.84, "z0": z0, "z1": z0 + 1.24, "kind": "door", "leaf": False},
        ],
        frame_mat="red_metal",
    )

    # Cabinas de aseos ordenadas y 100% alojadas DENTRO de la medialuna exterior (v < -0.10, cero invasión al pasillo!)
    # Pasillo interior de aseos a v = -0.58 + 3 cabinas paralelas hacia el muro curvo exterior (v = -0.58..-1.45)
    sb.add_wall(
        layer, "interior_wall", pt_B(20.45, -0.58), pt_B(23.15, -0.58), 0.09, z0, z0 + WALL_H * 0.82,
        openings=[
            {"t0": 0.08, "t1": 0.28, "z0": z0, "z1": z0 + 1.12, "kind": "door", "leaf": False},
            {"t0": 0.38, "t1": 0.58, "z0": z0, "z1": z0 + 1.12, "kind": "door", "leaf": False},
            {"t0": 0.68, "t1": 0.88, "z0": z0, "z1": z0 + 1.12, "kind": "door", "leaf": False},
        ],
    )
    for u_cab in (21.35, 22.25):
        sb.add_wall(layer, "interior_wall", pt_B(u_cab, -0.58), pt_B(u_cab, -1.42), 0.09, z0, z0 + WALL_H * 0.80)

    # 3) ARCO CURVO INTERIOR EN "C" DE LA ESCALERA DE CARACOL (v > 1.20, detrás del pasillo!)
    #    Sobre el MISMO círculo (ROT_C, ROT_R = 2.16), de +18° a +118°, abierto ampliamente al pasillo!
    sb.add_curved_wall(
        layer, "concrete", ROT_C[0], ROT_C[1],
        ROT_R - 0.22, ROT_R, 18, 118, z0, z_top, segs=12,
    )

    # Escalera de caracol 3D limpia dentro del arco trasero-derecho (abierta al pasillo en v = 0.7..1.4)
    stair_c = pt_B(22.45, 1.52)
    stair_r = 0.90
    if not is_top_floor:
        sb.add_spiral_stairs(
            layer, "concrete", stair_c[0], stair_c[1],
            r_in=0.20, r_out=stair_r, z0=z0, z1=z1 - 0.04,
            turns=0.85, steps=14, start_deg=-100, rail_mat="red_metal",
        )
    else:
        sb.add_cylinder(layer, "concrete", stair_c[0], stair_c[1], 0.20, z0, z_top, segs=10)

    # Hueco del ascensor junto a la escalera (remetido en el lado de aulas, u=18.8, v=2.15, SIN bloquear el pasillo!)
    el_c = pt_B(18.85, 2.08)
    sb.add_oriented_box(layer, "concrete", el_c[0], el_c[1], 1.10, 1.05, z0, z_top, UB[0], UB[1])
    door_c = pt_B(18.85, 1.52)
    sb.add_oriented_box(layer, "wood", door_c[0], door_c[1], 0.60, 0.08, z0, z0 + WALL_H * 0.80, UB[0], UB[1])


# ==============================================================================
#  Helper: Tabique de pasillo de Edificio B cortado limpiamente alrededor de la rotonda!
# ==============================================================================

def _build_edif_b_rooms(sb: SceneBuilder, layer: str, z0: float, z_top: float,
                        room_u, stepped=False):
    """
    Construye el muro de pasillo y las aulas del Edificio B respetando la zona de la rotonda
    (sin que ningún tabique crema cruce el interior del cilindro ni la escalera de caracol!).
    """
    v_corr = 1.48
    # En la zona de la rotonda (u ≈ 19.7..24.2), el muro del pasillo se retranquea a v = 2.78
    # (detrás del cilindro de radio 2.16 centrado en v=0.51 -> borde trasero en v=2.67!)
    v_rot_clear = 2.82

    for i in range(len(room_u) - 1):
        ua, ub = room_u[i], room_u[i + 1]
        # Si este tramo coincide con ascensor/rotonda (u = 18.2..24.3), retranquear pared del aula detrás!
        is_rot_zone = (ub > 18.3 and ua < 24.2)
        v_front = v_rot_clear if is_rot_zone else v_corr

        sb.add_wall(
            layer, "interior_wall", pt_B(ua, v_front), pt_B(ub, v_front), 0.15, z0, z_top,
            openings=[
                {"t0": 0.08, "t1": 0.24, "z0": z0, "z1": z0 + 1.22, "kind": "door", "leaf": False},
                {"t0": 0.34, "t1": 0.86, "z0": z0 + 0.52, "z1": z0 + 1.18, "kind": "window", "mullions": 2},
            ],
            frame_mat="red_metal",
        )
        # Tabique divisorio izquierdo del aula (arrancando desde v_front, nunca dentro del cilindro!)
        sb.add_wall(layer, "interior_wall", pt_B(ua, v_front), pt_B(ua, B_DEPTH - 0.18), 0.15, z0, z_top)

        if stepped:
            # Aulas con gradas escalonadas (Planta 0)
            avail = (B_DEPTH - 0.22) - (v_front + 0.65)
            n_tiers = 4 if avail > 2.2 else 2
            dt = avail / float(n_tiers)
            for t_i in range(n_tiers):
                va = v_front + 0.65 + t_i * dt
                vb = va + dt
                zt = z0 + (t_i + 1) * 0.11
                pts_tier = [pt_B(ua + 0.12, va), pt_B(ub - 0.12, va), pt_B(ub - 0.12, vb), pt_B(ua + 0.12, vb)]
                sb.add_prism(layer, "floor_classroom", pts_tier, z0, zt, top_mat="floor_classroom")
            p_desk = pt_B(0.5 * (ua + ub), v_front + 0.32)
            sb.add_oriented_box(layer, "wood", p_desk[0], p_desk[1], 1.2, 0.32, z0, z0 + 0.35, UB[0], UB[1])
        else:
            # Aulas superiores con pilar estructural interior
            if (B_DEPTH - v_front) > 2.4:
                pc = pt_B(0.5 * (ua + ub), v_front + (B_DEPTH - v_front) * 0.5)
                sb.add_oriented_box(layer, "concrete", pc[0], pc[1], 0.24, 0.24, z0, z_top, UB[0], UB[1])
            pts_r = [pt_B(ua + 0.08, v_front + 0.08), pt_B(ub - 0.08, v_front + 0.08),
                     pt_B(ub - 0.08, B_DEPTH - 0.16), pt_B(ua + 0.08, B_DEPTH - 0.16)]
            sb.add_prism(layer, "floor_classroom", pts_r, z0, z0 + 0.02, top_mat="floor_classroom")

    # Cierre del último aula a la derecha
    sb.add_wall(layer, "interior_wall", pt_B(room_u[-1], v_corr), pt_B(room_u[-1], B_DEPTH - 0.18), 0.15, z0, z_top)


# ==============================================================================
#  3. PLANTA 0 (PLANTA BAJA — baja.jpg + fotos reales 4, 5, 6)
# ==============================================================================

def build_planta_0(sb: SceneBuilder):
    L = "Planta_0_Baja"
    z0, z1 = Z_P0, Z_P1
    z_top = z0 + WALL_H

    # -------------------- EDIFICIO A Planta 0 --------------------
    sb.add_prism(L, "concrete", [A0, A1, A2, A3], z0 - SLAB_T, z0, top_mat="floor_interior")

    # Fachada delantera azul de Planta 0 (exacto a foto 3!):
    # - Mitad izquierda (v=0..5.4): pórtico azul con 2 pilares + cerramiento retranqueado con puertas de cristal
    sb.add_oriented_box(L, "facade_blue", *pt_A(A_LEN_U - 0.14, 2.1), 0.34, 0.48, z0, z_top, UA[0], UA[1])
    sb.add_oriented_box(L, "facade_blue", *pt_A(A_LEN_U - 0.14, 4.3), 0.34, 0.56, z0, z_top, UA[0], UA[1])
    sb.add_wall(L, "facade_blue", pt_A(A_LEN_U - 0.14, 0.0), pt_A(A_LEN_U - 0.14, 5.5), 0.32, z_top - 0.30, z_top)
    sb.add_wall(L, "plaster_white", pt_A(A_LEN_U - 1.55, 0.2), pt_A(A_LEN_U - 1.55, 5.5), 0.24, z0, z_top,
                openings=[{"t0": 0.45, "t1": 0.85, "z0": z0, "z1": z0 + 1.32, "kind": "door", "leaf": True, "leaf_mat": "glass"}],
                frame_mat="plinth_dark")
    # - Mitad derecha (v=5.4..13.7): fachada azul maciza con banda horizontal limpia de 4 ventanas (foto 3!)
    sb.add_wall(L, "facade_blue", pt_A(A_LEN_U - 0.14, 5.4), A2, 0.28, z0, z_top,
                openings=make_ribbon_windows(4, z0, z_top, 0.42, 0.72, 0.05, 0.04, 1), frame_mat="red_metal")

    sb.add_wall(L, "facade_blue", A0, A1, 0.28, z0, z_top,
                openings=make_punched_windows(5, z0, z_top, 0.44, 0.78, 0.08, 0.45, 0), frame_mat="red_metal")
    sb.add_wall(L, "facade_blue", A0, A3, 0.28, z0, z_top,
                openings=make_ribbon_windows(3, z0, z_top, 0.45, 0.72, 0.15, 0.10, 1), frame_mat="red_metal")
    sb.add_wall(L, "facade_blue", A3, A2, 0.28, z0, z_top,
                openings=[
                    {"t0": 0.08, "t1": 0.24, "z0": z0 + 0.45, "z1": z0 + 1.22, "kind": "window", "mullions": 1},
                    {"t0": 0.34, "t1": 0.58, "z0": z0, "z1": z0 + 1.35, "kind": "window", "mullions": 3},
                    {"t0": 0.64, "t1": 0.84, "z0": z0, "z1": z0 + 1.35, "kind": "door", "leaf": True, "leaf_mat": "glass"},
                ], frame_mat="red_metal")

    # Hall Circular Central
    hall_c = pt_A(6.8, 6.8)
    r_hall = 3.25
    sb.add_cylinder(L, "paving", hall_c[0], hall_c[1], r_hall - 0.08, z0, z0 + 0.02, segs=32)
    for k in range(12):
        ang = math.radians(190 + k * 13.5)
        cx = hall_c[0] + r_hall * math.cos(ang)
        cy = hall_c[1] + r_hall * math.sin(ang)
        sb.add_oriented_box(L, "interior_wall", cx, cy, 0.22, 0.22, z0, z_top, math.cos(ang), math.sin(ang))
    sb.add_curved_wall(L, "interior_wall", hall_c[0], hall_c[1], r_hall - 0.14, r_hall + 0.14,
                       85, 178, z0, z_top, segs=10, windows=[1, 3, 5, 7, 8], frame_mat="red_metal")
    sb.add_curved_wall(L, "interior_wall", hall_c[0], hall_c[1], r_hall - 0.14, r_hall + 0.14,
                       -12, 58, z0, z_top, segs=8, windows=[1, 2, 4, 5, 6], frame_mat="red_metal")
    sb.add_curved_wall(L, "wood", hall_c[0], hall_c[1], r_hall - 0.45, r_hall - 0.05,
                       58, 92, z0, z0 + 0.68, segs=6)

    sb.add_wall(L, "interior_wall", pt_A(2.8, 0.2), pt_A(2.8, 12.2), 0.16, z0, z_top,
                openings=[{"t0": 0.08 + i * 0.16, "t1": 0.15 + i * 0.16, "z0": z0, "z1": z0 + 1.22, "kind": "door", "leaf": False}
                          for i in range(6)])
    for v_div in (2.2, 4.2, 6.2, 8.2, 10.2, 12.0):
        sb.add_wall(L, "interior_wall", pt_A(0.2, v_div), pt_A(2.8, v_div), 0.14, z0, z_top)

    sb.add_wall(L, "interior_wall", pt_A(10.4, 5.2), pt_A(10.4, 13.4), 0.16, z0, z_top,
                openings=[{"t0": 0.10 + i * 0.24, "t1": 0.20 + i * 0.24, "z0": z0, "z1": z0 + 1.22, "kind": "door", "leaf": False}
                          for i in range(4)])
    for v_div in (5.2, 7.2, 9.2, 11.4):
        sb.add_wall(L, "interior_wall", pt_A(10.4, v_div), pt_A(13.0, v_div), 0.14, z0, z_top)

    for (uc, vc) in [(4.2, 11.4), (7.0, 11.6), (9.0, 11.4), (8.2, 2.8), (4.6, 3.6)]:
        cx, cy = pt_A(uc, vc)
        sb.add_oriented_box(L, "concrete", cx, cy, 0.24, 0.24, z0, z_top, UA[0], UA[1])

    # -------------------- EDIFICIO B Planta 0 (SIN escaleras interiores al fondo!) --------------------
    sb.add_prism(L, "concrete", [B_FL, B_FR, B_BR, B_BL], z0 - SLAB_T, z0, top_mat="floor_interior")

    b_front_l_ops = [
        {"t0": 0.04, "t1": 0.56, "z0": z0 + 0.14, "z1": z0 + 1.38, "kind": "window", "mullions": 7, "diag_bracing": True},
        {"t0": 0.62, "t1": 0.78, "z0": z0, "z1": z0 + 1.38, "kind": "window", "mullions": 2},
        {"t0": 0.82, "t1": 0.96, "z0": z0 + 0.14, "z1": z0 + 1.38, "kind": "window", "mullions": 2, "diag_bracing": True},
    ]
    sb.add_wall(L, "brick", B_FL, pt_B(B_FRONT_ROT_L, 0.0), 0.30, z0, z_top, openings=b_front_l_ops, frame_mat="red_metal")
    sb.add_wall(L, "brick", pt_B(B_FRONT_ROT_R, 0.0), B_FR, 0.30, z0, z_top,
                openings=[
                    {"t0": 0.04, "t1": 0.24, "z0": z0, "z1": z0 + 1.25, "kind": "door", "leaf": True, "leaf_mat": "wood"},
                    {"t0": 0.32, "t1": 0.86, "z0": z0 + 0.30, "z1": z0 + 1.32, "kind": "window", "mullions": 3, "diag_bracing": True},
                ], frame_mat="red_metal")
    sb.add_wall(L, "brick", B_BL, B_BR, 0.32, z0, z_top,
                openings=make_punched_windows(9, z0, z_top, 0.50, 0.84, 0.04, 0.45, 1), frame_mat="red_metal")
    # Extremo lejano-izquierdo: muro de ladrillo liso con puerta de salida a la escalera exterior (foto 3!)
    sb.add_wall(L, "brick", B_FL, B_BL, 0.30, z0, z_top,
                openings=[{"t0": 0.14, "t1": 0.36, "z0": z0, "z1": z0 + 1.30, "kind": "door", "leaf": True, "leaf_mat": "glass"}])
    sb.add_wall(L, "brick", B_FR, B_BR, 0.30, z0, z_top)

    # 6 aulas con gradas respetando la zona del ascensor y rotonda (pasillo 100% continuo!)
    room_u = [0.2, 4.7, 9.2, 13.7, 18.2, 24.3, B_LEN + 0.6]
    _build_edif_b_rooms(sb, L, z0, z_top, room_u, stepped=True)

    _build_single_rotonda_floor(sb, L, z0, z1, is_basement=False)
    _build_exterior_steel_stair_floor(sb, L, z0, z1, has_flights=True)


# ==============================================================================
#  4. PLANTA 1 (PRIMERA PLANTA — primera.jpg + fotos reales 4 y 6!)
# ==============================================================================

def build_planta_1(sb: SceneBuilder):
    L = "Planta_1"
    z0, z1 = Z_P1, Z_P2
    z_top = z0 + WALL_H

    # Losa Planta 1 Edificio A con HUECO CIRCULAR central
    hall_c = pt_A(6.8, 6.8)
    r_hole = 3.15
    n_seg = 24
    for i in range(n_seg):
        a0 = 2.0 * math.pi * i / n_seg
        a1 = 2.0 * math.pi * (i + 1) / n_seg
        def ray_box(ang):
            cu, cv = math.cos(ang), math.sin(ang)
            ts = []
            if cu > 1e-6: ts.append((A_LEN_U - 6.8) / cu)
            if cu < -1e-6: ts.append((0.0 - 6.8) / cu)
            if cv > 1e-6: ts.append((A_LEN_V - 6.8) / cv)
            if cv < -1e-6: ts.append((0.0 - 6.8) / cv)
            t = min(ts)
            return pt_A(6.8 + cu * t, 6.8 + cv * t)
        p_in0 = pt_A(6.8 + r_hole * math.cos(a0), 6.8 + r_hole * math.sin(a0))
        p_in1 = pt_A(6.8 + r_hole * math.cos(a1), 6.8 + r_hole * math.sin(a1))
        sb.add_prism(L, "concrete", [p_in0, ray_box(a0), ray_box(a1), p_in1], z0 - SLAB_T, z0, top_mat="floor_interior")

    # Fachada delantera azul de Planta 1 (EXACTO A FOTO 3!! SIN HUECO TRANSPARENTE!):
    # - Izquierda (v=0..5.4): marco azul + balcón retranqueado con celosía blanca + MURO INTERIOR CERRADO detrás!
    sb.add_wall(L, "facade_blue", A1, pt_A(A_LEN_U - 0.14, 5.4), 0.28, z0, z_top,
                openings=[
                    {"t0": 0.14, "t1": 0.36, "z0": z0, "z1": z_top - 0.20, "kind": "open"},
                    {"t0": 0.44, "t1": 0.86, "z0": z0 + 0.05, "z1": z_top - 0.20, "kind": "open"},
                ])
    # Cerramiento retranqueado sólido detrás del pórtico/balcón azul (evita ver a través del edificio!)
    sb.add_wall(L, "plaster_white", pt_A(A_LEN_U - 1.55, 0.2), pt_A(A_LEN_U - 1.55, 5.5), 0.24, z0, z_top,
                openings=[
                    {"t0": 0.20, "t1": 0.34, "z0": z0 + 0.30, "z1": z0 + 1.25, "kind": "window", "mullions": 0},
                    {"t0": 0.54, "t1": 0.78, "z0": z0, "z1": z0 + 1.25, "kind": "door", "leaf": True, "leaf_mat": "glass"},
                ], frame_mat="plinth_dark")
    # Celosía de lamas horizontales blancas en el balcón del Edificio A (foto 3!)
    for lz in (0.14, 0.28, 0.42, 0.56, 0.70):
        sb._add_beam_3d(L, "plaster_white",
                        (*pt_A(A_LEN_U - 0.22, 2.4), z0 + lz),
                        (*pt_A(A_LEN_U - 0.22, 4.65), z0 + lz), 0.032)
    # Mitad derecha: fachada azul maciza con UNA banda horizontal corrida limpia de 3 ventanas (foto 3!)
    sb.add_wall(L, "facade_blue", pt_A(A_LEN_U - 0.14, 5.4), A2, 0.28, z0, z_top,
                openings=make_ribbon_windows(3, z0, z_top, 0.46, 0.72, 0.06, 0.05, 1), frame_mat="red_metal")

    sb.add_wall(L, "facade_blue", A0, A1, 0.28, z0, z_top,
                openings=make_punched_windows(5, z0, z_top, 0.42, 0.74, 0.08, 0.45, 0), frame_mat="red_metal")
    sb.add_wall(L, "facade_blue", A0, A3, 0.28, z0, z_top,
                openings=make_ribbon_windows(3, z0, z_top, 0.48, 0.74, 0.15, 0.08, 1), frame_mat="red_metal")
    sb.add_wall(L, "facade_blue", A3, A2, 0.28, z0, z_top,
                openings=make_ribbon_windows(8, z0, z_top, 0.45, 0.76, 0.05, 0.025, 0), frame_mat="red_metal")

    # Galería circular + envolvente diagonal crema en Planta 1
    sb.add_curved_wall(L, "interior_wall", hall_c[0], hall_c[1], r_hole, r_hole + 0.22,
                       0, 360, z0, z0 + WALL_H * 0.90, segs=24,
                       windows=list(range(0, 24, 2)), frame_mat="red_metal", glass_mat="glass")
    sb.add_wall(L, "interior_wall", pt_A(2.6, 5.2), pt_A(5.4, 11.4), 0.16, z0, z_top,
                openings=[{"t0": 0.42, "t1": 0.58, "z0": z0, "z1": z0 + 1.20, "kind": "door", "leaf": False}])
    sb.add_wall(L, "interior_wall", pt_A(8.2, 2.2), pt_A(11.0, 8.4), 0.16, z0, z_top,
                openings=[{"t0": 0.42, "t1": 0.58, "z0": z0, "z1": z0 + 1.20, "kind": "door", "leaf": False}])
    sb.add_wall(L, "interior_wall", pt_A(5.4, 11.4), pt_A(7.2, 9.8), 0.16, z0, z_top)
    sb.add_wall(L, "interior_wall", pt_A(8.2, 2.2), pt_A(6.4, 3.8), 0.16, z0, z_top)

    for (uc, vc) in [(2.2, 3.2), (2.2, 8.2), (2.2, 11.4), (5.2, 11.8), (8.2, 11.8), (11.2, 11.4), (11.2, 5.0), (11.2, 2.2)]:
        cx, cy = pt_A(uc, vc)
        sb.add_oriented_box(L, "concrete", cx, cy, 0.24, 0.24, z0, z_top, UA[0], UA[1])

    # ---- CUERPO DE PLANTA 1 DEL BLOQUE DE DESPACHOS (FOTOS 1 y 3!! PORTAL DOBLE ALTURA ABIERTO + 5 LOGGIAS!)
    # La losa de Planta 1 arranca en u = 3.5 para dejar el gran portal esquinero (u = 1.4..3.5)
    # ABIERTO EN DOBLE ALTURA de suelo a Planta 2 (EXACTO A FOTO 1!!)
    p1_bar = [pt_D(3.5, -D_HALF_W), pt_D(10.6, -D_HALF_W), pt_D(10.6, D_HALF_W), pt_D(3.5, D_HALF_W)]
    sb.add_prism(L, "concrete", p1_bar, z0 - SLAB_T, z0, top_mat="floor_interior")

    # Fachada calle (v = -D_HALF_W, u = 3.5..10.6): LOS 5 HUECOS PROFUNDOS CUADRADOS EN LOGGIA (FOTO 1!!)
    # Marco exterior blanco profundo (0.55) con aberturas abiertas + pared retranqueada sombreada detrás!
    sb.add_wall(
        L, "plaster_white", pt_D(3.5, -D_HALF_W), pt_D(10.6, -D_HALF_W), 0.56, z0, z_top,
        openings=[
            {"t0": 0.04 + i * 0.19, "t1": 0.16 + i * 0.19, "z0": z0 + 0.14, "z1": z_top - 0.16, "kind": "open"}
            for i in range(5)
        ],
    )
    # Fondo sombreado retranqueado de las 5 loggias (sin cristal brillante, como foto 1!)
    sb.add_wall(
        L, "concrete", pt_D(3.5, -D_HALF_W + 0.56), pt_D(10.6, -D_HALF_W + 0.56), 0.18, z0, z_top,
        openings=make_punched_windows(5, z0, z_top, 0.25, 0.78, 0.06, 0.45, 0),
        frame_mat="plinth_dark",
    )

    # Fachada delantera-plaza (v = +D_HALF_W, foto 3 izquierda!): 5 ventanas retranqueadas entre pilares redondos
    sb.add_wall(
        L, "plaster_white", pt_D(3.5, D_HALF_W), pt_D(10.6, D_HALF_W), 0.30, z0, z_top,
        openings=make_punched_windows(5, z0, z_top, 0.20, 0.82, 0.05, 0.56, 0),
        frame_mat="red_metal",
    )
    # Cierre superior del testero izquierdo (u = 0.0) sobre el portal abierto (foto 1 y foto 3!)
    sb.add_wall(L, "plaster_white", pt_D(0.0, -D_HALF_W), pt_D(0.0, D_HALF_W), 0.30, z_top - 0.22, z_top)

    # Edificio B Planta 1 + tramo P1 de escalera exterior entre edificios
    _build_edif_b_upper_floor(sb, L, z0, z1, has_rear_balcony=False, n_rooms=6, is_p3_ribbon=False)
    _build_exterior_steel_stair_floor(sb, L, z0, z1, has_flights=True)


# ==============================================================================
#  Helper: Plantas superiores de Edificio B (P1, P2, P3)
# ==============================================================================

def _build_edif_b_upper_floor(sb: SceneBuilder, layer: str, z0: float, z1: float,
                              has_rear_balcony=True, n_rooms=7,
                              is_top_floor=False, is_p3_ribbon=False):
    z_top = z0 + WALL_H
    sb.add_prism(layer, "concrete", [B_FL, B_FR, B_BR, B_BL], z0 - SLAB_T, z0, top_mat="floor_interior")

    if is_p3_ribbon:
        sb.add_wall(layer, "plaster_white", B_FL, pt_B(B_FRONT_ROT_L, 0.0), 0.28, z0, z_top,
                    openings=[{"t0": 0.03, "t1": 0.97, "z0": z0 + 0.62, "z1": z0 + 1.38,
                               "kind": "window", "mullions": 11, "diag_bracing": True}],
                    frame_mat="red_metal")
        sb.add_wall(layer, "plaster_white", pt_B(B_FRONT_ROT_R, 0.0), B_FR, 0.28, z0, z_top,
                    openings=[{"t0": 0.06, "t1": 0.90, "z0": z0 + 0.62, "z1": z0 + 1.38,
                               "kind": "window", "mullions": 3, "diag_bracing": True}],
                    frame_mat="red_metal")
    else:
        sb.add_wall(layer, "plaster_white", B_FL, pt_B(B_FRONT_ROT_L, 0.0), 0.28, z0, z_top,
                    openings=make_punched_windows(10, z0, z_top, 0.34, 0.78, 0.04, 0.34, 0),
                    frame_mat="red_metal")
        sb.add_wall(layer, "plaster_white", pt_B(B_FRONT_ROT_R, 0.0), B_FR, 0.28, z0, z_top,
                    openings=make_punched_windows(3, z0, z_top, 0.34, 0.78, 0.08, 0.38, 0),
                    frame_mat="red_metal")

    # Extremo lejano-izquierdo (foto 3!): muro blanco limpio con pequeños balcones retranqueados en esquina
    sb.add_wall(layer, "plaster_white", B_FL, B_BL, 0.28, z0, z_top,
                openings=[{"t0": 0.08, "t1": 0.28, "z0": z0 + 0.12, "z1": z0 + 1.28, "kind": "window", "mullions": 0}],
                frame_mat="red_metal")

    # Testero cercano derecho liso blanco
    sb.add_wall(layer, "plaster_white", B_FR, B_BR, 0.28, z0, z_top,
                openings=[{"t0": 0.08, "t1": 0.16, "z0": z0 + 0.10, "z1": z0 + 1.45, "kind": "window", "mullions": 0}]
                if not is_p3_ribbon else None,
                frame_mat="concrete")

    if has_rear_balcony:
        balc_depth = 0.85
        b_bl_out = (B_BL[0] + VB[0] * balc_depth, B_BL[1] + VB[1] * balc_depth)
        b_br_out = (B_BR[0] + VB[0] * balc_depth, B_BR[1] + VB[1] * balc_depth)
        sb.add_prism(layer, "concrete", [B_BL, B_BR, b_br_out, b_bl_out], z0 - SLAB_T, z0, top_mat="paving")
        sb.add_railing(layer, "red_metal", b_bl_out, b_br_out, z0, height=0.68, post_spacing=1.35)
        sb.add_railing(layer, "red_metal", B_BL, b_bl_out, z0, height=0.68, post_spacing=0.8)
        sb.add_railing(layer, "red_metal", B_BR, b_br_out, z0, height=0.68, post_spacing=0.8)
        for k in range(8):
            t = (k + 0.5) / 8.0
            px = b_bl_out[0] + (b_br_out[0] - b_bl_out[0]) * t
            py = b_bl_out[1] + (b_br_out[1] - b_bl_out[1]) * t
            sb.add_oriented_box(layer, "plaster_white", px, py, 0.22, 0.22, z0, z_top, UB[0], UB[1])
        sb.add_wall(layer, "plaster_white", B_BL, B_BR, 0.24, z0, z_top,
                    openings=make_ribbon_windows(12, z0, z_top, 0.14, 0.86, 0.03, 0.02, 1), frame_mat="red_metal")
    else:
        sb.add_wall(layer, "plaster_white", B_BL, B_BR, 0.28, z0, z_top,
                    openings=make_punched_windows(11, z0, z_top, 0.34, 0.78, 0.04, 0.36, 0), frame_mat="red_metal")

    # Aulas limpias respetando la zona del ascensor y rotonda (sin pasarela cerrada ni escalera interior!)
    u_left_end = 18.2
    step_l = (u_left_end - 0.2) / float(max(1, n_rooms - 2))
    room_u = [0.2 + i * step_l for i in range(max(1, n_rooms - 2))] + [u_left_end, 24.3, B_LEN + 0.6]
    _build_edif_b_rooms(sb, layer, z0, z_top, room_u, stepped=False)

    _build_single_rotonda_floor(sb, layer, z0, z1, is_basement=False, is_top_floor=is_top_floor)


# ==============================================================================
#  Helper: Bloque de Despachos (Plantas 2, 3, 4 — fotos reales 3, 4, 6!)
# ==============================================================================

def _build_office_bar_floor(sb: SceneBuilder, layer: str, z0: float, z1: float, is_top_floor=False):
    z_top = z0 + WALL_H

    d_poly = [
        pt_D(0.0, -D_HALF_W),
        pt_D(D_LEN, -D_HALF_W),
        pt_D(D_LEN, D_HALF_W),
        pt_D(0.0, D_HALF_W),
    ]
    sb.add_prism(layer, "concrete", d_poly, z0 - SLAB_T, z0, top_mat="floor_interior")

    # Fachada izquierda-calle (v = -D_HALF_W, foto 1!): sellada exactamente contra el casetón (u=10.34..13.54)
    # - Tramo izquierdo calle (u=0.0..10.38): ventana más grande sobre el pilar de esquina + 7 ventanas pequeñas (foto 1!)
    sb.add_wall(
        layer, "plaster_white", pt_D(0.0, -D_HALF_W), pt_D(1.8, -D_HALF_W), 0.24, z0, z_top,
        openings=[{"t0": 0.28, "t1": 0.74, "z0": z0 + 0.22, "z1": z0 + 1.32, "kind": "window", "mullions": 0}],
        frame_mat="red_metal",
    )
    sb.add_wall(
        layer, "plaster_white", pt_D(1.8, -D_HALF_W), pt_D(10.38, -D_HALF_W), 0.24, z0, z_top,
        openings=make_punched_windows(7, z0, z_top, 0.34, 0.78, 0.04, 0.34, 0),
        frame_mat="red_metal",
    )
    # - Tramo derecho calle (u=13.50..D_LEN): 7 ventanas pequeñas ordenadas
    sb.add_wall(
        layer, "plaster_white", pt_D(13.50, -D_HALF_W), pt_D(D_LEN, -D_HALF_W), 0.24, z0, z_top,
        openings=make_punched_windows(7, z0, z_top, 0.34, 0.78, 0.04, 0.34, 0),
        frame_mat="red_metal",
    )

    # Fachada delantera-plaza (v = +D_HALF_W, foto 3!): sellada al milímetro contra CAS_PTS (u=10.24 y u=13.56, CERO HUECOS!)
    sb.add_wall(
        layer, "plaster_white", pt_D(0.0, D_HALF_W), pt_D(1.4, D_HALF_W), 0.24, z0, z_top,
        openings=[{"t0": 0.10, "t1": 0.90, "z0": z0 + 0.14, "z1": z0 + 1.36, "kind": "window", "mullions": 1}],
        frame_mat="red_metal",
    )
    sb.add_wall(
        layer, "plaster_white", pt_D(1.4, D_HALF_W), pt_D(10.28, D_HALF_W), 0.24, z0, z_top,
        openings=make_punched_windows(5, z0, z_top, 0.34, 0.78, 0.06, 0.32, 0),
        frame_mat="red_metal",
    )
    sb.add_wall(
        layer, "plaster_white", pt_D(13.52, D_HALF_W), pt_D(D_LEN, D_HALF_W), 0.24, z0, z_top,
        openings=make_punched_windows(8, z0, z_top, 0.34, 0.78, 0.04, 0.30, 0),
        frame_mat="red_metal",
    )

    # Testero izquierdo liso en blanco (foto 1 derecha): pared sólida sin huecos raros
    sb.add_wall(
        layer, "plaster_white", pt_D(0.0, -D_HALF_W), pt_D(0.0, D_HALF_W), 0.26, z0, z_top,
        openings=[{"t0": 0.12, "t1": 0.22, "z0": z0 + 0.30, "z1": z0 + 1.25, "kind": "window", "mullions": 0}],
        frame_mat="red_metal",
    )
    # Extremo derecho mirando a Edificio B
    sb.add_wall(
        layer, "plaster_white", pt_D(D_LEN, -D_HALF_W), pt_D(D_LEN, D_HALF_W), 0.24, z0, z_top,
        openings=[
            {"t0": 0.12, "t1": 0.45, "z0": z0 + 0.20, "z1": z0 + 1.35, "kind": "window", "mullions": 1},
            {"t0": 0.60, "t1": 0.92, "z0": z0 + 0.05, "z1": z0 + 1.38, "kind": "window", "mullions": 1},
        ],
        frame_mat="red_metal",
    )

    # NÚCLEO VERTICAL CENTRAL (CASETÓN) 100 % CERRADO POR TODOS SUS LADOS EXTERIORES (EXACTO A FOTOS 1 y 3!!)
    sb.add_prism(layer, "concrete", CAS_PTS, z0 - SLAB_T, z0, top_mat="floor_interior")
    # 1) Cara delantera-izquierda saliente (pt_D(10.24,+W) -> CAS[2]): fachada blanca con ventanita estrecha vertical (foto 3!)
    sb.add_wall(layer, "plaster_white", pt_D(10.24, D_HALF_W), CAS_PTS[2], 0.24, z0, z_top,
                openings=[{"t0": 0.18, "t1": 0.34, "z0": z0 + 0.20, "z1": z0 + 1.32, "kind": "window", "mullions": 0}],
                frame_mat="red_metal")
    # 2) Cara de retorno delantera-derecha (CAS[2] -> pt_D(13.56,+W)): ¡CERRADA 100%! (elimina el gran hueco de imagen 2!)
    sb.add_wall(layer, "plaster_white", CAS_PTS[2], pt_D(13.56, D_HALF_W), 0.24, z0, z_top,
                openings=[{"t0": 0.20, "t1": 0.72, "z0": z0 + 0.16, "z1": z0 + 1.34, "kind": "window", "mullions": 1}]
                if not is_top_floor else None,
                frame_mat="red_metal")
    # 3) Cara calle-izquierda saliente (pt_D(10.34,-W) -> CAS[0]): columna de ventanas verticales estrechas (foto 1!)
    sb.add_wall(layer, "plaster_white", pt_D(10.34, -D_HALF_W), CAS_PTS[0], 0.24, z0, z_top,
                openings=[{"t0": 0.25, "t1": 0.65, "z0": z0 + 0.18, "z1": z0 + 1.34, "kind": "window", "mullions": 0}],
                frame_mat="red_metal")
    # 4) Cara calle-derecha de retorno (CAS[0] -> pt_D(13.54,-W)): cerrada 100% en blanco!
    sb.add_wall(layer, "plaster_white", CAS_PTS[0], pt_D(13.54, -D_HALF_W), 0.24, z0, z_top)

    # Pasillo central longitudinal y despachos individuales a ambos lados
    vc_in = 0.56
    n_left = 13
    du_l = (D_LEN - 0.6) / float(n_left)
    for i in range(n_left):
        ua = 0.3 + i * du_l
        ub = ua + du_l
        sb.add_wall(layer, "interior_wall", pt_D(ua, -vc_in), pt_D(ub, -vc_in), 0.12, z0, z_top,
                    openings=[{"t0": 0.32, "t1": 0.66, "z0": z0, "z1": z0 + 1.22, "kind": "door", "leaf": False}],
                    frame_mat="wood")
        if i > 0:
            sb.add_wall(layer, "interior_wall", pt_D(ua, -D_HALF_W + 0.14), pt_D(ua, -vc_in), 0.12, z0, z_top)

    for seg_start, seg_end, n_off in [(0.3, 10.2, 5), (13.6, D_LEN - 0.3, 8)]:
        du_r = (seg_end - seg_start) / float(n_off)
        for i in range(n_off):
            ua = seg_start + i * du_r
            ub = ua + du_r
            sb.add_wall(layer, "interior_wall", pt_D(ua, vc_in), pt_D(ub, vc_in), 0.12, z0, z_top,
                        openings=[{"t0": 0.32, "t1": 0.66, "z0": z0, "z1": z0 + 1.22, "kind": "door", "leaf": False}],
                        frame_mat="wood")
            if i > 0:
                sb.add_wall(layer, "interior_wall", pt_D(ua, vc_in), pt_D(ua, D_HALF_W - 0.14), 0.12, z0, z_top)

    if not is_top_floor:
        zm = 0.5 * (z0 + z1)
        sb.add_stairs(layer, "concrete", pt_D(11.3, 1.15), pt_D(13.6, 1.15), width=0.82, z0=z0, z1=zm, steps=6, rail_mat="red_metal")
        sb.add_stairs(layer, "concrete", pt_D(13.6, 2.05), pt_D(11.3, 2.05), width=0.82, z0=zm, z1=z1 - 0.04, steps=6, rail_mat="red_metal")
        land_c = pt_D(14.1, 1.60)
        sb.add_oriented_box(layer, "concrete", land_c[0], land_c[1], 0.9, 1.8, zm - 0.10, zm, UD[0], UD[1])
    elev_c = pt_D(12.2, 2.95)
    sb.add_oriented_box(layer, "concrete", elev_c[0], elev_c[1], 1.05, 1.00, z0, z_top, UD[0], UD[1])


# ==============================================================================
#  5. PLANTA 2
# ==============================================================================

def build_planta_2(sb: SceneBuilder):
    L = "Planta_2"
    z0, z1 = Z_P2, Z_P3

    hole_u0, hole_u1 = 4.2, 9.4
    hole_v0, hole_v1 = 4.2, 9.4
    roof_strips = [
        [pt_A(0.0, 0.0), pt_A(A_LEN_U, 0.0), pt_A(A_LEN_U, hole_v0), pt_A(0.0, hole_v0)],
        [pt_A(0.0, hole_v1), pt_A(A_LEN_U, hole_v1), pt_A(A_LEN_U, A_LEN_V), pt_A(0.0, A_LEN_V)],
        [pt_A(0.0, hole_v0), pt_A(hole_u0, hole_v0), pt_A(hole_u0, hole_v1), pt_A(0.0, hole_v1)],
        [pt_A(hole_u1, hole_v0), pt_A(A_LEN_U, hole_v0), pt_A(A_LEN_U, hole_v1), pt_A(hole_u1, hole_v1)],
    ]
    for strip in roof_strips:
        sb.add_prism(L, "concrete", strip, z0 - SLAB_T, z0 + 0.02, top_mat="roof_edif_a")

    parapet_h = 3.63
    for pa, pb in [(A0, A1), (A1, A2), (A2, A3), (A3, A0)]:
        sb.add_wall(L, "facade_blue", pa, pb, 0.28, z0, parapet_h, top_mat="concrete")
    h0, h1, h2, h3 = pt_A(hole_u0, hole_v0), pt_A(hole_u1, hole_v0), pt_A(hole_u1, hole_v1), pt_A(hole_u0, hole_v1)
    for pa, pb in [(h0, h1), (h1, h2), (h2, h3), (h3, h0)]:
        sb.add_wall(L, "interior_wall", pa, pb, 0.18, z0, z0 + 0.18)

    _build_office_bar_floor(sb, L, z0, z1)
    _build_edif_b_upper_floor(sb, L, z0, z1, has_rear_balcony=True, n_rooms=7, is_p3_ribbon=False)
    _build_exterior_steel_stair_floor(sb, L, z0, z1, has_flights=True)


# ==============================================================================
#  6. PLANTA 3
# ==============================================================================

def build_planta_3(sb: SceneBuilder):
    L = "Planta_3"
    z0, z1 = Z_P3, Z_P4
    _build_office_bar_floor(sb, L, z0, z1)
    _build_edif_b_upper_floor(sb, L, z0, z1, has_rear_balcony=True, n_rooms=7,
                              is_top_floor=True, is_p3_ribbon=True)
    _build_exterior_steel_stair_floor(sb, L, z0, z1, has_flights=True)


# ==============================================================================
#  7. PLANTA 4 + CUBIERTA EDIFICIO B Y ROTONDA ÚNICA
# ==============================================================================

def build_planta_4(sb: SceneBuilder):
    L = "Planta_4"
    z0, z1 = Z_P4, Z_ROOF_D

    _build_office_bar_floor(sb, L, z0, z1, is_top_floor=True)

    sb.add_prism(L, "plaster_white", [B_FL, B_FR, B_BR, B_BL], z0 - SLAB_T, z0 + 0.03, top_mat="roof_grey")
    for pa, pb in [(B_FL, B_FR), (B_FR, B_BR), (B_BR, B_BL), (B_BL, B_FL)]:
        sb.add_wall(L, "plaster_white", pa, pb, 0.26, z0, z0 + 0.26, top_mat="plaster_white")

    # Resalte blanco angular alrededor de la rotonda sobre la cubierta del Edificio B
    sb.add_wall(L, "plaster_white", pt_B(18.6, 0.1), pt_B(21.4, 2.5), 0.16, z0, z0 + 0.18)
    sb.add_wall(L, "plaster_white", pt_B(21.4, 2.5), pt_B(26.6, 2.0), 0.16, z0, z0 + 0.18)
    sb.add_wall(L, "plaster_white", pt_B(26.6, 2.0), pt_B(25.2, 0.1), 0.16, z0, z0 + 0.18)

    _build_single_rotonda_floor(sb, L, z0, Z_TOWER_TOP, is_roof_drum=True)
    _build_exterior_steel_stair_floor(sb, L, z0, z1, has_flights=False)


# ==============================================================================
#  8. CUBIERTAS: BLOQUE DE DESPACHOS, CASETÓN CENTRAL Y TAPA DE ROTONDA
# ==============================================================================

def build_cubiertas(sb: SceneBuilder):
    L = "Cubiertas"
    z0 = Z_ROOF_D

    # Cubierta ligera metálica de la escalera exterior (a ras de cubierta, nunca más alta que el edificio!)
    _build_exterior_steel_stair_floor(sb, L, z0, z0, is_roof=True)

    d_poly = [
        pt_D(0.0, -D_HALF_W),
        pt_D(D_LEN, -D_HALF_W),
        pt_D(D_LEN, D_HALF_W),
        pt_D(0.0, D_HALF_W),
    ]
    sb.add_prism(L, "plaster_white", d_poly, z0 - SLAB_T, z0 + 0.03, top_mat="roof_grey")
    for i in range(4):
        sb.add_wall(L, "plaster_white", d_poly[i], d_poly[(i + 1) % 4], 0.24, z0, z0 + 0.28, top_mat="plaster_white")

    # Casetón central blanco 100 % cerrado + ventanita vertical (frente-izq) + óculo (retorno der) + corona metálica (foto 3!)
    sb.add_prism(L, "plaster_white", CAS_PTS, z0 - SLAB_T, Z_CASETON_TOP, top_mat="roof_grey")
    for i in range(4):
        sb.add_wall(L, "plaster_white", CAS_PTS[i], CAS_PTS[(i + 1) % 4], 0.22, Z_CASETON_TOP, Z_CASETON_TOP + 0.20)
        sb.add_railing(L, "plinth_dark", CAS_PTS[i], CAS_PTS[(i + 1) % 4], Z_CASETON_TOP + 0.20, height=0.45, post_spacing=0.85)
    # Ventanita vertical superior en cara frente-plaza (CAS[1]->CAS[2]) y cara calle (CAS[0]->CAS[1])
    sb.add_wall(L, "plaster_white", CAS_PTS[1], CAS_PTS[2], 0.26, z0, Z_CASETON_TOP,
                openings=[{"t0": 0.56, "t1": 0.64, "z0": z0 + 0.45, "z1": Z_CASETON_TOP - 0.45, "kind": "window", "mullions": 0}],
                frame_mat="red_metal")
    sb.add_wall(L, "plaster_white", CAS_PTS[0], CAS_PTS[1], 0.26, z0, Z_CASETON_TOP,
                openings=[{"t0": 0.16, "t1": 0.28, "z0": z0 + 0.35, "z1": Z_CASETON_TOP - 0.45, "kind": "window", "mullions": 0}],
                frame_mat="red_metal")
    # Óculo / ojo de buey en la cara de retorno derecha (CAS[2]->CAS[3], foto 3!)
    sb.add_wall(L, "plaster_white", CAS_PTS[2], CAS_PTS[3], 0.26, z0, Z_CASETON_TOP,
                openings=[{"t0": 0.14, "t1": 0.26, "z0": Z_CASETON_TOP - 1.05, "z1": Z_CASETON_TOP - 0.45, "kind": "window", "mullions": 0}],
                frame_mat="plinth_dark")

    # Tapa superior circular de grava arena del cilindro único de la Rotonda
    sb.add_cylinder(L, "concrete", ROT_C[0], ROT_C[1], ROT_R, Z_TOWER_TOP - 0.10, Z_TOWER_TOP + 0.04,
                    segs=32, top_mat="roof_grey")
    sb.add_curved_wall(L, "plaster_white", ROT_C[0], ROT_C[1],
                       ROT_R - 0.16, ROT_R + 0.02, 0, 360, Z_TOWER_TOP, Z_TOWER_TOP + 0.16, segs=32)


# ==============================================================================
#  MAIN
# ==============================================================================

def build_full_scene():
    sb = SceneBuilder(uv_scale=0.40)
    build_exteriores(sb)
    build_planta_m1(sb)
    build_planta_0(sb)
    build_planta_1(sb)
    build_planta_2(sb)
    build_planta_3(sb)
    build_planta_4(sb)
    build_cubiertas(sb)
    return sb


def main():
    tex_dir = os.path.join(SCRIPT_DIR, "textures")
    print("[1/4] Generando texturas PBR procedurales HD (512x512)...")
    textures_png = generate_all_textures(tex_dir, size=512)
    print(f"      -> {len(textures_png)} texturas PNG creadas en {tex_dir}")

    print("[2/4] Construyendo geometria arquitectonica V5...")
    sb = build_full_scene()
    total_tris, per_layer = sb.stats()
    print(f"      -> Total triangulos: {total_tris:,}")
    for lname, cnt in per_layer.items():
        print(f"         - {lname:20s}: {cnt:6,d} tris")

    glb_path = os.path.join(SCRIPT_DIR, "Etsiit_Detallado.glb")
    obj_path = os.path.join(SCRIPT_DIR, "Etsiit_Detallado.obj")
    mtl_path = os.path.join(SCRIPT_DIR, "Etsiit_Detallado.mtl")
    unity_bundle_path = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Totem", "EtsiitDetailed.bytes")

    print("[3/4] Exportando GLB (glTF 2.0 con texturas embebidas) y OBJ+MTL...")
    sb.export_glb(glb_path, textures_png)
    sb.export_obj_mtl(obj_path, mtl_path, tex_rel_dir="textures")
    print(f"      -> GLB: {glb_path} ({os.path.getsize(glb_path)/1024:.1f} KB)")
    print(f"      -> OBJ: {obj_path} ({os.path.getsize(obj_path)/1024:.1f} KB)")

    print("[4/4] Exportando bundle binario para Unity (EtsiitDetailed.bytes)...")
    sb.export_unity_bundle(unity_bundle_path, textures_png)
    print(f"      -> Unity Bundle: {unity_bundle_path} ({os.path.getsize(unity_bundle_path)/1024:.1f} KB)")
    print("Listo!")


if __name__ == "__main__":
    main()
