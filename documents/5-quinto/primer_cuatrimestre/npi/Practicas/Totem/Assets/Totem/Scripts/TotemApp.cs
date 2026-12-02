using System;
using UnityEngine;
using UnityEngine.UI;

namespace Totem
{
    /// <summary>
    /// Arranque y esqueleto del tótem. Se crea solo al darle a Play (no hace falta montar nada en
    /// la escena) y construye por código la cámara, el lienzo vertical, la entrada de la mano,
    /// el cursor y las pantallas.
    ///
    /// Resolución: todo se diseña sobre un marco de 1080×1920 (9:16). El escalador del lienzo
    /// usa "Expand", así que el marco cabe entero en cualquier pantalla: en la vertical grande
    /// del tótem ocupa todo, y en un monitor apaisado se ve centrado con el fondo a los lados.
    /// </summary>
    [DefaultExecutionOrder(0)]
    public class TotemApp : MonoBehaviour
    {
        public const int MapLayer = 30;

        public CampusData Data { get; private set; }
        public UserSession User { get; set; }
        public RectTransform Frame { get; private set; }
        public RectTransform Overlays { get; private set; }

        private CanvasScaler canvasScaler;
        private int screenRotationSteps;
        private RectTransform content;
        private TotemScreen current;
        private CanvasGroup contentGroup;
        private float transition = 1f;

        private Text clock;
        private Text dateLabel;
        private Text userChip;
        private Image userChipBg;
        private Text hint;
        private Text sensorStatus;
        private RectTransform idleBanner;
        private Text idleText;
        private RectTransform logoutBar;
        private Image logoutFill;
        private RectTransform toast;
        private Text toastText;
        private float toastUntil;
        private Text debugText;
        private RectTransform modal;
        private float modalUntil;
        private RectTransform[] blobs;
        private readonly RouteBeacon beacon = new RouteBeacon();
        private Text beaconNote;
        private Vector2 parallax;
        private CanvasGroup toastGroup;
        private bool toastShown;

        private static readonly string[] Days = { "domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado" };
        private static readonly string[] Months =
            { "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<TotemApp>() != null) return;
            new GameObject("Totem").AddComponent<TotemApp>();
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Data = CampusData.Load();
            User = new UserSession();

            SetUpCamera();
            var inputHost = new GameObject("Mano");
            inputHost.transform.SetParent(transform, false);
            HandInput.Create(inputHost);

            BuildCanvas();
            HandInput.I.Frame = Frame;
            ShowStartScreen();
        }

        /// <summary>
        /// Pantalla inicial: la de bienvenida, o la que se pida con <c>-pantalla</c> (para pruebas y
        /// demostraciones): login, destinos, aulas, lugares, horario o mapa (estas tres últimas, ya
        /// identificado con la cuenta de demostración).
        /// </summary>
        private void ShowStartScreen()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string screen = null;
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-pantalla") screen = args[i + 1];
            if (screen == null)
            {
                ShowAttract();
                return;
            }
            HandInput.I.ResetIdle();
            if (screen != "login")
                User = new UserSession { Guest = false, Year = TotemConfig.DemoYear, Group = TotemConfig.DemoGroup, Subgroup = TotemConfig.DemoSubgroup };
            switch (screen)
            {
                case "login": ShowLogin(); break;
                case "destinos": ShowDestinations(); break;
                case "aulas": Show(new DestinationScreen(DestinationScreen.StartAt.Classroom)); break;
                case "lugares": Show(new DestinationScreen(DestinationScreen.StartAt.Places)); break;
                case "horario": ShowTimetable(); break;
                case "mapa": ShowMap(Destination.ForRoom("2.2"), ShowDestinations); break;
                default: ShowAttract(); break;
            }
        }

        // --- Construcción -------------------------------------------------------------------------

        private void SetUpCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Camara principal");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.BackgroundTop;
            cam.cullingMask = 0; // La interfaz va en un lienzo de superposición; el mapa tiene su cámara.
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("Lienzo");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            canvasScaler = scaler;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = TotemConfig.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;

