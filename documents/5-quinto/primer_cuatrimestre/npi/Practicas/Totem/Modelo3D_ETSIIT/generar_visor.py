"""
Genera visor_3d.html: visor WebGL 1.0 100% offline (sin CDN ni CORS al abrir por file://)
con el modelo 3D detallado de la ETSIIT, texturas PBR embebidas, cámara orbital, selector
de plantas Y un EDITOR INTERACTIVO DE NODOS Y RUTAS 3D:
  - Seleccionar cualquier nodo de graph.json (o crear nuevos nodos), arrastrarlo o hacer
    Shift+Clic / modo "Colocar" directamente sobre el plano 3D de su planta.
  - Ajuste fino por coordenadas (X, Y, Z) y planta (P-1..P4) con sincronización opcional
    para nodos verticales (ascensor / escalera).
  - Cálculo inteligente de rutas 3D:
      * ESCALERA DE CARACOL (STAIRS): hélice 3D en espiral subiendo por los peldaños reales.
      * ASCENSOR (ELEVATOR): tramo estrictamente vertical por el hueco del ascensor.
      * CAMINAR (WALK): trayectoria elevada sobre el suelo con rampas suaves y esquinas limpias.
  - Pulso animado recorriendo la ruta + botones de Copiar JSON y Descargar model_nodes.json.
"""

import base64
import http.server
import json
import os
import re
import socketserver
import struct
import sys
import webbrowser
import zlib

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from generar_etsiit_3d import build_full_scene, Z_M1, Z_P0, Z_P1, Z_P2, Z_P3, Z_P4, pt_B, pt_D
from textures_gen import generate_all_textures
from geom_builder import MATERIALS


