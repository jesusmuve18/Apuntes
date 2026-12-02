using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// La mano siempre visible: un cursor con un anillo que se llena al dejarlo quieto sobre un
    /// botón (o mientras se mantienen los dedos o el pulgar). Encima, cinco puntos que se encienden
    /// según los dedos estirados que ve el sensor.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class HandCursor : MonoBehaviour
    {
        public static HandCursor I { get; private set; }

        /// <summary>Progreso externo (0-1) de este fotograma: dedos, pulgar… Se borra cada fotograma.</summary>
        public float ExternalProgress { get; set; }
        public Color ExternalColor { get; set; }

        /// <summary>Desactiva los botones (por ejemplo mientras hay una ventana encima).</summary>
        public bool DwellEnabled = true;

        private RectTransform root;
        private CanvasGroup group;
        private Image halo;
        private Image ring;
        private Image fill;
        private Image dot;
        private Image[] fingerDots;
        private DwellButton current;
        private float dwell;
        private bool waitExit;
        private float pulse;
        private float fist;
        private float over;
        private Image shadow;
        private Image ripple;

        /// <summary>Lo que lleva llenado el anillo sobre este botón (0 si el cursor no está encima).</summary>
        public float DwellProgressOn(DwellButton button)
        {
            return button != null && button == current && !waitExit ? dwell : 0f;
        }

        public static HandCursor Create(RectTransform parent)
        {
            RectTransform root = UiKit.NewRect("Cursor", parent);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.zero;
            root.sizeDelta = new Vector2(150f, 150f);
            var c = root.gameObject.AddComponent<HandCursor>();
            c.root = root;
            c.Build();
            return c;
        }

        private void Awake()
        {
            I = this;
        }

        private void Build()
        {
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            // Sombra difusa bajo el cursor: lo separa del contenido, como si flotara encima.
            shadow = UiKit.Image(root, "Sombra", new Color(0f, 0f, 0f, 0.35f), UiKit.Glow());
            UiKit.Place(shadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(190f, 190f));
            halo = UiKit.Image(root, "Halo", new Color(1f, 1f, 1f, 0.10f), UiKit.Glow());
            UiKit.Stretch(halo.rectTransform, 0, 0, 1, 1, -40, -40, -40, -40);
            ripple = UiKit.Image(root, "Onda", Palette.WithAlpha(Palette.Accent, 0f), UiKit.Ring(0.06f));
            UiKit.Stretch(ripple.rectTransform);
            ring = UiKit.Image(root, "Anillo", new Color(1f, 1f, 1f, 0.30f), UiKit.Ring(0.13f));
            UiKit.Stretch(ring.rectTransform);
            fill = UiKit.Image(root, "Progreso", Palette.Accent, UiKit.Ring(0.13f));
            UiKit.Stretch(fill.rectTransform);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            fill.fillAmount = 0f;
            dot = UiKit.Image(root, "Punto", Palette.Text, UiKit.Circle());
            UiKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));

            fingerDots = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                // Arco por encima del cursor, del pulgar (izquierda) al meñique.
                float angle = Mathf.Lerp(150f, 30f, i / 4f) * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 108f;
                fingerDots[i] = UiKit.Image(root, "Dedo" + i, Color.white, UiKit.Circle());
                UiKit.Place(fingerDots[i].rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(20f, 20f));
            }
        }

        private void Update()
        {
            HandInput hand = HandInput.I;
            if (hand == null) return;
            float dt = Time.unscaledDeltaTime;

            group.alpha = Mathf.MoveTowards(group.alpha, hand.Present ? 1f : 0f, dt * 4f);
            RectTransform frame = (RectTransform)root.parent;
            Vector2 size = frame.rect.size;
            root.anchoredPosition = new Vector2(hand.Screen.x * size.x, hand.Screen.y * size.y);

            UpdateDwell(hand, dt);

            float progress = dwell;
            Color fillColor = Palette.Accent;
            if (ExternalProgress > progress)
            {
                progress = ExternalProgress;
                fillColor = ExternalColor.a > 0f ? ExternalColor : Palette.AccentWarm;
            }
            if (hand.LogoutProgress > 0.05f)
            {
                progress = hand.LogoutProgress;
                fillColor = Palette.Danger;
            }
            fill.fillAmount = progress;
            fill.color = fillColor;
            ExternalProgress = 0f;
            ExternalColor = new Color(0, 0, 0, 0);

            pulse = Mathf.MoveTowards(pulse, 0f, dt * 2.5f);
            fist = Mathf.MoveTowards(fist, hand.Fist ? 1f : 0f, dt * 8f);
            over = Mathf.MoveTowards(over, current != null ? 1f : 0f, dt * 6f);
            float dotScale = Mathf.Lerp(1f, 0.62f, Ease.OutCubic(fist));
            dot.rectTransform.localScale = Vector3.one * (dotScale + pulse * 0.45f);
            dot.color = Color.Lerp(Palette.Text, Palette.AccentWarm, fist);
            halo.color = Color.Lerp(new Color(1f, 1f, 1f, 0.08f), Palette.WithAlpha(Palette.Accent, 0.22f), over);
            halo.rectTransform.localScale = Vector3.one * (1f + 0.12f * over);
            // Sobre un botón el cursor "se acerca" a él: la sombra se recoge.
            shadow.rectTransform.localScale = Vector3.one * (1f - 0.15f * over);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -10f + 4f * over);
            // Al confirmar, una onda sale del cursor y se desvanece.
            float k = 1f - pulse;
            ripple.rectTransform.localScale = Vector3.one * (1f + 0.9f * Ease.OutCubic(k));
            ripple.color = Palette.WithAlpha(Palette.Accent, 0.6f * pulse);

            for (int i = 0; i < 5; i++)
            {
                bool on = hand.Present && i < hand.Fingers;
                fingerDots[i].color = on ? Palette.Accent : new Color(1f, 1f, 1f, 0.18f);
            }
        }

        private void UpdateDwell(HandInput hand, float dt)
        {
            DwellButton hovered = null;
            if (hand.Present && DwellEnabled && !hand.Fist) hovered = DwellButton.At(hand.CursorPixels);
            if (hovered != current)
            {
                if (current != null) current.Hovered = false;
                current = hovered;
                dwell = 0f;
                waitExit = false;
                if (current != null) current.Hovered = true;
            }
            if (current == null || waitExit)
            {
                dwell = 0f;
                return;
            }
            dwell += dt / Mathf.Max(0.2f, current.DwellSeconds);
            if (dwell >= 1f)
            {
                dwell = 0f;
                waitExit = true; // Hay que salir del botón para volver a pulsarlo.
                pulse = 1f;
                DwellButton pressed = current;
                pressed.Activate();
            }
        }

        /// <summary>Olvida el botón actual (al cambiar de pantalla).</summary>
        public void ResetDwell()
        {
            if (current != null) current.Hovered = false;
            current = null;
            dwell = 0f;
            waitExit = false;
        }

        public void Pulse()
        {
            pulse = 1f;
        }
    }
}