            RectTransform root = (RectTransform)canvasGo.transform;
            Image bg = UiKit.Image(root, "Fondo", Color.white, UiKit.VerticalGradient(Palette.BackgroundBottom, Palette.BackgroundTop));
            UiKit.Stretch(bg.rectTransform);

            // Manchas de luz muy suaves que se mueven despacio y, con la mano, en paralaje: cada
            // capa a distinta "profundidad" (las grandes, lejos, se mueven menos).
            blobs = new RectTransform[3];
            Color[] blobColors = { Palette.Accent, Palette.AccentWarm, Palette.Accent };
            float[] blobSizes = { 1700f, 1300f, 1000f };
            for (int i = 0; i < blobs.Length; i++)
            {
                Image b = UiKit.Image(root, "Luz" + i, Palette.WithAlpha(blobColors[i], i == 1 ? 0.07f : 0.09f), UiKit.Glow());
                blobs[i] = b.rectTransform;
                UiKit.Place(blobs[i], new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(blobSizes[i], blobSizes[i]));
            }
            // Viñeta: oscurece los bordes y centra la mirada en el contenido.
            Image vignette = UiKit.Image(root, "Vineta", new Color(1f, 1f, 1f, 0.55f), UiKit.Vignette());
            UiKit.Stretch(vignette.rectTransform);

            Frame = UiKit.NewRect("Marco 9x16", root);
            UiKit.Place(Frame, new Vector2(0.5f, 0.5f), Vector2.zero, TotemConfig.ReferenceResolution);

            BuildHeader();
            content = UiKit.NewRect("Contenido", Frame);
            UiKit.Stretch(content, 0, 0, 1, 1, 64, 220, 64, 280);
            contentGroup = content.gameObject.AddComponent<CanvasGroup>();
            BuildFooter();

            Overlays = UiKit.NewRect("Avisos", Frame);
            UiKit.Stretch(Overlays);
            BuildIdleBanner();
            BuildLogoutBar();
            BuildToast();

            debugText = UiKit.Label(Frame, "", 26, Palette.AccentWarm, TextAnchor.UpperLeft);
            UiKit.Stretch(debugText.rectTransform, 0, 0, 1, 1, 30, 30, 30, 240);
            debugText.gameObject.SetActive(false);

