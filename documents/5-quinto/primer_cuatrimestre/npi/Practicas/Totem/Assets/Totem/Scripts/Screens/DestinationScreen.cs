using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// «¿A dónde quieres ir?» antes del mapa. Se escribe con una ruleta de letras (y salen los
    /// destinos que coinciden) o se elige una categoría: Aulas (ruleta de números: planta y
    /// número), Lugares de interés, Cafetería o Comedor. Al elegir, se abre el mapa con la ruta.
    /// </summary>
    public class DestinationScreen : TotemScreen
    {
        private enum Step { Search, Places, Classroom }

        /// <summary>Por dónde empieza la pantalla (para abrirla directamente en una categoría).</summary>
        public enum StartAt { Search, Places, Classroom }

        private readonly StartAt start;
        private Step step = Step.Search;
        private RectTransform stepRoot;
        private string typed = "";
        private Text typedLabel;
        private RectTransform results;
        private string[] wheelSymbols;
        private List<DwellButton> wheel;

        public override string Hint
        {
            get
            {
                if (step == Step.Classroom) return "Deja el cursor sobre la planta y luego sobre el número del aula";
                if (step == Step.Places) return "Deja el cursor sobre el sitio al que quieres ir";
                return "Escribe con la ruleta de letras  ·  o elige una de las opciones de abajo";
            }
        }

        public DestinationScreen() : this(StartAt.Search) { }

        public DestinationScreen(StartAt start)
        {
            this.start = start;
        }

        protected override void OnBuild()
        {
            BackButton(GoBack);
            ShowStep(start == StartAt.Places ? Step.Places : start == StartAt.Classroom ? Step.Classroom : Step.Search);
        }

        private void GoBack()
        {
            if (step == Step.Search) App.ShowHome();
            else ShowStep(Step.Search);
        }

        private void ShowStep(Step s)
        {
            step = s;
            typed = "";
            wheel = null; // la ruleta se rehace en cada paso
            wheelSymbols = null;
            if (stepRoot != null) Object.Destroy(stepRoot.gameObject);
            stepRoot = UiKit.NewRect("Paso", Root);
            UiKit.Stretch(stepRoot, 0, 0, 1, 1, 0, 0, 0, 130);
            if (HandCursor.I != null) HandCursor.I.ResetDwell();
            switch (s)
            {
                case Step.Search: BuildSearch(); break;
                case Step.Places: BuildPlaces(); break;
                default: BuildClassroom(); break;
            }
            CardDepth.Entrance(stepRoot);
        }

        // ------------------------------------------------------------------ escribir el destino

        private void BuildSearch()
        {
            Heading("¿A dónde quieres ir?");
            typedLabel = Field(DeleteLetter);
            wheelSymbols = SymbolWheel.Letters();
            wheel = SymbolWheel.Build(stepRoot, new Vector2(0f, -590f), 300f, 80f, 38, wheelSymbols,
                AddLetter, "Deja la mano\nsobre una letra");
            results = UiKit.NewRect("Opciones", stepRoot);
            UiKit.Stretch(results, 0, 0, 1, 0, 0, 0, 0, -330);
            RefreshSearch();
        }

        private void AddLetter(string letter)
        {
            if (typed.Length >= 14) return;
            typed += letter;
            RefreshSearch();
        }

        private void DeleteLetter()
        {
            if (typed.Length == 0) return;
            typed = typed.Substring(0, typed.Length - 1);
            RefreshSearch();
        }

        private void RefreshSearch()
        {
            // Solo se pueden marcar las letras que dejan algún sitio por encontrar.
            SetEnabled(s => Destinations.Search(App.Data, typed + s, 1).Count > 0);
            typedLabel.text = typed.Length == 0 ? "<color=#" + ColorUtility.ToHtmlStringRGB(Palette.TextMuted) + ">Escribe con la ruleta…</color>" : typed + "_";
            UiKit.Clear(results);
            if (HandCursor.I != null) HandCursor.I.ResetDwell();

            if (typed.Length == 0)
            {
                // Sin nada escrito: las cuatro categorías.
                Option(0, "Aulas", Palette.Accent, () => ShowStep(Step.Classroom));
                Option(1, "Lugares de interés", Palette.SurfaceHigh, () => ShowStep(Step.Places));
                Option(2, "Cafetería", Palette.AccentWarm, () => Go(Destinations.First(App.Data, Destination.Kinds.Cafeteria)));
                Option(3, "Comedor", Palette.AccentWarm, () => Go(Destinations.First(App.Data, Destination.Kinds.Canteen)));
                return;
            }

            List<Destination> found = Destinations.Search(App.Data, typed, 4);
            if (found.Count == 0)
            {
                Text none = UiKit.Label(results, "No hay ningún sitio que empiece por «" + typed + "».\nBorra alguna letra.",
                    Palette.Body, Palette.TextMuted, TextAnchor.MiddleCenter);
                UiKit.Stretch(none.rectTransform);
                return;
            }
            for (int i = 0; i < found.Count; i++)
            {
                Destination d = found[i];
                Option(i, d.Label, i == 0 ? Palette.Accent : Palette.SurfaceHigh, () => Go(d));
            }
        }

        // ------------------------------------------------------------------ lugares de interés

        private void BuildPlaces()
        {
            Heading("Lugares de interés");
            List<Destination> places = Destinations.Places(App.Data);
            for (int i = 0; i < places.Count; i++)
            {
                Destination d = places[i];
                DwellButton b = UiKit.Button(stepRoot, d.Label, Palette.SurfaceHigh, () => Go(d), Palette.Body);
                UiKit.Place(b.Box, new Vector2(0.5f, 1f),
                    new Vector2((i % 2 == 0 ? -1 : 1) * 240f, -250f - (i / 2) * 190f), new Vector2(450f, 160f));
            }
        }

        // ------------------------------------------------------------------ aulas: ruleta de números

        private void BuildClassroom()
        {
            Heading("¿Qué aula?");
            typedLabel = Field(DeleteDigit);
            wheelSymbols = SymbolWheel.Digits();
            wheel = SymbolWheel.Build(stepRoot, new Vector2(0f, -600f), 290f, 120f, 56, wheelSymbols,
                AddDigit, "Planta y\nnúmero");
            results = UiKit.NewRect("Aulas", stepRoot);
            UiKit.Stretch(results, 0, 0, 1, 0, 0, 0, 0, -330);
            RefreshClassroom();
        }

        private void AddDigit(string digit)
        {
            if (typed.Length == 0)
            {
                // Primero la planta: tiene que haber alguna aula en ella.
                if (Destinations.Classrooms(App.Data).Find(d => d.Room.StartsWith(digit + ".")) == null)
                {
                    App.Toast("No hay aulas en la planta " + digit + ".");
                    return;
                }
                typed = digit + ".";
            }
            else if (typed.Length == 2)
            {
                string room = typed + digit;
                Destination d = Destinations.Classrooms(App.Data).Find(x => x.Room == room);
                if (d == null)
                {
                    App.Toast("No existe el aula " + room + ".");
                    return;
                }
                typed = room;
                RefreshClassroom();
                Go(d);
                return;
            }
            RefreshClassroom();
        }

        private void DeleteDigit()
        {
            typed = ""; // vuelve a elegir la planta
            RefreshClassroom();
        }

        private void RefreshClassroom()
        {
            // Primero solo las plantas con aulas; luego, solo los números que existen en esa planta.
            List<Destination> rooms = Destinations.Classrooms(App.Data);
            if (typed.Length == 0) SetEnabled(s => rooms.Exists(d => d.Room.StartsWith(s + ".")));
            else if (typed.Length == 2) SetEnabled(s => rooms.Exists(d => d.Room == typed + s));
            else SetEnabled(s => false);
            typedLabel.text = "Aula " + (typed.Length == 0 ? "_._" : typed.Length == 2 ? typed + "_" : typed);
            UiKit.Clear(results);
            if (HandCursor.I != null) HandCursor.I.ResetDwell();

            // Atajos: las aulas de la planta elegida (o, al principio, una pista de las plantas).
            if (typed.Length == 0)
            {
                Text tip = UiKit.Label(results, "Primero la planta (0, 1, 2 o 3) y luego el número del aula.",
                    Palette.Body, Palette.TextMuted, TextAnchor.MiddleCenter);
                UiKit.Stretch(tip.rectTransform);
                return;
            }
            List<Destination> floor = Destinations.Classrooms(App.Data).FindAll(d => d.Room.StartsWith(typed));
            for (int i = 0; i < floor.Count && i < 4; i++)
            {
                Destination d = floor[i];
                Option(i, d.Label, Palette.SurfaceHigh, () => Go(d));
            }
        }

        // ------------------------------------------------------------------ piezas comunes

        /// <summary>Enciende en la ruleta los símbolos que llevan a algo y apaga (en oscuro) los demás.</summary>
        private void SetEnabled(System.Predicate<string> valid)
        {
            if (wheel == null || wheelSymbols == null) return;
            for (int i = 0; i < wheel.Count && i < wheelSymbols.Length; i++)
                if (wheel[i] != null) wheel[i].Interactable = valid(wheelSymbols[i]);
        }

        private void Go(Destination d)
        {
            if (d == null) return;
            App.ShowMap(d, App.ShowDestinations);
        }

        private void Heading(string text)
        {
            Text q = UiKit.Label(stepRoot, text, Palette.Title, Palette.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.Stretch(q.rectTransform, 0, 1, 1, 1, 0, -110, 0, 0);
        }

        /// <summary>
        /// Cuadro con lo escrito y, a su derecha, «Borrar»: fuera de la ruleta, para no borrar sin
        /// querer al pasar la mano por el centro. Tiene la espera normal de los botones.
        /// </summary>
        private Text Field(System.Action onDelete)
        {
            Image field = UiKit.Card(stepRoot, "Texto", Palette.Surface, 36);
            UiKit.Place((RectTransform)field.transform.parent, new Vector2(0.5f, 1f), new Vector2(-115f, -175f), new Vector2(670f, 110f));
            Text t = UiKit.Label(field.transform, "", Palette.Heading, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(t.rectTransform, 0, 0, 1, 1, 30, 0, 30, 0);
            DwellButton delete = UiKit.Button(stepRoot, "‹ Borrar", Palette.SurfaceHigh, onDelete, Palette.Small + 4);
            UiKit.Place(delete.Box, new Vector2(0.5f, 1f), new Vector2(345f, -175f), new Vector2(210f, 110f));
            return t;
        }

        /// <summary>Botón de la rejilla 2×2 de abajo.</summary>
        private void Option(int index, string text, Color color, System.Action onPick)
        {
            DwellButton b = UiKit.Button(results, text, color, onPick, Palette.Body);
            UiKit.Place(b.Box, new Vector2(0.5f, 1f),
                new Vector2((index % 2 == 0 ? -1 : 1) * 240f, -80f - (index / 2) * 165f), new Vector2(450f, 145f));
            if (color == Palette.Accent || color == Palette.AccentWarm) b.TextColor = Palette.Ink;
        }
    }
}
