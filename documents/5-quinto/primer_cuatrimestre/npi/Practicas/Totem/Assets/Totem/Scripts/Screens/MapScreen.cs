using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Totem
{
    /// <summary>
    /// Mapa 3D con la ruta hasta el destino elegido y, al lado, el QR para llevársela al móvil
    /// (a la vez se anuncia por la wifi con un número). Con 1 puño cerrado sobre el mapa se
    /// gira e inclina; con los 2 puños cerrados a la vez se desplaza el mapa (al soltar uno se para);
    /// con las dos manos abiertas se hace zoom (separándolas), se gira (girándolas) y se cambia de
    /// planta visible (diferencia de altura entre palmas, una hacia arriba y otra hacia abajo).
    /// </summary>
    public class MapScreen : TotemScreen
    {
        /// <summary>Grados que gira el mapa al arrastrar el puño todo el ancho de la pantalla.</summary>
        private const float DragYawPerScreen = 140f;
        /// <summary>Grados que se inclina al arrastrar todo el alto.</summary>
        private const float DragPitchPerScreen = 60f;

        private readonly Destination target;
        private readonly Action onBack;
        private bool accessible;
        private NodeInfo destination;
        private RouteInfo route;
        private Map3D map;
        private RawImage view;
        private Text routeLabel;
        private Text stopsLabel;
        private Text floorLabel;
        private RectTransform grabBox;
        private Text grabLabel;
        private DwellButton resetButton;
        private DwellButton toggle;
        private RectTransform qrPanel;
        private RawImage qrImage;
        private Texture2D qrTexture;
        private Text qrLabel;
        private bool dragging;
        private bool twoFistPanning;
        private bool panReleasedWait;
        private Vector2 lastDragScreen;

        public MapScreen(Destination target, Action onBack)
        {
            this.target = target;
            this.onBack = onBack;
        }

        public override string Hint
        {
            get { return "1 puño: girar  ·  2 puños: mover  ·  2 manos abiertas: zoom, rotar y plantas"; }
        }

        protected override void OnBuild()
        {
            BackButton(onBack ?? App.ShowHome);
            Title("Cómo llegar", 120);
            routeLabel = UiKit.Label(Root, "", Palette.Body, Palette.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            UiKit.Stretch(routeLabel.rectTransform, 0, 1, 1, 1, 0, -300, 0, 232);

            Image card = UiKit.Card(Root, "Mapa", Palette.MapBackground, 48);
            RectTransform holder = (RectTransform)card.transform.parent;
            UiKit.Stretch(holder, 0, 0, 1, 1, 0, 450, 0, 320);
            var viewport = UiKit.NewRect("Vista", card.transform);
            UiKit.Stretch(viewport, 0, 0, 1, 1, 12, 12, 12, 12);
            // Sin RectMask2D porque recorta con ejes sin rotar y oculta el mapa al girar el marco 90°/270°.
            view = UiKit.NewRect("Imagen", viewport).gameObject.AddComponent<RawImage>();
            view.raycastTarget = false;
            UiKit.Stretch(view.rectTransform);

            grabBox = UiKit.NewRect("Arrastre", card.transform);
            UiKit.Place(grabBox, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(820f, 90f));
            Image grabBg = UiKit.Image(grabBox, "Fondo", Palette.WithAlpha(Palette.BackgroundTop, 0.85f), UiKit.Rounded(40));
            UiKit.Stretch(grabBg.rectTransform);
            grabLabel = UiKit.Label(grabBox, "Girando el mapa · abre la mano para soltarlo", Palette.Small, Palette.Text,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(grabLabel.rectTransform);
            grabBox.gameObject.SetActive(false);

            RectTransform floorBox = UiKit.NewRect("Planta", card.transform);
            UiKit.Place(floorBox, new Vector2(0f, 1f), new Vector2(260f, -66f), new Vector2(460f, 76f));
            Image floorBg = UiKit.Image(floorBox, "Fondo", Palette.WithAlpha(Palette.BackgroundTop, 0.84f), UiKit.Rounded(36));
            UiKit.Stretch(floorBg.rectTransform);
            floorLabel = UiKit.Label(floorBox, "Edificio completo", Palette.Small - 2, Palette.Text,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(floorLabel.rectTransform);

            resetButton = UiKit.Button(card.transform, "Restablecer vista", Palette.WithAlpha(Palette.SurfaceHigh, 0.92f), ResetView, Palette.Small - 2);
            UiKit.Place(resetButton.Box, new Vector2(1f, 1f), new Vector2(-190f, -66f), new Vector2(320f, 80f));
            resetButton.DwellSeconds = 0.9f;

            // Abajo a la izquierda: datos de la ruta y el cambio escalera/ascensor.
            stopsLabel = UiKit.Label(Root, "", Palette.Small, Palette.TextMuted, TextAnchor.UpperLeft);
            UiKit.Stretch(stopsLabel.rectTransform, 0, 0, 0.56f, 0, 0, 170, 0, -420);
            toggle = UiKit.Button(Root, "", Palette.SurfaceHigh, ToggleAccessible, Palette.Small + 2);
            UiKit.Place(toggle.Box, new Vector2(0f, 0f), new Vector2(260f, 75f), new Vector2(500f, 130f));

            // Abajo a la derecha: el QR para llevarse la ruta.
            qrPanel = UiKit.NewRect("QR", Root);
            UiKit.Place(qrPanel, new Vector2(1f, 0f), new Vector2(-200f, 215f), new Vector2(400f, 430f));
            Image paper = UiKit.Image(qrPanel, "Papel", Color.white, UiKit.Rounded(24));
            UiKit.Place(paper.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(300f, 300f));
            qrImage = UiKit.NewRect("Codigo", paper.transform).gameObject.AddComponent<RawImage>();
            qrImage.raycastTarget = false;
            UiKit.Stretch(qrImage.rectTransform, 0, 0, 1, 1, 12, 12, 12, 12);
            qrLabel = UiKit.Label(qrPanel, "", 26, Palette.Text, TextAnchor.UpperCenter);
            UiKit.Stretch(qrLabel.rectTransform, 0, 0, 1, 0, 0, 0, 0, -120);

            destination = target == null
                ? App.Data.Node(App.Data.Graph.building != null ? App.Data.Graph.building.defaultDestinationNodeId : "aula_2_2")
                : target.NodeId != null ? App.Data.Node(target.NodeId) : App.Data.NodeForRoom(target.Room);
            Rebuild();
        }

        private void Rebuild()
        {
            // Se conservan giro, inclinación, zoom, desplazamiento y planta aislada al cambiar de ruta.
            float yaw = map != null ? map.Yaw : -25f;
            float pitch = map != null ? map.Pitch : 50f;
            float zoom = map != null ? map.Zoom : 1f;
            Vector2 pan = map != null ? map.PanOffset : Vector2.zero;
            int activeFloor = map != null ? map.ActiveFloor : Map3D.FloorAll;
            if (map != null) Object.Destroy(map.gameObject);
            route = destination != null ? App.Data.RouteTo(destination.id, accessible) : null;
            Rect r = view.rectTransform.rect;
            int w = Mathf.Max(256, Mathf.RoundToInt((r.width > 10f ? r.width : 928f) * 1.25f));
            int h = Mathf.Max(256, Mathf.RoundToInt((r.height > 10f ? r.height : 700f) * 1.25f));
            map = Map3D.Create(App.Data, route, w, h);
            map.Yaw = yaw;
            map.Pitch = pitch;
            map.Zoom = zoom;
            map.PanOffset = pan;
            map.SetActiveFloor(activeFloor);
            view.texture = map.Target;
            UpdateFloorBadge();

            string name = target != null ? target.Label : (destination != null ? destination.nameEs : "Destino");
            if (route != null)
            {
                NodeInfo start = App.Data.Node(route.stops[0].nodeId);
                routeLabel.text = (start != null ? start.nameEs : "Entrada") + "  ›  " + name;
                stopsLabel.text = route.stops.Count + " puntos de paso · " + (accessible ? "por el ascensor" : "por la escalera")
                    + "\n\nEn el móvil sigue la ruta con las fotos y los puntos NFC.";
                ShowQr(route.stops[0].nodeId);
            }
            else
            {
                routeLabel.text = name + (target != null && target.Room != null ? " · " + FloorName(target.Room) : "");
                stopsLabel.text = "En esta demo aún no hay ruta guiada hasta " + Lower(name)
                    + ".\nLa única ruta completa es la del aula 2.2.";
                HideQr();
            }
            toggle.SetText(accessible ? "Ver ruta por escalera" : "Ver ruta con ascensor");
            toggle.Interactable = route != null;
            toggle.gameObject.SetActive(route != null);
        }

        /// <summary>«Aula 1.3» → «el aula 1.3»; «Cafetería» → «la cafetería».</summary>
        private static string Lower(string name)
        {
            if (name.StartsWith("Aula ")) return "el aula " + name.Substring(5);
            string l = name.ToLowerInvariant();
            bool masculine = l == "comedor" || l == "salón de actos";
            bool plural = l == "aseos";
            return (plural ? "los " : masculine ? "el " : "la ") + l;
        }

        private void ShowQr(string startId)
        {
            string payload = TotemConfig.RouteQrPrefix + startId + ">" + destination.id + (accessible ? ":ascensor" : "");
            if (qrTexture != null) Object.Destroy(qrTexture);
            qrTexture = QrTexture.Create(payload);
            qrImage.texture = qrTexture;
            int pin = App.StartRouteBeacon(payload);
            qrLabel.text = "<b>Llévatela al móvil</b>\nEscanéalo con la app o pulsa «Recibir del tótem» (nº <b>" + pin + "</b>)";
            qrPanel.gameObject.SetActive(true);
        }

        private void HideQr()
        {
            App.StopRouteBeacon();
            qrPanel.gameObject.SetActive(false);
        }

        private static string FloorName(string room)
        {
            char c = room.Length > 0 ? room[0] : '?';
            if (c == '0') return "planta baja";
            return c >= '1' && c <= '9' ? "planta " + c : "planta desconocida";
        }

        private void UpdateFloorBadge()
        {
            if (floorLabel == null || map == null) return;
            floorLabel.text = map.ActiveFloorLabel;
            floorLabel.color = map.ActiveFloor == Map3D.FloorAll ? Palette.Text : Palette.AccentWarm;
        }

        private void ResetView()
        {
            if (map == null) return;
            dragging = false;
            twoFistPanning = false;
            panReleasedWait = false;
            map.ResetView();
            UpdateFloorBadge();
            App.Toast("Vista restablecida", 1.6f);
        }

        private void ToggleAccessible()
        {
            accessible = !accessible;
            Rebuild();
        }

        public override bool AllowsLogout { get { return !dragging && !twoFistPanning && !panReleasedWait; } }

        public override void Tick(HandInput hand)
        {
            if (map == null) return;
            bool over = hand.Present && RectTransformUtility.RectangleContainsScreenPoint(view.rectTransform, hand.CursorPixels, null);

            // 1) Dos puños cerrados a la vez: desplazar el mapa. Al soltar cualquiera de los dos se para.
            if (hand.Present && hand.TwoFists && !App.ModalOpen)
            {
                twoFistPanning = true;
                dragging = false;
                panReleasedWait = false;
            }
            else if (twoFistPanning)
            {
                twoFistPanning = false;
                // Si se ha soltado solo un puño y queda el otro cerrado, no pasar de golpe a girar ni salir.
                panReleasedWait = hand.Present && hand.Fist;
            }

            if (!hand.Present || !hand.Fist || App.ModalOpen)
            {
                panReleasedWait = false;
                dragging = false;
            }

            // 2) Un solo puño cerrado sobre el mapa: girar e inclinar la cámara (deteniendo zoom y plantas).
            if (!twoFistPanning && !panReleasedWait && hand.FistStarted && !hand.TwoFists && (over || hand.TwoHands) && !App.ModalOpen)
            {
                dragging = true;
                lastDragScreen = hand.Screen;
            }

            hand.FistGesturesBlocked = dragging || twoFistPanning || panReleasedWait;

            if (twoFistPanning)
            {
                map.Pan(hand.TwoHandPanDelta);
                if (grabLabel != null) grabLabel.text = "Desplazando el mapa · abre un puño para soltarlo";
            }
            else if (dragging)
            {
                Vector2 delta = hand.Screen - lastDragScreen;
                map.Yaw += delta.x * DragYawPerScreen;
                map.Pitch -= delta.y * DragPitchPerScreen;
                if (grabLabel != null) grabLabel.text = "Girando el mapa · abre la mano para soltarlo";
            }
            else if (hand.Present && !hand.Fist && !panReleasedWait)
            {
                map.Zoom *= hand.ZoomFactor;
                map.Yaw += hand.TwoHandTurnDegrees;
                if (hand.FloorStep != 0)
                {
                    map.StepFloor(hand.FloorStep);
                    UpdateFloorBadge();
                }
            }

            lastDragScreen = hand.Screen;
            grabBox.gameObject.SetActive(dragging || twoFistPanning);
        }

        public override void OnExit()
        {
            if (HandInput.I != null) HandInput.I.FistGesturesBlocked = false;
            App.StopRouteBeacon();
            if (qrTexture != null) Object.Destroy(qrTexture);
            qrTexture = null;
            if (map != null) Object.Destroy(map.gameObject);
            map = null;
        }
    }
}