HTML_TEMPLATE = r"""<!DOCTYPE html>
<html lang="es">
<head>
<meta charset="utf-8">
<title>Visor 3D + Editor de Nodos y Rutas — ETSIIT (UGR)</title>
<style>
  * { box-sizing: border-box; margin: 0; padding: 0; }
  body { background: #141115; color: #f1ecea; font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif; overflow: hidden; user-select: none; }
  canvas { display: block; width: 100vw; height: 100vh; cursor: grab; }
  canvas.placing { cursor: crosshair; }
  canvas:active { cursor: grabbing; }
  canvas.placing:active { cursor: crosshair; }

  .panel {
    position: fixed; top: 12px;
    background: rgba(24, 19, 22, 0.92); border: 1px solid rgba(255,255,255,0.12);
    border-radius: 14px; padding: 13px 14px; backdrop-filter: blur(8px);
    box-shadow: 0 12px 32px rgba(0,0,0,0.48); z-index: 10;
  }
  #hud { left: 12px; width: 256px; max-height: calc(100vh - 56px); overflow-y: auto; }
  #editor { right: 12px; width: 320px; max-height: calc(100vh - 24px); overflow-y: auto; }

  h1 { font-size: 14px; font-weight: 700; letter-spacing: 0.2px; margin-bottom: 3px; color: #f7f2f0; }
  h2 { font-size: 13px; font-weight: 700; color: #f7f2f0; margin-bottom: 6px; display: flex; align-items: center; justify-content: space-between; }
  .sub { font-size: 11px; color: #a89998; margin-bottom: 10px; line-height: 1.35; }
  .section { font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.8px; color: #c49b94; margin: 10px 0 6px; }
  .grid { display: grid; grid-template-columns: repeat(2, 1fr); gap: 5px; }
  .grid3 { display: grid; grid-template-columns: repeat(3, 1fr); gap: 5px; }

  button {
    background: #2b2226; color: #ece5e3; border: 1px solid rgba(255,255,255,0.10);
    border-radius: 8px; padding: 6px 8px; font-size: 11.5px; font-weight: 500; cursor: pointer;
    transition: background 0.12s, border-color 0.12s;
  }
  button:hover { background: #3b2e33; border-color: rgba(224,133,124,0.55); }
  button.active { background: #c65d55; border-color: #ef9c95; color: #fff; font-weight: 700; }
  button.primary { background: #367856; border-color: #6bc496; color: #fff; font-weight: 700; }
  button.primary:hover { background: #419168; }
  button.save-btn {
    width: 100%; padding: 9px 10px; font-size: 12.5px; font-weight: 700;
    background: linear-gradient(135deg, #2f855a, #2b6cb0); border-color: #7ee09b; color: #fff;
  }
  button.save-btn:hover { filter: brightness(1.12); }
  button.save-btn:disabled { opacity: 0.6; cursor: wait; }
  button.warn { background: #7a3b34; border-color: #e0857c; color: #fff; }
  button.small { padding: 4px 7px; font-size: 11px; }
  .save-status {
    font-size: 10.5px; color: #b8a9a7; margin: 5px 0 7px; line-height: 1.3;
    background: rgba(255,255,255,0.04); border-radius: 7px; padding: 5px 7px;
  }
  .edge-list {
    max-height: 128px; overflow-y: auto; border: 1px solid rgba(255,255,255,0.09);
    border-radius: 9px; background: #191316; padding: 4px; margin-top: 6px;
  }
  .edge-item {
    display: flex; align-items: center; justify-content: space-between; gap: 5px;
    padding: 4px 6px; border-radius: 6px; font-size: 11px;
  }
  .edge-item:hover { background: #2c2227; }
  .edge-label { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; flex: 1; }
  .kbadge {
    font-size: 9.5px; font-weight: 700; padding: 1px 5px; border-radius: 4px; flex-shrink: 0;
  }
  .kbadge.WALK { background: rgba(242,140,115,0.22); color: #f6b09f; }
  .kbadge.STAIRS { background: rgba(82,224,245,0.20); color: #7cebf9; }
  .kbadge.ELEVATOR { background: rgba(250,209,77,0.22); color: #fbd86c; }
  .edge-del {
    background: transparent; border: none; color: #c98680; padding: 1px 5px; font-size: 12px;
    line-height: 1; border-radius: 4px;
  }
  .edge-del:hover { background: #6b2926; color: #fff; }
  .section-row { display: flex; align-items: center; justify-content: space-between; margin: 10px 0 6px; }
  .section-row .section { margin: 0; }

  select, input[type=text], input[type=number] {
    width: 100%; background: #1c1619; color: #f3eceb;
    border: 1px solid rgba(255,255,255,0.14); border-radius: 7px;
    padding: 5px 7px; font-size: 12px; outline: none;
  }
  select:focus, input:focus { border-color: #e0857c; }
  label.chk { display: flex; align-items: center; gap: 7px; cursor: pointer; font-size: 11.5px; margin-top: 5px; color: #ddd2d0; }
  input[type=checkbox] { accent-color: #e0857c; width: 14px; height: 14px; cursor: pointer; }

  .node-list {
    max-height: 175px; overflow-y: auto; border: 1px solid rgba(255,255,255,0.09);
    border-radius: 9px; background: #191316; padding: 4px; margin-bottom: 8px;
  }
  .node-item {
    display: flex; align-items: center; justify-content: space-between; gap: 6px;
    padding: 5px 7px; border-radius: 6px; cursor: pointer; font-size: 11.5px;
    transition: background 0.1s;
  }
  .node-item:hover { background: #2c2227; }
  .node-item.sel { background: #4a292b; border: 1px solid #e0857c; color: #fff; font-weight: 600; }
  .badge {
    font-size: 10px; font-weight: 700; padding: 1px 5px; border-radius: 5px;
    background: #2f252a; color: #e8b98e; flex-shrink: 0;
  }
  .coord-row { display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 6px; margin: 6px 0; }
  .field label { display: block; font-size: 10px; color: #b39f9e; margin-bottom: 2px; }
  .hint-box {
    background: rgba(224,133,124,0.13); border: 1px solid rgba(224,133,124,0.38);
    border-radius: 8px; padding: 7px 9px; font-size: 11px; color: #f6ddd9;
    line-height: 1.35; margin: 7px 0;
  }
  .toast {
    position: fixed; bottom: 16px; left: 50%; transform: translateX(-50%);
    background: #2e6b4c; color: #fff; padding: 8px 16px; border-radius: 10px;
    font-size: 12.5px; font-weight: 600; box-shadow: 0 8px 24px rgba(0,0,0,0.45);
    opacity: 0; pointer-events: none; transition: opacity 0.2s; z-index: 50;
  }
  .toast.show { opacity: 1; }

  #labels { position: fixed; inset: 0; pointer-events: none; overflow: hidden; z-index: 5; }
  .nlabel {
    position: absolute; transform: translate(-50%, -135%);
    background: rgba(20, 15, 18, 0.84); color: #f5eeec;
    border: 1px solid rgba(255,255,255,0.22); border-radius: 6px;
    padding: 2px 6px; font-size: 10.5px; font-weight: 600; white-space: nowrap;
    box-shadow: 0 3px 10px rgba(0,0,0,0.45);
  }
  .nlabel.sel { background: #c65d55; border-color: #ffd5cf; color: #fff; font-size: 11.5px; z-index: 6; }
  .nlabel.start { border-color: #7ee09b; }
  .nlabel.end { border-color: #f3c27a; }

  #info {
    position: fixed; bottom: 12px; left: 12px; font-size: 11px; color: #a89998;
    background: rgba(24,19,22,0.85); padding: 6px 11px; border-radius: 9px;
    border: 1px solid rgba(255,255,255,0.08); z-index: 10;
  }
  #status { position: fixed; top: 50%; left: 50%; transform: translate(-50%,-50%); font-size: 14px; color: #e8b98e; z-index: 20; }
</style>
</head>
<body>
<canvas id="gl"></canvas>
<div id="labels"></div>
<div id="status">Cargando modelo 3D ETSIIT…</div>

<!-- PANEL IZQUIERDO: PLANTAS Y CÁMARA -->
<div class="panel" id="hud">
  <h1>ETSIIT 3D — Visor</h1>
  <div class="sub">Arrastrar: girar · Rueda: zoom · Clic dcho: mover · <b>Shift+Clic</b>: colocar nodo seleccionado.</div>

  <div class="section">Corte por planta</div>
  <div class="grid" id="cutBtns">
    <button data-cut="7" class="active">Completo</button>
    <button data-cut="1">Sótano (-1)</button>
    <button data-cut="2">Planta 0 (Baja)</button>
    <button data-cut="3">Planta 1</button>
    <button data-cut="4">Planta 2</button>
    <button data-cut="5">Planta 3</button>
    <button data-cut="6">Planta 4 / Tej. B</button>
    <button data-cut="0">Solo Exteriores</button>
  </div>

  <label class="chk"><input type="checkbox" id="ghostChk" checked> Plantas superiores translúcidas</label>
  <label class="chk"><input type="checkbox" id="extChk" checked> Mostrar exteriores y parcela</label>
  <label class="chk"><input type="checkbox" id="lblChk" checked> Etiquetas de nodos</label>
  <label class="chk"><input type="checkbox" id="pulseChk" checked> Animar pulso de ruta</label>

  <div class="section">Vistas rápidas</div>
  <div class="grid">
    <button id="camGif">Picado</button>
    <button id="camTop">Cenital (editar)</button>
    <button id="camBack">Trasera</button>
    <button id="camRotonda">Zoom Rotonda</button>
  </div>
</div>

<!-- PANEL DERECHO: EDITOR DE NODOS Y RUTAS 3D -->
<div class="panel" id="editor">
  <h2>
    <span>Editor de Nodos y Rutas</span>
    <span style="display:flex;gap:4px;">
      <button class="small" id="btnAddNode">+ Nodo</button>
      <button class="small warn" id="btnDelNode" title="Eliminar nodo seleccionado">🗑</button>
    </span>
  </h2>

  <div class="field" style="margin-bottom:8px;">
    <label>Ruta activa a visualizar</label>
    <select id="routeSelect"></select>
  </div>

  <div class="section">Nodos del mapa (clic para editar)</div>
  <div class="node-list" id="nodeList"></div>

  <div class="grid" style="margin-bottom:6px;">
    <button id="btnPlaceMode">📍 Colocar con clic</button>
    <button id="btnFocusNode">🎯 Enfocar nodo</button>
  </div>

  <div class="hint-box" id="placeHint" style="display:none;">
    <b>Modo colocación activo:</b> haz clic sobre cualquier punto del edificio para situar <b id="placeTargetName"></b> en su planta (o desactívalo para volver a girar con clic izquierdo).
  </div>

  <div id="nodeForm">
    <div class="grid" style="margin-bottom:6px;">
      <div class="field">
        <label>ID del nodo</label>
        <input type="text" id="inpId" readonly>
      </div>
      <div class="field">
        <label>Planta</label>
        <select id="inpFloor">
          <option value="P-1">P-1 (Sótano)</option>
          <option value="P0">P0 (Baja)</option>
          <option value="P1">P1 (Primera)</option>
          <option value="P2">P2 (Segunda)</option>
          <option value="P3">P3 (Tercera)</option>
          <option value="P4">P4 (Cuarta)</option>
        </select>
      </div>
    </div>

    <div class="field" style="margin-bottom:6px;">
      <label>Nombre visible (graph.json)</label>
      <input type="text" id="inpNameEs" placeholder="Ej: Aula 1.2, Cafetería…">
    </div>

    <div class="coord-row">
      <div class="field"><label>X (STL)</label><input type="number" step="0.1" id="inpX"></div>
      <div class="field"><label>Y (STL)</label><input type="number" step="0.1" id="inpY"></div>
      <div class="field"><label>Z (altura)</label><input type="number" step="0.05" id="inpZ"></div>
    </div>

    <label class="chk"><input type="checkbox" id="syncVertChk" checked> Sincronizar X/Y con su par vertical (escalera/ascensor)</label>
    <label class="chk"><input type="checkbox" id="autoCutChk" checked> Cortar vista automáticamente a la planta del nodo</label>
    <label class="chk"><input type="checkbox" id="showAllEdgesChk" checked> Mostrar todas las conexiones del grafo en 3D</label>

    <div class="section-row">
      <div class="section">Conexiones (aristas)</div>
      <label style="font-size:10.5px;color:#b8a9a7;display:flex;align-items:center;gap:4px;cursor:pointer;">
        <input type="checkbox" id="filterNodeEdgesChk"> Solo nodo sel.
      </label>
    </div>
    <div class="grid" style="margin-bottom:5px;">
      <div class="field"><label>Desde</label><select id="selEdgeFrom"></select></div>
      <div class="field"><label>Hasta</label><select id="selEdgeTo"></select></div>
    </div>
    <div style="display:grid;grid-template-columns:1fr auto auto;gap:5px;align-items:end;">
      <div class="field">
        <label>Tipo de tramo</label>
        <select id="selEdgeKind">
          <option value="WALK">WALK (Caminar)</option>
          <option value="STAIRS">STAIRS (Escalera)</option>
          <option value="ELEVATOR">ELEVATOR (Ascensor)</option>
        </select>
      </div>
      <button class="primary small" id="btnAddEdge" style="height:28px;">+ Conectar</button>
      <button class="small" id="btnConnectMode" style="height:28px;" title="Conectar haciendo clic en otro nodo 3D">🔗 Clic</button>
    </div>
    <div class="hint-box" id="connectHint" style="display:none;">
      <b>Modo conectar activo:</b> haz clic sobre otro nodo del mapa 3D para unirlo con <b id="connectSourceName"></b>.
    </div>
    <div class="edge-list" id="edgeList"></div>

    <div class="section">Ajustes de escalera en espiral</div>
    <div class="coord-row">
      <div class="field"><label>Radio espiral</label><input type="number" step="0.05" min="0.2" max="2.0" id="inpSpiralR" value="0.62"></div>
      <div class="field"><label>Vueltas/planta</label><input type="number" step="0.05" min="0.25" max="2.0" id="inpSpiralTurns" value="0.85"></div>
      <div class="field"><label>Ángulo inicio°</label><input type="number" step="10" id="inpSpiralDeg" value="-100"></div>
    </div>
  </div>

  <div class="section">Guardar en Unity y actualizar visor</div>
  <button class="save-btn" id="btnSaveAll">💾 Guardar y actualizar visor</button>
  <div class="save-status" id="saveStatus">Comprobando modo de guardado…</div>
  <div class="grid3">
    <button class="small" id="btnCopyJson">📋 Copiar</button>
    <button class="small" id="btnDownloadJson">⬇ Nodos</button>
    <button class="small" id="btnDownloadGraph">⬇ Grafo</button>
  </div>
  <div style="margin-top:5px;">
    <button class="warn small" id="btnResetNodes" style="width:100%;">↺ Restablecer cambios</button>
  </div>
</div>

<div id="info">__STATS__</div>
<div class="toast" id="toast"></div>

<script>
const MODEL_META = __META_JSON__;
const BIN_B64 = "__BIN_B64__";
const TEX_MAP = __TEX_JSON__;
/*__GRAPH_START__*/const INIT_GRAPH = __GRAPH_JSON__;/*__GRAPH_END__*/
/*__FULL_GRAPH_START__*/const FULL_GRAPH = __FULL_GRAPH_JSON__;/*__FULL_GRAPH_END__*/
/*__NODES_START__*/const INIT_NODES = __NODES_JSON__;/*__NODES_END__*/

(async function main() {
  const canvas = document.getElementById("gl");
  const gl = canvas.getContext("webgl", { antialias: true, alpha: false });
  if (!gl) { document.getElementById("status").textContent = "WebGL no disponible."; return; }

  // Decode compressed model geometry
  const rawStr = atob(BIN_B64);
  const compressed = new Uint8Array(rawStr.length);
  for (let i = 0; i < rawStr.length; i++) compressed[i] = rawStr.charCodeAt(i);
  const ds = new DecompressionStream("deflate");
  const writer = ds.writable.getWriter();
  writer.write(compressed);
  writer.close();
  const binBuf = await new Response(ds.readable).arrayBuffer();
  const f32 = new Float32Array(binBuf);

  // ---------------- Program 1: Textured architectural mesh ----------------
  const vsTex = `
    attribute vec3 aPos;
    attribute vec3 aNrm;
    attribute vec2 aUv;
    uniform mat4 uMVP;
    varying vec3 vNrm;
    varying vec2 vUv;
    void main() {
      gl_Position = uMVP * vec4(aPos, 1.0);
      vNrm = aNrm;
      vUv = aUv;
    }
  `;
  const fsTex = `
    precision mediump float;
    varying vec3 vNrm;
    varying vec2 vUv;
    uniform sampler2D uTex;
    uniform float uAlpha;
    uniform float uGhost;
    void main() {
      vec3 n = normalize(vNrm);
      vec3 l1 = normalize(vec3(0.45, 0.78, 0.42));
      vec3 l2 = normalize(vec3(-0.60, 0.45, -0.50));
      float d1 = max(dot(n, l1), 0.0);
      float d2 = max(dot(n, l2), 0.0);
      float hemi = 0.36 + 0.14 * n.y;
      float sh = clamp(hemi + 0.56 * d1 + 0.18 * d2, 0.25, 1.12);
      vec3 col = texture2D(uTex, vUv).rgb * sh;
      if (uGhost > 0.5) col = mix(col, vec3(0.75, 0.80, 0.90), 0.38);
      gl_FragColor = vec4(col, uAlpha);
    }
  `;

  // ---------------- Program 2: Solid color overlay (routes, markers, gizmo) ----------------
  const vsCol = `
    attribute vec3 aPos;
    attribute vec4 aCol;
    uniform mat4 uMVP;
    varying vec4 vCol;
    void main() {
      gl_Position = uMVP * vec4(aPos, 1.0);
      vCol = aCol;
    }
  `;
  const fsCol = `
    precision mediump float;
    varying vec4 vCol;
    void main() { gl_FragColor = vCol; }
  `;

  function makeProg(vs, fs) {
    function comp(type, src) {
      const s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s); return s;
    }
    const p = gl.createProgram();
    gl.attachShader(p, comp(gl.VERTEX_SHADER, vs));
    gl.attachShader(p, comp(gl.FRAGMENT_SHADER, fs));
    gl.linkProgram(p);
    return p;
  }
  const progTex = makeProg(vsTex, fsTex);
  const progCol = makeProg(vsCol, fsCol);

  // Upload textures
  const glTex = {};
  await Promise.all(Object.entries(TEX_MAP).map(([name, b64]) => new Promise(resolve => {
    const img = new Image();
    img.onload = () => {
      const t = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, t);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, img);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.REPEAT);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.REPEAT);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      gl.generateMipmap(gl.TEXTURE_2D);
      glTex[name] = t;
      resolve();
    };
    img.src = "data:image/png;base64," + b64;
  })));

  const meshVbo = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, meshVbo);
  gl.bufferData(gl.ARRAY_BUFFER, f32, gl.STATIC_DRAW);

  const dynVbo = gl.createBuffer();
  document.getElementById("status").style.display = "none";

  // ---------------- Floor & Node State ----------------
  const FLOOR_Z = { "P-1": -1.7025, "P0": 0.0, "P1": 1.7025, "P2": 3.405, "P3": 5.1075, "P4": 6.81 };
  const FLOOR_CUT = { "P-1": 1, "P0": 2, "P1": 3, "P2": 4, "P3": 5, "P4": 6 };

  let savedNodesSnapshot = JSON.parse(JSON.stringify(INIT_NODES));
  let savedGraphSnapshot = JSON.parse(JSON.stringify(INIT_GRAPH));
  let savedFullGraphSnapshot = JSON.parse(JSON.stringify(FULL_GRAPH));

  function cloneInitNodes() {
    return savedNodesSnapshot.nodes.map(n => ({ ...n }));
  }
  function cloneInitEdges() {
    return savedGraphSnapshot.edges.map(e => ({ from: e.from, to: e.to, kind: e.kind || "WALK" }));
  }
  function cloneNodeNames() {
    const m = {};
    for (const gn of savedGraphSnapshot.nodes) m[gn.id] = gn.nameEs || gn.id;
    return m;
  }

  let nodes = cloneInitNodes();
  let edges = cloneInitEdges();
  let nodeNames = cloneNodeNames();
  let selectedId = nodes[0] ? nodes[0].id : null;
  let activeRouteId = savedGraphSnapshot.routes[0] ? savedGraphSnapshot.routes[0].id : "ALL";
  let placeMode = false;
  let connectMode = false;
  let hoverPtStl = null;
  let syncVert = true;
  let autoCut = true;
  let showAllEdges = true;
  let filterNodeEdges = false;
  let showLabels = true;
  let animatePulse = true;
  let spiralRadius = (savedNodesSnapshot.spiral && savedNodesSnapshot.spiral.radius) || 0.62;
  let spiralTurnsPerFloor = (savedNodesSnapshot.spiral && savedNodesSnapshot.spiral.turnsPerFloor) || 0.85;
  let spiralStartDeg = (savedNodesSnapshot.spiral && savedNodesSnapshot.spiral.startDeg !== undefined) ? savedNodesSnapshot.spiral.startDeg : -100;
  document.getElementById("inpSpiralR").value = spiralRadius;
  document.getElementById("inpSpiralTurns").value = spiralTurnsPerFloor;
  document.getElementById("inpSpiralDeg").value = spiralStartDeg;

  // Map edge lookup by "from->to"
  let edgeMap = {};
  function rebuildEdgeMap() {
    edgeMap = {};
    for (const e of edges) {
      edgeMap[e.from + "->" + e.to] = e;
      edgeMap[e.to + "->" + e.from] = { ...e, from: e.to, to: e.from };
    }
  }
  rebuildEdgeMap();

  // Coordinate conversions: STL (x, y, z) <-> WebGL Y-up (X=x, Y=z, Z=-y)
  function stlToGl(x, y, z) { return [x, z, -y]; }
  function glToStl(X, Y, Z) { return [X, -Z, Y]; }

  // ---------------- Smart 3D Route Builder ----------------
  const ROUTE_LIFT = 0.24;

  function buildEdgePoints(nA, nB, kind) {
    const zA = nA.z + ROUTE_LIFT;
    const zB = nB.z + ROUTE_LIFT;
    const dz = zB - zA;

    if (kind === "ELEVATOR" && Math.abs(dz) > 0.2) {
      // Ascensor: tramo estrictamente vertical por el centro del hueco!
      const cx = 0.5 * (nA.x + nB.x);
      const cy = 0.5 * (nA.y + nB.y);
      const pts = [[nA.x, nA.y, zA]];
      if (Math.hypot(cx - nA.x, cy - nA.y) > 0.05) pts.push([cx, cy, zA]);
      const steps = 8;
      for (let i = 1; i <= steps; i++) {
        pts.push([cx, cy, zA + dz * (i / steps)]);
      }
      if (Math.hypot(nB.x - cx, nB.y - cy) > 0.05) pts.push([nB.x, nB.y, zB]);
      return pts;
    }

    if (kind === "STAIRS" && Math.abs(dz) > 0.2) {
      // Escalera de caracol: hélice 3D real subiendo/bajando en espiral por los peldaños!
      const cx = 0.5 * (nA.x + nB.x);
      const cy = 0.5 * (nA.y + nB.y);
      const nFloors = Math.max(0.5, Math.abs(dz) / 1.7025);
      const totalTurns = spiralTurnsPerFloor * nFloors;
      const dir = dz >= 0 ? 1 : -1;
      const segs = Math.max(24, Math.round(nFloors * 28));
      const a0 = (spiralStartDeg * Math.PI) / 180;
      const r = spiralRadius;

      const pts = [];
      // Entrada limpia desde el nodo de salida hacia el inicio de la espiral
      const sx = cx + r * Math.cos(a0);
      const sy = cy + r * Math.sin(a0);
      pts.push([nA.x, nA.y, zA]);
      if (Math.hypot(sx - nA.x, sy - nA.y) > 0.08) pts.push([sx, sy, zA]);

      for (let i = 1; i <= segs; i++) {
        const t = i / segs;
        const ang = a0 + dir * totalTurns * 2 * Math.PI * t;
        pts.push([
          cx + r * Math.cos(ang),
          cy + r * Math.sin(ang),
          zA + dz * t,
        ]);
      }
      // Salida limpia al nodo de llegada
      const last = pts[pts.length - 1];
      if (Math.hypot(nB.x - last[0], nB.y - last[1]) > 0.08) {
        pts.push([nB.x, nB.y, zB]);
      }
      return pts;
    }

    // WALK (caminar): interpolación limpia (con rampa suave si cambia Z entre calle y terraza)
    const dist = Math.hypot(nB.x - nA.x, nB.y - nA.y);
    const sub = Math.max(2, Math.ceil(dist / 1.5));
    const pts = [];
    for (let i = 0; i <= sub; i++) {
      const t = i / sub;
      pts.push([nA.x + (nB.x - nA.x) * t, nA.y + (nB.y - nA.y) * t, zA + dz * t]);
    }
    return pts;
  }

  function getActiveRoutePolylines() {
    const byId = {};
    for (const n of nodes) byId[n.id] = n;
    const polylines = []; // [{ points: [[x,y,z]...], kind }]
    const bgPolylines = [];
    if (activeRouteId === "ALL") {
      for (const e of edges) {
        if (byId[e.from] && byId[e.to]) {
          polylines.push({ points: buildEdgePoints(byId[e.from], byId[e.to], e.kind), kind: e.kind });
        }
      }
      return { polylines, bgPolylines, startId: null, endId: null, fullPath: [] };
    }
    const route = savedGraphSnapshot.routes.find(r => r.id === activeRouteId);
    if (!route) return { polylines: [], bgPolylines: [], startId: null, endId: null, fullPath: [] };
    const fullPath = [];
    const activeKeys = new Set();
    for (let i = 0; i < route.stops.length - 1; i++) {
      const aId = route.stops[i].nodeId;
      const bId = route.stops[i + 1].nodeId;
      const nA = byId[aId], nB = byId[bId];
      if (!nA || !nB) continue;
      activeKeys.add(aId + "->" + bId);
      activeKeys.add(bId + "->" + aId);
      const e = edgeMap[aId + "->" + bId];
      const kind = e ? e.kind : "WALK";
      const pts = buildEdgePoints(nA, nB, kind);
      polylines.push({ points: pts, kind });
      for (let k = (fullPath.length ? 1 : 0); k < pts.length; k++) fullPath.push(pts[k]);
    }
    if (showAllEdges) {
      for (const e of edges) {
        if (activeKeys.has(e.from + "->" + e.to)) continue;
        if (byId[e.from] && byId[e.to]) {
          bgPolylines.push({ points: buildEdgePoints(byId[e.from], byId[e.to], e.kind), kind: e.kind });
        }
      }
    }
    return {
      polylines,
      bgPolylines,
      startId: route.stops[0] ? route.stops[0].nodeId : null,
      endId: route.stops.length ? route.stops[route.stops.length - 1].nodeId : null,
      fullPath,
    };
  }

  // ---------------- Dynamic 3D Geometry Helpers (tubes, spheres, rings) ----------------
  function pushTri(arr, p0, p1, p2, col) {
    arr.push(
      p0[0], p0[1], p0[2], col[0], col[1], col[2], col[3],
      p1[0], p1[1], p1[2], col[0], col[1], col[2], col[3],
      p2[0], p2[1], p2[2], col[0], col[1], col[2], col[3]
    );
  }
  function pushQuad(arr, p0, p1, p2, p3, col) {
    pushTri(arr, p0, p1, p2, col);
    pushTri(arr, p0, p2, p3, col);
  }
  function pushTubeSegment(arr, a, b, rad, col) {
    const dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2];
    const l = Math.hypot(dx, dy, dz);
    if (l < 1e-4) return;
    const ux = dx / l, uy = dy / l, uz = dz / l;
    let rx, ry, rz;
    if (Math.abs(uy) < 0.9) { rx = uz; ry = 0; rz = -ux; }
    else { rx = 1; ry = 0; rz = 0; }
    const rl = Math.hypot(rx, ry, rz) || 1;
    rx /= rl; ry /= rl; rz /= rl;
    const vx = uy * rz - uz * ry, vy = uz * rx - ux * rz, vz = ux * ry - uy * rx;

    const segs = 6;
    const rA = [], rB = [];
    for (let i = 0; i < segs; i++) {
      const ang = (i / segs) * Math.PI * 2;
      const c = Math.cos(ang) * rad, s = Math.sin(ang) * rad;
      const ox = rx * c + vx * s, oy = ry * c + vy * s, oz = rz * c + vz * s;
      rA.push([a[0] + ox, a[1] + oy, a[2] + oz]);
      rB.push([b[0] + ox, b[1] + oy, b[2] + oz]);
    }
    for (let i = 0; i < segs; i++) {
      const j = (i + 1) % segs;
      pushQuad(arr, rA[i], rA[j], rB[j], rB[i], col);
    }
  }
  function pushOcta(arr, c, r, col) {
    const top = [c[0], c[1] + r * 1.2, c[2]];
    const bot = [c[0], c[1] - r * 0.6, c[2]];
    const ring = [];
    const segs = 10;
    for (let i = 0; i < segs; i++) {
      const a = (i / segs) * Math.PI * 2;
      ring.push([c[0] + r * Math.cos(a), c[1] + r * 0.15, c[2] + r * Math.sin(a)]);
    }
    for (let i = 0; i < segs; i++) {
      const j = (i + 1) % segs;
      pushTri(arr, ring[i], ring[j], top, col);
      pushTri(arr, ring[j], ring[i], bot, [col[0]*0.7, col[1]*0.7, col[2]*0.7, col[3]]);
    }
  }
  function pushRing(arr, c, rIn, rOut, col) {
    const segs = 20;
    for (let i = 0; i < segs; i++) {
      const a0 = (i / segs) * Math.PI * 2;
      const a1 = ((i + 1) / segs) * Math.PI * 2;
      const p0 = [c[0] + rIn * Math.cos(a0), c[1], c[2] + rIn * Math.sin(a0)];
      const p1 = [c[0] + rOut * Math.cos(a0), c[1], c[2] + rOut * Math.sin(a0)];
      const p2 = [c[0] + rOut * Math.cos(a1), c[1], c[2] + rOut * Math.sin(a1)];
      const p3 = [c[0] + rIn * Math.cos(a1), c[1], c[2] + rIn * Math.sin(a1)];
      pushQuad(arr, p0, p1, p2, p3, col);
    }
  }

  // ---------------- Camera & Raycasting ----------------
  let yaw = 0.68, pitch = 0.62, dist = 54.0;
  let target = [-4.0, 2.2, -3.0];
  let cutLevel = 7;
  let showGhost = true;
  let showExt = true;

  function getEye() {
    return [
      target[0] + dist * Math.cos(pitch) * Math.sin(yaw),
      target[1] + dist * Math.sin(pitch),
      target[2] + dist * Math.cos(pitch) * Math.cos(yaw),
    ];
  }
  function mul4(a, b) {
    const o = new Float32Array(16);
    for (let c = 0; c < 4; c++)
      for (let r = 0; r < 4; r++)
        o[c*4+r] = a[r]*b[c*4] + a[4+r]*b[c*4+1] + a[8+r]*b[c*4+2] + a[12+r]*b[c*4+3];
    return o;
  }
  function persp(fov, aspect, n, f) {
    const t = 1 / Math.tan(fov * 0.5), nf = 1 / (n - f);
    return new Float32Array([t/aspect,0,0,0, 0,t,0,0, 0,0,(f+n)*nf,-1, 0,0,2*f*n*nf,0]);
  }
  function lookAt(eye, ctr) {
    let zx = eye[0]-ctr[0], zy = eye[1]-ctr[1], zz = eye[2]-ctr[2];
    let zl = Math.hypot(zx, zy, zz) || 1; zx/=zl; zy/=zl; zz/=zl;
    let xx = zz, xy = 0, xz = -zx;
    let xl = Math.hypot(xx, xy, xz) || 1; xx/=xl; xy/=xl; xz/=xl;
    let yx = zy*xz - zz*xy, yy = zz*xx - zx*xz, yz = zx*xy - zy*xx;
    return new Float32Array([
      xx, yx, zx, 0,
      xy, yy, zy, 0,
      xz, yz, zz, 0,
      -(xx*eye[0]+xy*eye[1]+xz*eye[2]),
      -(yx*eye[0]+yy*eye[1]+yz*eye[2]),
      -(zx*eye[0]+zy*eye[1]+zz*eye[2]),
      1
    ]);
  }
  function projectPoint(mvp, p) {
    const x = mvp[0]*p[0] + mvp[4]*p[1] + mvp[8]*p[2] + mvp[12];
    const y = mvp[1]*p[0] + mvp[5]*p[1] + mvp[9]*p[2] + mvp[13];
    const z = mvp[2]*p[0] + mvp[6]*p[1] + mvp[10]*p[2] + mvp[14];
    const w = mvp[3]*p[0] + mvp[7]*p[1] + mvp[11]*p[2] + mvp[15];
    if (w <= 0.01) return null;
    return [
      (x / w * 0.5 + 0.5) * window.innerWidth,
      (-y / w * 0.5 + 0.5) * window.innerHeight,
      z / w,
    ];
  }
  function rayPlaneY(clientX, clientY, planeY) {
    const eye = getEye();
    const aspect = window.innerWidth / window.innerHeight;
    const fov = 0.62;
    const tanH = Math.tan(fov * 0.5);
    const ndcX = (clientX / window.innerWidth) * 2 - 1;
    const ndcY = 1 - (clientY / window.innerHeight) * 2;
    let fx = target[0]-eye[0], fy = target[1]-eye[1], fz = target[2]-eye[2];
    const fl = Math.hypot(fx, fy, fz) || 1; fx/=fl; fy/=fl; fz/=fl;
    let rx = -fz, ry = 0, rz = fx;
    const rl = Math.hypot(rx, ry, rz) || 1; rx/=rl; ry/=rl; rz/=rl;
    const ux = ry*fz - rz*fy, uy = rz*fx - rx*fz, uz = rx*fy - ry*fx;
    const dx = fx + rx * ndcX * tanH * aspect + ux * ndcY * tanH;
    const dy = fy + ry * ndcX * tanH * aspect + uy * ndcY * tanH;
    const dz = fz + rz * ndcX * tanH * aspect + uz * ndcY * tanH;
    if (Math.abs(dy) < 1e-5) return null;
    const t = (planeY - eye[1]) / dy;
    if (t <= 0) return null;
    return [eye[0] + dx * t, planeY, eye[2] + dz * t];
  }

  // ---------------- UI & Node Editing Logic ----------------
  const toastEl = document.getElementById("toast");
  let toastTimer = null;
  function showToast(msg) {
    toastEl.textContent = msg;
    toastEl.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => toastEl.classList.remove("show"), 2200);
  }

  function getSelectedNode() {
    return nodes.find(n => n.id === selectedId) || null;
  }

  function setCutLevel(lvl) {
    cutLevel = lvl;
    document.querySelectorAll("#cutBtns button").forEach(b => {
      b.classList.toggle("active", parseInt(b.dataset.cut, 10) === lvl);
    });
  }

  function findVerticalPair(node) {
    if (!node) return null;
    const m = node.id.match(/^(escalera|ascensor)_p/i);
    if (!m) return null;
    const prefix = m[1].toLowerCase() + "_p";
    return nodes.filter(n => n.id !== node.id && n.id.toLowerCase().startsWith(prefix));
  }

  function updateNodePosition(node, nx, ny, nz) {
    node.x = Math.round(nx * 100) / 100;
    node.y = Math.round(ny * 100) / 100;
    if (nz !== undefined) node.z = Math.round(nz * 100) / 100;
    if (syncVert) {
      const pairs = findVerticalPair(node);
      if (pairs) {
        for (const p of pairs) { p.x = node.x; p.y = node.y; }
      }
    }
    syncForm();
  }

  function syncForm() {
    const n = getSelectedNode();
    if (!n) return;
    document.getElementById("inpId").value = n.id;
    document.getElementById("inpFloor").value = n.floorId || "P0";
    document.getElementById("inpNameEs").value = nodeNames[n.id] || n.id;
    document.getElementById("inpX").value = n.x.toFixed(2);
    document.getElementById("inpY").value = n.y.toFixed(2);
    document.getElementById("inpZ").value = n.z.toFixed(2);
    document.getElementById("placeTargetName").textContent = n.id;
    document.getElementById("connectSourceName").textContent = n.id;
  }

  function renderEdgeSelects() {
    const selFrom = document.getElementById("selEdgeFrom");
    const selTo = document.getElementById("selEdgeTo");
    const prevTo = selTo.value;
    selFrom.innerHTML = "";
    selTo.innerHTML = "";
    for (const n of nodes) {
      const lbl = `${n.id} (${n.floorId})`;
      const o1 = document.createElement("option"); o1.value = n.id; o1.textContent = lbl; selFrom.appendChild(o1);
      const o2 = document.createElement("option"); o2.value = n.id; o2.textContent = lbl; selTo.appendChild(o2);
    }
    if (selectedId && nodes.some(n => n.id === selectedId)) selFrom.value = selectedId;
    if (prevTo && nodes.some(n => n.id === prevTo) && prevTo !== selFrom.value) {
      selTo.value = prevTo;
    } else {
      const other = nodes.find(n => n.id !== selFrom.value);
      if (other) selTo.value = other.id;
    }
  }

  function renderEdgeList() {
    const el = document.getElementById("edgeList");
    el.innerHTML = "";
    const shown = edges
      .map((e, idx) => ({ e, idx }))
      .filter(({ e }) => !filterNodeEdges || !selectedId || e.from === selectedId || e.to === selectedId);
    if (!shown.length) {
      el.innerHTML = `<div style="font-size:11px;color:#8e7f7e;padding:6px;text-align:center;">Sin conexiones${filterNodeEdges ? " para este nodo" : ""}.</div>`;
      return;
    }
    for (const { e, idx } of shown) {
      const div = document.createElement("div");
      div.className = "edge-item";
      const lbl = document.createElement("span");
      lbl.className = "edge-label";
      lbl.textContent = `${e.from} ↔ ${e.to}`;
      lbl.title = `${e.from} ↔ ${e.to} (${e.kind})`;
      lbl.style.cursor = "pointer";
      lbl.onclick = () => selectNode(e.from === selectedId ? e.to : e.from, false);
      const kb = document.createElement("span");
      kb.className = "kbadge " + (e.kind || "WALK");
      kb.textContent = e.kind || "WALK";
      const del = document.createElement("button");
      del.className = "edge-del";
      del.textContent = "✕";
      del.title = "Eliminar conexión";
      del.onclick = ev => {
        ev.stopPropagation();
        edges.splice(idx, 1);
        rebuildEdgeMap();
        renderEdgeList();
        showToast(`Conexión ${e.from} ↔ ${e.to} eliminada.`);
      };
      div.appendChild(lbl);
      div.appendChild(kb);
      div.appendChild(del);
      el.appendChild(div);
    }
  }

  function addConnection(fromId, toId, kind) {
    if (!fromId || !toId) { showToast("Selecciona nodo origen y destino."); return; }
    if (fromId === toId) { showToast("Origen y destino no pueden ser el mismo nodo."); return; }
    const existing = edges.find(e => (e.from === fromId && e.to === toId) || (e.from === toId && e.to === fromId));
    if (existing) {
      existing.kind = kind;
      rebuildEdgeMap();
      renderEdgeList();
      showToast(`Conexión ${fromId} ↔ ${toId} actualizada a ${kind}.`);
      return;
    }
    edges.push({ from: fromId, to: toId, kind });
    rebuildEdgeMap();
    renderEdgeList();
    showToast(`Conexión añadida: ${fromId} ↔ ${toId} (${kind}).`);
  }

  function renderNodeList() {
    const el = document.getElementById("nodeList");
    el.innerHTML = "";
    for (const n of nodes) {
      const nm = nodeNames[n.id];
      const div = document.createElement("div");
      div.className = "node-item" + (n.id === selectedId ? " sel" : "");
      div.innerHTML = `<span>${n.id}${nm && nm !== n.id ? ' <span style="color:#a89998;font-weight:400;">· ' + nm.split('(')[0].trim() + '</span>' : ''}</span><span class="badge">${n.floorId}</span>`;
      div.onclick = () => selectNode(n.id);
      el.appendChild(div);
    }
    syncForm();
    renderEdgeSelects();
    renderEdgeList();
  }

  function selectNode(id, doAutoCut = true) {
    selectedId = id;
    const n = getSelectedNode();
    if (n && doAutoCut && autoCut && FLOOR_CUT[n.floorId] !== undefined) {
      setCutLevel(FLOOR_CUT[n.floorId]);
    }
    renderNodeList();
  }

  // Populate routes dropdown
  const routeSelect = document.getElementById("routeSelect");
  for (const r of savedGraphSnapshot.routes) {
    const opt = document.createElement("option");
    opt.value = r.id;
    opt.textContent = r.id + (r.accessible ? " (ascensor)" : " (escalera caracol)");
    routeSelect.appendChild(opt);
  }
  const optAll = document.createElement("option");
  optAll.value = "ALL";
  optAll.textContent = "Todas las conexiones del grafo";
  routeSelect.appendChild(optAll);
  routeSelect.value = activeRouteId;
  routeSelect.onchange = () => { activeRouteId = routeSelect.value; };

  // Form bindings
  document.getElementById("inpFloor").onchange = e => {
    const n = getSelectedNode(); if (!n) return;
    n.floorId = e.target.value;
    n.z = FLOOR_Z[n.floorId] !== undefined ? FLOOR_Z[n.floorId] : 0.0;
    if (autoCut && FLOOR_CUT[n.floorId] !== undefined) setCutLevel(FLOOR_CUT[n.floorId]);
    renderNodeList();
  };
  document.getElementById("inpNameEs").oninput = e => {
    const n = getSelectedNode(); if (!n) return;
    nodeNames[n.id] = e.target.value;
  };
  document.getElementById("inpNameEs").onchange = () => renderNodeList();
  document.getElementById("inpX").oninput = e => {
    const n = getSelectedNode(); const v = parseFloat(e.target.value);
    if (n && !isNaN(v)) updateNodePosition(n, v, n.y);
  };
  document.getElementById("inpY").oninput = e => {
    const n = getSelectedNode(); const v = parseFloat(e.target.value);
    if (n && !isNaN(v)) updateNodePosition(n, n.x, v);
  };
  document.getElementById("inpZ").oninput = e => {
    const n = getSelectedNode(); const v = parseFloat(e.target.value);
    if (n && !isNaN(v)) { n.z = v; }
  };
  document.getElementById("syncVertChk").onchange = e => { syncVert = e.target.checked; };
  document.getElementById("autoCutChk").onchange = e => { autoCut = e.target.checked; };
  document.getElementById("showAllEdgesChk").onchange = e => { showAllEdges = e.target.checked; };
  document.getElementById("filterNodeEdgesChk").onchange = e => { filterNodeEdges = e.target.checked; renderEdgeList(); };
  document.getElementById("lblChk").onchange = e => { showLabels = e.target.checked; };
  document.getElementById("pulseChk").onchange = e => { animatePulse = e.target.checked; };
  document.getElementById("inpSpiralR").oninput = e => { const v = parseFloat(e.target.value); if (v > 0.1) spiralRadius = v; };
  document.getElementById("inpSpiralTurns").oninput = e => { const v = parseFloat(e.target.value); if (v > 0.1) spiralTurnsPerFloor = v; };
  document.getElementById("inpSpiralDeg").oninput = e => { const v = parseFloat(e.target.value); if (!isNaN(v)) spiralStartDeg = v; };

  function setPlaceMode(on) {
    placeMode = on;
    if (on) setConnectMode(false);
    document.getElementById("btnPlaceMode").classList.toggle("active", on);
    document.getElementById("placeHint").style.display = on ? "block" : "none";
    canvas.classList.toggle("placing", on);
    if (!on) hoverPtStl = null;
  }
  function setConnectMode(on) {
    connectMode = on;
    if (on && placeMode) {
      placeMode = false;
      document.getElementById("btnPlaceMode").classList.remove("active");
      document.getElementById("placeHint").style.display = "none";
      hoverPtStl = null;
    }
    document.getElementById("btnConnectMode").classList.toggle("active", on);
    document.getElementById("connectHint").style.display = on ? "block" : "none";
    canvas.classList.toggle("placing", on || placeMode);
  }
  document.getElementById("btnPlaceMode").onclick = () => setPlaceMode(!placeMode);
  document.getElementById("btnConnectMode").onclick = () => setConnectMode(!connectMode);
  document.getElementById("btnAddEdge").onclick = () => {
    addConnection(
      document.getElementById("selEdgeFrom").value,
      document.getElementById("selEdgeTo").value,
      document.getElementById("selEdgeKind").value
    );
  };

  document.getElementById("btnFocusNode").onclick = () => {
    const n = getSelectedNode(); if (!n) return;
    const g = stlToGl(n.x, n.y, n.z);
    target = [g[0], g[1] + 0.5, g[2]];
    dist = 20;
    pitch = 0.85;
  };

  document.getElementById("btnAddNode").onclick = () => {
    const id = prompt("ID del nuevo nodo (ej: cafeteria, secretaria, aula_1_2):");
    if (!id) return;
    const clean = id.trim().toLowerCase().replace(/\s+/g, "_");
    if (!clean) return;
    if (nodes.some(n => n.id === clean)) { showToast("Ese ID ya existe."); return; }
    const pretty = prompt("Nombre visible del nodo (opcional):", clean.replace(/_/g, " ").replace(/\b\w/g, c => c.toUpperCase())) || clean;
    const fl = document.getElementById("inpFloor").value || "P0";
    const cur = getSelectedNode();
    nodes.push({ id: clean, floorId: fl, x: cur ? cur.x + 1 : 0, y: cur ? cur.y : 0, z: FLOOR_Z[fl] || 0 });
    nodeNames[clean] = pretty.trim() || clean;
    selectNode(clean);
    setPlaceMode(true);
    showToast("Nodo «" + clean + "» creado. Haz clic en el mapa para situarlo.");
  };

  document.getElementById("btnDelNode").onclick = () => {
    const n = getSelectedNode();
    if (!n) return;
    if (nodes.length <= 1) { showToast("Debe quedar al menos un nodo."); return; }
    if (!confirm(`¿Eliminar el nodo «${n.id}» y todas sus conexiones?`)) return;
    nodes = nodes.filter(x => x.id !== n.id);
    edges = edges.filter(e => e.from !== n.id && e.to !== n.id);
    delete nodeNames[n.id];
    rebuildEdgeMap();
    selectedId = nodes[0] ? nodes[0].id : null;
    renderNodeList();
    showToast(`Nodo «${n.id}» eliminado.`);
  };

  function buildModelNodesObj() {
    return {
      comment: "Posición de los nodos sobre el modelo 3D detallado de la ETSIIT (unidades del STL, Z arriba).",
      spiral: { radius: spiralRadius, turnsPerFloor: spiralTurnsPerFloor, startDeg: spiralStartDeg },
      floors: Object.entries(FLOOR_Z).map(([id, z]) => ({ id, z: Math.round(z * 1000) / 1000 })),
      nodes: nodes.map(n => ({
        id: n.id,
        floorId: n.floorId,
        x: Math.round(n.x * 100) / 100,
        y: Math.round(n.y * 100) / 100,
        z: Math.round(n.z * 100) / 100,
      })),
    };
  }

  function buildMergedGraphObj() {
    const g = JSON.parse(JSON.stringify(savedFullGraphSnapshot));
    const FLOOR_META = {
      "P-1": { nameEs: "Planta sótano", nameEn: "Basement", level: -1 },
      "P0":  { nameEs: "Planta baja", nameEn: "Ground floor", level: 0 },
      "P1":  { nameEs: "Primera planta", nameEn: "First floor", level: 1 },
      "P2":  { nameEs: "Segunda planta", nameEn: "Second floor", level: 2 },
      "P3":  { nameEs: "Tercera planta", nameEn: "Third floor", level: 3 },
      "P4":  { nameEs: "Cuarta planta", nameEn: "Fourth floor", level: 4 },
    };
    const existingFloors = new Set((g.floors || []).map(f => f.id));
    for (const n of nodes) {
      if (!existingFloors.has(n.floorId)) {
        const fm = FLOOR_META[n.floorId] || { nameEs: n.floorId, nameEn: n.floorId, level: 0 };
        g.floors.push({ id: n.floorId, nameEs: fm.nameEs, nameEn: fm.nameEn, planAsset: "", level: fm.level });
        existingFloors.add(n.floorId);
      }
    }
    const oldNodeById = {};
    for (const on of (g.nodes || [])) oldNodeById[on.id] = on;
    g.nodes = nodes.map(n => {
      const prev = oldNodeById[n.id];
      const nameEs = (nodeNames[n.id] || (prev && prev.nameEs) || n.id).trim();
      if (prev) {
        return { ...prev, id: n.id, floorId: n.floorId, nameEs };
      }
      return {
        id: n.id,
        floorId: n.floorId,
        nameEs,
        nameEn: nameEs,
        descriptionEs: nameEs,
        descriptionEn: nameEs,
        planX: 0.5,
        planY: 0.5,
      };
    });

    const oldEdges = g.edges || [];
    g.edges = edges.map(e => {
      const exact = oldEdges.find(oe => oe.from === e.from && oe.to === e.to);
      if (exact) return { ...exact, kind: e.kind };
      const rev = oldEdges.find(oe => oe.from === e.to && oe.to === e.from);
      if (rev) {
        return {
          from: e.from,
          to: e.to,
          kind: e.kind,
          instructionEs: rev.reverseInstructionEs || rev.instructionEs || "",
          instructionEn: rev.reverseInstructionEn || rev.instructionEn || "",
          reverseInstructionEs: rev.instructionEs || "",
          reverseInstructionEn: rev.instructionEn || "",
        };
      }
      const nA = nodeNames[e.from] || e.from;
      const nB = nodeNames[e.to] || e.to;
      const verbEs = e.kind === "STAIRS" ? "Usa las escaleras hasta" : (e.kind === "ELEVATOR" ? "Toma el ascensor hasta" : "Camina hasta");
      const verbEn = e.kind === "STAIRS" ? "Take the stairs to" : (e.kind === "ELEVATOR" ? "Take the lift to" : "Walk to");
      return {
        from: e.from,
        to: e.to,
        kind: e.kind,
        instructionEs: `${verbEs} ${nB}.`,
        instructionEn: `${verbEn} ${nB}.`,
        reverseInstructionEs: `${verbEs} ${nA}.`,
        reverseInstructionEn: `${verbEn} ${nA}.`,
      };
    });
    return g;
  }

  function buildCompactGraphObj(fullGraph) {
    return {
      nodes: fullGraph.nodes.map(n => ({ id: n.id, floorId: n.floorId, nameEs: n.nameEs })),
      edges: fullGraph.edges.map(e => ({ from: e.from, to: e.to, kind: e.kind })),
      routes: (fullGraph.routes || []).map(r => ({
        id: r.id,
        accessible: !!r.accessible,
        stops: (r.stops || []).map(s => ({ nodeId: s.nodeId })),
      })),
    };
  }

  function buildExportJson() {
    return JSON.stringify(buildModelNodesObj(), null, 2);
  }

  function downloadFile(filename, content) {
    const blob = new Blob([content], { type: "application/json" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url; a.download = filename; a.click();
    URL.revokeObjectURL(url);
  }

  // ---- Save & Update Visor (Direct Local Server OR File System Access API OR Fallback) ----
  let serverAvailable = false;
  let projectDirHandle = null;
  const saveStatusEl = document.getElementById("saveStatus");

  async function detectSaveMode() {
    if (location.protocol === "http:" || location.protocol === "https:") {
      try {
        const res = await fetch("/api/ping", { cache: "no-store" });
        if (res.ok) {
          const j = await res.json();
          if (j && j.ok) {
            serverAvailable = true;
            saveStatusEl.innerHTML = `<span style="color:#7ee09b;font-weight:600;">● Guardado directo activo</span> · guarda en Unity y actualiza <code>visor_3d.html</code> en 1 clic.`;
            return;
          }
        }
      } catch {}
    }
    if (typeof window.showDirectoryPicker === "function") {
      saveStatusEl.innerHTML = `📁 <b>Modo archivo:</b> al pulsar guardar elegirás la carpeta <code>Totem</code> (1 vez) para escribir directo en disco. O usa <code>python3 Modelo3D_ETSIIT/generar_visor.py --serve</code>.`;
    } else {
      saveStatusEl.innerHTML = `ℹ Abierto en modo <code>file://</code>: para guardado directo en 1 clic lanza <code>python3 Modelo3D_ETSIIT/generar_visor.py --serve</code>.`;
    }
  }
  detectSaveMode();

  function patchHtmlContent(html, compactGraph, fullGraph, modelNodes) {
    const rep = (src, tag, varName, obj) => {
      const start = `/*__${tag}_START__*/`;
      const end = `/*__${tag}_END__*/`;
      const i0 = src.indexOf(start);
      const i1 = src.indexOf(end);
      if (i0 < 0 || i1 < 0 || i1 < i0) return src;
      return src.slice(0, i0) + start + `const ${varName} = ${JSON.stringify(obj)};` + src.slice(i1);
    };
    let out = html;
    out = rep(out, "GRAPH", "INIT_GRAPH", compactGraph);
    out = rep(out, "FULL_GRAPH", "FULL_GRAPH", fullGraph);
    out = rep(out, "NODES", "INIT_NODES", modelNodes);
    return out;
  }

  async function writeTextHandle(dirHandle, relParts, text) {
    let cur = dirHandle;
    for (let i = 0; i < relParts.length - 1; i++) {
      cur = await cur.getDirectoryHandle(relParts[i], { create: true });
    }
    const fh = await cur.getFileHandle(relParts[relParts.length - 1], { create: true });
    const w = await fh.createWritable();
    await w.write(text);
    await w.close();
  }

  document.getElementById("btnSaveAll").onclick = async () => {
    const btn = document.getElementById("btnSaveAll");
    const modelNodes = buildModelNodesObj();
    const fullGraph = buildMergedGraphObj();
    const compactGraph = buildCompactGraphObj(fullGraph);
    btn.disabled = true;
    try {
      if (serverAvailable) {
        const res = await fetch("/api/save", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ modelNodes, fullGraph, compactGraph }),
        });
        const data = await res.json();
        if (!res.ok || !data.ok) throw new Error(data.error || "Error al guardar");
        savedNodesSnapshot = JSON.parse(JSON.stringify(modelNodes));
        savedGraphSnapshot = JSON.parse(JSON.stringify(compactGraph));
        savedFullGraphSnapshot = JSON.parse(JSON.stringify(fullGraph));
        showToast("✓ Guardado en Unity (nodos + grafo) y visor_3d.html actualizado.");
        return;
      }

      if (typeof window.showDirectoryPicker === "function") {
        if (!projectDirHandle) {
          projectDirHandle = await window.showDirectoryPicker({ mode: "readwrite" });
        }
        // Verificar si es la carpeta raíz Totem (contiene Assets y Modelo3D_ETSIIT)
        let hasAssets = false, hasModelo = false;
        try { await projectDirHandle.getDirectoryHandle("Assets"); hasAssets = true; } catch {}
        try { await projectDirHandle.getDirectoryHandle("Modelo3D_ETSIIT"); hasModelo = true; } catch {}
        if (!hasAssets || !hasModelo) {
          projectDirHandle = null;
          showToast("Selecciona la carpeta raíz «Totem» (la que contiene Assets y Modelo3D_ETSIIT).");
          return;
        }
        await writeTextHandle(projectDirHandle, ["Assets", "Resources", "Totem", "model_nodes.json"], JSON.stringify(modelNodes, null, 2) + "\n");
        await writeTextHandle(projectDirHandle, ["Assets", "Resources", "Totem", "graph.json"], JSON.stringify(fullGraph, null, 2) + "\n");
        try {
          const mDir = await projectDirHandle.getDirectoryHandle("Modelo3D_ETSIIT");
          const vFh = await mDir.getFileHandle("visor_3d.html");
          const oldHtml = await (await vFh.getFile()).text();
          const newHtml = patchHtmlContent(oldHtml, compactGraph, fullGraph, modelNodes);
          const w = await vFh.createWritable();
          await w.write(newHtml);
          await w.close();
        } catch (err) {
          console.warn("No se pudo actualizar visor_3d.html directamente:", err);
        }
        savedNodesSnapshot = JSON.parse(JSON.stringify(modelNodes));
        savedGraphSnapshot = JSON.parse(JSON.stringify(compactGraph));
        savedFullGraphSnapshot = JSON.parse(JSON.stringify(fullGraph));
        saveStatusEl.innerHTML = `<span style="color:#7ee09b;font-weight:600;">● Carpeta Totem vinculada</span> · guarda directo en disco.`;
        showToast("✓ Guardado en model_nodes.json, graph.json y visor_3d.html.");
        return;
      }

      // Fallback sin servidor ni File System Access API
      downloadFile("model_nodes.json", JSON.stringify(modelNodes, null, 2) + "\n");
      downloadFile("graph.json", JSON.stringify(fullGraph, null, 2) + "\n");
      showToast("Descargados model_nodes.json y graph.json. Para 1 clic usa: generar_visor.py --serve");
    } catch (err) {
      if (err && err.name === "AbortError") return;
      console.error(err);
      showToast("Error al guardar: " + (err.message || err));
    } finally {
      btn.disabled = false;
    }
  };

  document.getElementById("btnCopyJson").onclick = async () => {
    const txt = buildExportJson();
    try {
      await navigator.clipboard.writeText(txt);
      showToast("model_nodes.json copiado al portapapeles.");
    } catch {
      const ta = document.createElement("textarea");
      ta.value = txt; document.body.appendChild(ta); ta.select();
      document.execCommand("copy"); ta.remove();
      showToast("JSON copiado al portapapeles.");
    }
  };

  document.getElementById("btnDownloadJson").onclick = () => {
    downloadFile("model_nodes.json", buildExportJson() + "\n");
    showToast("Descargado model_nodes.json");
  };

  document.getElementById("btnDownloadGraph").onclick = () => {
    downloadFile("graph.json", JSON.stringify(buildMergedGraphObj(), null, 2) + "\n");
    showToast("Descargado graph.json");
  };

  document.getElementById("btnResetNodes").onclick = () => {
    nodes = cloneInitNodes();
    edges = cloneInitEdges();
    nodeNames = cloneNodeNames();
    rebuildEdgeMap();
    if (!nodes.some(n => n.id === selectedId)) selectedId = nodes[0] ? nodes[0].id : null;
    renderNodeList();
    showToast("Cambios restablecidos al último guardado.");
  };

  // Floor cut & camera preset controls
  document.querySelectorAll("#cutBtns button").forEach(btn => {
    btn.addEventListener("click", () => setCutLevel(parseInt(btn.dataset.cut, 10)));
  });
  document.getElementById("ghostChk").addEventListener("change", e => { showGhost = e.target.checked; });
  document.getElementById("extChk").addEventListener("change", e => { showExt = e.target.checked; });
  document.getElementById("camGif").onclick = () => { yaw = 0.68; pitch = 0.62; dist = 54; target = [-4.0, 2.2, -3.0]; };
  document.getElementById("camTop").onclick = () => { yaw = 0.08; pitch = 1.48; dist = 56; target = [-3.5, 2.0, -3.5]; };
  document.getElementById("camBack").onclick = () => { yaw = -2.42; pitch = 0.56; dist = 54; target = [-4.0, 2.5, -3.0]; };
  document.getElementById("camRotonda").onclick = () => { yaw = 0.45; pitch = 0.72; dist = 20; target = [3.5, 2.2, -13.5]; };

  // Mouse interaction (orbit / pan / pick node / place node)
  let dragMode = 0, lx = 0, ly = 0, downX = 0, downY = 0;
  let lastMvp = null;

  canvas.addEventListener("contextmenu", e => e.preventDefault());
  canvas.addEventListener("mousedown", e => {
    downX = e.clientX; downY = e.clientY;
    lx = e.clientX; ly = e.clientY;
    if (e.button === 0 && (placeMode || e.shiftKey)) {
      const n = getSelectedNode();
      if (n) {
        const hit = rayPlaneY(e.clientX, e.clientY, n.z);
        if (hit) {
          const stl = glToStl(hit[0], hit[1], hit[2]);
          updateNodePosition(n, stl[0], stl[1]);
          dragMode = 3; // dragging node on floor plane!
          return;
        }
      }
    }
    dragMode = e.button === 2 ? 2 : 1;
  });

  window.addEventListener("mouseup", e => {
    const moved = Math.hypot(e.clientX - downX, e.clientY - downY);
    if (dragMode === 1 && moved < 5 && lastMvp && !placeMode) {
      // Check if user clicked directly on a 3D node pin
      let bestId = null, bestD = 22;
      for (const n of nodes) {
        const sp = projectPoint(lastMvp, stlToGl(n.x, n.y, n.z + ROUTE_LIFT));
        if (!sp) continue;
        const d = Math.hypot(sp[0] - e.clientX, sp[1] - e.clientY);
        if (d < bestD) { bestD = d; bestId = n.id; }
      }
      if (bestId) {
        if (connectMode && selectedId && bestId !== selectedId) {
          addConnection(selectedId, bestId, document.getElementById("selEdgeKind").value);
        } else {
          selectNode(bestId);
        }
      }
    }
    dragMode = 0;
  });

  window.addEventListener("mousemove", e => {
    if (placeMode || e.shiftKey) {
      const n = getSelectedNode();
      if (n) {
        const hit = rayPlaneY(e.clientX, e.clientY, n.z);
        hoverPtStl = hit ? glToStl(hit[0], hit[1], hit[2]) : null;
      }
    } else {
      hoverPtStl = null;
    }

    if (!dragMode) return;
    const dx = e.clientX - lx, dy = e.clientY - ly;
    lx = e.clientX; ly = e.clientY;
    if (dragMode === 3) {
      const n = getSelectedNode();
      if (n) {
        const hit = rayPlaneY(e.clientX, e.clientY, n.z);
        if (hit) {
          const stl = glToStl(hit[0], hit[1], hit[2]);
          updateNodePosition(n, stl[0], stl[1]);
        }
      }
    } else if (dragMode === 1) {
      yaw -= dx * 0.007;
      pitch = Math.max(0.08, Math.min(1.54, pitch + dy * 0.007));
    } else if (dragMode === 2) {
      const s = dist * 0.0014;
      const rx = Math.cos(yaw), rz = -Math.sin(yaw);
      const fx = -Math.sin(yaw), fz = -Math.cos(yaw);
      target[0] -= (dx * rx - dy * fx) * s;
      target[2] -= (dx * rz - dy * fz) * s;
    }
  });

  canvas.addEventListener("wheel", e => {
    e.preventDefault();
    dist = Math.max(7, Math.min(130, dist * (e.deltaY > 0 ? 1.09 : 0.92)));
  }, { passive: false });

  renderNodeList();

  // ---------------- WebGL Render Loop ----------------
  const locPosTex = gl.getAttribLocation(progTex, "aPos");
  const locNrmTex = gl.getAttribLocation(progTex, "aNrm");
  const locUvTex  = gl.getAttribLocation(progTex, "aUv");
  const uMVPTex   = gl.getUniformLocation(progTex, "uMVP");
  const uTexSamp  = gl.getUniformLocation(progTex, "uTex");
  const uAlphaTex = gl.getUniformLocation(progTex, "uAlpha");
  const uGhostTex = gl.getUniformLocation(progTex, "uGhost");

  const locPosCol = gl.getAttribLocation(progCol, "aPos");
  const locColCol = gl.getAttribLocation(progCol, "aCol");
  const uMVPCol   = gl.getUniformLocation(progCol, "uMVP");

  const labelsDiv = document.getElementById("labels");
  const labelElems = {};

  function resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const w = Math.floor(window.innerWidth * dpr), h = Math.floor(window.innerHeight * dpr);
    if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; gl.viewport(0, 0, w, h); }
  }

  gl.enable(gl.DEPTH_TEST);
  gl.enable(gl.BLEND);
  gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
  gl.clearColor(0.08, 0.07, 0.09, 1.0);

  let startTime = performance.now();

  function frame(now) {
    resize();
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);

    const eye = getEye();
    const mvp = mul4(persp(0.62, canvas.width / canvas.height, 0.4, 300.0), lookAt(eye, target));
    lastMvp = mvp;

    // ======== 1) Draw Architectural 3D Model ========
    gl.useProgram(progTex);
    gl.uniformMatrix4fv(uMVPTex, false, mvp);
    gl.uniform1i(uTexSamp, 0);
    gl.bindBuffer(gl.ARRAY_BUFFER, meshVbo);
    gl.enableVertexAttribArray(locPosTex); gl.vertexAttribPointer(locPosTex, 3, gl.FLOAT, false, 32, 0);
    gl.enableVertexAttribArray(locNrmTex); gl.vertexAttribPointer(locNrmTex, 3, gl.FLOAT, false, 32, 12);
    gl.enableVertexAttribArray(locUvTex);  gl.vertexAttribPointer(locUvTex,  2, gl.FLOAT, false, 32, 24);

    gl.enable(gl.DEPTH_TEST);
    gl.depthMask(true);
    gl.uniform1f(uGhostTex, 0.0);
    for (let li = 0; li < MODEL_META.length; li++) {
      if (li === 0 && !showExt) continue;
      if (li > cutLevel) continue;
      for (const d of MODEL_META[li].draws) {
        if (d.alpha < 0.99) continue;
        gl.uniform1f(uAlphaTex, 1.0);
        gl.bindTexture(gl.TEXTURE_2D, glTex[d.mat]);
        gl.drawArrays(gl.TRIANGLES, d.first, d.count);
      }
    }
    gl.depthMask(false);
    for (let li = 0; li < MODEL_META.length; li++) {
      if (li === 0 && !showExt) continue;
      if (li > cutLevel) continue;
      for (const d of MODEL_META[li].draws) {
        if (d.alpha >= 0.99) continue;
        gl.uniform1f(uAlphaTex, d.alpha);
        gl.bindTexture(gl.TEXTURE_2D, glTex[d.mat]);
        gl.drawArrays(gl.TRIANGLES, d.first, d.count);
      }
    }
    if (showGhost && cutLevel < MODEL_META.length - 1) {
      gl.uniform1f(uGhostTex, 1.0);
      gl.uniform1f(uAlphaTex, 0.045);
      for (let li = cutLevel + 1; li < MODEL_META.length; li++) {
        for (const d of MODEL_META[li].draws) {
          gl.bindTexture(gl.TEXTURE_2D, glTex[d.mat]);
          gl.drawArrays(gl.TRIANGLES, d.first, d.count);
        }
      }
    }
    gl.disableVertexAttribArray(locPosTex);
    gl.disableVertexAttribArray(locNrmTex);
    gl.disableVertexAttribArray(locUvTex);

    // ======== 2) Build & Draw 3D Smart Route + Node Pins (Always visible on top!) ========
    const dyn = [];
    const { polylines, bgPolylines, startId, endId, fullPath } = getActiveRoutePolylines();

    // Draw background graph connections (other edges not in active route) softly so new edges are always visible!
    for (const pl of bgPolylines) {
      let col = [0.95, 0.55, 0.45, 0.52];
      if (pl.kind === "STAIRS") col = [0.32, 0.88, 0.96, 0.55];
      else if (pl.kind === "ELEVATOR") col = [0.98, 0.82, 0.30, 0.55];
      for (let i = 0; i < pl.points.length - 1; i++) {
        const a = stlToGl(pl.points[i][0], pl.points[i][1], pl.points[i][2]);
        const b = stlToGl(pl.points[i+1][0], pl.points[i+1][1], pl.points[i+1][2]);
        pushTubeSegment(dyn, a, b, 0.075, col);
      }
    }

    // Color palette by edge kind: WALK = coral/amber gradient, STAIRS = bright cyan/teal spiral, ELEVATOR = electric gold vertical
    for (const pl of polylines) {
      let colMain = [0.95, 0.55, 0.45, 0.96];
      let colHalo = [0.95, 0.55, 0.45, 0.25];
      if (pl.kind === "STAIRS") {
        colMain = [0.32, 0.88, 0.96, 0.98];
        colHalo = [0.32, 0.88, 0.96, 0.26];
      } else if (pl.kind === "ELEVATOR") {
        colMain = [0.98, 0.82, 0.30, 0.98];
        colHalo = [0.98, 0.82, 0.30, 0.26];
      }
      for (let i = 0; i < pl.points.length - 1; i++) {
        const a = stlToGl(pl.points[i][0], pl.points[i][1], pl.points[i][2]);
        const b = stlToGl(pl.points[i+1][0], pl.points[i+1][1], pl.points[i+1][2]);
        pushTubeSegment(dyn, a, b, 0.24, colHalo);
        pushTubeSegment(dyn, a, b, 0.11, colMain);
      }
    }

    // Animated pulse traveling smoothly along the 3D route (spiral + elevator + walk!)
    if (animatePulse && fullPath.length >= 2) {
      let totalLen = 0;
      const lens = [];
      for (let i = 1; i < fullPath.length; i++) {
        const d = Math.hypot(
          fullPath[i][0] - fullPath[i-1][0],
          fullPath[i][1] - fullPath[i-1][1],
          fullPath[i][2] - fullPath[i-1][2]
        );
        lens.push(d); totalLen += d;
      }
      if (totalLen > 0.01) {
        const t = ((now - startTime) * 0.00018) % 1.0;
        let rem = t * totalLen;
        let pos = fullPath[fullPath.length - 1];
        for (let i = 0; i < lens.length; i++) {
          if (rem <= lens[i] && lens[i] > 1e-4) {
            const k = rem / lens[i];
            pos = [
              fullPath[i][0] + (fullPath[i+1][0] - fullPath[i][0]) * k,
              fullPath[i][1] + (fullPath[i+1][1] - fullPath[i][1]) * k,
              fullPath[i][2] + (fullPath[i+1][2] - fullPath[i][2]) * k,
            ];
            break;
          }
          rem -= lens[i];
        }
        pushOcta(dyn, stlToGl(pos[0], pos[1], pos[2]), 0.34, [1.0, 1.0, 1.0, 1.0]);
      }
    }

    // Draw all nodes as crisp 3D pins + selection ring
    for (const n of nodes) {
      const g = stlToGl(n.x, n.y, n.z + ROUTE_LIFT);
      const isSel = n.id === selectedId;
      let col = [0.92, 0.90, 0.88, 0.95];
      if (n.id === startId) col = [0.46, 0.86, 0.56, 1.0];
      else if (n.id === endId) col = [0.96, 0.72, 0.40, 1.0];
      if (isSel) col = [1.0, 0.36, 0.34, 1.0];
      pushOcta(dyn, g, isSel ? 0.44 : 0.30, col);
      // Drop stem down to floor z
      pushTubeSegment(dyn, stlToGl(n.x, n.y, n.z), g, 0.045, col);
      if (isSel) {
        const pulseR = 0.55 + 0.25 * Math.sin(now * 0.006);
        pushRing(dyn, stlToGl(n.x, n.y, n.z + 0.08), pulseR, pulseR + 0.14, [1.0, 0.48, 0.42, 0.90]);
      }
    }

    // Hover crosshair ring when placing a node
    if (hoverPtStl) {
      const n = getSelectedNode();
      if (n) {
        const hg = stlToGl(hoverPtStl[0], hoverPtStl[1], n.z + 0.10);
        pushRing(dyn, hg, 0.35, 0.52, [0.40, 0.95, 0.70, 0.92]);
      }
    }

    if (dyn.length > 0) {
      gl.useProgram(progCol);
      gl.uniformMatrix4fv(uMVPCol, false, mvp);
      gl.bindBuffer(gl.ARRAY_BUFFER, dynVbo);
      gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(dyn), gl.DYNAMIC_DRAW);
      gl.enableVertexAttribArray(locPosCol); gl.vertexAttribPointer(locPosCol, 3, gl.FLOAT, false, 28, 0);
      gl.enableVertexAttribArray(locColCol); gl.vertexAttribPointer(locColCol, 4, gl.FLOAT, false, 28, 12);

      // Draw overlay cleanly ON TOP so routes through buildings & stairs are always clearly visible
      gl.disable(gl.DEPTH_TEST);
      gl.depthMask(false);
      gl.drawArrays(gl.TRIANGLES, 0, dyn.length / 7);
      gl.enable(gl.DEPTH_TEST);
      gl.depthMask(true);

      gl.disableVertexAttribArray(locPosCol);
      gl.disableVertexAttribArray(locColCol);
    }

    // ======== 3) Update 2D projected node labels ========
    const activeSet = new Set(nodes.map(n => n.id));
    for (const id of Object.keys(labelElems)) {
      if (!activeSet.has(id)) { labelElems[id].remove(); delete labelElems[id]; }
    }
    for (const n of nodes) {
      let el = labelElems[n.id];
      if (!el) {
        el = document.createElement("div");
        el.className = "nlabel";
        labelsDiv.appendChild(el);
        labelElems[n.id] = el;
      }
      if (!showLabels) { el.style.display = "none"; continue; }
      const sp = projectPoint(mvp, stlToGl(n.x, n.y, n.z + ROUTE_LIFT + 0.35));
      if (!sp || sp[2] > 1.0) { el.style.display = "none"; continue; }
      el.style.display = "block";
      el.style.left = sp[0].toFixed(1) + "px";
      el.style.top = sp[1].toFixed(1) + "px";
      el.textContent = n.id;
      el.className = "nlabel" + (n.id === selectedId ? " sel" : "") + (n.id === startId ? " start" : "") + (n.id === endId ? " end" : "");
    }

    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
})();
</script>
</body>
</html>
"""


