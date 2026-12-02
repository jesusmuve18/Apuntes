using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Horario de los días en tarjetas. Si el usuario se ha identificado se usan su curso y su
    /// grupo directamente; solo al invitado se le pregunta el curso (dedos 1-4). El cuatrimestre
    /// no se pregunta: sale de la fecha (de febrero a julio, el segundo; el resto del año, el primero).
    /// Dejando el cursor sobre una clase se abre el mapa 3D con la ruta hasta su aula.
    /// </summary>
    public class TimetableScreen : TotemScreen
    {
        private static readonly string[] DayNames = { "", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes" };

        private enum Step { Year, Days }

        private Step step = Step.Year;
        private int year;
        private int semester;
        private FingerPicker picker;
        private RectTransform stepRoot;
        private readonly List<DwellButton> options = new List<DwellButton>();

        public override string Hint
        {
            get
            {
                if (step == Step.Days) return "Puño cerrado para arrastrar los días  ·  Deja el cursor sobre una clase para ver cómo llegar";
                return "Enseña los dedos y mantenlos  ·  o deja el cursor sobre una opción";
            }
        }

        protected override void OnBuild()
        {
            BackButton(GoBack);
            if (App.User.Guest)
            {
                ShowStep(Step.Year);
                return;
            }
            year = App.User.Year;
            semester = CurrentSemester();
            ShowStep(Step.Days);
        }

        private void GoBack()
        {
            if (step == Step.Days && App.User.Guest) ShowStep(Step.Year);
            else App.ShowHome();
        }

        /// <summary>Letra del grupo: la del usuario identificado o la A (la única cargada) para el invitado.</summary>
        private char GroupLetter { get { return App.User.Guest ? 'A' : App.User.Group; } }

        private void ShowStep(Step s)
        {
            step = s;
            options.Clear();
            if (stepRoot != null) UnityEngine.Object.Destroy(stepRoot.gameObject);
            stepRoot = UiKit.NewRect("Paso", Root);
            UiKit.Stretch(stepRoot, 0, 0, 1, 1, 0, 0, 0, 130);
            if (HandCursor.I != null) HandCursor.I.ResetDwell();

            switch (s)
            {
                case Step.Year:
                    picker = new FingerPicker(1, 4);
                    BuildChoice("¿De qué curso?", new[] { "1º", "2º", "3º", "4º" },
                        App.User.Guest ? 0 : App.User.Year, ChooseYear);
                    break;
                default:
                    picker = null;
                    BuildDays();
                    break;
            }
            CardDepth.Entrance(stepRoot);
        }

        private static int CurrentSemester()
        {
            int m = DateTime.Now.Month;
            return m >= 2 && m <= 7 ? 2 : 1;
        }

        public override void Tick(HandInput hand)
        {
            if (picker == null) return;
            int n = picker.Update(hand);
            // Resalta la opción que corresponde a los dedos que se están enseñando.
            for (int i = 0; i < options.Count; i++)
                if (hand.Present && picker.Current == i + 1) options[i].Highlighted = true;
            if (n < 1) return;
            if (step == Step.Year) ChooseYear(n);
        }

        private void ChooseYear(int n)
        {
            if (n != 1)
            {
                App.Toast("En esta demo solo está cargado el horario de 1º A.");
                return;
            }
            year = n;
            semester = CurrentSemester();
            ShowStep(Step.Days);
        }

        private void BuildChoice(string question, string[] labels, int suggested, Action<int> choose)
        {
            Text q = UiKit.Label(stepRoot, question, Palette.Title, Palette.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.Stretch(q.rectTransform, 0, 1, 1, 1, 0, -110, 0, 0);

            bool grid = labels.Length > 2;
            Vector2 size = grid ? new Vector2(440f, 420f) : new Vector2(440f, 560f);
            for (int i = 0; i < labels.Length; i++)
            {
                int value = i + 1;
                DwellButton b = UiKit.Button(stepRoot, "", value == suggested ? Palette.SurfaceHigh : Palette.Surface, () => choose(value));
                Vector2 pos = grid
                    ? new Vector2((i % 2 == 0 ? -1 : 1) * 240f, -400f - (i / 2) * 460f)
                    : new Vector2((i == 0 ? -1 : 1) * 240f, -500f);
                UiKit.Place(b.Box, new Vector2(0.5f, 1f), pos, size);
                Transform body = b.Label.transform.parent;

                Text big = UiKit.Label(body, labels[i], grid ? 120 : 96, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiKit.Stretch(big.rectTransform, 0, 0.35f, 1, 1, 10, 0, 10, 20);
                RectTransform dots = UiKit.FingerDots(body, value, Palette.Accent, 30f);
                UiKit.Place(dots, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(300f, 60f));
                Text cap = UiKit.Label(body, value == 1 ? "1 dedo" : value + " dedos", Palette.Small, Palette.TextMuted, TextAnchor.MiddleCenter);
                UiKit.Place(cap.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(300f, 50f));
                if (value == suggested)
                {
                    Image tag = UiKit.Image(body, "Etiqueta", Palette.Accent, UiKit.Rounded(22));
                    UiKit.Place(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(200f, 50f));
                    Text tagText = UiKit.Label(tag.transform, "Tu curso", 26, Palette.BackgroundTop, TextAnchor.MiddleCenter, FontStyle.Bold);
                    UiKit.Stretch(tagText.rectTransform);
                }
                options.Add(b);
            }
        }

        private void BuildDays()
        {
            TimetableFile tt = App.Data.Timetable;
            SemesterInfo sem = tt.semesters.Count >= semester ? tt.semesters[semester - 1] : null;
            string sub = App.User.SubgroupId;
            string header = year + "º " + GroupLetter + " · " + (semester == 1 ? "1er" : "2º") + " cuatrimestre";
            Text h = UiKit.Label(stepRoot, header, Palette.Heading, Palette.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.Stretch(h.rectTransform, 0, 1, 1, 1, 0, -80, 0, 0);

            if (year != 1 || GroupLetter != 'A')
            {
                // En la demo solo está el horario de 1º A: mejor decirlo que enseñar clases de otro grupo.
                Image card = UiKit.Card(stepRoot, "SinHorario", Palette.Surface, 48);
                UiKit.Place((RectTransform)card.transform.parent, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(880f, 420f));
                Text msg = UiKit.Label(card.transform,
                    "Todavía no tenemos cargado el horario de " + year + "º " + GroupLetter + ".\n\nEn esta demo solo está el de 1º A.",
                    Palette.Body, Palette.TextMuted, TextAnchor.MiddleCenter);
                UiKit.Stretch(msg.rectTransform, 0, 0, 1, 1, 50, 40, 50, 40);
                return;
            }
            Text filter = UiKit.Label(stepRoot, sub != null ? "Subgrupo " + sub + " (y clases de todo el grupo)" : "Todos los subgrupos",
                Palette.Small, Palette.TextMuted, TextAnchor.UpperLeft);
            UiKit.Stretch(filter.rectTransform, 0, 1, 1, 1, 0, -140, 0, 85);

            CardCarousel days = CardCarousel.Create(stepRoot, "Dias");
            UiKit.Stretch((RectTransform)days.transform, 0, 0, 1, 1, 0, 0, 0, 150);
            days.Spacing = 860f;
            for (int d = 1; d <= 5; d++)
            {
                RectTransform card = days.AddCard(new Vector2(800f, 1040f));
                Image bg = UiKit.Card(card, "Fondo", Palette.Surface, 48);
                UiKit.Stretch((RectTransform)bg.transform.parent);
                Text title = UiKit.Label(bg.transform, DayNames[d], 60, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.Stretch(title.rectTransform, 0, 1, 1, 1, 50, -120, 40, 30);

                List<ClassInfo> classes = sem != null ? Merge(sem.classes.FindAll(c => c.day == d && (sub == null || string.IsNullOrEmpty(c.subgroup) || c.subgroup == sub))) : new List<ClassInfo>();
                if (classes.Count == 0)
                {
                    Text none = UiKit.Label(bg.transform, "Sin clases", Palette.Body, Palette.TextMuted, TextAnchor.MiddleCenter);
                    UiKit.Stretch(none.rectTransform);
                    continue;
                }
                float top = 140f;
                float available = 1040f - top - 40f;
                float rowH = Mathf.Min(150f, available / classes.Count);
                for (int i = 0; i < classes.Count; i++)
                    AddClassRow(bg.transform, sem, classes[i], top + i * rowH, rowH - 14f);
            }
            int today = (int)DateTime.Now.DayOfWeek;
            days.Jump(today >= 1 && today <= 5 ? today - 1 : 0);
        }

        private void AddClassRow(Transform card, SemesterInfo sem, ClassInfo c, float top, float height)
        {
            ClassInfo cls = c;
            bool hasRoute = App.Data.NodeForRoom(c.room) != null;
            DwellButton row = UiKit.Button(card, "", hasRoute ? Palette.SurfaceHigh : Palette.WithAlpha(Palette.SurfaceHigh, 0.75f),
                () => App.ShowMap(cls.room), Palette.Small);
            RectTransform rt = row.Box;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(36f, -top - height);
            rt.offsetMax = new Vector2(-36f, -top);
            Transform body = row.Label.transform.parent;
            int big = height > 110f ? 36 : 28;

            Text time = UiKit.Label(body, c.start + "\n" + c.end, big - 4, Palette.Accent, TextAnchor.MiddleCenter, Weight.Mono);
            UiKit.Stretch(time.rectTransform, 0, 0, 0, 1, 10, 0, -150, 0);
            Text subject = UiKit.Label(body, App.Data.SubjectName(sem, c.subject), big, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            subject.horizontalOverflow = HorizontalWrapMode.Wrap;
            subject.resizeTextForBestFit = true;
            subject.resizeTextMinSize = 22;
            subject.resizeTextMaxSize = big;
            UiKit.Stretch(subject.rectTransform, 0, 0, 1, 1, 170, 6, 200, 6);
            string where = "Aula " + c.room + (string.IsNullOrEmpty(c.subgroup) ? "" : "\n" + c.subgroup);
            Text room = UiKit.Label(body, where, big - 6, hasRoute ? Palette.AccentWarm : Palette.TextMuted, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.Stretch(room.rectTransform, 1, 0, 1, 1, -190, 0, 24, 0);
        }

        /// <summary>Junta las horas seguidas de la misma clase (09:30-10:30 + 10:30-11:30).</summary>
        private static List<ClassInfo> Merge(List<ClassInfo> list)
        {
            list.Sort((a, b) =>
            {
                int t = string.CompareOrdinal(a.start, b.start);
                return t != 0 ? t : string.CompareOrdinal(a.subgroup ?? "", b.subgroup ?? "");
            });
            var result = new List<ClassInfo>();
            foreach (ClassInfo c in list)
            {
                ClassInfo prev = result.Find(p => p.end == c.start && p.subject == c.subject && p.room == c.room && (p.subgroup ?? "") == (c.subgroup ?? ""));
                if (prev != null)
                {
                    prev.end = c.end;
                    continue;
                }
                result.Add(new ClassInfo { day = c.day, start = c.start, end = c.end, subject = c.subject, room = c.room, subgroup = c.subgroup });
            }
            return result;
        }
    }
}
