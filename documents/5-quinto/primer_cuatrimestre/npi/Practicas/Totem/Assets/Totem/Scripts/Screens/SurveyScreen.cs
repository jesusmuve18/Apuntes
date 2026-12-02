using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Encuesta de salida: pulgar arriba o abajo (o dejar el cursor sobre la respuesta).
    /// Las respuestas se guardan en un CSV en la carpeta de datos de la aplicación.
    /// </summary>
    public class SurveyScreen : TotemScreen
    {
        private const float TimeoutSeconds = 20f;

        private readonly ThumbPicker thumbs = new ThumbPicker();
        private DwellButton yes;
        private DwellButton no;
        private Text thanks;
        private float shownAt;
        private float leaveAt = -1f;

        public override string Hint { get { return "Pulgar arriba o abajo y mantenlo  ·  o deja el cursor sobre la respuesta"; } }
        public override bool AllowsLogout { get { return false; } }

        protected override void OnBuild()
        {
            shownAt = Time.unscaledTime;
            Title("Antes de irte…", 40);
            Subtitle("¿Te ha resultado útil el tótem?", 160);

            yes = Choice("Sí", Palette.Success, true, -240f, () => Answer(1));
            no = Choice("No", Palette.Danger, false, 240f, () => Answer(-1));

            thanks = UiKit.Label(Root, "", Palette.Title, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(thanks.rectTransform, 0, 0, 1, 0, 0, 200, 0, -420);

            DwellButton skip = UiKit.Button(Root, "Saltar", Palette.SurfaceHigh, () => Answer(0), Palette.Small);
            UiKit.Place(skip.Box, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(360f, 110f));
        }

        private DwellButton Choice(string text, Color color, bool up, float x, Action onPick)
        {
            DwellButton b = UiKit.Button(Root, "", Palette.Surface, onPick);
            UiKit.Place(b.Box, new Vector2(0.5f, 1f), new Vector2(x, -700f), new Vector2(430f, 620f));
            Transform body = b.Label.transform.parent;
            RectTransform icon = Icons.Thumb(body, color, up, 300f);
            icon.anchoredPosition = new Vector2(0f, 80f);
            Text t = UiKit.Label(body, text, 80, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(380f, 120f));
            return b;
        }

        public override void Tick(HandInput hand)
        {
            if (leaveAt > 0f)
            {
                if (Time.unscaledTime > leaveAt) App.EndSession();
                return;
            }
            int t = thumbs.Update(hand);
            if (thumbs.Current > 0) yes.Highlighted = true;
            if (thumbs.Current < 0) no.Highlighted = true;
            if (t != 0) Answer(t);
            else if (Time.unscaledTime - shownAt > TimeoutSeconds) Answer(0);
        }

        private void Answer(int vote)
        {
            if (leaveAt > 0f) return;
            Save(vote);
            yes.Interactable = false;
            no.Interactable = false;
            thanks.text = vote == 0 ? "¡Hasta pronto!" : "¡Gracias por tu opinión!";
            leaveAt = Time.unscaledTime + 2.5f;
        }

        private void Save(int vote)
        {
            try
            {
                string file = Path.Combine(Application.persistentDataPath, "encuesta.csv");
                bool header = !File.Exists(file);
                using (var w = new StreamWriter(file, true))
                {
                    if (header) w.WriteLine("fecha;usuario;respuesta");
                    string answer = vote > 0 ? "si" : (vote < 0 ? "no" : "sin respuesta");
                    w.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ";" + App.User.Label + ";" + answer);
                }
                Debug.Log("[Totem] Encuesta guardada en " + file);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Totem] No se pudo guardar la encuesta: " + e.Message);
            }
        }
    }
}