def load_initial_graph_and_nodes():
    graph_path = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Totem", "graph.json")
    nodes_path = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Totem", "model_nodes.json")

    with open(graph_path, "r", encoding="utf-8") as f:
        graph = json.load(f)
    with open(nodes_path, "r", encoding="utf-8") as f:
        old_nodes = json.load(f)

    floor_by_id = {n["id"]: n.get("floorId", "P0") for n in graph.get("nodes", [])}
    floor_z = {
        "P-1": round(Z_M1, 3),
        "P0":  round(Z_P0, 3),
        "P1":  round(Z_P1, 3),
        "P2":  round(Z_P2, 3),
        "P3":  round(Z_P3, 3),
        "P4":  round(Z_P4, 3),
    }

    nodes_out = []
    for n in old_nodes.get("nodes", []):
        nid = n["id"]
        fl = n.get("floorId") or floor_by_id.get(nid, "P0")
        nz = n.get("z", floor_z.get(fl, 0.0))
        nodes_out.append({"id": nid, "floorId": fl, "x": n["x"], "y": n["y"], "z": nz})

    compact_graph = {
        "nodes": [{"id": n["id"], "floorId": n["floorId"], "nameEs": n["nameEs"]} for n in graph.get("nodes", [])],
        "edges": [{"from": e["from"], "to": e["to"], "kind": e["kind"]} for e in graph.get("edges", [])],
        "routes": [{"id": r["id"], "accessible": r["accessible"], "stops": [{"nodeId": s["nodeId"]} for s in r["stops"]]}
                   for r in graph.get("routes", [])],
    }
    nodes_data = {
        "spiral": old_nodes.get("spiral", {"radius": 0.62, "turnsPerFloor": 0.85, "startDeg": -100}),
        "floors": old_nodes.get("floors", [{"id": k, "z": v} for k, v in floor_z.items()]),
        "nodes": nodes_out,
    }
    return compact_graph, graph, nodes_data