            HandCursor.Create(Frame);
        }

        private void BuildHeader()
        {
            RectTransform header = UiKit.NewRect("Cabecera", Frame);
            UiKit.Stretch(header, 0, 1, 1, 1, 64, -190, 64, 50);

            Image logo = UiKit.Image(header, "Logo", Palette.Accent, UiKit.Rounded(30));
            UiKit.Place(logo.rectTransform, new Vector2(0f, 0.5f), new Vector2(60f, 0f), new Vector2(120f, 120f));
            Image logoEdge = UiKit.Image(logo.transform, "Filo", Palette.WithAlpha(Color.white, 0.35f), UiKit.RoundedEdge(30));
            UiKit.Stretch(logoEdge.rectTransform);
            Text mark = UiKit.Label(logo.transform, "ETS\nIIT", 30, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            mark.lineSpacing = 0.9f;
            UiKit.Stretch(mark.rectTransform);

            Text title = UiKit.Label(header, "Punto de información", 46, Palette.Text, TextAnchor.LowerLeft, FontStyle.Bold);
            UiKit.Stretch(title.rectTransform, 0, 0.5f, 1, 1, 150, 0, 300, 0);
            Text sub = UiKit.Label(header, "ETSI Informática y de Telecomunicación", 30, Palette.TextMuted, TextAnchor.UpperLeft);
            UiKit.Stretch(sub.rectTransform, 0, 0, 1, 0.5f, 150, 0, 300, 4);

            clock = UiKit.Label(header, "", 64, Palette.Text, TextAnchor.LowerRight, Weight.Mono);
            UiKit.Stretch(clock.rectTransform, 0.6f, 0.45f, 1, 1, 0, 0, 0, 0);
            dateLabel = UiKit.Label(header, "", 28, Palette.TextMuted, TextAnchor.UpperRight);
            UiKit.Stretch(dateLabel.rectTransform, 0.5f, 0, 1, 0.45f, 0, 0, 0, 4);

            userChipBg = UiKit.Image(Frame, "Usuario", Palette.SurfaceHigh, UiKit.Rounded(30));
            UiKit.Place(userChipBg.rectTransform, new Vector2(1f, 1f), new Vector2(-224f, -236f), new Vector2(320f, 64f));
            Image chipEdge = UiKit.Image(userChipBg.transform, "Filo", Palette.Edge, UiKit.RoundedEdge(30));
            UiKit.Stretch(chipEdge.rectTransform);
            userChip = UiKit.Label(userChipBg.transform, "", 28, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(userChip.rectTransform);
        }

        private void BuildFooter()
        {
            Image bar = UiKit.Card(Frame, "Ayuda de gestos", UiKit.Glass(Palette.Surface), 40, false);
            RectTransform holder = (RectTransform)bar.transform.parent;
            UiKit.Stretch(holder, 0, 0, 1, 0, 40, 50, 40, -190);
            hint = UiKit.Label(bar.transform, "", 34, Palette.Text, TextAnchor.MiddleCenter);
            UiKit.Stretch(hint.rectTransform, 0, 0, 1, 1, 40, 36, 40, 8);
            sensorStatus = UiKit.Label(bar.transform, "", 24, Palette.TextMuted, TextAnchor.LowerCenter);
            UiKit.Stretch(sensorStatus.rectTransform, 0, 0, 1, 1, 20, 10, 20, 0);
        }

        private void BuildIdleBanner()
        {
            Image card = UiKit.Card(Overlays, "Inactividad", Palette.AccentWarm, 36);
            idleBanner = (RectTransform)card.transform.parent;
            UiKit.Place(idleBanner, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(900f, 120f));
            idleText = UiKit.Label(card.transform, "", 36, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(idleText.rectTransform, 0, 0, 1, 1, 20, 0, 20, 0);
            idleBanner.gameObject.SetActive(false);
        }

        private void BuildLogoutBar()
        {
            logoutBar = UiKit.NewRect("Salir", Overlays);
            UiKit.Place(logoutBar, new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(60f, 900f));
            Image track = UiKit.Image(logoutBar, "Pista", Palette.WithAlpha(Color.white, 0.15f), UiKit.Rounded(28));
            UiKit.Stretch(track.rectTransform);
            logoutFill = UiKit.Image(logoutBar, "Relleno", Palette.Danger, UiKit.Rounded(28));
            logoutFill.rectTransform.anchorMin = new Vector2(0f, 1f);
            logoutFill.rectTransform.anchorMax = new Vector2(1f, 1f);
            logoutFill.rectTransform.pivot = new Vector2(0.5f, 1f);
            logoutFill.rectTransform.anchoredPosition = Vector2.zero;
            Text label = UiKit.Label(logoutBar, "Baja la mano cerrada para salir", 30, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-60f, 0f), new Vector2(800f, 60f));
            label.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            logoutBar.gameObject.SetActive(false);
        }

        private void BuildToast()
        {
            Image card = UiKit.Card(Overlays, "Mensaje", Palette.SurfaceHigh, 36);
            toast = (RectTransform)card.transform.parent;
            UiKit.Place(toast, new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(920f, 150f));
            toastText = UiKit.Label(card.transform, "", 36, Palette.Text, TextAnchor.MiddleCenter);
            UiKit.Stretch(toastText.rectTransform, 0, 0, 1, 1, 30, 10, 30, 10);
            toastGroup = Tween.GroupOf(toast);
            toastGroup.alpha = 0f;
            toast.gameObject.SetActive(false);
        }

        /// <summary>El aviso sube desde abajo con un fundido; al ocultarlo, baja y se desvanece.</summary>
        private void AnimateToast(bool show)
        {
            toastShown = show;
            Tween.Kill(toast);
            Vector2 rest = new Vector2(0f, 330f);
            Vector2 low = new Vector2(0f, 250f);
            if (show)
            {
                toast.gameObject.SetActive(true);
                Vector2 from = toastGroup.alpha > 0.01f ? toast.anchoredPosition : low;
                float a0 = toastGroup.alpha;
                Tween.Run(toast, 0.45f, Ease.OutQuint, e =>
                {
                    toast.anchoredPosition = Vector2.Lerp(from, rest, e);
                    toastGroup.alpha = Mathf.Lerp(a0, 1f, e);
                });
            }
            else
            {
                Vector2 from = toast.anchoredPosition;
                float a0 = toastGroup.alpha;
                Tween.Run(toast, 0.3f, Ease.InCubic, e =>
                {
                    toast.anchoredPosition = Vector2.Lerp(from, low, e);
                    toastGroup.alpha = Mathf.Lerp(a0, 0f, e);
                }, 0f, () => toast.gameObject.SetActive(false));
            }
        }

        // --- Navegación ---------------------------------------------------------------------------

        public void Show(TotemScreen screen)
        {
            if (current != null)
            {
                current.OnExit();
                Destroy(current.Root.gameObject);
            }
            CloseModal();
            if (HandCursor.I != null) HandCursor.I.ResetDwell();
            current = screen;
            screen.Build(this, content);
            transition = 0f;
            contentGroup.alpha = 0f;
        }

        public void ShowAttract()
        {
            Show(new AttractScreen());
        }

        public void ShowLogin()
        {
            Show(new LoginScreen());
        }

        public void ShowHome()
        {
            Show(new HomeScreen());
        }

        public void ShowTimetable()
        {
            Show(new TimetableScreen());
        }

        /// <summary>«¿A dónde quieres ir?»: ruleta de letras, categorías y ruleta de números para aulas.</summary>
        public void ShowDestinations()
        {
            Show(new DestinationScreen());
        }

        /// <summary>Mapa 3D con la ruta hasta un aula del horario; «Volver» regresa al horario.</summary>
        public void ShowMap(string room)
        {
            Show(new MapScreen(Destination.ForRoom(room), ShowTimetable));
        }

        /// <summary>Mapa 3D con la ruta hasta un destino; <paramref name="onBack"/> es lo que hace «Volver».</summary>
        public void ShowMap(Destination destination, System.Action onBack)
        {
            Show(new MapScreen(destination, onBack));
        }

        /// <summary>Empieza a anunciar una ruta por la wifi; devuelve el número de comprobación.</summary>
        public int StartRouteBeacon(string payload)
        {
            beacon.Stop();
            return beacon.Start(payload);
        }

        public void StopRouteBeacon()
        {
            beacon.Stop();
        }

        public void ShowSurvey()
        {
            Show(new SurveyScreen());
        }

        /// <summary>Termina la sesión y vuelve a la pantalla de bienvenida.</summary>
        public void EndSession()
        {
            User = new UserSession();
            ShowAttract();
        }

        public void Toast(string message, float seconds = 3.5f)
        {
            toastText.text = message;
            AnimateToast(true);
            toastUntil = Time.unscaledTime + seconds;
        }

        // --- Ventanas encima ----------------------------------------------------------------------

        /// <summary>Abre una ventana encima de la pantalla; solo sus botones responden.</summary>
        public RectTransform OpenModal(float autoCloseSeconds)
        {
            CloseModal();
            modal = UiKit.NewRect("Ventana", Overlays);
            UiKit.Stretch(modal);
            Image scrim = UiKit.Image(modal, "Velo", Palette.Scrim);
            UiKit.Stretch(scrim.rectTransform, 0, 0, 1, 1, -2000, -2000, -2000, -2000);
            // La ventana aparece con un fundido y se acerca desde un poco más pequeña.
            CanvasGroup modalGroup = Tween.GroupOf(modal);
            RectTransform opened = modal;
            Tween.Run(opened, 0.4f, Ease.OutQuint, e =>
            {
                modalGroup.alpha = Ease.OutCubic(Mathf.Clamp01(e * 1.5f));
                float s = Mathf.Lerp(0.94f, 1f, e);
                opened.localScale = new Vector3(s, s, 1f);
            });
            modalUntil = autoCloseSeconds > 0f ? Time.unscaledTime + autoCloseSeconds : float.MaxValue;
            DwellButton.ModalRoot = modal;
            if (HandCursor.I != null)
            {
                HandCursor.I.ResetDwell();
                HandCursor.I.transform.SetAsLastSibling();
            }
            return modal;
        }

        private Texture2D qrTexture;

        public void CloseModal()
        {
            beacon.Stop();
            if (qrTexture != null) Destroy(qrTexture);
            qrTexture = null;
            if (modal != null) Destroy(modal.gameObject);
            modal = null;
            DwellButton.ModalRoot = null;
        }

        public bool ModalOpen { get { return modal != null; } }

        /// <summary>Aviso de ayuda (tarjeta «Pedir ayuda» del menú).</summary>
        public void ShowAssistance()
        {
            RectTransform m = OpenModal(9f);
            Image card = UiKit.Card(m, "Ayuda", Palette.Surface, 48);
            RectTransform holder = (RectTransform)card.transform.parent;
            UiKit.Place(holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 1000f));
            RectTransform icon = Icons.Hand(card.transform, Palette.AccentWarm, 280f);
            icon.anchoredPosition = new Vector2(0f, 270f);
            Text title = UiKit.Label(card.transform, "Hemos avisado a conserjería", Palette.Heading, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(800f, 140f));
            Text body = UiKit.Label(card.transform,
                "Quédate junto al tótem: alguien vendrá a ayudarte en unos minutos.\nMientras, puedes seguir usándolo.",
                Palette.Body, Palette.TextMuted, TextAnchor.MiddleCenter);
            UiKit.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -130f), new Vector2(780f, 220f));
            DwellButton ok = UiKit.Button(card.transform, "Entendido", Palette.Accent, CloseModal);
            UiKit.Place(ok.Box, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(520f, 130f));
            ok.TextColor = Palette.BackgroundTop;
            Debug.Log("[Totem] Petición de asistencia");
        }

        /// <summary>
        /// Ventana con el QR que se lleva la ruta a la app del móvil. Mientras está abierta, la ruta
        /// se anuncia también por la red local (<see cref="RouteBeacon"/>) con un número de
        /// comprobación que se enseña grande.
        /// </summary>
        public void ShowRouteQr(string payload, string routeTitle)
        {
            RectTransform m = OpenModal(90f);
            int pin = beacon.Start(payload);
            Image card = UiKit.Card(m, "Ruta al movil", Palette.Surface, 48);
            RectTransform holder = (RectTransform)card.transform.parent;
            UiKit.Place(holder, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(920f, 1520f));

            Text title = UiKit.Label(card.transform, "Llévate la ruta", Palette.Heading, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(840f, 90f));
            Text sub = UiKit.Label(card.transform, routeTitle, Palette.Small, Palette.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(840f, 60f));

            Image white = UiKit.Image(card.transform, "Papel", Color.white, UiKit.Rounded(28));
            UiKit.Place(white.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(600f, 600f));
            var qr = UiKit.NewRect("QR", white.transform).gameObject.AddComponent<RawImage>();
            if (qrTexture != null) Destroy(qrTexture);
            qrTexture = QrTexture.Create(payload);
            qr.texture = qrTexture;
            qr.raycastTarget = false;
            UiKit.Stretch(qr.rectTransform, 0, 0, 1, 1, 20, 20, 20, 20);

            // Sin QR: la app recibe la ruta por la wifi y el usuario comprueba este número.
            Image pinBox = UiKit.Image(card.transform, "Numero", Palette.SurfaceHigh, UiKit.Rounded(28));
            UiKit.Place(pinBox.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -175f), new Vector2(820f, 150f));
            Text pinText = UiKit.Label(pinBox.transform, pin.ToString(), 104, Palette.AccentWarm, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(pinText.rectTransform, 0, 0, 0.27f, 1, 10, 0, 0, 0);
            Text pinHow = UiKit.Label(pinBox.transform,
                "En la app pulsa «Recibir del tótem» y comprueba el número " + pin + ".",
                Palette.Small, Palette.Text, TextAnchor.MiddleLeft);
            UiKit.Stretch(pinHow.rectTransform, 0.27f, 0, 1, 1, 10, 10, 30, 10);
            beaconNote = UiKit.Label(card.transform, "", 24, Palette.TextMuted, TextAnchor.MiddleCenter);
            UiKit.Place(beaconNote.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -295f), new Vector2(820f, 40f));
            UpdateBeaconNote();

            Text how = UiKit.Label(card.transform,
                "O pulsa «Leer QR del tótem» y apunta a este código: la ruta se abrirá en tu móvil.",
                Palette.Small, Palette.TextMuted, TextAnchor.MiddleCenter);
            UiKit.Place(how.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(800f, 110f));
            Text code = UiKit.Label(card.transform, payload, 24, Palette.WithAlpha(Palette.TextMuted, 0.7f), TextAnchor.MiddleCenter);
            UiKit.Place(code.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 205f), new Vector2(800f, 40f));
            DwellButton done = UiKit.Button(card.transform, "Listo", Palette.Accent, CloseModal);
            UiKit.Place(done.Box, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(480f, 120f));
            done.TextColor = Palette.BackgroundTop;
        }

        /// <summary>Nota bajo el número: si la ruta se está enviando por la red o no.</summary>
        private void UpdateBeaconNote()
        {
            if (beaconNote == null) return;
            string text;
            if (beacon.NetworkError) text = "Sin red: usa el QR";
            else if (beacon.Active) text = "Enviando por la wifi del edificio…";
            else if (beacon.Expired) text = "Envío por red terminado: usa el QR";
            else text = "";
            if (beaconNote.text != text) beaconNote.text = text;
        }

        // --- Bucle --------------------------------------------------------------------------------

        private void Update()
        {
            HandInput hand = HandInput.I;
            float dt = Time.unscaledDeltaTime;

            if (SimInput.Pressed(SimKey.F)) UnityEngine.Screen.fullScreen = !UnityEngine.Screen.fullScreen;
            if (SimInput.Pressed(SimKey.H)) debugText.gameObject.SetActive(!debugText.gameObject.activeSelf);
            if (SimInput.Pressed(SimKey.Escape)) EndSession();
            if (SimInput.CtrlHeld)
            {
                if (SimInput.Pressed(SimKey.Right)) RotateScreen(1);
                else if (SimInput.Pressed(SimKey.Left)) RotateScreen(-1);
                else if (SimInput.Pressed(SimKey.Up) && screenRotationSteps != 0) RotateScreen(-screenRotationSteps);
            }

            // Entrada de pantalla: fundido, sube un poco y se asienta desde un 97 % de tamaño.
            transition = Mathf.MoveTowards(transition, 1f, dt * 2.6f);
            float eased = Ease.OutQuint(transition);
            contentGroup.alpha = Ease.OutCubic(Mathf.Clamp01(transition * 1.6f));
            content.anchoredPosition = new Vector2(0f, -40f * (1f - eased));
            float zoom = Mathf.Lerp(0.97f, 1f, eased);
            content.localScale = new Vector3(zoom, zoom, 1f);

            if (modal != null && Time.unscaledTime > modalUntil) CloseModal();
            beacon.Tick();
            UpdateBeaconNote();

            if (current != null) current.Tick(hand);

            if (current != null && current.AllowsLogout && !ModalOpen && hand.LogoutTriggered) OnLogoutGesture();
            UpdateIdle(hand);
            UpdateChrome(hand);
            AnimateBlobs();
        }

        /// <summary>
        /// Gira el marco 9:16 de la aplicación en pasos de 90° (Ctrl + Flecha Derecha/Izquierda/Arriba)
        /// para poder ver y probar el tótem en vertical sobre un monitor apaisado sin girar Windows.
        /// </summary>
        private void RotateScreen(int deltaSteps)
        {
            screenRotationSteps = ((screenRotationSteps + deltaSteps) % 4 + 4) % 4;
            if (Frame != null)
            {
                Frame.localRotation = Quaternion.Euler(0f, 0f, -90f * screenRotationSteps);
                Frame.localScale = Vector3.one;
            }
            if (canvasScaler != null)
            {
                Vector2 refRes = TotemConfig.ReferenceResolution;
                canvasScaler.referenceResolution = (screenRotationSteps % 2 == 1)
                    ? new Vector2(refRes.y, refRes.x)
                    : refRes;
            }
            Toast("Pantalla rotada " + (screenRotationSteps * 90) + "°  (Ctrl + Flechas para girar)", 2f);
        }

        private void OnDestroy()
        {
            beacon.Stop();
        }

        private void OnApplicationQuit()
        {
            beacon.Stop();
        }

        private void OnLogoutGesture()
        {
            if (current is LoginScreen) EndSession();
            else ShowSurvey();
        }

        private void UpdateIdle(HandInput hand)
        {
            bool counts = current != null && current.UsesIdleTimeout;
            float idle = hand.IdleSeconds;
            if (counts && idle > TotemConfig.IdleSeconds)
            {
                idleBanner.gameObject.SetActive(false);
                EndSession();
                return;
            }
            bool warn = counts && idle > TotemConfig.IdleWarningSeconds;
            idleBanner.gameObject.SetActive(warn);
            if (warn)
            {
                int left = Mathf.CeilToInt(TotemConfig.IdleSeconds - idle);
                idleText.text = "¿Sigues ahí? Vuelvo al inicio en " + left + " s";
            }
        }

        private void UpdateChrome(HandInput hand)
        {
            DateTime now = DateTime.Now;
            clock.text = now.ToString("HH:mm");
            dateLabel.text = Days[(int)now.DayOfWeek] + ", " + now.Day + " de " + Months[now.Month - 1];

            bool showUser = !(current is AttractScreen) && !(current is LoginScreen);
            userChipBg.gameObject.SetActive(showUser);
            userChip.text = User.Label;

            hint.text = current != null ? current.Hint : "";
            sensorStatus.text = hand.SourceLabel;

            bool showLogout = hand.LogoutProgress > 0.08f && current != null && current.AllowsLogout && !ModalOpen;
            logoutBar.gameObject.SetActive(showLogout);
            if (showLogout) logoutFill.rectTransform.sizeDelta = new Vector2(0f, 900f * hand.LogoutProgress);

            if (toastShown && Time.unscaledTime > toastUntil) AnimateToast(false);

            if (debugText.gameObject.activeSelf)
            {
                debugText.text = string.Format(
                    "Fuente: {0}\nMano: {1}  pantalla ({2:0.00}, {3:0.00})\nPalma (m): {4}\nPuño: {5} (agarre {6:0.00})  dedos: {7}  pulgar: {8}\nGiro: {9:0}°  dos manos: {10}\nSalir: {11:0.00}  tirar: {12:0.00}",
                    hand.SourceLabel, hand.Present, hand.Screen.x, hand.Screen.y, hand.Palm.ToString("F3"),
                    hand.Fist, hand.Grab, hand.Fingers, hand.Thumb, hand.RollDegrees, hand.TwoHands,
                    hand.LogoutProgress, hand.PullProgress);
            }
        }

        private void AnimateBlobs()
        {
            // Paralaje con la mano (suavizado): la luz se aleja un poco hacia el lado contrario.
            HandInput hand = HandInput.I;
            Vector2 aim = hand != null && hand.Present ? new Vector2(hand.Screen.x - 0.5f, hand.Screen.y - 0.5f) : Vector2.zero;
            parallax = Vector2.Lerp(parallax, aim, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
            float t = Time.unscaledTime * 0.05f;
            for (int i = 0; i < blobs.Length; i++)
            {
                float p = t + i * 2.1f;
                float depth = 60f + 50f * i;
                blobs[i].anchoredPosition = new Vector2(Mathf.Sin(p * 1.3f) * 700f, Mathf.Cos(p) * 900f + (i - 1) * 500f)
                    - parallax * depth;
            }
        }
    }
}
