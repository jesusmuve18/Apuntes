using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Elegir un número enseñando dedos: hay que mantenerlo un momento (el anillo del cursor se
    /// llena). Tras confirmar, hay que cambiar de número (o quitar la mano) para repetirlo.
    /// </summary>
    public class FingerPicker
    {
        public readonly int Min;
        public readonly int Max;
        public int Current { get; private set; }
        public float Progress { get; private set; }

        private int candidate = -1;
        private int pending = -1;
        private float pendingTime;
        private float hold;
        private int lastConfirmed = -1;
        private bool needsChange;

        public FingerPicker(int min, int max)
        {
            Min = min;
            Max = max;
        }

        public bool IsValid(int n)
        {
            return n >= Min && n <= Max;
        }

        /// <summary>Devuelve el número confirmado en este fotograma, o -1.</summary>
        public int Update(HandInput hand)
        {
            float dt = Time.unscaledDeltaTime;
            if (!hand.Present)
            {
                candidate = -1;
                hold = 0f;
                Progress = 0f;
                needsChange = false;
                Current = -1;
                return -1;
            }

            int n = hand.Fingers;
            // El sensor a veces parpadea un dedo: un cambio solo cuenta si dura un poco.
            if (n != candidate)
            {
                if (n == pending)
                {
                    pendingTime += dt;
                }
                else
                {
                    pending = n;
                    pendingTime = 0f;
                }
                if (pendingTime > 0.2f || candidate < 0)
                {
                    candidate = n;
                    hold = 0f;
                }
            }
            Current = candidate;

            if (needsChange)
            {
                if (candidate != lastConfirmed) needsChange = false;
                else
                {
                    Progress = 0f;
                    return -1;
                }
            }
            if (!IsValid(candidate))
            {
                Progress = 0f;
                return -1;
            }
            hold += dt;
            Progress = Mathf.Clamp01(hold / TotemConfig.FingerHoldSeconds);
            if (HandCursor.I != null) HandCursor.I.ExternalProgress = Progress;
            if (hold < TotemConfig.FingerHoldSeconds) return -1;
            hold = 0f;
            Progress = 0f;
            needsChange = true;
            lastConfirmed = candidate;
            if (HandCursor.I != null) HandCursor.I.Pulse();
            return candidate;
        }
    }

    /// <summary>Pulgar arriba (+1) o abajo (-1) mantenido un momento.</summary>
    public class ThumbPicker
    {
        private int candidate;
        private float hold;
        public float Progress { get; private set; }
        public int Current { get { return candidate; } }

        public int Update(HandInput hand)
        {
            int t = hand.Present ? hand.Thumb : 0;
            if (t != candidate)
            {
                candidate = t;
                hold = 0f;
            }
            if (candidate == 0)
            {
                Progress = 0f;
                return 0;
            }
            hold += Time.unscaledDeltaTime;
            Progress = Mathf.Clamp01(hold / TotemConfig.ThumbHoldSeconds);
            if (HandCursor.I != null)
            {
                HandCursor.I.ExternalProgress = Progress;
                HandCursor.I.ExternalColor = candidate > 0 ? Palette.Success : Palette.Danger;
            }
            if (hold < TotemConfig.ThumbHoldSeconds) return 0;
            hold = -10f; // no repetir hasta cambiar
            return candidate;
        }
    }

    /// <summary>
    /// Tarjetas en fila: deslizar la mano rápido pasa una; con el puño cerrado se arrastran despacio
    /// y al abrir la mano se quedan en la más cercana. La del centro se elige dejando el cursor encima.
    /// </summary>
    public class CardCarousel : MonoBehaviour
    {
        public float Spacing = 780f;
        public Action<int> OnChanged;

        private readonly List<RectTransform> cards = new List<RectTransform>();
        private readonly List<CanvasGroup> groups = new List<CanvasGroup>();
        private readonly List<Image> dots = new List<Image>();
        private RectTransform dotRow;
        private float pos;
        private float target;
        private bool dragging;
        private float velocity;
        private int lastIndex = -1;

        public int Index { get { return Mathf.Clamp(Mathf.RoundToInt(target), 0, Mathf.Max(0, cards.Count - 1)); } }
        public int Count { get { return cards.Count; } }

        public static CardCarousel Create(Transform parent, string name)
        {
            RectTransform rt = UiKit.NewRect(name, parent);
            var c = rt.gameObject.AddComponent<CardCarousel>();
            c.dotRow = UiKit.NewRect("Indicador", rt);
            UiKit.Place(c.dotRow, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(600f, 30f));
            return c;
        }

        /// <summary>Crea una tarjeta vacía (el contenido lo pone la pantalla) de este tamaño.</summary>
        public RectTransform AddCard(Vector2 size)
        {
            RectTransform card = UiKit.NewRect("Tarjeta" + cards.Count, transform);
            UiKit.Place(card, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), size);
            groups.Add(card.gameObject.AddComponent<CanvasGroup>());
            cards.Add(card);
            Image d = UiKit.Image(dotRow, "Punto", Color.white, UiKit.Rounded(7));
            dots.Add(d);
            LayoutDots();
            dotRow.SetAsLastSibling();
            return card;
        }

        public void Jump(int index)
        {
            target = Mathf.Clamp(index, 0, Mathf.Max(0, cards.Count - 1));
            pos = target;
        }

        private void LayoutDots()
        {
            for (int i = 0; i < dots.Count; i++)
                UiKit.Place(dots[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(DotX(i), 0f), new Vector2(18f, 18f));
        }

        private float DotX(int i)
        {
            return (i - (dots.Count - 1) / 2f) * 44f;
        }

        private void Update()
        {
            HandInput hand = HandInput.I;
            float dt = Time.unscaledDeltaTime;
            int last = Mathf.Max(0, cards.Count - 1);
            if (hand != null && hand.Present && hand.Fist && cards.Count > 1)
            {
                // Arrastre lento con el puño: la tarjeta sigue a la mano.
                float frameWidth = TotemConfig.ReferenceResolution.x;
                pos -= hand.FistDragDelta * frameWidth / Spacing * 1.4f;
                pos = Mathf.Clamp(pos, -0.3f, last + 0.3f);
                dragging = true;
            }
            else
            {
                if (dragging)
                {
                    target = Mathf.Clamp(Mathf.Round(pos), 0, last);
                    dragging = false;
                }
                // Muelle amortiguado: arranca con decisión y se posa sin rebotar.
                pos = Mathf.SmoothDamp(pos, target, ref velocity, 0.22f, Mathf.Infinity, dt);
            }
            if (dragging) velocity = 0f;

            for (int i = 0; i < cards.Count; i++)
            {
                float offset = i - pos;
                float a = Mathf.Min(Mathf.Abs(offset), 2f);
                // Las de los lados se quedan "detrás": más pequeñas, algo más bajas y más tenues.
                cards[i].anchoredPosition = new Vector2(offset * Spacing, 30f - 26f * a);
                float s = 1f - 0.12f * a;
                cards[i].localScale = new Vector3(s, s, 1f);
                groups[i].alpha = 1f - 0.55f * a;
                bool centered = !dragging && Mathf.Abs(i - target) < 0.01f && Mathf.Abs(offset) < 0.08f;
                foreach (DwellButton b in cards[i].GetComponentsInChildren<DwellButton>(true)) b.Interactable = centered;
            }
            // Indicador: la página actual se alarga en una pastilla.
            for (int i = 0; i < dots.Count; i++)
            {
                float on = Mathf.Clamp01(1f - Mathf.Abs(i - pos));
                dots[i].color = Color.Lerp(new Color(1f, 1f, 1f, 0.22f), Palette.Accent, on);
                dots[i].rectTransform.sizeDelta = new Vector2(Mathf.Lerp(18f, 52f, Ease.InOutSine(on)), 18f);
                dots[i].rectTransform.anchoredPosition = new Vector2(DotX(i), 0f);
            }

            if (Index != lastIndex)
            {
                lastIndex = Index;
                if (OnChanged != null) OnChanged(Index);
            }
        }
    }
}
