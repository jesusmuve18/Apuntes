using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Ruleta de símbolos (letras o números) colocados en círculo. Se elige uno dejando el cursor
    /// encima un momento, como cualquier botón del tótem, pero con menos espera para escribir
    /// rápido. El centro queda libre (solo una pista): por ahí pasa la mano todo el rato, así que
    /// ahí no se pone ningún botón (borrar va aparte, junto al texto).
    /// </summary>
    public static class SymbolWheel
    {
        public const float SymbolDwell = 0.75f;

        /// <param name="parent">Dónde se dibuja.</param>
        /// <param name="center">Centro de la ruleta, anclado arriba en el centro del padre.</param>
        /// <param name="radius">Radio del círculo de símbolos.</param>
        /// <param name="size">Tamaño de cada botón.</param>
        /// <returns>Los botones en el mismo orden que <paramref name="symbols"/> (para apagar los que no valen).</returns>
        public static List<DwellButton> Build(Transform parent, Vector2 center, float radius, float size, int fontSize,
            string[] symbols, Action<string> onPick, string centerText)
        {
            var buttons = new List<DwellButton>();

            // Aro de fondo: marca la ruleta como una sola pieza.
            Image ring = UiKit.Image(parent, "Aro", Palette.WithAlpha(Palette.Surface, 0.6f), UiKit.Ring(0.18f));
            UiKit.Place(ring.rectTransform, new Vector2(0.5f, 1f), center, Vector2.one * (radius * 2f + size * 1.25f));
            ring.raycastTarget = false;

            for (int i = 0; i < symbols.Length; i++)
            {
                string symbol = symbols[i];
                float angle = (float)i / symbols.Length * Mathf.PI * 2f; // empieza arriba y va en el sentido del reloj
                Vector2 pos = center + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                DwellButton b = UiKit.Button(parent, symbol, Palette.SurfaceHigh, () => onPick(symbol), fontSize);
                UiKit.Place(b.Box, new Vector2(0.5f, 1f), pos, Vector2.one * size);
                b.DwellSeconds = SymbolDwell;
                b.DarkWhenDisabled = true;
                buttons.Add(b);
            }

            if (!string.IsNullOrEmpty(centerText))
            {
                Text hint = UiKit.Label(parent, centerText, Palette.Small, Palette.WithAlpha(Palette.TextMuted, 0.7f), TextAnchor.MiddleCenter);
                UiKit.Place(hint.rectTransform, new Vector2(0.5f, 1f), center, new Vector2(radius * 1.2f, 120f));
            }
            return buttons;
        }

        public static string[] Letters()
        {
            return new[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "Ñ",
                "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z" };
        }

        public static string[] Digits()
        {
            return new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        }
    }
}
