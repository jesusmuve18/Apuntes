using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>Iconos sencillos dibujados con formas (la fuente integrada no trae emojis).</summary>
    public static class Icons
    {
        /// <summary>Fondo circular del icono, centrado en el padre.</summary>
        private static RectTransform Badge(Transform parent, Color color, float size)
        {
            Image bg = UiKit.Image(parent, "Icono", Palette.WithAlpha(color, 0.18f), UiKit.Circle());
            UiKit.Place(bg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            return bg.rectTransform;
        }

        public static RectTransform Calendar(Transform parent, Color color, float size = 260f)
        {
            RectTransform b = Badge(parent, color, size);
            float w = size * 0.52f;
            Image body = UiKit.Image(b, "Hoja", color, UiKit.Rounded(16));
            UiKit.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -size * 0.03f), new Vector2(w, w * 0.9f));
            Image header = UiKit.Image(b, "Cabecera", Color.white, UiKit.Rounded(10));
            UiKit.Place(header.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, w * 0.27f), new Vector2(w * 0.82f, w * 0.14f));
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    Image cell = UiKit.Image(b, "Dia", Palette.WithAlpha(Color.white, 0.85f), UiKit.Rounded(6));
                    UiKit.Place(cell.rectTransform, new Vector2(0.5f, 0.5f),
                        new Vector2((c - 1) * w * 0.27f, -r * w * 0.24f - w * 0.02f), new Vector2(w * 0.18f, w * 0.16f));
                }
            }
            return b;
        }

        /// <summary>Plantas apiladas en perspectiva (el mapa 3D).</summary>
        public static RectTransform Layers(Transform parent, Color color, float size = 260f)
        {
            RectTransform b = Badge(parent, color, size);
            for (int i = 0; i < 3; i++)
            {
                RectTransform holder = UiKit.NewRect("Planta" + i, b);
                UiKit.Place(holder, new Vector2(0.5f, 0.5f), new Vector2(0f, (1 - i) * size * 0.13f), new Vector2(size, size));
                holder.localScale = new Vector3(1f, 0.55f, 1f);
                Color c = i == 0 ? color : Palette.WithAlpha(Color.white, 0.55f + 0.2f * i);
                Image layer = UiKit.Image(holder, "Losa", c, UiKit.Rounded(12));
                UiKit.Place(layer.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.4f, size * 0.4f));
                layer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            return b;
        }

        /// <summary>Mano abierta saludando.</summary>
        public static RectTransform Hand(Transform parent, Color color, float size = 260f)
        {
            RectTransform b = Badge(parent, color, size);
            Image palm = UiKit.Image(b, "Palma", color, UiKit.Rounded(30));
            UiKit.Place(palm.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -size * 0.1f), new Vector2(size * 0.32f, size * 0.3f));
            float[] heights = { 0.2f, 0.27f, 0.29f, 0.26f };
            for (int i = 0; i < 4; i++)
            {
                Image f = UiKit.Image(b, "Dedo", color, UiKit.Rounded(20));
                f.rectTransform.pivot = new Vector2(0.5f, 0f);
                f.rectTransform.anchorMin = f.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                f.rectTransform.sizeDelta = new Vector2(size * 0.07f, size * heights[i]);
                f.rectTransform.anchoredPosition = new Vector2((i - 1.5f) * size * 0.08f, size * 0.02f);
            }
            Image thumb = UiKit.Image(b, "Pulgar", color, UiKit.Rounded(20));
            thumb.rectTransform.pivot = new Vector2(0.5f, 0f);
            thumb.rectTransform.anchorMin = thumb.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            thumb.rectTransform.sizeDelta = new Vector2(size * 0.07f, size * 0.18f);
            thumb.rectTransform.anchoredPosition = new Vector2(-size * 0.17f, -size * 0.12f);
            thumb.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 40f);
            return b;
        }

        /// <summary>Flecha saliendo de una puerta.</summary>
        public static RectTransform Exit(Transform parent, Color color, float size = 260f)
        {
            RectTransform b = Badge(parent, color, size);
            Image door = UiKit.Image(b, "Puerta", Palette.WithAlpha(Color.white, 0.85f), UiKit.Rounded(10));
            UiKit.Place(door.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-size * 0.08f, 0f), new Vector2(size * 0.26f, size * 0.42f));
            Image shaft = UiKit.Image(b, "Flecha", color, UiKit.Rounded(8));
            UiKit.Place(shaft.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.08f, 0f), new Vector2(size * 0.3f, size * 0.07f));
            Text head = UiKit.Label(b, "›", Mathf.RoundToInt(size * 0.45f), color, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(head.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.24f, size * 0.03f), new Vector2(size * 0.3f, size * 0.5f));
            return b;
        }

        /// <summary>Pulgar arriba o abajo dibujado con formas.</summary>
        public static RectTransform Thumb(Transform parent, Color color, bool up, float size = 260f)
        {
            RectTransform b = Badge(parent, color, size);
            RectTransform holder = UiKit.NewRect("Pulgar", b);
            UiKit.Place(holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            if (!up) holder.localRotation = Quaternion.Euler(0f, 0f, 180f);
            Image fist = UiKit.Image(holder, "Puño", color, UiKit.Rounded(24));
            UiKit.Place(fist.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.03f, -size * 0.08f), new Vector2(size * 0.3f, size * 0.28f));
            Image thumb = UiKit.Image(holder, "Dedo", color, UiKit.Rounded(20));
            UiKit.Place(thumb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-size * 0.05f, size * 0.14f), new Vector2(size * 0.1f, size * 0.26f));
            for (int i = 0; i < 3; i++)
            {
                Image line = UiKit.Image(holder, "Pliegue", Palette.WithAlpha(Color.black, 0.18f), UiKit.Rounded(4));
                UiKit.Place(line.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.08f, -size * (0.01f + i * 0.07f)), new Vector2(size * 0.16f, size * 0.015f));
            }
            return b;
        }
    }
}
