using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Totem
{
    /// <summary>
    /// Maqueta 3D detallada de la ETSIIT (por plantas independientes con texturas PBR embebidas)
    /// y la ruta 3D inteligente encima (hélice en espiral para la escalera de caracol, tramo
    /// estrictamente vertical para el ascensor y trazado suave a pie).
    ///
    /// Carga primero el paquete detallado <c>Resources/Totem/EtsiitDetailed.bytes</c> (8 capas:
    /// exteriores, sótano, plantas 0..4 y cubiertas) y conserva el STL antiguo como respaldo.
    /// Permite aislar cualquier planta dejando las demás muy translúcidas, acercar mucho más el
    /// zoom y desplazar (pan) el punto de enfoque por toda la escuela.
    ///
    /// La posición de cada nodo y los parámetros de la espiral están en
    /// <c>Resources/Totem/model_nodes.json</c>.
    /// </summary>
    public class Map3D : MonoBehaviour
    {
        /// <summary>Metros de Unity por unidad del modelo (unidades del STL).</summary>
        private const float Scale = 0.22f;
        /// <summary>Elevación de la ruta sobre la cota de cada planta, en unidades del STL (igual que en visor_3d.html).</summary>
        private const float RouteLiftStl = 0.24f;
        /// <summary>Altura entre plantas en unidades del STL.</summary>
        private const float FloorHeightStl = 1.7025f;

        /// <summary>Límites y valores iniciales de perspectiva del mapa.</summary>
        public const float DefaultYaw = -25f;
        public const float DefaultPitch = 50f;
        public const float DefaultZoom = 1f;
        public const float MinZoom = 0.55f;
        public const float MaxZoom = 6.5f;

        /// <summary>Planta mínima (-1 = edificio completo) y máxima (5 = Planta 4).</summary>
        public const int FloorAll = -1;
        public const int MinFloor = -1;
        public const int MaxFloor = 5;

        // Constantes del modo de respaldo (STL antiguo)
        private const float LegacyStorey = 2.27f;
        private const float LegacyBay = 2.6f;
        private const float PlotMargin = 2.2f;
        private const float CornerRadius = 3f;
        private const float GrassBand = 1.6f;
        private const float PlotDepth = 0.9f;

        private static readonly string[] FloorLabels =
        {
            "Planta -1 · Sótano",
            "Planta 0 · Planta baja",
            "Planta 1 · Primera planta",
            "Planta 2 · Segunda planta",
            "Planta 3 · Tercera planta",
            "Planta 4 · Cuarta planta",
        };

        private static readonly float[] FloorElevationsStl =
        {
            -1.702f, 0f, 1.703f, 3.405f, 5.108f, 6.81f,
        };

        // Colores de la ruta idénticos a visor_3d.html: coral (caminar), cian (escalera caracol), oro (ascensor)
        private static readonly Color WalkColor = new Color(0.95f, 0.55f, 0.45f, 1f);
        private static readonly Color StairsColor = new Color(0.32f, 0.88f, 0.96f, 1f);
        private static readonly Color ElevatorColor = new Color(0.98f, 0.82f, 0.30f, 1f);

        public RenderTexture Target { get; private set; }
        public float Yaw = DefaultYaw;
        public float Pitch = DefaultPitch;
        public float Zoom = DefaultZoom;
        /// <summary>Desplazamiento horizontal (X, Z en metros de Unity) del punto de enfoque sobre la maqueta.</summary>
        public Vector2 PanOffset = Vector2.zero;
        /// <summary>Planta aislada actual: -1 = edificio completo, 0 = P-1 (Sótano), 1 = P0, ..., 5 = P4.</summary>
        public int ActiveFloor { get; private set; } = FloorAll;

        public string ActiveFloorLabel
        {
            get
            {
                if (!detailedModel || ActiveFloor < 0 || ActiveFloor >= FloorLabels.Length)
                    return "Edificio completo";
                return FloorLabels[ActiveFloor];
            }
        }

        // La maqueta se carga una sola vez y se comparte entre instancias (al cambiar de ruta).
        private static bool built;
        private static bool detailedModel;
        private static Vector2 modelCenter;
        private static float plotRadius = 28f;
        private static readonly List<Part> parts = new List<Part>();
        private static ModelNodes modelNodes;
        private static Material overlayMaterial;
        private static Shader solidShader;
        private static Shader ghostShader;

        private Camera cam;
        private float currentFocusY = 0.6f;
        private readonly List<LayerInstance> layerInstances = new List<LayerInstance>();
        private readonly List<Vector3> path = new List<Vector3>();
        private readonly List<LineRenderer> routeCoreLines = new List<LineRenderer>();
        private readonly List<LineRenderer> routeHaloLines = new List<LineRenderer>();
        private readonly List<Transform> billboards = new List<Transform>();
        private readonly List<Material> labelMaterials = new List<Material>();
        private Transform pulse;
        private Transform destinationRing;
        private float pulseTime;
        private float pathLength;

        public static Map3D Create(CampusData data, RouteInfo route, int textureWidth, int textureHeight)
        {
            var go = new GameObject("Mapa 3D");
            go.transform.position = new Vector3(0f, -500f, 0f);
            var map = go.AddComponent<Map3D>();
            map.Build(data, route, textureWidth, textureHeight);
            SetLayer(go.transform, TotemApp.MapLayer);
            return map;
        }

        /// <summary>Cambia la planta visible: -1 = completo, 0 = P-1, 1 = P0, ..., 5 = P4.</summary>
        public void SetActiveFloor(int floor)
        {
            ActiveFloor = detailedModel ? Mathf.Clamp(floor, MinFloor, MaxFloor) : FloorAll;
            ApplyFloorVisibility();
        }

        /// <summary>Sube (+1) o baja (-1) una planta en la visualización.</summary>
        public void StepFloor(int delta)
        {
            if (delta == 0) return;
            SetActiveFloor(ActiveFloor + delta);
        }

        /// <summary>Restablece perspectiva, zoom, desplazamiento y vista de edificio completo.</summary>
        public void ResetView()
        {
            Yaw = DefaultYaw;
            Pitch = DefaultPitch;
            Zoom = DefaultZoom;
            PanOffset = Vector2.zero;
            SetActiveFloor(FloorAll);
            UpdateCamera();
        }

        /// <summary>
        /// Desplaza el mapa según el movimiento normalizado de pantalla (<paramref name="screenDelta"/>)
        /// alineado con la orientación actual de la cámara y escalado con el zoom.
        /// </summary>
        public void Pan(Vector2 screenDelta)
        {
            if (screenDelta.sqrMagnitude < 1e-8f) return;
            float rad = Yaw * Mathf.Deg2Rad;
            // Vectores derecha y adelante sobre el plano XZ acordes con Quaternion.Euler(Pitch, Yaw, 0)
            Vector2 right = new Vector2(Mathf.Cos(rad), -Mathf.Sin(rad));
            Vector2 forward = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
            float speed = plotRadius * Scale * 1.55f / Mathf.Max(MinZoom, Zoom);
            // Arrastrar las manos hacia la derecha/arriba arrastra el mapa con ellas (el foco se mueve en sentido contrario)
            PanOffset -= (right * screenDelta.x + forward * screenDelta.y) * speed;
            float maxPan = plotRadius * Scale * 0.95f;
            if (PanOffset.magnitude > maxPan) PanOffset = PanOffset.normalized * maxPan;
        }

        private void Build(CampusData data, RouteInfo route, int texW, int texH)
        {
            BuildModel();
            foreach (Part p in parts)
            {
                var go = new GameObject(p.Name);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.SolidMaterials;
                layerInstances.Add(new LayerInstance(p, mr));
            }
            ApplyFloorVisibility();

            BuildRoute(data, route);
            BuildCamera(texW, texH);
        }

        private void ApplyFloorVisibility()
        {
            if (!detailedModel) return;
            for (int i = 0; i < layerInstances.Count; i++)
            {
                LayerInstance inst = layerInstances[i];
                if (ActiveFloor < 0)
                {
                    inst.Renderer.sharedMaterials = inst.Part.SolidMaterials;
                }
                else
                {
                    // Capa 0 = Exteriores_Parcela, Capa 1 = P-1, Capa 2 = P0, ..., Capa 6 = P4, Capa 7 = Cubiertas
                    int activeLayerIdx = ActiveFloor + 1;
                    if (inst.Part.LayerIndex == activeLayerIdx)
                    {
                        inst.Renderer.sharedMaterials = inst.Part.SolidMaterials;
                    }
                    else if (inst.Part.LayerIndex == 0)
                    {
                        // En Planta Baja (P0) el exterior y el paseo cubierto forman parte de la planta;
                        // en el resto de plantas se deja una silueta muy suave de la parcela como referencia.
                        inst.Renderer.sharedMaterials = ActiveFloor == 1
                            ? inst.Part.SolidMaterials
                            : inst.Part.SoftGhostMaterials;
                    }
                    else
                    {
                        // Todas las demás plantas y cubiertas se ven ultra-translúcidas (alpha ~ 0.042)
                        inst.Renderer.sharedMaterials = inst.Part.GhostMaterials;
                    }
                }
            }
        }

        // ================================================================== maqueta

        private static void BuildModel()
        {
            if (built && parts.Count > 0 && parts[0].Mesh != null) return;
            parts.Clear();
            built = true;

            solidShader = Resources.Load<Shader>("Totem/Shaders/MapSolid");
            ghostShader = Resources.Load<Shader>("Totem/Shaders/MapGhost");
            Shader overlay = Resources.Load<Shader>("Totem/Shaders/MapOverlay");
            if (overlay == null) overlay = Shader.Find("Sprites/Default");
            overlayMaterial = new Material(overlay) { name = "Mapa encima" };

            TextAsset nodesJson = Resources.Load<TextAsset>("Totem/model_nodes");
            if (nodesJson != null) modelNodes = JsonUtility.FromJson<ModelNodes>(nodesJson.text);

            if (TryLoadDetailedBundle())
            {
                detailedModel = true;
                return;
            }

            detailedModel = false;
            BuildLegacyStlModel();
        }

        /// <summary>
        /// Carga el paquete binario ETSIIT3D v1 (<c>Resources/Totem/EtsiitDetailed.bytes</c>) con las
        /// 17 texturas PBR embebidas y las 8 capas independientes por planta.
        /// </summary>
        private static bool TryLoadDetailedBundle()
        {
            TextAsset asset = Resources.Load<TextAsset>("Totem/EtsiitDetailed");
            if (asset == null) return false;
            byte[] b = asset.bytes;
            if (b == null || b.Length < 20) return false;
            if (Encoding.ASCII.GetString(b, 0, 8) != "ETSIIT3D")
            {
                Debug.LogWarning("[Totem] EtsiitDetailed.bytes no tiene cabecera ETSIIT3D válida.");
                return false;
            }

            int pos = 8;
            uint version = BitConverter.ToUInt32(b, pos); pos += 4;
            uint texCount = BitConverter.ToUInt32(b, pos); pos += 4;
            uint layerCount = BitConverter.ToUInt32(b, pos); pos += 4;
            if (version != 1 || texCount == 0 || layerCount == 0) return false;

            var solidMatPool = new Material[texCount];
            var ghostMatPool = new Material[texCount];
            var softGhostMatPool = new Material[texCount];

            for (int t = 0; t < texCount; t++)
            {
                int nameLen = BitConverter.ToUInt16(b, pos); pos += 2;
                string texName = Encoding.UTF8.GetString(b, pos, nameLen); pos += nameLen;
                float alpha = BitConverter.ToSingle(b, pos); pos += 4;
                int pngLen = (int)BitConverter.ToUInt32(b, pos); pos += 4;

                var pngBytes = new byte[pngLen];
                Buffer.BlockCopy(b, pos, pngBytes, 0, pngLen);
                pos += pngLen;

                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                {
                    name = texName,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 8,
                };
                ImageConversion.LoadImage(tex, pngBytes, false);

                bool isGlass = alpha < 0.99f;
                solidMatPool[t] = isGlass
                    ? MakeGhostMaterial(tex, 0f, Mathf.Clamp(alpha, 0.42f, 0.72f))
                    : MakeSolidMaterial(tex);
                // Plantas inactivas: muchísimo más translúcidas que en el visor (alpha = 0.038, cristal 0.022)
                ghostMatPool[t] = MakeGhostMaterial(tex, 0.58f, isGlass ? 0.022f : 0.038f);
                // Parcela exterior cuando se inspecciona una planta superior
                softGhostMatPool[t] = MakeGhostMaterial(tex, 0.55f, isGlass ? 0.024f : 0.045f);
            }

            // Leemos primero todas las capas para calcular exactamente el centro y radio del campus
            var rawLayers = new List<RawLayer>((int)layerCount);
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;

            for (int li = 0; li < layerCount; li++)
            {
                int lnameLen = BitConverter.ToUInt16(b, pos); pos += 2;
                string lname = Encoding.UTF8.GetString(b, pos, lnameLen); pos += lnameLen;
                int vCount = (int)BitConverter.ToUInt32(b, pos); pos += 4;

                var stlPos = new Vector3[vCount];
                var uvs = new Vector2[vCount];
                var cols = new Color32[vCount];
                for (int v = 0; v < vCount; v++)
                {
                    float vx = BitConverter.ToSingle(b, pos);
                    float vy = BitConverter.ToSingle(b, pos + 4);
                    float vz = BitConverter.ToSingle(b, pos + 8);
                    // Saltamos normal (12 bytes en pos+12..pos+23), leemos UV y color de vértice
                    float u = BitConverter.ToSingle(b, pos + 24);
                    float vv = BitConverter.ToSingle(b, pos + 28);
                    byte cr = b[pos + 32];
                    byte cg = b[pos + 33];
                    byte cb = b[pos + 34];
                    byte ca = b[pos + 35];
                    pos += 36;

                    stlPos[v] = new Vector3(vx, vy, vz);
                    uvs[v] = new Vector2(u, vv);
                    cols[v] = new Color32(cr, cg, cb, ca);

                    if (vx < minX) minX = vx;
                    if (vx > maxX) maxX = vx;
                    if (vy < minY) minY = vy;
                    if (vy > maxY) maxY = vy;
                }

                int subCount = (int)BitConverter.ToUInt32(b, pos); pos += 4;
                var subTex = new int[subCount];
                var subIdx = new int[subCount][];
                for (int s = 0; s < subCount; s++)
                {
                    int tIdx = (int)BitConverter.ToUInt32(b, pos); pos += 4;
                    int iCount = (int)BitConverter.ToUInt32(b, pos); pos += 4;
                    var indices = new int[iCount];
                    for (int k = 0; k < iCount; k++)
                    {
                        indices[k] = (int)BitConverter.ToUInt32(b, pos);
                        pos += 4;
                    }
                    subTex[s] = tIdx;
                    subIdx[s] = indices;
                }

                rawLayers.Add(new RawLayer
                {
                    Index = li,
                    Name = lname,
                    StlPos = stlPos,
                    Uvs = uvs,
                    Colors = cols,
                    SubTex = subTex,
                    SubIdx = subIdx,
                });
            }

            modelCenter = new Vector2(0.5f * (minX + maxX), 0.5f * (minY + maxY));
            plotRadius = Mathf.Max(20f, 0.5f * Mathf.Sqrt((maxX - minX) * (maxX - minX) + (maxY - minY) * (maxY - minY)) * 0.85f);

            foreach (RawLayer rl in rawLayers)
            {
                var mesh = new Mesh { name = rl.Name };
                if (rl.StlPos.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;

                var localVerts = new Vector3[rl.StlPos.Length];
                for (int v = 0; v < rl.StlPos.Length; v++) localVerts[v] = ToLocal(rl.StlPos[v]);

                mesh.vertices = localVerts;
                mesh.uv = rl.Uvs;
                mesh.colors32 = rl.Colors;
                mesh.subMeshCount = rl.SubIdx.Length;

                var sMats = new Material[rl.SubIdx.Length];
                var gMats = new Material[rl.SubIdx.Length];
                var sgMats = new Material[rl.SubIdx.Length];
                for (int s = 0; s < rl.SubIdx.Length; s++)
                {
                    mesh.SetTriangles(rl.SubIdx[s], s, false);
                    int ti = Mathf.Clamp(rl.SubTex[s], 0, solidMatPool.Length - 1);
                    sMats[s] = solidMatPool[ti];
                    gMats[s] = ghostMatPool[ti];
                    sgMats[s] = softGhostMatPool[ti];
                }
                mesh.RecalculateBounds();
                parts.Add(new Part(rl.Index, rl.Name, mesh, sMats, gMats, sgMats));
            }

            return true;
        }

        private static Material MakeSolidMaterial(Texture2D texture)
        {
            Material m = solidShader != null ? new Material(solidShader) : new Material(Shader.Find("Sprites/Default"));
            m.mainTexture = texture;
            if (m.HasProperty("_FogColor")) m.SetColor("_FogColor", Palette.MapBackground);
            if (m.HasProperty("_FogNear")) m.SetFloat("_FogNear", 26f);
            if (m.HasProperty("_FogFar")) m.SetFloat("_FogFar", 78f);
            return m;
        }

        private static Material MakeGhostMaterial(Texture2D texture, float ghostMix, float alpha)
        {
            Shader sh = ghostShader != null ? ghostShader : Shader.Find("Sprites/Default");
            var m = new Material(sh);
            m.mainTexture = texture;
            if (m.HasProperty("_GhostTint")) m.SetColor("_GhostTint", new Color(0.76f, 0.82f, 0.92f, 1f));
            if (m.HasProperty("_GhostMix")) m.SetFloat("_GhostMix", ghostMix);
            if (m.HasProperty("_Alpha")) m.SetFloat("_Alpha", alpha);
            if (m.HasProperty("_FogColor")) m.SetColor("_FogColor", Palette.MapBackground);
            if (m.HasProperty("_FogNear")) m.SetFloat("_FogNear", 26f);
            if (m.HasProperty("_FogFar")) m.SetFloat("_FogFar", 78f);
            return m;
        }

        // ================================================================== respaldo STL antiguo

        private static void BuildLegacyStlModel()
        {
            List<Tri> tris = ReadStl();
            if (tris == null) return;

            var ground = new List<Vector3>();
            var buildings = new List<Tri>();
            foreach (Tri t in tris)
            {
                if (t.Top < 0.75f) { ground.Add(t.A); ground.Add(t.B); ground.Add(t.C); }
                else buildings.Add(t);
            }

            Vector2[] corners = PlotTriangle(ground, buildings);
            modelCenter = (corners[0] + corners[1] + corners[2]) / 3f;
            plotRadius = 0f;
            foreach (Vector2 c in corners) plotRadius = Mathf.Max(plotRadius, (c - modelCenter).magnitude);

            parts.Add(BuildPlot(corners));
            parts.Add(BuildBuildings(buildings));
            parts.Add(BuildTrees(corners, buildings));
        }

        private static List<Tri> ReadStl()
        {
            TextAsset stl = Resources.Load<TextAsset>("Totem/Etsiit");
            if (stl == null)
            {
                Debug.LogWarning("[Totem] Falta el modelo Resources/Totem/EtsiitDetailed.bytes y el respaldo Etsiit.bytes");
                return null;
            }
            byte[] b = stl.bytes;
            int count = b.Length >= 84 ? BitConverter.ToInt32(b, 80) : 0;
            if (count <= 0 || b.Length < 84 + count * 50) return null;
            var tris = new List<Tri>(count);
            for (int i = 0; i < count; i++)
            {
                int o = 84 + i * 50 + 12;
                var t = new Tri { A = ReadVec(b, o), B = ReadVec(b, o + 12), C = ReadVec(b, o + 24) };
                t.Top = Mathf.Max(t.A.z, Mathf.Max(t.B.z, t.C.z));
                t.Normal = Vector3.Cross(t.B - t.A, t.C - t.A).normalized;
                tris.Add(t);
            }
            return tris;
        }

        private static Vector2[] PlotTriangle(List<Vector3> ground, List<Tri> buildings)
        {
            Vector2 right = Vector2.zero, bottom = Vector2.zero, top = Vector2.zero;
            float maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector3 v in ground)
            {
                if (v.x > maxX) { maxX = v.x; right = v; }
                if (v.y < minY) { minY = v.y; bottom = v; }
                if (v.y > maxY) { maxY = v.y; top = v; }
            }
            var c = new[] { top, right, bottom };
            Vector2 centroid = (c[0] + c[1] + c[2]) / 3f;

            var linePoint = new Vector2[3];
            var lineNormal = new Vector2[3];
            for (int i = 0; i < 3; i++)
            {
                Vector2 a = c[i];
                Vector2 n = OutNormal(a, c[(i + 1) % 3], centroid);
                float worst = 0f;
                foreach (Tri t in buildings)
                {
                    worst = Mathf.Max(worst, Vector2.Dot((Vector2)t.A - a, n));
                    worst = Mathf.Max(worst, Vector2.Dot((Vector2)t.B - a, n));
                    worst = Mathf.Max(worst, Vector2.Dot((Vector2)t.C - a, n));
                }
                linePoint[i] = a + n * (worst + PlotMargin);
                lineNormal[i] = n;
            }
            var corners = new Vector2[3];
            for (int i = 0; i < 3; i++)
                corners[i] = Intersect(linePoint[(i + 2) % 3], lineNormal[(i + 2) % 3], linePoint[i], lineNormal[i]);
            return corners;
        }

        private static Vector2 Intersect(Vector2 p1, Vector2 n1, Vector2 p2, Vector2 n2)
        {
            float c1 = Vector2.Dot(n1, p1), c2 = Vector2.Dot(n2, p2);
            float det = n1.x * n2.y - n1.y * n2.x;
            if (Mathf.Abs(det) < 1e-6f) return p1;
            return new Vector2((c1 * n2.y - n1.y * c2) / det, (n1.x * c2 - c1 * n2.x) / det);
        }

        private static List<Vector2> RoundedOutline(Vector2[] corners, float inset)
        {
            Vector2 centroid = (corners[0] + corners[1] + corners[2]) / 3f;
            float r = Mathf.Max(0.2f, CornerRadius - inset);
            var outline = new List<Vector2>();
            for (int i = 0; i < 3; i++)
            {
                Vector2 prev = corners[(i + 2) % 3], cur = corners[i], next = corners[(i + 1) % 3];
                Vector2 bis = ((prev - cur).normalized + (next - cur).normalized).normalized;
                float half = Vector2.Angle(prev - cur, next - cur) * 0.5f * Mathf.Deg2Rad;
                Vector2 center = cur + bis * (CornerRadius / Mathf.Sin(half));
                Vector2 nIn = OutNormal(prev, cur, centroid), nOut = OutNormal(cur, next, centroid);
                float a0 = Mathf.Atan2(nIn.y, nIn.x);
                float delta = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, Mathf.Atan2(nOut.y, nOut.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                const int steps = 10;
                for (int s = 0; s <= steps; s++)
                {
                    float a = a0 + delta * s / steps;
                    outline.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            }
            return outline;
        }

        private static Vector2 OutNormal(Vector2 a, Vector2 b, Vector2 centroid)
        {
            Vector2 d = (b - a).normalized;
            Vector2 n = new Vector2(d.y, -d.x);
            return Vector2.Dot(n, centroid - a) > 0f ? -n : n;
        }

        private static Part BuildPlot(Vector2[] corners)
        {
            List<Vector2> outer = RoundedOutline(corners, 0f);
            List<Vector2> inner = RoundedOutline(corners, GrassBand);
            Vector2 center = (corners[0] + corners[1] + corners[2]) / 3f;
            var mb = new MeshBuilder(3);
            Color top = Color.white;

            int ci = mb.Add(new Vector3(center.x, center.y, 0f), center / 7f, top);
            for (int i = 0; i < inner.Count; i++)
            {
                Vector2 a = inner[i], b = inner[(i + 1) % inner.Count];
                int ia = mb.Add(new Vector3(a.x, a.y, 0f), a / 7f, top);
                int ib = mb.Add(new Vector3(b.x, b.y, 0f), b / 7f, top);
                mb.Tri(0, ci, ia, ib);
            }
            for (int i = 0; i < outer.Count; i++)
            {
                int j = (i + 1) % outer.Count;
                Vector2 o0 = outer[i], o1 = outer[j], i0 = inner[i], i1 = inner[j];
                mb.Quad(1,
                    mb.Add(new Vector3(o0.x, o0.y, 0f), o0 / 2f, top),
                    mb.Add(new Vector3(o1.x, o1.y, 0f), o1 / 2f, top),
                    mb.Add(new Vector3(i1.x, i1.y, 0f), i1 / 2f, top),
                    mb.Add(new Vector3(i0.x, i0.y, 0f), i0 / 2f, top));
            }
            Color edgeTop = new Color(0.36f, 0.27f, 0.25f), edgeBottom = new Color(0.16f, 0.11f, 0.11f);
            for (int i = 0; i < outer.Count; i++)
            {
                Vector2 o0 = outer[i], o1 = outer[(i + 1) % outer.Count];
                mb.Quad(2,
                    mb.Add(new Vector3(o0.x, o0.y, 0f), Vector2.zero, edgeTop),
                    mb.Add(new Vector3(o1.x, o1.y, 0f), Vector2.zero, edgeTop),
                    mb.Add(new Vector3(o1.x, o1.y, -PlotDepth), Vector2.zero, edgeBottom),
                    mb.Add(new Vector3(o0.x, o0.y, -PlotDepth), Vector2.zero, edgeBottom));
            }
            var mats = new[] { MakeSolidMaterial(MapTextures.Paving), MakeSolidMaterial(MapTextures.Grass), MakeSolidMaterial(MapTextures.White) };
            return new Part(0, "Parcela", mb.ToMesh("Parcela"), mats, mats, mats);
        }

        private static Part BuildBuildings(List<Tri> buildings)
        {
            var mb = new MeshBuilder(4);
            Vector3 light = new Vector3(0.45f, -0.55f, 0.70f).normalized;
            Vector2 tower = new Vector2(4.3f, 14.6f);
            foreach (Tri t in buildings)
            {
                Vector3 n = t.Normal;
                Vector3 centroid = (t.A + t.B + t.C) / 3f;
                bool roof = Mathf.Abs(n.z) > 0.7f;
                int sub = roof ? 3 : (((Vector2)centroid - tower).magnitude < 2.4f ? 2 : (centroid.y > 12.2f ? 0 : 1));
                float lambert = Mathf.Abs(Vector3.Dot(n, light));
                float shade = roof ? 0.92f + 0.08f * lambert : 0.58f + 0.42f * lambert;
                Color ca = Shade(shade, t.A.z, roof), cb = Shade(shade, t.B.z, roof), cc = Shade(shade, t.C.z, roof);
                Vector2 ua, ub, uc;
                if (roof)
                {
                    ua = (Vector2)t.A / 6f; ub = (Vector2)t.B / 6f; uc = (Vector2)t.C / 6f;
                }
                else
                {
                    Vector2 h = new Vector2(-n.y, n.x).normalized;
                    ua = new Vector2(Vector2.Dot(t.A, h) / LegacyBay, t.A.z / LegacyStorey);
                    ub = new Vector2(Vector2.Dot(t.B, h) / LegacyBay, t.B.z / LegacyStorey);
                    uc = new Vector2(Vector2.Dot(t.C, h) / LegacyBay, t.C.z / LegacyStorey);
                }
                mb.Tri(sub, mb.Add(t.A, ua, ca), mb.Add(t.B, ub, cb), mb.Add(t.C, uc, cc));
            }
            var mats = new[] { MakeSolidMaterial(MapTextures.Brick), MakeSolidMaterial(MapTextures.Plaster), MakeSolidMaterial(MapTextures.Concrete), MakeSolidMaterial(MapTextures.Roof) };
            return new Part(1, "Edificios", mb.ToMesh("Edificios"), mats, mats, mats);
        }

        private static Color Shade(float shade, float z, bool roof)
        {
            float ao = roof ? 1f : Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(z / 2.5f));
            float v = shade * ao;
            return new Color(v, v, v, 1f);
        }

        private static Part BuildTrees(Vector2[] corners, List<Tri> buildings)
        {
            var mb = new MeshBuilder(1);
            var rng = new System.Random(7);
            List<Vector2> inner = RoundedOutline(corners, 0.8f);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector2 p in inner) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            var placed = new List<Vector2>();
            int tries = 0;
            while (placed.Count < 34 && tries++ < 3000)
            {
                var p = new Vector2(Mathf.Lerp(min.x, max.x, (float)rng.NextDouble()), Mathf.Lerp(min.y, max.y, (float)rng.NextDouble()));
                if (!InsideConvex(inner, p) || NearBuilding(buildings, p, 1.6f) || NearRoute(p, 1.6f)) continue;
                bool crowded = false;
                foreach (Vector2 q in placed) if ((q - p).sqrMagnitude < 4.4f) { crowded = true; break; }
                if (crowded) continue;
                placed.Add(p);
                AddTree(mb, p, 0.85f + (float)rng.NextDouble() * 0.5f, (float)rng.NextDouble());
            }
            var mats = new[] { MakeSolidMaterial(MapTextures.White) };
            return new Part(2, "Arboles", mb.ToMesh("Arboles"), mats, mats, mats);
        }

        private static void AddTree(MeshBuilder mb, Vector2 p, float size, float hue)
        {
            Color trunk = new Color(0.36f, 0.25f, 0.18f);
            float w = 0.12f * size, h = 0.9f * size;
            var b = new[] { new Vector2(-w, -w), new Vector2(w, -w), new Vector2(w, w), new Vector2(-w, w) };
            for (int i = 0; i < 4; i++)
            {
                Vector2 a0 = p + b[i], a1 = p + b[(i + 1) % 4];
                Color c = trunk * (0.7f + 0.3f * (i % 2));
                c.a = 1f;
                mb.Quad(0, mb.Add(new Vector3(a0.x, a0.y, 0f), Vector2.zero, c), mb.Add(new Vector3(a1.x, a1.y, 0f), Vector2.zero, c),
                    mb.Add(new Vector3(a1.x, a1.y, h), Vector2.zero, c), mb.Add(new Vector3(a0.x, a0.y, h), Vector2.zero, c));
            }
            Color leaf = Color.Lerp(new Color(0.27f, 0.45f, 0.26f), new Color(0.42f, 0.55f, 0.28f), hue);
            float r = 0.75f * size, z0 = h * 0.75f, zMid = h + 0.55f * size, zTop = h + 1.7f * size;
            Vector3 low = new Vector3(p.x, p.y, z0), high = new Vector3(p.x, p.y, zTop);
            for (int i = 0; i < 6; i++)
            {
                float a0 = i * Mathf.PI / 3f, a1 = (i + 1) * Mathf.PI / 3f;
                Vector3 v0 = new Vector3(p.x + Mathf.Cos(a0) * r, p.y + Mathf.Sin(a0) * r, zMid);
                Vector3 v1 = new Vector3(p.x + Mathf.Cos(a1) * r, p.y + Mathf.Sin(a1) * r, zMid);
                float lit = 0.62f + 0.38f * Mathf.Clamp01(0.5f + 0.5f * Mathf.Cos((a0 + a1) * 0.5f - 2.2f));
                Color up = leaf * (lit + 0.1f), down = leaf * (lit * 0.7f);
                up.a = 1f; down.a = 1f;
                mb.Tri(0, mb.Add(v0, Vector2.zero, up), mb.Add(v1, Vector2.zero, up), mb.Add(high, Vector2.zero, up));
                mb.Tri(0, mb.Add(v0, Vector2.zero, down), mb.Add(v1, Vector2.zero, down), mb.Add(low, Vector2.zero, down));
            }
        }

        private static bool InsideConvex(List<Vector2> poly, Vector2 p)
        {
            Vector2 c = Vector2.zero;
            foreach (Vector2 q in poly) c += q;
            c /= poly.Count;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                if ((b - a).sqrMagnitude < 1e-8f) continue;
                if (Vector2.Dot(p - a, OutNormal(a, b, c)) > 0f) return false;
            }
            return true;
        }

        private static bool NearBuilding(List<Tri> buildings, Vector2 p, float margin)
        {
            foreach (Tri t in buildings)
            {
                if (Mathf.Abs(t.Normal.z) < 0.7f) continue;
                if (DistToTri(p, t.A, t.B, t.C) < margin) return true;
            }
            return false;
        }

        private static bool NearRoute(Vector2 p, float margin)
        {
            if (modelNodes == null || modelNodes.nodes == null) return false;
            foreach (ModelNode n in modelNodes.nodes)
                if ((new Vector2(n.x, n.y) - p).magnitude < margin) return true;
            return false;
        }

        private static float DistToTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            if (!(neg && pos)) return 0f;
            return Mathf.Min(DistToSeg(p, a, b), Mathf.Min(DistToSeg(p, b, c), DistToSeg(p, c, a)));
        }

        private static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        private static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (a + ab * t - p).magnitude;
        }

        private static Vector3 ReadVec(byte[] b, int o)
        {
            return new Vector3(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8));
        }

        /// <summary>Del modelo STL (Z arriba) al espacio local de Unity (Y arriba), centrado y a escala.</summary>
        private static Vector3 ToLocal(Vector3 stl)
        {
            return new Vector3((stl.x - modelCenter.x) * Scale, stl.z * Scale, (stl.y - modelCenter.y) * Scale);
        }

        /// <summary>Coordenadas STL (x, y, z) de un nodo, usando su z propia o la de su planta.</summary>
        private static bool TryNodeStl(CampusData data, string id, out Vector3 stl)
        {
            stl = Vector3.zero;
            if (modelNodes == null || modelNodes.nodes == null) return false;
            ModelNode n = modelNodes.nodes.Find(x => x.id == id);
            if (n == null) return false;

            float z;
            if (!float.IsNaN(n.z))
            {
                z = n.z;
            }
            else
            {
                z = 0f;
                string floorId = !string.IsNullOrEmpty(n.floorId) ? n.floorId : null;
                if (floorId == null)
                {
                    NodeInfo info = data.Node(id);
                    if (info != null) floorId = info.floorId;
                }
                if (floorId != null && modelNodes.floors != null)
                {
                    ModelFloor f = modelNodes.floors.Find(x => x.id == floorId);
                    if (f != null) z = f.z;
                }
            }

            stl = new Vector3(n.x, n.y, z);
            return true;
        }

        // ================================================================== ruta 3D inteligente (idéntica a visor_3d.html)

        private void BuildRoute(CampusData data, RouteInfo route)
        {
            if (route == null || route.stops == null || route.stops.Count < 2 || modelNodes == null) return;

            var stopStl = new List<Vector3>();
            var stopIds = new List<string>();
            foreach (RouteStop stop in route.stops)
            {
                Vector3 stl;
                if (TryNodeStl(data, stop.nodeId, out stl))
                {
                    stopStl.Add(stl);
                    stopIds.Add(stop.nodeId);
                }
            }
            if (stopStl.Count < 2) return;

            for (int i = 0; i < stopStl.Count - 1; i++)
            {
                string kind = data.EdgeKind(stopIds[i], stopIds[i + 1]);
                List<Vector3> segStl = BuildEdgePointsStl(stopStl[i], stopStl[i + 1], kind);
                var segLocal = new Vector3[segStl.Count];
                for (int k = 0; k < segStl.Count; k++)
                {
                    Vector3 loc = ToLocal(segStl[k]);
                    segLocal[k] = loc;
                    if (k > 0 || path.Count == 0) path.Add(loc);
                }

                Color segColor = WalkColor;
                if (kind == "STAIRS") segColor = StairsColor;
                else if (kind == "ELEVATOR") segColor = ElevatorColor;

                routeHaloLines.Add(CreateSegmentLine("Ruta halo " + i, segLocal, 0.14f, 0.28f, segColor, 39));
                routeCoreLines.Add(CreateSegmentLine("Ruta " + i, segLocal, 0.062f, 0.98f, segColor, 40));
            }

            if (path.Count < 2) return;

            // Marcadores en las paradas reales (no en cada vértice de la espiral)
            for (int i = 1; i < stopStl.Count - 1; i++)
            {
                Vector3 loc = ToLocal(new Vector3(stopStl[i].x, stopStl[i].y, stopStl[i].z + RouteLiftStl));
                Marker("Parada", loc, 0.16f, Palette.Text, 41);
            }

            Vector3 startLoc = ToLocal(new Vector3(stopStl[0].x, stopStl[0].y, stopStl[0].z + RouteLiftStl));
            Vector3 endLoc = ToLocal(new Vector3(stopStl[stopStl.Count - 1].x, stopStl[stopStl.Count - 1].y, stopStl[stopStl.Count - 1].z + RouteLiftStl));
            Marker("Salida", startLoc, 0.34f, Palette.Success, 42);
            Marker("Destino", endLoc, 0.40f, Palette.AccentWarm, 42);
            destinationRing = Marker("Aviso", endLoc, 0.40f, Palette.AccentWarm, 41, UiKit.Ring(0.18f));
            pulse = Marker("Pulso", path[0], 0.22f, Color.white, 43);

            NodeInfo first = data.Node(stopIds[0]);
            NodeInfo last = data.Node(stopIds[stopIds.Count - 1]);
            Label(first != null ? first.nameEs : "Salida", startLoc + Vector3.up * 0.36f);
            Label(last != null ? last.nameEs : "Destino", endLoc + Vector3.up * 0.44f);

            pathLength = 0f;
            for (int i = 1; i < path.Count; i++) pathLength += Vector3.Distance(path[i - 1], path[i]);
        }

        /// <summary>
        /// Genera los puntos 3D de un tramo en coordenadas del STL, reproduciendo exactamente la
        /// geometría de <c>visor_3d.html</c>: espiral helicoidal en escalera de caracol, vertical
        /// pura en ascensor e interpolación con rampa suave al caminar.
        /// </summary>
        private static List<Vector3> BuildEdgePointsStl(Vector3 nA, Vector3 nB, string kind)
        {
            float zA = nA.z + RouteLiftStl;
            float zB = nB.z + RouteLiftStl;
            float dz = zB - zA;
            var pts = new List<Vector3>();

            if (kind == "ELEVATOR" && Mathf.Abs(dz) > 0.2f)
            {
                float cx = 0.5f * (nA.x + nB.x);
                float cy = 0.5f * (nA.y + nB.y);
                pts.Add(new Vector3(nA.x, nA.y, zA));
                if (Vector2.Distance(new Vector2(cx, cy), new Vector2(nA.x, nA.y)) > 0.05f)
                    pts.Add(new Vector3(cx, cy, zA));
                const int steps = 8;
                for (int i = 1; i <= steps; i++)
                    pts.Add(new Vector3(cx, cy, zA + dz * (i / (float)steps)));
                if (Vector2.Distance(new Vector2(nB.x, nB.y), new Vector2(cx, cy)) > 0.05f)
                    pts.Add(new Vector3(nB.x, nB.y, zB));
                return pts;
            }

            if (kind == "STAIRS" && Mathf.Abs(dz) > 0.2f)
            {
                float r = modelNodes != null && modelNodes.spiral != null && modelNodes.spiral.radius > 0.05f
                    ? modelNodes.spiral.radius : 0.62f;
                float turnsPerFloor = modelNodes != null && modelNodes.spiral != null && modelNodes.spiral.turnsPerFloor > 0.05f
                    ? modelNodes.spiral.turnsPerFloor : 0.85f;
                float startDeg = modelNodes != null && modelNodes.spiral != null
                    ? modelNodes.spiral.startDeg : -100f;

                float cx = 0.5f * (nA.x + nB.x);
                float cy = 0.5f * (nA.y + nB.y);
                float nFloors = Mathf.Max(0.5f, Mathf.Abs(dz) / FloorHeightStl);
                float totalTurns = turnsPerFloor * nFloors;
                float dir = dz >= 0f ? 1f : -1f;
                int segs = Mathf.Max(24, Mathf.RoundToInt(nFloors * 28f));
                float a0 = startDeg * Mathf.Deg2Rad;

                float sx = cx + r * Mathf.Cos(a0);
                float sy = cy + r * Mathf.Sin(a0);
                pts.Add(new Vector3(nA.x, nA.y, zA));
                if (Vector2.Distance(new Vector2(sx, sy), new Vector2(nA.x, nA.y)) > 0.08f)
                    pts.Add(new Vector3(sx, sy, zA));

                for (int i = 1; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float ang = a0 + dir * totalTurns * 2f * Mathf.PI * t;
                    pts.Add(new Vector3(cx + r * Mathf.Cos(ang), cy + r * Mathf.Sin(ang), zA + dz * t));
                }

                Vector3 last = pts[pts.Count - 1];
                if (Vector2.Distance(new Vector2(nB.x, nB.y), new Vector2(last.x, last.y)) > 0.08f)
                    pts.Add(new Vector3(nB.x, nB.y, zB));
                return pts;
            }

            // WALK: tramo lineal subdividido (con rampa suave si cambia Z, ej. entrada -> paseo)
            float distXY = Vector2.Distance(new Vector2(nA.x, nA.y), new Vector2(nB.x, nB.y));
            int sub = Mathf.Max(2, Mathf.CeilToInt(distXY / 1.5f));
            for (int i = 0; i <= sub; i++)
            {
                float t = i / (float)sub;
                pts.Add(new Vector3(Mathf.Lerp(nA.x, nB.x, t), Mathf.Lerp(nA.y, nB.y, t), zA + dz * t));
            }
            return pts;
        }

        private LineRenderer CreateSegmentLine(string name, Vector3[] positions, float width, float alpha, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = positions.Length;
            line.SetPositions(positions);
            line.widthMultiplier = width;
            line.numCornerVertices = 6;
            line.numCapVertices = 6;
            line.sharedMaterial = overlayMaterial;
            line.sortingOrder = order;
            Color c = Palette.WithAlpha(color, alpha);
            line.startColor = c;
            line.endColor = c;
            return line;
        }

        private void BuildCamera(int texW, int texH)
        {
            Target = new RenderTexture(texW, texH, 24, RenderTextureFormat.ARGB32);
            Target.antiAliasing = 4;
            Target.Create();
            var camGo = new GameObject("Camara del mapa");
            camGo.transform.SetParent(transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.targetTexture = Target;
            cam.cullingMask = 1 << TotemApp.MapLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.MapBackground;
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.06f;
            cam.farClipPlane = 220f;
            UpdateCamera();
        }

        private Transform Marker(string name, Vector3 local, float size, Color color, int order, Sprite sprite = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite != null ? sprite : UiKit.Circle();
            sr.sharedMaterial = overlayMaterial;
            sr.sortingOrder = order;
            sr.color = color;
            float scale = size / sr.sprite.bounds.size.x;
            sr.transform.localScale = Vector3.one * scale;
            sr.transform.localPosition = local + Vector3.up * 0.04f;
            billboards.Add(sr.transform);
            return sr.transform;
        }

        private void Label(string text, Vector3 local)
        {
            var go = new GameObject("Etiqueta");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var tm = go.AddComponent<TextMesh>();
            Font font = UiKit.FontOf(Weight.SemiBold);
            tm.font = font;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.055f;
            tm.anchor = TextAnchor.LowerCenter;
            tm.color = Palette.Text;
            var mat = new Material(overlayMaterial.shader) { mainTexture = font.material.mainTexture };
            labelMaterials.Add(mat);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = 60;
            billboards.Add(go.transform);
        }

        private void OnEnable()
        {
            Font.textureRebuilt += OnFontRebuilt;
        }

        private void OnDisable()
        {
            Font.textureRebuilt -= OnFontRebuilt;
        }

        private void OnFontRebuilt(Font font)
        {
            if (font != UiKit.FontOf(Weight.SemiBold)) return;
            foreach (Material m in labelMaterials) if (m != null) m.mainTexture = font.material.mainTexture;
        }

        private void LateUpdate()
        {
            Zoom = Mathf.Clamp(Zoom, MinZoom, MaxZoom);
            Pitch = Mathf.Clamp(Pitch, 16f, 82f);

            // Suavizado vertical del enfoque hacia la planta aislada
            float targetFocusY = (detailedModel && ActiveFloor >= 0 && ActiveFloor < FloorElevationsStl.Length)
                ? FloorElevationsStl[ActiveFloor] * Scale + 0.18f
                : 0.55f;
            currentFocusY = Mathf.Lerp(currentFocusY, targetFocusY, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));

            // Mantiene el grosor de la ruta legible de lejos y fino al acercar mucho el zoom (espiral nítida)
            float zoomWidthScale = Mathf.Clamp(1f / Mathf.Sqrt(Zoom), 0.42f, 1.25f);
            for (int i = 0; i < routeCoreLines.Count; i++)
                if (routeCoreLines[i] != null) routeCoreLines[i].widthMultiplier = 0.062f * zoomWidthScale;
            for (int i = 0; i < routeHaloLines.Count; i++)
                if (routeHaloLines[i] != null) routeHaloLines[i].widthMultiplier = 0.140f * zoomWidthScale;

            UpdateCamera();
            foreach (Transform b in billboards) b.rotation = cam.transform.rotation;

            if (pulse != null && pathLength > 0f)
            {
                pulseTime = (pulseTime + Time.unscaledDeltaTime / 4.8f) % 1f;
                pulse.localPosition = PointAt(pulseTime * pathLength) + Vector3.up * 0.04f;
            }
            if (destinationRing != null)
            {
                float k = (Time.unscaledTime * 0.8f) % 1f;
                float s = 0.42f * (1f + k * 1.6f) / UiKit.Ring(0.18f).bounds.size.x;
                destinationRing.localScale = Vector3.one * s;
                destinationRing.GetComponent<SpriteRenderer>().color = Palette.WithAlpha(Palette.AccentWarm, 1f - k);
            }
        }

        private Vector3 PointAt(float distance)
        {
            for (int i = 1; i < path.Count; i++)
            {
                float seg = Vector3.Distance(path[i - 1], path[i]);
                if (distance <= seg && seg > 0f) return Vector3.Lerp(path[i - 1], path[i], distance / seg);
                distance -= seg;
            }
            return path[path.Count - 1];
        }

        private void UpdateCamera()
        {
            if (cam == null) return;
            Vector3 center = transform.position + new Vector3(PanOffset.x, currentFocusY, PanOffset.y);
            float distance = plotRadius * Scale * 2.25f / Zoom;
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            cam.transform.position = center + rot * new Vector3(0f, 0f, -distance);
            cam.transform.rotation = rot;
        }

        private void OnDestroy()
        {
            foreach (Material m in labelMaterials) if (m != null) Destroy(m);
            if (Target != null)
            {
                if (cam != null) cam.targetTexture = null;
                Target.Release();
                Destroy(Target);
            }
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        // ================================================================== tipos auxiliares

        private struct Tri
        {
            public Vector3 A, B, C, Normal;
            public float Top;
        }

        private class RawLayer
        {
            public int Index;
            public string Name;
            public Vector3[] StlPos;
            public Vector2[] Uvs;
            public Color32[] Colors;
            public int[] SubTex;
            public int[][] SubIdx;
        }

        private class Part
        {
            public readonly int LayerIndex;
            public readonly string Name;
            public readonly Mesh Mesh;
            public readonly Material[] SolidMaterials;
            public readonly Material[] GhostMaterials;
            public readonly Material[] SoftGhostMaterials;

            public Part(int layerIndex, string name, Mesh mesh, Material[] solidMaterials, Material[] ghostMaterials, Material[] softGhostMaterials)
            {
                LayerIndex = layerIndex;
                Name = name;
                Mesh = mesh;
                SolidMaterials = solidMaterials;
                GhostMaterials = ghostMaterials;
                SoftGhostMaterials = softGhostMaterials;
            }
        }

        private struct LayerInstance
        {
            public readonly Part Part;
            public readonly MeshRenderer Renderer;

            public LayerInstance(Part part, MeshRenderer renderer)
            {
                Part = part;
                Renderer = renderer;
            }
        }

        private class MeshBuilder
        {
            private readonly List<Vector3> verts = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int>[] subs;

            public MeshBuilder(int submeshes)
            {
                subs = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) subs[i] = new List<int>();
            }

            public int Add(Vector3 stl, Vector2 uv, Color color)
            {
                verts.Add(ToLocal(stl));
                uvs.Add(uv);
                colors.Add(color);
                return verts.Count - 1;
            }

            public void Tri(int sub, int a, int b, int c)
            {
                subs[sub].Add(a); subs[sub].Add(b); subs[sub].Add(c);
            }

            public void Quad(int sub, int a, int b, int c, int d)
            {
                Tri(sub, a, b, c);
                Tri(sub, a, c, d);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetUVs(0, uvs);
                m.SetColors(colors);
                m.subMeshCount = subs.Length;
                for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
                m.RecalculateBounds();
                return m;
            }
        }

#pragma warning disable 0649
        [Serializable]
        private class ModelNodes
        {
            public ModelSpiral spiral;
            public List<ModelFloor> floors;
            public List<ModelNode> nodes;
        }

        [Serializable]
        private class ModelSpiral
        {
            public float radius = 0.62f;
            public float turnsPerFloor = 0.85f;
            public float startDeg = -100f;
        }

        [Serializable]
        private class ModelFloor
        {
            public string id;
            public float z;
        }

        [Serializable]
        private class ModelNode
        {
            public string id;
            public string floorId;
            public float x;
            public float y;
            public float z = float.NaN;
        }
#pragma warning restore 0649
    }
}