def load_or_generate_textures(tex_dir, force_regen=False):
    if not force_regen and os.path.isdir(tex_dir):
        loaded = {}
        ok = True
        for name in MATERIALS:
            p = os.path.join(tex_dir, f"{name}.png")
            if os.path.exists(p):
                with open(p, "rb") as f:
                    loaded[name] = f.read()
            else:
                ok = False
                break
        if ok:
            return loaded
    return generate_all_textures(tex_dir, size=512)


def patch_visor_html_inplace(html_path, compact_graph, full_graph, nodes_data):
    """Actualiza en milisegundos los bloques JSON embebidos en visor_3d.html sin recomprimir el modelo 3D."""
    with open(html_path, "r", encoding="utf-8") as f:
        html = f.read()

    def replace_block(src, tag, var_name, obj):
        start = f"/*__{tag}_START__*/"
        end = f"/*__{tag}_END__*/"
        i0 = src.find(start)
        i1 = src.find(end)
        if i0 < 0 or i1 < 0 or i1 < i0:
            raise ValueError(f"Marcador {tag} no encontrado en {html_path}")
        payload = json.dumps(obj, ensure_ascii=False, separators=(",", ":"))
        return src[:i0] + start + f"const {var_name} = {payload};" + src[i1:]

    html = replace_block(html, "GRAPH", "INIT_GRAPH", compact_graph)
    html = replace_block(html, "FULL_GRAPH", "FULL_GRAPH", full_graph)
    html = replace_block(html, "NODES", "INIT_NODES", nodes_data)

    tmp_path = html_path + ".tmp"
    with open(tmp_path, "w", encoding="utf-8") as f:
        f.write(html)
    os.replace(tmp_path, html_path)


