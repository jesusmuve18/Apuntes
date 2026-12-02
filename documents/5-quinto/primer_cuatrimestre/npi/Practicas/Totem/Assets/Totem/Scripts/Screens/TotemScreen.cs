using UnityEngine;

namespace Totem
{
    /// <summary>
    /// Una pantalla del tótem. Se construye entera al mostrarse y se destruye al salir, así que
    /// no guarda estado entre visitas.
    /// </summary>
    public abstract class TotemScreen
    {
        protected TotemApp App { get; private set; }
        public RectTransform Root { get; private set; }

        /// <summary>Gestos disponibles, para la barra de ayuda de abajo.</summary>
        public virtual string Hint { get { return ""; } }

        /// <summary>Si el gesto de salir (puño y bajar) está permitido aquí.</summary>
        public virtual bool AllowsLogout { get { return true; } }

        /// <summary>Si cuenta el tiempo sin manos para volver al inicio.</summary>
        public virtual bool UsesIdleTimeout { get { return true; } }

        public void Build(TotemApp app, RectTransform parent)
        {
            App = app;
            Root = UiKit.NewRect(GetType().Name, parent);
            UiKit.Stretch(Root);
            OnBuild();
            // Las tarjetas de la pantalla entran escalonadas (de arriba abajo).
            CardDepth.Entrance(Root);
        }

        protected abstract void OnBuild();

        public virtual void Tick(HandInput hand)
        {
        }

        public virtual void OnExit()
        {
        }

        /// <summary>Título grande arriba del contenido.</summary>
        protected UnityEngine.UI.Text Title(string text, float top = 0f)
        {
            UnityEngine.UI.Text t = UiKit.Label(Root, text, Palette.Title, Palette.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.Stretch(t.rectTransform, 0, 1, 1, 1, 0, -top - 100, 0, top);
            return t;
        }

        protected UnityEngine.UI.Text Subtitle(string text, float top)
        {
            UnityEngine.UI.Text t = UiKit.Label(Root, text, Palette.Body, Palette.TextMuted, TextAnchor.UpperLeft);
            UiKit.Stretch(t.rectTransform, 0, 1, 1, 1, 0, -top - 140, 0, top);
            return t;
        }

        /// <summary>Botón "Volver" arriba a la izquierda.</summary>
        protected DwellButton BackButton(System.Action onBack)
        {
            DwellButton b = UiKit.Button(Root, "‹  Volver", Palette.SurfaceHigh, onBack, Palette.Small);
            UiKit.Place(b.Box, new Vector2(0f, 1f), new Vector2(130f, -50f), new Vector2(260f, 100f));
            return b;
        }
    }
}
