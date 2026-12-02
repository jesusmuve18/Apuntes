using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Pantalla de reposo y tutorial: se muestra al arrancar y tras 30 s sin nadie delante.
    /// Enseña en bucle los gestos con una pequeña animación; al acercar la mano empieza la sesión.
    /// </summary>
    public class AttractScreen : TotemScreen
    {
        private static readonly string[] Tips =
        {
            "Mueve la mano sobre el sensor:\nel círculo de la pantalla te sigue.",
            "Deja el círculo quieto sobre un botón\nhasta que se llene el anillo.",
            "Desliza la mano rápido\npara pasar tarjetas.",
            "Con el puño cerrado, mueve la mano despacio\npara arrastrar las tarjetas.",
            "Enseña los dedos y mantenlos\npara elegir un número.",
            "Para salir, cierra el puño\ny baja la mano despacio.",
        };
        private const float TipSeconds = 4.2f;

        private RectTransform stage;
        private Image demoDot;
        private Image demoRing;
        private DemoBox demoButton;
        private DemoBox[] demoCards;
        private Text demoNumber;
        private Image[] demoFingers;
        private Text tipText;
        private Text tipCounter;
        private Text cta;
        private RectTransform hello;
        private Vector2 helloBase;
        private float tipAt;
        private float elapsed;
        private float presentFor;
        private int shownTip = -1;

        private struct DemoBox
        {
            public RectTransform Rect;
            public Image Body;
        }

        public override string Hint { get { return "Acerca la mano al sensor para empezar"; } }
        public override bool AllowsLogout { get { return false; } }
        public override bool UsesIdleTimeout { get { return false; } }

        protected override void OnBuild()
        {
            Text helloText = UiKit.Label(Root, "¡Hola!", 120, Palette.Text, TextAnchor.UpperCenter, FontStyle.Bold);
            hello = UiKit.Stretch(helloText.rectTransform, 0, 1, 1, 1, 0, -170, 0, 20);
            helloBase = hello.anchoredPosition;
            Text sub = UiKit.Label(Root, "Horarios, mapa 3D del edificio y rutas\nque te puedes llevar al móvil.",
                Palette.Body, Palette.TextMuted, TextAnchor.UpperCenter);
            UiKit.Stretch(sub.rectTransform, 0, 1, 1, 1, 0, -320, 0, 190);

            Image card = UiKit.Card(Root, "Tutorial", Palette.Surface, 56);
            RectTransform holder = (RectTransform)card.transform.parent;
            UiKit.Stretch(holder, 0, 0, 1, 1, 0, 250, 0, 380);

            stage = UiKit.NewRect("Escenario", card.transform);
            UiKit.Stretch(stage, 0, 0.36f, 1, 1, 40, 0, 40, 40);
            Image stageBg = stage.gameObject.AddComponent<Image>();
            stageBg.sprite = UiKit.Rounded(40);
            stageBg.type = Image.Type.Sliced;
            stageBg.color = Palette.WithAlpha(Palette.BackgroundTop, 0.55f);
            stageBg.raycastTarget = false;
            // Mask por stencil en vez de RectMask2D para que siga viéndose al girar la pantalla 90°/270°.
            stage.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            demoButton = Box(stage, new Vector2(380f, 140f), Palette.SurfaceHigh, "Mi horario");
            demoCards = new DemoBox[3];
            for (int i = 0; i < 3; i++)
                demoCards[i] = Box(stage, new Vector2(300f, 400f), i == 1 ? Palette.Accent : Palette.SurfaceHigh, (i + 1).ToString());

            demoNumber = UiKit.Label(stage, "", 220, Palette.AccentWarm, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(demoNumber.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(400f, 240f));
            demoFingers = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                demoFingers[i] = UiKit.Image(stage, "Dedo", Palette.Accent, UiKit.Rounded(18));
                UiKit.Place(demoFingers[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - 2) * 70f, -150f), new Vector2(44f, 110f));
            }

            demoRing = UiKit.Image(stage, "Anillo", Palette.Accent, UiKit.Ring(0.16f));
            demoRing.type = Image.Type.Filled;
            demoRing.fillMethod = Image.FillMethod.Radial360;
            demoRing.fillOrigin = (int)Image.Origin360.Top;
            UiKit.Place(demoRing.rectTransform, Vector2.one * 0.5f, Vector2.zero, new Vector2(130f, 130f));
            demoDot = UiKit.Image(stage, "Mano", Palette.Text, UiKit.Circle());
            UiKit.Place(demoDot.rectTransform, Vector2.one * 0.5f, Vector2.zero, new Vector2(46f, 46f));

            tipText = UiKit.Label(card.transform, "", 46, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(tipText.rectTransform, 0, 0.1f, 1, 0.36f, 40, 0, 40, 0);
            tipCounter = UiKit.Label(card.transform, "", Palette.Small, Palette.TextMuted, TextAnchor.MiddleCenter);
            UiKit.Stretch(tipCounter.rectTransform, 0, 0, 1, 0.1f, 40, 20, 40, 0);

            cta = UiKit.Label(Root, "Acerca la mano para empezar", 56, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(cta.rectTransform, 0, 0, 1, 0, 0, 60, 0, -200);
        }

        private static DemoBox Box(Transform parent, Vector2 size, Color color, string text)
        {
            Image body = UiKit.Image(parent, "Caja", color, UiKit.Rounded(30));
            UiKit.Place(body.rectTransform, Vector2.one * 0.5f, Vector2.zero, size);
            Image edge = UiKit.Image(body.transform, "Filo", Palette.Edge, UiKit.RoundedEdge(30));
            UiKit.Stretch(edge.rectTransform);
            Text t = UiKit.Label(body.transform, text, 44, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(t.rectTransform);
            return new DemoBox { Rect = body.rectTransform, Body = body };
        }

        public override void Tick(HandInput hand)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            int tip = (int)(elapsed / TipSeconds) % Tips.Length;
            float t = (elapsed % TipSeconds) / TipSeconds;
            if (tip != shownTip)
            {
                shownTip = tip;
                tipText.text = Tips[tip];
                tipCounter.text = (tip + 1) + " / " + Tips.Length;
                tipAt = elapsed;
            }
            Animate(tip, t);
            AnimateIdle(t);

            // Empieza cuando la mano lleva un momento delante del sensor (no nada más volver aquí,
            // para que quien acaba de salir no abra otra sesión sin querer).
            presentFor = hand.Present && elapsed > 2.5f ? presentFor + dt : 0f;
            if (presentFor > 0.8f) App.ShowLogin();
        }

        /// <summary>
        /// Movimiento de reposo, lento y discreto: el saludo flota, el consejo entra subiendo y se
        /// funde antes de cambiar, y la llamada a la acción "respira".
        /// </summary>
        private void AnimateIdle(float t)
        {
            hello.anchoredPosition = helloBase + new Vector2(0f, 8f * Mathf.Sin(elapsed * 1.6f));
            float fadeIn = Ease.OutCubic(Mathf.Clamp01((elapsed - tipAt) / 0.5f));
            float fadeOut = Mathf.Clamp01((1f - t) * TipSeconds / 0.3f);
            tipText.color = Palette.WithAlpha(Palette.Text, Mathf.Min(fadeIn, fadeOut));
            tipText.rectTransform.anchoredPosition = new Vector2(0f, -18f * (1f - fadeIn));
            float breath = 0.5f + 0.5f * Mathf.Sin(elapsed * 2.2f);
            cta.color = Palette.WithAlpha(Palette.Accent, 0.7f + 0.3f * breath);
            float s = 1f + 0.015f * breath;
            cta.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        private void Animate(int tip, float t)
        {
            bool showButton = tip == 1;
            bool showCards = tip == 2 || tip == 3;
            bool showFingers = tip == 4;
            demoButton.Rect.gameObject.SetActive(showButton);
            foreach (DemoBox c in demoCards) c.Rect.gameObject.SetActive(showCards);
            demoNumber.gameObject.SetActive(showFingers);
            foreach (Image f in demoFingers) f.gameObject.SetActive(showFingers);
            demoRing.fillAmount = 0f;
            demoRing.color = Palette.Accent;
            demoDot.color = Palette.Text;
            demoDot.rectTransform.localScale = Vector3.one;
            Vector2 dot = Vector2.zero;
            float w = 300f;

            switch (tip)
            {
                case 0: // El cursor sigue a la mano (un ocho).
                {
                    float a = t * Mathf.PI * 2f;
                    dot = new Vector2(Mathf.Sin(a) * w, Mathf.Sin(a * 2f) * 120f);
                    break;
                }
                case 1: // Permanencia sobre un botón.
                {
                    Vector2 target = Vector2.zero;
                    Vector2 start = new Vector2(-w, -160f);
                    float move = Mathf.Clamp01(t / 0.25f);
                    dot = Vector2.Lerp(start, target, Smooth(move));
                    demoRing.fillAmount = Mathf.Clamp01((t - 0.25f) / 0.45f);
                    bool pressed = t > 0.7f;
                    demoButton.Body.color = pressed ? Palette.Accent : Palette.SurfaceHigh;
                    demoButton.Rect.localScale = Vector3.one * (pressed ? 1.05f : 1f);
                    break;
                }
                case 2: // Deslizar rápido.
                {
                    float swipe = Smooth(Mathf.Clamp01((t - 0.35f) / 0.15f));
                    for (int i = 0; i < 3; i++)
                        demoCards[i].Rect.anchoredPosition = new Vector2((i - 1) * 340f - swipe * 340f, 0f);
                    dot = new Vector2(Mathf.Lerp(w, -w, swipe), -190f);
                    break;
                }
                case 3: // Arrastrar despacio con el puño.
                {
                    float drag = Smooth(Mathf.Clamp01((t - 0.15f) / 0.7f));
                    for (int i = 0; i < 3; i++)
                        demoCards[i].Rect.anchoredPosition = new Vector2((i - 1) * 340f - drag * 340f, 0f);
                    dot = new Vector2(Mathf.Lerp(w * 0.6f, -w * 0.6f, drag), -190f);
                    demoDot.color = Palette.AccentWarm;
                    demoDot.rectTransform.localScale = Vector3.one * 0.65f;
                    break;
                }
                case 4: // Dedos.
                {
                    int n = 1 + (int)(t * 3.999f);
                    demoNumber.text = n.ToString();
                    for (int i = 0; i < 5; i++)
                        demoFingers[i].color = i < n ? Palette.Accent : Palette.WithAlpha(Color.white, 0.15f);
                    dot = new Vector2(250f, 20f);
                    demoRing.fillAmount = (t * 4f) % 1f;
                    demoRing.color = Palette.AccentWarm;
                    break;
                }
                case 5: // Salir: puño y bajar.
                {
                    float drop = Smooth(Mathf.Clamp01((t - 0.1f) / 0.75f));
                    dot = new Vector2(0f, Mathf.Lerp(200f, -220f, drop));
                    demoDot.color = Palette.AccentWarm;
                    demoDot.rectTransform.localScale = Vector3.one * 0.65f;
                    demoRing.fillAmount = drop;
                    demoRing.color = Palette.Danger;
                    break;
                }
                default:
                    break;
            }
            demoDot.rectTransform.anchoredPosition = dot;
            demoRing.rectTransform.anchoredPosition = dot;
        }

        private static float Smooth(float x)
        {
            return x * x * (3f - 2f * x);
        }
    }
}