def run_local_server(visor_path, port=8765, open_browser=True):
    """Servidor HTTP local ligero para guardar model_nodes.json, graph.json y actualizar visor_3d.html en 1 clic."""
    graph_path = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Totem", "graph.json")
    nodes_path = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Totem", "model_nodes.json")

    class VisorHandler(http.server.BaseHTTPRequestHandler):
        def log_message(self, fmt, *args):
            pass

        def _send_json(self, status, obj):
            body = json.dumps(obj, ensure_ascii=False).encode("utf-8")
            self.send_response(status)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            self.wfile.write(body)

        def do_GET(self):
            if self.path.startswith("/api/ping"):
                self._send_json(200, {"ok": True})
                return
            if self.path in ("/", "/visor_3d.html", "/index.html") or self.path.startswith("/?"):
                with open(visor_path, "rb") as f:
                    data = f.read()
                self.send_response(200)
                self.send_header("Content-Type", "text/html; charset=utf-8")
                self.send_header("Content-Length", str(len(data)))
                self.send_header("Cache-Control", "no-store")
                self.end_headers()
                self.wfile.write(data)
                return
            self.send_error(404)

        def do_POST(self):
            if self.path != "/api/save":
                self.send_error(404)
                return
            try:
                length = int(self.headers.get("Content-Length", "0"))
                payload = json.loads(self.rfile.read(length).decode("utf-8"))
                model_nodes = payload["modelNodes"]
                full_graph = payload["fullGraph"]
                compact_graph = payload["compactGraph"]

                with open(nodes_path, "w", encoding="utf-8") as f:
                    json.dump(model_nodes, f, ensure_ascii=False, indent=2)
                    f.write("\n")
                with open(graph_path, "w", encoding="utf-8") as f:
                    json.dump(full_graph, f, ensure_ascii=False, indent=2)
                    f.write("\n")
                patch_visor_html_inplace(visor_path, compact_graph, full_graph, model_nodes)
                print(f"[Guardado] model_nodes.json ({len(model_nodes.get('nodes', []))} nodos), graph.json ({len(full_graph.get('edges', []))} conexiones) y visor_3d.html actualizados.")
                self._send_json(200, {"ok": True})
            except Exception as exc:
                self._send_json(500, {"ok": False, "error": str(exc)})

    class ReusableTCPServer(socketserver.TCPServer):
        allow_reuse_address = True

    url = f"http://127.0.0.1:{port}/"
    print(f"Servidor del Visor 3D activo en {url} (Ctrl+C para detener)")
    with ReusableTCPServer(("127.0.0.1", port), VisorHandler) as httpd:
        if open_browser:
            webbrowser.open(url)
        try:
            httpd.serve_forever()
        except KeyboardInterrupt:
            print("\nServidor detenido.")


