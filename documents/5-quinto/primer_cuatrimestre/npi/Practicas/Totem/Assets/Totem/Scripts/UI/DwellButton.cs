using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Botón que se pulsa dejando el cursor de la mano encima un momento. El anillo del cursor
    /// se va llenando (lo dibuja <see cref="HandCursor"/>).
    /// </summary>
    public class DwellButton : MonoBehaviour
    {
        public static readonly List<DwellButton> All = new List<DwellButton>();

        /// <summary>Si hay una ventana encima, solo valen los botones que cuelgan de ella.</summary>
        public static Transform ModalRoot;

        public bool Interactable = true;
        /// <summary>Si no se puede pulsar, se ve casi apagado (para las opciones que no llevan a nada).</summary>
        public bool DarkWhenDisabled;
        public float DwellSeconds = TotemConfig.DwellSeconds;
        public Color TextColor = Palette.Text;

        private Image body;
        private Image glow;
        private Text label;
        private Action onActivate;
        private Color baseColor;
        private float hover;
        private float flash;
        private CardDepth depth;

        public Text Label { get { return label; } }
        public RectTransform Box { get { return (RectTransform)transform; } }
        public bool Hovered { get; set; }

        /// <summary>Resaltado pedido por la pantalla en este fotograma (por ejemplo, por los dedos).</summary>
        public bool Highlighted { get; set; }

        public void Init(Image body, Text label, Action onActivate)
        {
            this.body = body;
            this.label = label;
            this.onActivate = onActivate;
            baseColor = body.color;
            depth = GetComponent<CardDepth>();
            // Anillo de foco fino alrededor del botón: cuelga del cuerpo para moverse con él.
            glow = UiKit.Image(body.transform, "Brillo", Palette.WithAlpha(Palette.Accent, 0f), UiKit.RoundedEdge(48, 4f, false));
            UiKit.Stretch(glow.rectTransform, 0, 0, 1, 1, -9, -9, -9, -9);
        }

        public void SetColor(Color c)
        {
            baseColor = c;
            if (body != null) body.color = c;
        }

        public void SetText(string text)
        {
            if (label != null) label.text = text;
        }

        public void Activate()
        {
            flash = 1f;
            if (onActivate != null) onActivate();
        }

        private void OnEnable()
        {
            All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            Hovered = false;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            hover = Mathf.MoveTowards(hover, (Hovered || Highlighted) && Interactable ? 1f : 0f, dt * 6f);
            Highlighted = false;
            flash = Mathf.MoveTowards(flash, 0f, dt * 2.5f);
            // Al pasar por encima se levanta; mientras se llena el anillo se va "hundiendo" un poco,
            // como un botón físico que se aprieta, y al activarse da un pequeño destello.
            float press = HandCursor.I != null ? HandCursor.I.DwellProgressOn(this) : 0f;
            float h = Ease.OutCubic(hover);
            float s = 1f + 0.035f * h - 0.025f * press * h + 0.04f * flash;
            transform.localScale = new Vector3(s, s, 1f);
            if (depth != null) depth.Lift = h * (1f - 0.7f * press);
            if (glow != null) glow.color = Palette.WithAlpha(Palette.Accent, 0.75f * h + 0.25f * flash);
            if (body != null)
            {
                Color c = Interactable ? baseColor
                    : DarkWhenDisabled ? Palette.WithAlpha(Color.Lerp(baseColor, Palette.BackgroundBottom, 0.7f), 0.55f)
                    : Color.Lerp(baseColor, Palette.Surface, 0.6f);
                body.color = Color.Lerp(c, Color.white, 0.07f * h + 0.22f * flash);
            }
            if (label != null)
                label.color = Interactable ? TextColor
                    : DarkWhenDisabled ? Palette.WithAlpha(Palette.TextMuted, 0.3f)
                    : Color.Lerp(TextColor, Palette.TextMuted, 0.6f);
        }

        /// <summary>El botón activo más pequeño que contiene el punto (el más concreto).</summary>
        public static DwellButton At(Vector2 screenPoint)
        {
            DwellButton best = null;
            float bestArea = float.MaxValue;
            foreach (DwellButton b in All)
            {
                if (!b.Interactable || !b.isActiveAndEnabled) continue;
                if (ModalRoot != null && !b.transform.IsChildOf(ModalRoot)) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(b.Box, screenPoint, null)) continue;
                Rect r = b.Box.rect;
                float area = r.width * r.height;
                if (area < bestArea)
                {
                    best = b;
                    bestArea = area;
                }
            }
            return best;
        }
    }
}
