using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>Pesos de la fuente Geist que trae el tótem (cada uno es un fichero aparte).</summary>
    public enum Weight
    {
        Regular,
        Medium,
        SemiBold,
        Bold,
        /// <summary>Geist Mono Medium: horas, códigos y cifras que conviene alinear.</summary>
        Mono,
    }

    /// <summary>
    /// Piezas de interfaz creadas por código (sin prefabs ni escenas): sprites redondeados
    /// generados al vuelo, textos, paneles y botones de permanencia.
    /// </summary>
    public static class UiKit
    {
        /// <summary>A partir de este tamaño el texto "en negrita" usa SemiBold (en grande Bold pesa demasiado).</summary>
        public const int DisplaySize = 60;

        private static Font fallback;
        private static readonly Font[] Fonts = new Font[5];
        private static readonly bool[] Missing = new bool[5];
        private static readonly string[] FontFiles = { "Geist-Regular", "Geist-Medium", "Geist-SemiBold", "Geist-Bold", "GeistMono-Medium" };
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        /// <summary>Fuente base del tótem (Geist Regular, o la integrada de Unity si falta).</summary>
        public static Font Font
        {
            get { return FontOf(Weight.Regular); }
        }

        /// <summary>
        /// Fuente de un peso concreto, cargada de Resources/Totem/Fonts. El Text antiguo de uGUI
        /// solo admite una fuente por texto, así que cada peso es un Font distinto (sin la negrita
        /// sintética de FontStyle.Bold).
        /// </summary>
        public static Font FontOf(Weight weight)
        {
            int i = (int)weight;
            if (Fonts[i] == null && !Missing[i])
            {
                Fonts[i] = Resources.Load<Font>("Totem/Fonts/" + FontFiles[i]);
                if (Fonts[i] == null)
                {
                    Missing[i] = true;
                    Debug.LogWarning("[Totem] Falta la fuente " + FontFiles[i] + "; se usa la integrada.");
                }
            }
            return Fonts[i] != null ? Fonts[i] : Fallback;
        }

        /// <summary>Si el peso pedido está de verdad (si no, se tira de la fuente integrada).</summary>
        public static bool HasFont(Weight weight)
        {
            FontOf(weight);
            return Fonts[(int)weight] != null;
        }

        private static Font Fallback
        {
            get
            {
                if (fallback == null) fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return fallback;
            }
        }

        /// <summary>Peso que corresponde a un estilo antiguo: Bold es Bold en texto normal y SemiBold en grande.</summary>
        public static Weight WeightFor(FontStyle style, int size)
        {
            if (style == FontStyle.Bold || style == FontStyle.BoldAndItalic)
                return size >= DisplaySize ? Weight.SemiBold : Weight.Bold;
            return Weight.Regular;
        }

        // --- Sprites generados -----------------------------------------------------------------

        /// <summary>Rectángulo redondeado de 9 cortes (radio en píxeles de la textura).</summary>
        public static Sprite Rounded(int radius, float softness = 1.5f)
        {
            string key = "r" + radius + "_" + softness;
            Sprite s;
            if (Sprites.TryGetValue(key, out s)) return s;
            // Margen transparente para que el borde difuminado quepa en la textura.
            int pad = Mathf.CeilToInt(softness) + 1;
            int size = (radius + pad) * 2 + 4;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float c = size / 2f;
            float half = c - pad;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distancia con signo al rectángulo redondeado.
                    float qx = Mathf.Abs(x + 0.5f - c) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - c) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float a = Mathf.Clamp01(0.5f - d / softness);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            float b = radius + pad + 1;
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            Sprites[key] = s;
            return s;
        }

        /// <summary>Sombra suave (rectángulo redondeado muy difuminado): la de ambiente.</summary>
        public static Sprite SoftShadow()
        {
            return Rounded(48, 40f);
        }

        /// <summary>Sombra directa: más pequeña y algo más definida que la de ambiente.</summary>
        public static Sprite KeyShadow()
        {
            return Rounded(40, 18f);
        }

        /// <summary>
        /// Filo de un rectángulo redondeado (grosor en píxeles), más opaco arriba que abajo: con
        /// 9 cortes el borde de arriba queda claro, los lados a medias y el de abajo casi invisible.
        /// Con <paramref name="lit"/> a false es un anillo uniforme (el foco de los botones).
        /// </summary>
        public static Sprite RoundedEdge(int radius, float width = 2f, bool lit = true)
        {
            string key = "e" + radius + "_" + width + (lit ? "l" : "");
            Sprite s;
            if (Sprites.TryGetValue(key, out s)) return s;
            const float softness = 1.2f;
            int pad = 2;
            int size = (radius + pad) * 2 + 4;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float c = size / 2f;
            float half = c - pad;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - c) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - c) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float a = Mathf.Clamp01(0.5f - d / softness) * Mathf.Clamp01(0.5f + (d + width) / softness);
                    float light = lit ? Mathf.Lerp(0.15f, 1f, Mathf.Clamp01((float)y / (size - 1))) : 1f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * light * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            float b = radius + pad + 1;
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            Sprites[key] = s;
            return s;
        }

        /// <summary>Viñeta: transparente en el centro y oscura hacia los bordes (da profundidad al fondo).</summary>
        public static Sprite Vignette()
        {
            Sprite s;
            if (Sprites.TryGetValue("vignette", out s)) return s;
            const int size = 128;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(new Vector2(dx, dy).magnitude / 1.414f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.35f) / 0.65f));
                    px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            Sprites["vignette"] = s;
            return s;
        }

        /// <summary>Luz difusa: círculo con caída suave (para las manchas de luz del fondo).</summary>
        public static Sprite Glow()
        {
            Sprite s;
            if (Sprites.TryGetValue("glow", out s)) return s;
            const int size = 128;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            Sprites["glow"] = s;
            return s;
        }

        public static Sprite Circle()
        {
            return Ring(0f);
        }

        /// <summary>Anillo; grosor en fracción del radio (0 = círculo lleno).</summary>
        public static Sprite Ring(float thickness)
        {
            string key = "ring" + thickness;
            Sprite s;
            if (Sprites.TryGetValue(key, out s)) return s;
            const int size = 256;
            var tex = NewTexture(size);
            var px = new Color32[size * size];
            float r = size / 2f - 2f;
            float inner = thickness <= 0f ? -1f : r * (1f - thickness);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    if (inner > 0f) a *= Mathf.Clamp01(d - inner + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            Sprites[key] = s;
            return s;
        }

        /// <summary>Degradado vertical (abajo -> arriba) para el fondo.</summary>
        public static Sprite VerticalGradient(Color bottom, Color top)
        {
            var tex = new Texture2D(2, 256, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < 256; y++)
            {
                Color c = Color.Lerp(bottom, top, y / 255f);
                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 2, 256), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Texture2D NewTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        // --- Construcción ------------------------------------------------------------------------

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Estira el rectángulo entre anclas (0-1) con márgenes en píxeles de diseño.</summary>
        public static RectTransform Stretch(RectTransform rt, float xMin = 0f, float yMin = 0f, float xMax = 1f, float yMax = 1f,
            float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = new Vector2(xMin, yMin);
            rt.anchorMax = new Vector2(xMax, yMax);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Coloca un rectángulo de tamaño fijo con su centro en un ancla.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null)
        {
            RectTransform rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border.sqrMagnitude > 0f ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            }
            return img;
        }

        /// <summary>
        /// Panel redondeado con profundidad: sombra de ambiente (ancha y tenue) y sombra directa
        /// (más cerca y marcada), el cuerpo y un filo de luz por arriba. Devuelve el cuerpo; su
        /// padre es el soporte, que lleva un <see cref="CardDepth"/> si hay sombra.
        /// </summary>
        public static Image Card(Transform parent, string name, Color color, int radius = 36, bool shadow = true)
        {
            RectTransform holder = NewRect(name, parent);
            RectTransform ambient = null;
            RectTransform key = null;
            if (shadow)
            {
                ambient = Image(holder, "Sombra", Palette.ShadowAmbient, SoftShadow()).rectTransform;
                Stretch(ambient);
                key = Image(holder, "Sombra directa", Palette.ShadowKey, KeyShadow()).rectTransform;
                Stretch(key);
            }
            Image body = Image(holder, "Fondo", color, Rounded(radius));
            Stretch(body.rectTransform);
            Image edge = Image(body.transform, "Filo", Palette.Edge, RoundedEdge(radius));
            Stretch(edge.rectTransform);
            if (shadow) holder.gameObject.AddComponent<CardDepth>().Init(body.rectTransform, ambient, key);
            return body;
        }

        /// <summary>Superficie "de cristal": el color de superficie con algo de transparencia.</summary>
        public static Color Glass(Color surface)
        {
            return Palette.WithAlpha(surface, surface.a * Palette.Glass);
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter,
            FontStyle style = FontStyle.Normal)
        {
            Weight weight = WeightFor(style, size);
            Text t = Label(parent, text, size, color, anchor, weight);
            // Sin Geist se mantiene la negrita de la fuente integrada.
            if (!HasFont(weight)) t.fontStyle = style;
            return t;
        }

        /// <summary>Texto con un peso concreto de Geist.</summary>
        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor, Weight weight)
        {
            RectTransform rt = NewRect("Texto", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = FontOf(weight);
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.05f;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        /// <summary>Botón que se activa dejando el cursor encima (anillo de permanencia).</summary>
        public static DwellButton Button(Transform parent, string text, Color color, System.Action onActivate, int fontSize = Palette.Body)
        {
            Image card = Card(parent, "Boton", color, 40);
            RectTransform holder = (RectTransform)card.transform.parent;
            Text label = Label(card.transform, text, fontSize, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform, 0, 0, 1, 1, 24, 8, 24, 8);
            var b = holder.gameObject.AddComponent<DwellButton>();
            b.Init(card, label, onActivate);
            return b;
        }

        /// <summary>Puntos que representan dedos (para enseñar cuántos hay que mostrar).</summary>
        public static RectTransform FingerDots(Transform parent, int count, Color color, float dot = 26f)
        {
            RectTransform row = NewRect("Dedos", parent);
            float total = count * dot + (count - 1) * dot * 0.6f;
            for (int i = 0; i < count; i++)
            {
                Image d = Image(row, "Dedo", color, Circle());
                Place(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-total / 2f + dot / 2f + i * dot * 1.6f, 0f), new Vector2(dot, dot * 1.6f));
            }
            return row;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }
    }
}
