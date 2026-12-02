using System;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>Menú principal en tarjetas: se pasan deslizando la mano y se abren con el botón.</summary>
    public class HomeScreen : TotemScreen
    {
        public override string Hint { get { return "Puño cerrado para arrastrar las tarjetas"; } }

        protected override void OnBuild()
        {
            string name = App.User.Guest ? "" : ", " + App.User.Year + "º " + App.User.Group;
            Title("Hola" + name);
            Subtitle("¿Qué necesitas?", 110);

            CardCarousel carousel = CardCarousel.Create(Root, "Menu");
            UiKit.Stretch((RectTransform)carousel.transform, 0, 0, 1, 1, 0, 0, 0, 230);

            AddCard(carousel, "Mi horario", "Mira tus clases de este cuatrimestre y cómo llegar a cada aula.",
                "Abrir horario", Palette.Accent, (p, c) => Icons.Calendar(p, c), App.ShowTimetable);
            AddCard(carousel, "Mapa 3D y rutas", "Elige a dónde vas, mira la ruta en 3D y llévatela al móvil.",
                "Abrir mapa", Palette.AccentWarm, (p, c) => Icons.Layers(p, c), App.ShowDestinations);
            AddCard(carousel, "Pedir ayuda", "Si necesitas a alguien, avisamos a conserjería para que venga a ayudarte.",
                "Avisar ahora", Palette.Danger, (p, c) => Icons.Hand(p, c), App.ShowAssistance);
            AddCard(carousel, "Terminar", "Cierra el puño y baja la mano despacio, o pulsa aquí. Te haremos una pregunta rápida.",
                "Terminar", Palette.TextMuted, (p, c) => Icons.Exit(p, c), App.ShowSurvey);
        }

        private static void AddCard(CardCarousel carousel, string title, string body, string action, Color color,
            Func<Transform, Color, RectTransform> icon, Action onOpen)
        {
            RectTransform card = carousel.AddCard(new Vector2(720f, 1000f));
            Image bg = UiKit.Card(card, "Fondo", Palette.Surface, 56);
            UiKit.Stretch((RectTransform)bg.transform.parent);

            Image stripe = UiKit.Image(bg.transform, "Color", color, UiKit.Rounded(8));
            UiKit.Place(stripe.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(160f, 14f));

            RectTransform ic = icon(bg.transform, color);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 1f);
            ic.anchoredPosition = new Vector2(0f, -230f);

            Text t = UiKit.Label(bg.transform, title, 64, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -450f), new Vector2(640f, 90f));
            Text b = UiKit.Label(bg.transform, body, Palette.Body, Palette.TextMuted, TextAnchor.UpperCenter);
            UiKit.Place(b.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -600f), new Vector2(620f, 200f));

            DwellButton open = UiKit.Button(bg.transform, action, color, onOpen);
            UiKit.Place(open.Box, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(560f, 140f));
            open.TextColor = Palette.BackgroundTop;
        }
    }
}