CANONICAL_LAYER_ORDER = [
    "Exteriores_Parcela",
    "Planta_-1_Sotano",
    "Planta_0_Baja",
    "Planta_1",
    "Planta_2",
    "Planta_3",
    "Planta_4",
    "Cubiertas",
]


def load_geometry_from_glb(glb_path, textures_png):
    """Carga geometría, normales, UVs y capas en orden canónico desde un archivo .glb."""
    with open(glb_path, "rb") as f:
        magic, _ver, _length = struct.unpack("<III", f.read(12))
        if magic != 0x46546C67:
            raise ValueError(f"Archivo GLB inválido: {glb_path}")
        jlen, _ = struct.unpack("<II", f.read(8))
        gltf = json.loads(f.read(jlen).decode("utf-8"))
        blen, _ = struct.unpack("<II", f.read(8))
        bin_data = f.read(blen)

    comp_fmt = {5120: "b", 5121: "B", 5122: "h", 5123: "H", 5125: "I", 5126: "f"}
    comp_size = {5120: 1, 5121: 1, 5122: 2, 5123: 2, 5125: 4, 5126: 4}
    type_cnt = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}

    def read_accessor(acc_idx):
        acc = gltf["accessors"][acc_idx]
        bv = gltf["bufferViews"][acc["bufferView"]]
        offset = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
        count = acc["count"]
        ct = acc["componentType"]
        nc = type_cnt[acc["type"]]
        fmt = "<" + comp_fmt[ct] * nc
        elem_bytes = comp_size[ct] * nc
        stride = bv.get("byteStride", elem_bytes)
        if nc == 1:
            return [struct.unpack_from(fmt, bin_data, offset + i * stride)[0] for i in range(count)]
        return [struct.unpack_from(fmt, bin_data, offset + i * stride) for i in range(count)]

    # Extraer imágenes embebidas si faltara alguna en textures_png
    mat_defs = gltf.get("materials", [])
    tex_defs = gltf.get("textures", [])
    img_defs = gltf.get("images", [])
    for md in mat_defs:
        mname = md.get("name")
        if mname and mname not in textures_png:
            bct = md.get("pbrMetallicRoughness", {}).get("baseColorTexture")
            if bct is not None:
                img_idx = tex_defs[bct["index"]]["source"]
                img = img_defs[img_idx]
                if "bufferView" in img:
                    bv = gltf["bufferViews"][img["bufferView"]]
                    off = bv.get("byteOffset", 0)
                    textures_png[mname] = bin_data[off:off + bv["byteLength"]]

    meshes_by_name = {m["name"]: m for m in gltf.get("meshes", [])}
    ordered_names = [n for n in CANONICAL_LAYER_ORDER if n in meshes_by_name]
    for m in gltf.get("meshes", []):
        if m["name"] not in ordered_names:
            ordered_names.append(m["name"])

    verts_bin = bytearray()
    meta = []
    vert_cursor = 0
    total_tris = 0

    for lname in ordered_names:
        mesh = meshes_by_name[lname]
        draws = []
        for prim in mesh.get("primitives", []):
            attrs = prim.get("attributes", {})
            if "POSITION" not in attrs:
                continue
            mat_idx = prim.get("material", 0)
            md = mat_defs[mat_idx] if mat_idx < len(mat_defs) else {}
            mname = md.get("name", "concrete")
            bcf = md.get("pbrMetallicRoughness", {}).get("baseColorFactor")
            if bcf and len(bcf) == 4:
                alpha = float(bcf[3])
            elif mname in MATERIALS:
                alpha = MATERIALS[mname][2][3]
            else:
                alpha = 1.0

            positions = read_accessor(attrs["POSITION"])
            normals = read_accessor(attrs["NORMAL"]) if "NORMAL" in attrs else None
            uvs = read_accessor(attrs["TEXCOORD_0"]) if "TEXCOORD_0" in attrs else None
            indices = read_accessor(prim["indices"]) if "indices" in prim else list(range(len(positions)))

            first = vert_cursor
            for vi in indices:
                p = positions[vi]
                n = normals[vi] if normals is not None else (0.0, 1.0, 0.0)
                u = uvs[vi] if uvs is not None else (0.0, 0.0)
                verts_bin.extend(struct.pack("<ffffffff", p[0], p[1], p[2], n[0], n[1], n[2], u[0], u[1]))
                vert_cursor += 1
            count = vert_cursor - first
            total_tris += count // 3
            draws.append({"mat": mname, "first": first, "count": count, "alpha": alpha})
        meta.append({"name": lname, "draws": draws})

    return verts_bin, meta, total_tris


