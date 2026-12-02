using UnityEngine;

namespace Totem
{
    /// <summary>
    /// Texturas de la maqueta, dibujadas por código (sin imágenes que importar) con los materiales
    /// que se ven en los planos: el ala de aulas de ladrillo con ventanas, el edificio A y el resto
    /// en blanco roto con la banda azul, cubiertas de hormigón, suelo de losas y césped.
    /// Cada textura es un módulo que se repite: en las fachadas, un tramo de una planta de alto.
    /// </summary>
    public static class MapTextures
    {
        private const int Size = 256;
        private static Texture2D brick, plaster, concrete, roof, paving, grass, white;

        public static Texture2D Brick { get { return brick ?? (brick = MakeBrick()); } }
        public static Texture2D Plaster { get { return plaster ?? (plaster = MakePlaster()); } }
        public static Texture2D Concrete { get { return concrete ?? (concrete = MakeConcrete()); } }
        public static Texture2D Roof { get { return roof ?? (roof = MakeRoof()); } }
        public static Texture2D Paving { get { return paving ?? (paving = MakePaving()); } }
        public static Texture2D Grass { get { return grass ?? (grass = MakeGrass()); } }
        public static Texture2D White { get { return white ?? (white = MakeWhite()); } }

        // ------------------------------------------------------------------ fachadas

        /// <summary>Ladrillo rojizo con una ventana grande por tramo (ala de aulas).</summary>
        private static Texture2D MakeBrick()
        {
            var rng = new System.Random(11);
            var px = new Color[Size * Size];
            Color mortar = new Color(0.80f, 0.74f, 0.68f);
            int rowH = 14, brickW = 44;
            for (int y = 0; y < Size; y++)
            {
                int row = y / rowH;
                int offset = (row % 2) * brickW / 2;
                for (int x = 0; x < Size; x++)
                {
                    int bx = (x + offset) / brickW;
                    bool joint = y % rowH < 2 || (x + offset) % brickW < 2;
                    float tint = Hash(row * 131 + bx * 17) * 0.10f - 0.05f;
                    Color c = joint ? mortar : new Color(0.60f + tint, 0.31f + tint * 0.6f, 0.25f + tint * 0.4f);
                    px[y * Size + x] = Noise(c, rng, 0.025f);
                }
            }
            Window(px, rng, 0.16f, 0.84f, 0.30f, 0.80f, true);
            Band(px, 0, 7, new Color(0.82f, 0.79f, 0.75f)); // canto del forjado
            return Build(px, "Ladrillo");
        }

        /// <summary>Blanco roto con banda corrida de ventanas y un remate azul (edificio A).</summary>
        private static Texture2D MakePlaster()
        {
            var rng = new System.Random(23);
            var px = new Color[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = Noise(new Color(0.90f, 0.88f, 0.84f), rng, 0.02f);
            Window(px, rng, 0.0f, 1.0f, 0.34f, 0.74f, false);
            Band(px, Size - 18, Size, new Color(0.20f, 0.30f, 0.56f)); // la banda azul de los planos
            Band(px, 0, 6, new Color(0.80f, 0.78f, 0.74f));
            return Build(px, "Revoco");
        }

        /// <summary>Hormigón claro con juntas (la torre redonda).</summary>
        private static Texture2D MakeConcrete()
        {
            var rng = new System.Random(37);
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    bool joint = x % 64 < 2 || y % 85 < 2;
                    Color c = joint ? new Color(0.62f, 0.61f, 0.60f) : new Color(0.80f, 0.79f, 0.77f);
                    px[y * Size + x] = Noise(c, rng, 0.03f);
                }
            Window(px, rng, 0.40f, 0.60f, 0.40f, 0.70f, true); // ventanuco
            return Build(px, "Hormigon");
        }

        /// <summary>Ventana: marco claro, vidrio oscuro con degradado y un reflejo en diagonal.</summary>
        private static void Window(Color[] px, System.Random rng, float x0, float x1, float y0, float y1, bool mullion)
        {
            int ax = (int)(x0 * Size), bx = (int)(x1 * Size), ay = (int)(y0 * Size), by = (int)(y1 * Size);
            Color frame = new Color(0.86f, 0.85f, 0.83f);
            for (int y = ay; y < by; y++)
                for (int x = ax; x < bx; x++)
                {
                    int i = y * Size + (x % Size);
                    bool edge = y - ay < 5 || by - y <= 5 || (bx - ax < Size && (x - ax < 5 || bx - x <= 5));
                    bool bar = mullion ? Mathf.Abs(x - (ax + bx) / 2) < 3 : (x % 64) < 4;
                    if (edge || bar) { px[i] = frame; continue; }
                    float t = (float)(y - ay) / (by - ay);
                    Color glass = Color.Lerp(new Color(0.11f, 0.15f, 0.21f), new Color(0.36f, 0.47f, 0.58f), t);
                    float streak = Mathf.Repeat((x - y * 0.8f) / 70f, 1f);
                    if (streak < 0.18f) glass = Color.Lerp(glass, new Color(0.72f, 0.80f, 0.86f), 0.35f * (1f - streak / 0.18f));
                    px[i] = Noise(glass, rng, 0.01f);
                }
        }

        // ------------------------------------------------------------------ cubiertas y suelo

        private static Texture2D MakeRoof()
        {
            var rng = new System.Random(41);
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    bool seam = x % 128 < 2 || y % 128 < 2;
                    Color c = seam ? new Color(0.60f, 0.58f, 0.56f) : new Color(0.74f, 0.72f, 0.69f);
                    px[y * Size + x] = Noise(c, rng, 0.05f);
                }
            return Build(px, "Cubierta");
        }

        private static Texture2D MakePaving()
        {
            var rng = new System.Random(53);
            var px = new Color[Size * Size];
            const int tile = 64;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    bool joint = x % tile < 2 || y % tile < 2;
                    float tint = Hash((x / tile) * 7 + (y / tile) * 13) * 0.06f - 0.03f;
                    Color c = joint ? new Color(0.66f, 0.62f, 0.58f) : new Color(0.79f + tint, 0.75f + tint, 0.70f + tint);
                    px[y * Size + x] = Noise(c, rng, 0.012f);
                }
            return Build(px, "Losas");
        }

        private static Texture2D MakeGrass()
        {
            var rng = new System.Random(67);
            var px = new Color[Size * Size];
            for (int i = 0; i < px.Length; i++)
            {
                float v = (float)rng.NextDouble();
                Color c = new Color(0.30f + v * 0.08f, 0.46f + v * 0.12f, 0.25f + v * 0.05f);
                px[i] = c;
            }
            return Build(px, "Cesped");
        }

        private static Texture2D MakeWhite()
        {
            var px = new Color[16 * 16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            t.Apply();
            t.name = "Blanco";
            return t;
        }

        // ------------------------------------------------------------------ utilidades

        private static void Band(Color[] px, int y0, int y1, Color c)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(Size, y1); y++)
                for (int x = 0; x < Size; x++) px[y * Size + x] = c;
        }

        private static Color Noise(Color c, System.Random rng, float amount)
        {
            float n = ((float)rng.NextDouble() - 0.5f) * 2f * amount;
            return new Color(Mathf.Clamp01(c.r + n), Mathf.Clamp01(c.g + n), Mathf.Clamp01(c.b + n), 1f);
        }

        private static float Hash(int n)
        {
            n = (n << 13) ^ n;
            return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
        }

        private static Texture2D Build(Color[] px, string name)
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            t.SetPixels(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.name = name;
            return t;
        }
    }
}
