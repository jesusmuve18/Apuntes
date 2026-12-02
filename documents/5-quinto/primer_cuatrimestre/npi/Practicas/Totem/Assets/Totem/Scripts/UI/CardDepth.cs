using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Profundidad de una tarjeta de <see cref="UiKit.Card"/>: dos sombras (ambiente ancha y
    /// directa más marcada), elevación al pasar por encima y un leve paralaje hacia la mano.
    ///
    /// El lienzo es de superposición (proyección ortográfica), así que girar la tarjeta en X/Y no
    /// se vería en perspectiva, solo más estrecha. En su lugar la tarjeta se desplaza unos
    /// píxeles hacia el cursor y la sombra hacia el lado contrario, como si la mano fuera la luz:
    /// eso sí se lee como relieve.
    /// </summary>
    public class CardDepth : MonoBehaviour
    {
        public static readonly List<CardDepth> All = new List<CardDepth>();

        /// <summary>Elevación pedida (0 = apoyada, 1 = levantada). La pone, p. ej., <see cref="DwellButton"/>.</summary>
        public float Lift { get; set; }

        /// <summary>Entrada de la tarjeta (0 = oculta abajo, 1 = en su sitio). Ver <see cref="Entrance"/>.</summary>
        public float Enter = 1f;

        /// <summary>Intensidad del paralaje con la mano (0 = nada).</summary>
        public float Parallax = 1f;

        private RectTransform body;
        private RectTransform ambient;
        private RectTransform key;
        private Image keyImage;
        private CanvasGroup group;
        private float lift;
        private Vector2 lean;

        private static readonly Vector4 AmbientInset = new Vector4(-30f, -46f, -30f, -18f); // izq, abajo, der, arriba
        private static readonly Vector4 KeyInset = new Vector4(-8f, -18f, -8f, 2f);

        public RectTransform Body { get { return body; } }

        public void Init(RectTransform body, RectTransform ambient, RectTransform key)
        {
            this.body = body;
            this.ambient = ambient;
            this.key = key;
            keyImage = key != null ? key.GetComponent<Image>() : null;
            Apply();
        }

        private void OnEnable()
        {
            All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            lift = Mathf.MoveTowards(lift, Mathf.Clamp01(Lift), dt * 5f);

            // Paralaje: solo cerca de la mano y suavizado, para que no "nade" con el temblor del sensor.
            Vector2 wanted = Vector2.zero;
            HandInput hand = HandInput.I;
            if (Parallax > 0f && hand != null && hand.Present && body != null)
            {
                RectTransform rt = (RectTransform)transform;
                Vector2 local;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, hand.CursorPixels, null, out local))
                {
                    Rect r = rt.rect;
                    float hx = Mathf.Max(1f, r.width * 0.5f);
                    float hy = Mathf.Max(1f, r.height * 0.5f);
                    Vector2 n = new Vector2(Mathf.Clamp((local.x - r.center.x) / hx, -1.5f, 1.5f),
                        Mathf.Clamp((local.y - r.center.y) / hy, -1.5f, 1.5f));
                    // Se apaga al alejarse de la tarjeta.
                    float reach = Mathf.Clamp01(1.8f - Mathf.Max(Mathf.Abs(n.x), Mathf.Abs(n.y)));
                    wanted = new Vector2(Mathf.Clamp(n.x, -1f, 1f), Mathf.Clamp(n.y, -1f, 1f)) * reach * Parallax;
                }
            }
            lean = Vector2.Lerp(lean, wanted, 1f - Mathf.Exp(-8f * dt));
            Apply();
        }

        private void Apply()
        {
            float e = Mathf.Clamp01(Enter);
            float rise = 6f * lift;
            Vector2 move = lean * (4f + 4f * lift) + new Vector2(0f, rise - 48f * (1f - e));
            if (body != null) body.anchoredPosition = move;

            // La sombra directa se aleja de la mano y crece al levantarse.
            Vector2 cast = move - lean * (8f + 6f * lift) - new Vector2(0f, 6f * lift);
            if (key != null)
            {
                SetInsets(key, KeyInset, 1f + 0.9f * lift);
                key.anchoredPosition = cast;
                if (keyImage != null) keyImage.color = Palette.WithAlpha(Palette.ShadowKey, Palette.ShadowKey.a * (1f - 0.25f * lift));
            }
            if (ambient != null)
            {
                SetInsets(ambient, AmbientInset, 1f + 0.5f * lift);
                ambient.anchoredPosition = move * 0.5f - lean * 6f;
            }

            if (e < 1f && group == null) group = Tween.GroupOf(this);
            if (group != null) group.alpha = e;
        }

        private static void SetInsets(RectTransform rt, Vector4 inset, float grow)
        {
            rt.offsetMin = new Vector2(inset.x * grow, inset.y * grow);
            rt.offsetMax = new Vector2(-inset.z * grow, -inset.w * grow);
        }

        /// <summary>
        /// Entrada escalonada de las tarjetas que cuelgan de <paramref name="root"/>: de arriba
        /// abajo y de izquierda a derecha, cada una un poco después de la anterior.
        /// </summary>
        public static void Entrance(Transform root, float startDelay = 0.04f, float step = 0.055f)
        {
            if (root == null) return;
            CardDepth[] cards = root.GetComponentsInChildren<CardDepth>(true);
            var list = new List<CardDepth>(cards);
            list.Sort((a, b) =>
            {
                Vector3 pa = a.transform.position;
                Vector3 pb = b.transform.position;
                if (Mathf.Abs(pa.y - pb.y) > 20f) return pb.y.CompareTo(pa.y);
                return pa.x.CompareTo(pb.x);
            });
            for (int i = 0; i < list.Count; i++)
            {
                CardDepth c = list[i];
                // Las que están dentro de otra tarjeta entran con su madre (no se escalonan dos veces).
                if (c.transform.parent != null && c.transform.parent.GetComponentInParent<CardDepth>() != null) continue;
                float delay = startDelay + Mathf.Min(i * step, 0.45f);
                Tween.Kill(c);
                Tween.Run(c, 0.55f, Ease.OutQuint, e => c.Enter = e, delay);
            }
        }
    }
}