def main():
    tex_dir = os.path.join(SCRIPT_DIR, "textures")
    force_regen = "--regen-textures" in sys.argv
    textures_png = load_or_generate_textures(tex_dir, force_regen=force_regen)

    default_manual_glb = os.path.join(SCRIPT_DIR, "Etsiit_Detallado_reparado_manual.glb")
    use_procedural = "--procedural" in sys.argv
    serve_mode = "--serve" in sys.argv
    no_browser = "--no-browser" in sys.argv
    port = 8765
    glb_arg = None
    for i, a in enumerate(sys.argv[1:]):
        if a == "--glb" and i + 2 < len(sys.argv):
            glb_arg = sys.argv[i + 2]
        elif a == "--port" and i + 2 < len(sys.argv):
            port = int(sys.argv[i + 2])
        elif a.endswith(".glb"):
            glb_arg = a

    glb_path = None if use_procedural else (glb_arg or (default_manual_glb if os.path.exists(default_manual_glb) else None))

    if glb_path and os.path.exists(glb_path):
        print(f"Cargando modelo 3D desde GLB: {glb_path}")
        verts_bin, meta, total_tris = load_geometry_from_glb(glb_path, textures_png)
        source_label = os.path.basename(glb_path)
    else:
        sb = build_full_scene()
        verts_bin = bytearray()
        meta = []
        vert_cursor = 0
        for lname in sb.layer_order:
            draws = []
            for mat, tris in sb.layers[lname].items():
                if not tris:
                    continue
                first = vert_cursor
                for v0, v1, v2, n, uv0, uv1, uv2 in tris:
                    ny = sb.to_yup(n)
                    for vp, uv in ((sb.to_yup(v0), uv0), (sb.to_yup(v1), uv1), (sb.to_yup(v2), uv2)):
                        verts_bin.extend(struct.pack("<ffffffff", vp[0], vp[1], vp[2], ny[0], ny[1], ny[2], uv[0], 1.0 - uv[1]))
                        vert_cursor += 1
                alpha = MATERIALS[mat][2][3]
                draws.append({"mat": mat, "first": first, "count": vert_cursor - first, "alpha": alpha})
            meta.append({"name": lname, "draws": draws})
        total_tris, _ = sb.stats()
        source_label = "procedural"

    comp = zlib.compress(bytes(verts_bin), 9)
    bin_b64 = base64.b64encode(comp).decode("ascii")
    tex_b64 = {k: base64.b64encode(v).decode("ascii") for k, v in textures_png.items()}
    compact_graph, full_graph, nodes_data = load_initial_graph_and_nodes()

    html = (
        HTML_TEMPLATE
        .replace("__META_JSON__", json.dumps(meta, separators=(",", ":")))
        .replace("__BIN_B64__", bin_b64)
        .replace("__TEX_JSON__", json.dumps(tex_b64, separators=(",", ":")))
        .replace("__GRAPH_JSON__", json.dumps(compact_graph, ensure_ascii=False, separators=(",", ":")))
        .replace("__FULL_GRAPH_JSON__", json.dumps(full_graph, ensure_ascii=False, separators=(",", ":")))
        .replace("__NODES_JSON__", json.dumps(nodes_data, ensure_ascii=False, separators=(",", ":")))
        .replace("__STATS__", f"ETSIIT 3D ({source_label}) · {total_tris:,} triángulos · {len(meta)} capas · Editor de nodos y conexiones 3D")
    )
    out_path = os.path.join(SCRIPT_DIR, "visor_3d.html")
    with open(out_path, "w", encoding="utf-8") as f:
        f.write(html)
    print(f"Visor + Editor interactivo creado: {out_path} ({os.path.getsize(out_path)/1024:.1f} KB)")

    if serve_mode:
        run_local_server(out_path, port=port, open_browser=not no_browser)


if __name__ == "__main__":
    main()
