using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Identificación: un QR que se escanea con el móvil (con la app o con la cámara) para entrar
    /// con tu cuenta (simulada: siempre la misma, ver <see cref="LoginRelay"/>), o «Entrar como
    /// invitado».
    /// Con la cuenta, el horario sale directamente con tu curso y grupo; como invitado se
    /// pregunta el curso dentro del horario. En el simulador, la tecla L hace como si se
    /// escaneara el QR.
    /// </summary>
    public class LoginScreen : TotemScreen
    {
        private readonly LoginRelay server = new LoginRelay();
        private float builtAt;
        private Texture2D qrTexture;
        private Text status;
        private float welcomeAt = -1f;

        public override string Hint { get { return "Escanea el QR con el móvil  ·  o deja la mano sobre «Entrar como invitado»"; } }

        protected override void OnBuild()
        {
            Title("Identifícate");
            Text how = UiKit.Label(Root,
                "Escanea este código con la app (<b>Leer QR del tótem</b>) o con la cámara del móvil y entrarás con tu cuenta: el horario saldrá ya con tu curso y tu grupo.",
                Palette.Body, Palette.TextMuted, TextAnchor.UpperLeft);
            UiKit.Stretch(how.rectTransform, 0, 1, 1, 1, 0, -300, 0, 120);

            server.Start();

            Image paper = UiKit.Image(Root, "Papel", Color.white, UiKit.Rounded(32));
            UiKit.Place(paper.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(620f, 620f));
            if (server.Url != null)
            {
                RawImage qr = UiKit.NewRect("QR", paper.transform).gameObject.AddComponent<RawImage>();
                qrTexture = QrTexture.Create(server.Url);
                qr.texture = qrTexture;
                qr.raycastTarget = false;
                UiKit.Stretch(qr.rectTransform, 0, 0, 1, 1, 24, 24, 24, 24);
            }
            else
            {
                paper.color = Palette.Surface;
                Text off = UiKit.Label(paper.transform, "Sin red no se puede entrar con el móvil.\nEntra como invitado.",
                    Palette.Body, Palette.TextMuted, TextAnchor.MiddleCenter);
                UiKit.Stretch(off.rectTransform, 0, 0, 1, 1, 40, 40, 40, 40);
            }

            builtAt = Time.unscaledTime;
            status = UiKit.Label(Root, "Hace falta internet en el móvil (datos o wifi, la que sea).",
                Palette.Small, Palette.TextMuted, TextAnchor.MiddleCenter);
            UiKit.Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -1000f), new Vector2(940f, 100f));

            DwellButton guest = UiKit.Button(Root, "Entrar como invitado", Palette.SurfaceHigh, EnterAsGuest);
            UiKit.Place(guest.Box, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(700f, 130f));
        }

        /// <summary>La cuenta con la que entra cualquiera que escanee el QR (demostración).</summary>
        private static UserSession DemoAccount()
        {
            return new UserSession
            {
                Guest = false,
                Year = TotemConfig.DemoYear,
                Group = TotemConfig.DemoGroup,
                Subgroup = TotemConfig.DemoSubgroup,
            };
        }

        private void EnterAsGuest()
        {
            App.User = new UserSession();
            App.ShowHome();
        }

        public override void Tick(HandInput hand)
        {
            if (welcomeAt > 0f)
            {
                if (Time.unscaledTime > welcomeAt) App.ShowHome();
                return;
            }
            server.Tick();
            // Mientras alguien saca el móvil no tiene la mano sobre el sensor: se esperan 2 minutos
            // antes de volver a la pantalla de bienvenida.
            if (Time.unscaledTime - builtAt < 120f && HandInput.I != null) HandInput.I.ResetIdle();
            if (server.Problem != null && server.Problem.Length > 0)
                status.text = "Sin conexión con el servicio de avisos: comprueba internet o entra como invitado.";
            if (server.ConsumeScan() || SimInput.Pressed(SimKey.L))
            {
                App.User = DemoAccount();
                Debug.Log("[Totem] Sesión iniciada con el QR: " + App.User.Label);
                status.text = "¡Hola! Sesión iniciada · " + App.User.Label;
                status.color = Palette.Success;
                status.fontSize = Palette.Body;
                welcomeAt = Time.unscaledTime + 1.4f;
            }
        }

        public override void OnExit()
        {
            server.Stop();
            if (qrTexture != null) Object.Destroy(qrTexture);
            qrTexture = null;
        }
    }
}
