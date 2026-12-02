using System.Collections.Generic;
using UnityEngine;

namespace Totem
{
    /// <summary>
    /// Estado de la mano principal y gestos detectados en este fotograma.
    ///
    /// Fuente: el Leap Motion si ve alguna mano; si no, el simulador (ratón y teclado) para poder
    /// probar sin sensor. Las pantallas solo leen las propiedades de aquí, nunca el sensor.
    ///
    /// Simulador: el ratón mueve la mano; clic izquierdo o Espacio = puño; clic derecho o W/A/S/D =
    /// desplazar mapa; R/T = subir/bajar planta; teclas 0-5 = dedos; Q/E = girar; rueda o Z/X = zoom;
    /// U/J = pulgar arriba/abajo; flechas arriba/abajo = acercar o alejar la mano (tirar hacia ti).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class HandInput : MonoBehaviour
    {
        public static HandInput I { get; private set; }

        /// <summary>Marco 9:16 donde vive la interfaz (lo asigna <see cref="TotemApp"/>).</summary>
        public RectTransform Frame;

        // --- Estado de la mano ------------------------------------------------------------------
        public bool Present { get; private set; }
        /// <summary>Posición en el marco, de 0 a 1 (0,0 = abajo a la izquierda).</summary>
        public Vector2 Screen { get; private set; }
        /// <summary>Posición de la palma en metros.</summary>
        public Vector3 Palm { get; private set; }
        public float Grab { get; private set; }
        public bool Fist { get; private set; }
        /// <summary>Dedos estirados (0-5).</summary>
        public int Fingers { get; private set; }
        /// <summary>Giro de la muñeca en grados (0 = palma hacia abajo).</summary>
        public float RollDegrees { get; private set; }
        /// <summary>+1 pulgar arriba, -1 pulgar abajo, 0 ninguno.</summary>
        public int Thumb { get; private set; }
        public bool TwoHands { get; private set; }
        /// <summary>True cuando ambas manos están visibles y tienen el puño cerrado a la vez.</summary>
        public bool TwoFists { get; private set; }

        // --- Gestos de este fotograma -----------------------------------------------------------
        /// <summary>-1 deslizar hacia la izquierda, +1 hacia la derecha, 0 nada.</summary>
        public int Swipe { get; private set; }
        public bool FistStarted { get; private set; }
        public bool FistReleased { get; private set; }
        /// <summary>Desplazamiento horizontal (fracción del ancho) con el puño cerrado.</summary>
        public float FistDragDelta { get; private set; }
        /// <summary>Factor de zoom de este fotograma (1 = sin cambio).</summary>
        public float ZoomFactor { get; private set; }
        /// <summary>Grados que han girado las dos manos este fotograma (vistas desde arriba).</summary>
        public float TwoHandTurnDegrees { get; private set; }
        /// <summary>Desplazamiento normalizado de pantalla arrastrando con los dos puños cerrados.</summary>
        public Vector2 TwoHandPanDelta { get; private set; }
        /// <summary>Cambio de planta detectado por diferencia de altura/orientación entre palmas (+1 subir, -1 bajar, 0 nada).</summary>
        public int FloorStep { get; private set; }
        /// <summary>
        /// Lo pone una pantalla mientras usa el puño para otra cosa (arrastrar el mapa): así no
        /// cuenta como gesto de salir ni de tirar hacia ti.
        /// </summary>
        public bool FistGesturesBlocked { get; set; }
        public float LogoutProgress { get; private set; }
        public bool LogoutTriggered { get; private set; }
        public float PullProgress { get; private set; }
        public bool PullTriggered { get; private set; }

        // --- Información --------------------------------------------------------------------------
        public bool UsingSimulator { get; private set; }
        public float LastSeenTime { get; private set; }
        public LeapBridge Leap { get; private set; }
        public float IdleSeconds { get { return Time.unscaledTime - LastSeenTime; } }

        /// <summary>Cuenta como si acabara de verse una mano (para abrir una pantalla sin que salte la inactividad).</summary>
        public void ResetIdle()
        {
            LastSeenTime = Time.unscaledTime;
        }

        /// <summary>Punto de la pantalla (píxeles) bajo el cursor, para comprobar botones.</summary>
        public Vector2 CursorPixels
        {
            get
            {
                if (Frame == null) return Vector2.zero;
                Rect r = Frame.rect;
                Vector3 local = new Vector3(Mathf.Lerp(r.xMin, r.xMax, Screen.x), Mathf.Lerp(r.yMin, r.yMax, Screen.y), 0f);
                return RectTransformUtility.WorldToScreenPoint(null, Frame.TransformPoint(local));
            }
        }

        private bool forceSimulator;
        private int primaryId = int.MinValue;
        private Vector2 smoothScreen;
        private bool hadHand;
        private float previousTwoHandDistance;
        private float previousTwoHandAngle = float.NaN;
        private bool hasPreviousTwoHandMid;
        private bool wasTwoFists;
        private Vector2 smoothTwoHandMid;
        private Vector2 previousTwoHandMid;
        private int floorPoseDir;
        private float floorPoseHold;
        private float lastFloorStepTime = -10f;

        private float lastMouseMove = -100f;
        private Vector2 lastMouse;
        private float simZ;
        private bool simPanActive;
        private Vector2 simPanLastScreen;

        private readonly List<Vector3> swipeHistory = new List<Vector3>(); // (t, x, y)
        private float lastSwipe = -10f;

        private bool fistGestureUsed;
        private float fistStartTime;
        private Vector3 fistStartPalm;
        private Vector2 fistStartScreen;
        private Vector2 previousScreen;


        public static HandInput Create(GameObject host)
        {
            var input = host.AddComponent<HandInput>();
            input.Leap = new LeapBridge(host);
            return input;
        }

        private void OnDestroy()
        {
            if (Leap != null) Leap.Dispose();
        }

        private void Awake()
        {
            I = this;
            LastSeenTime = -1000f;
            ZoomFactor = 1f;
        }

        private void Update()
        {
            ResetFrameEvents();
            if (SimInput.Pressed(SimKey.M)) forceSimulator = !forceSimulator;

            Leap.Poll();
            RawHand primary;
            RawHand secondary;
            int count = PickHands(out primary, out secondary);

            UsingSimulator = count == 0;
            if (count == 0 && !ReadSimulator(out primary)) count = -1;

            if (count < 0)
            {
                SetAbsent();
                return;
            }

            if (!UsingSimulator)
            {
                Vector2 target = new Vector2(
                    Mathf.InverseLerp(TotemConfig.LeapMinX, TotemConfig.LeapMaxX, primary.Palm.x),
                    Mathf.InverseLerp(TotemConfig.LeapMinY, TotemConfig.LeapMaxY, primary.Palm.y));
                if (!hadHand) smoothScreen = target;
                float k = 1f - Mathf.Pow(TotemConfig.CursorSmoothing, Time.unscaledDeltaTime * 60f);
                smoothScreen = Vector2.Lerp(smoothScreen, target, k);
                Screen = smoothScreen;
                ReadZoomFromHands(count, primary, secondary);
            }

            Vector3 palm = primary.Palm;
            if (TotemConfig.InvertLeapZ) palm.z = -palm.z;
            Palm = palm;
            Grab = primary.Grab;
            Fingers = Fist ? Mathf.Min(primary.ExtendedFingers, 1) : primary.ExtendedFingers;
            if (Grab > 0.95f) Fingers = 0;
            float roll = Mathf.Atan2(primary.Normal.x, -primary.Normal.y) * Mathf.Rad2Deg;
            RollDegrees = TotemConfig.InvertRoll ? -roll : roll;
            Thumb = 0;
            if (primary.ThumbExtended && primary.ExtendedFingers <= 2)
            {
                if (primary.ThumbDirection.y > 0.55f) Thumb = 1;
                else if (primary.ThumbDirection.y < -0.55f) Thumb = -1;
            }

            if (!hadHand)
            {
                previousScreen = Screen;
                swipeHistory.Clear();
            }
            Present = true;
            hadHand = true;
            LastSeenTime = Time.unscaledTime;

            UpdateFist();
            UpdateSwipe();
            previousScreen = Screen;
        }

        private void ResetFrameEvents()
        {
            Swipe = 0;
            FistStarted = false;
            FistReleased = false;
            FistDragDelta = 0f;
            ZoomFactor = 1f;
            TwoHandTurnDegrees = 0f;
            TwoHandPanDelta = Vector2.zero;
            FloorStep = 0;
            LogoutTriggered = false;
            PullTriggered = false;
        }

        private void SetAbsent()
        {
            if (Fist) FistReleased = true;
            Present = false;
            Fist = false;
            hadHand = false;
            TwoHands = false;
            TwoFists = false;
            wasTwoFists = false;
            hasPreviousTwoHandMid = false;
            simPanActive = false;
            floorPoseDir = 0;
            floorPoseHold = 0f;
            Thumb = 0;
            Fingers = 0;
            LogoutProgress = 0f;
            PullProgress = 0f;
        }

        private int PickHands(out RawHand primary, out RawHand secondary)
        {
            primary = default(RawHand);
            secondary = default(RawHand);
            IList<RawHand> hands = Leap.Hands;
            if (forceSimulator || hands.Count == 0) return 0;
            int index = -1;
            for (int i = 0; i < hands.Count; i++)
                if (hands[i].Id == primaryId) index = i;
            if (index < 0)
            {
                // Se prefiere la mano derecha como cursor.
                index = 0;
                for (int i = 0; i < hands.Count; i++)
                    if (!hands[i].IsLeft) { index = i; break; }
            }
            int prevPrimaryId = primaryId;
            primary = hands[index];
            if (hands.Count > 1)
            {
                secondary = hands[index == 0 ? 1 : 0];
                // Si la mano secundaria tiene el puño cerrado mientras la principal está abierta
                // (o acaba de abrirse al soltar uno de los dos puños), pasa a ser la principal.
                if (((!Fist && primary.Grab <= TotemConfig.FistOn) || (Fist && primary.Grab <= TotemConfig.FistOff))
                    && secondary.Grab > TotemConfig.FistOn)
                {
                    RawHand tmp = primary;
                    primary = secondary;
                    secondary = tmp;
                }
            }
            if (primary.Id != prevPrimaryId) hadHand = false;
            primaryId = primary.Id;
            return Mathf.Min(hands.Count, 2);
        }

        private void ReadZoomFromHands(int count, RawHand primary, RawHand secondary)
        {
            TwoHands = count >= 2;
            if (!TwoHands)
            {
                TwoFists = false;
                wasTwoFists = false;
                previousTwoHandDistance = 0f;
                previousTwoHandAngle = float.NaN;
                hasPreviousTwoHandMid = false;
                floorPoseDir = 0;
                floorPoseHold = 0f;
                return;
            }

            // Con los DOS puños cerrados a la vez se desplaza el mapa; al soltar cualquiera de los dos se para.
            float grabThreshold = wasTwoFists ? TotemConfig.FistOff : TotemConfig.FistOn;
            bool primaryClosed = primary.Grab > grabThreshold;
            bool secondaryClosed = secondary.Grab > grabThreshold;
            TwoFists = primaryClosed && secondaryClosed;
            wasTwoFists = TwoFists;

            if (TwoFists)
            {
                previousTwoHandDistance = 0f;
                previousTwoHandAngle = float.NaN;
                floorPoseDir = 0;
                floorPoseHold = 0f;

                Vector3 midPalm = 0.5f * (primary.Palm + secondary.Palm);
                Vector2 midScreen = new Vector2(
                    Mathf.InverseLerp(TotemConfig.LeapMinX, TotemConfig.LeapMaxX, midPalm.x),
                    Mathf.InverseLerp(TotemConfig.LeapMinY, TotemConfig.LeapMaxY, midPalm.y));
                if (!hasPreviousTwoHandMid)
                {
                    smoothTwoHandMid = midScreen;
                    previousTwoHandMid = midScreen;
                    hasPreviousTwoHandMid = true;
                }
                else
                {
                    float k = 1f - Mathf.Pow(TotemConfig.CursorSmoothing, Time.unscaledDeltaTime * 60f);
                    smoothTwoHandMid = Vector2.Lerp(smoothTwoHandMid, midScreen, k);
                    Vector2 panDelta = smoothTwoHandMid - previousTwoHandMid;
                    if (panDelta.magnitude < 0.18f) TwoHandPanDelta = panDelta;
                    previousTwoHandMid = smoothTwoHandMid;
                }
                return;
            }

            // Al abrir cualquiera de los dos puños se detiene el desplazamiento de inmediato.
            hasPreviousTwoHandMid = false;

            // Si queda un puño cerrado (un solo puño), se detienen zoom, rotación y cambio de planta.
            if (primary.Grab > TotemConfig.FistOn || secondary.Grab > TotemConfig.FistOn)
            {
                previousTwoHandDistance = 0f;
                previousTwoHandAngle = float.NaN;
                floorPoseDir = 0;
                floorPoseHold = 0f;
                return;
            }

            RawHand leftHand = primary.IsLeft ? primary : secondary;
            RawHand rightHand = primary.IsLeft ? secondary : primary;

            // 1) Cambio de planta: diferencia de altura entre palmas (una palma hacia arriba y otra hacia abajo).
            float dy = rightHand.Palm.y - leftHand.Palm.y;
            bool rightPalmUp = rightHand.Normal.y > 0.28f && leftHand.Normal.y < -0.28f;
            bool leftPalmUp = leftHand.Normal.y > 0.28f && rightHand.Normal.y < -0.28f;
            bool oppositePalms = rightPalmUp || leftPalmUp;

            int poseDir = 0;
            if (oppositePalms)
            {
                if (Mathf.Abs(dy) >= 0.04f) poseDir = dy > 0f ? 1 : -1;
                else poseDir = rightPalmUp ? 1 : -1;
            }
            else if (Mathf.Abs(dy) >= 0.085f)
            {
                poseDir = dy > 0f ? 1 : -1;
            }

            if (poseDir != 0)
            {
                if (poseDir == floorPoseDir) floorPoseHold += Time.unscaledDeltaTime;
                else { floorPoseDir = poseDir; floorPoseHold = Time.unscaledDeltaTime; }

                if (floorPoseHold >= 0.14f && Time.unscaledTime - lastFloorStepTime >= 0.75f)
                {
                    FloorStep = poseDir;
                    lastFloorStepTime = Time.unscaledTime;
                    floorPoseHold = 0f;
                }
                previousTwoHandDistance = Vector3.Distance(primary.Palm, secondary.Palm);
                return;
            }
            else if (Mathf.Abs(dy) < 0.035f)
            {
                floorPoseDir = 0;
                floorPoseHold = 0f;
            }

            // 2) Zoom con las dos manos abiertas (separar / juntar palmas).
            float d = Vector3.Distance(primary.Palm, secondary.Palm);
            if (previousTwoHandDistance > 0.01f && d > 0.01f)
                ZoomFactor = Mathf.Clamp(d / previousTwoHandDistance, 0.85f, 1.18f);
            previousTwoHandDistance = d;

            // 3) Giro con las dos manos abiertas: ángulo de la línea que las une vista desde arriba (X-Z).
            Vector3 left = leftHand.Palm;
            Vector3 right = rightHand.Palm;
            float angle = Mathf.Atan2(right.z - left.z, right.x - left.x) * Mathf.Rad2Deg;
            if (TotemConfig.InvertLeapZ) angle = -angle;
            if (!float.IsNaN(previousTwoHandAngle))
            {
                float delta = Mathf.DeltaAngle(previousTwoHandAngle, angle);
                if (Mathf.Abs(delta) < 25f) TwoHandTurnDegrees = delta; // saltos grandes = manos cruzadas o perdidas
            }
            previousTwoHandAngle = angle;
        }

        /// <summary>Mano simulada con ratón y teclado. Devuelve false si nadie lo está usando.</summary>
        private bool ReadSimulator(out RawHand hand)
        {
            hand = default(RawHand);
            TwoHands = false;
            TwoFists = false;
            wasTwoFists = false;
            if (!SimInput.MousePresent || Frame == null) return false;

            Vector2 mouse = SimInput.MousePosition;
            if ((mouse - lastMouse).sqrMagnitude > 1f || SimInput.AnyActivity || Mathf.Abs(SimInput.Scroll) > 0.01f)
                lastMouseMove = Time.unscaledTime;
            lastMouse = mouse;
            if (Time.unscaledTime - lastMouseMove > 8f) return false;

            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Frame, mouse, null, out local)) return false;
            Rect r = Frame.rect;
            Vector2 s = new Vector2(Mathf.InverseLerp(r.xMin, r.xMax, local.x), Mathf.InverseLerp(r.yMin, r.yMax, local.y));
            if (local.x < r.xMin || local.x > r.xMax || local.y < r.yMin || local.y > r.yMax) return false;
            Screen = s;

            float dt = Time.unscaledDeltaTime;
            if (!SimInput.CtrlHeld && SimInput.Held(SimKey.Up)) simZ += 0.25f * dt;
            else if (!SimInput.CtrlHeld && SimInput.Held(SimKey.Down)) simZ -= 0.25f * dt;
            else simZ = Mathf.MoveTowards(simZ, 0f, 0.1f * dt);
            simZ = Mathf.Clamp(simZ, -0.15f, 0.15f);

            bool fist = SimInput.LeftButton || SimInput.Held(SimKey.Space);
            int fingers = 5;
            if (SimInput.Held(SimKey.Digit0)) fingers = 0;
            if (SimInput.Held(SimKey.Digit1)) fingers = 1;
            if (SimInput.Held(SimKey.Digit2)) fingers = 2;
            if (SimInput.Held(SimKey.Digit3)) fingers = 3;
            if (SimInput.Held(SimKey.Digit4)) fingers = 4;
            if (SimInput.Held(SimKey.Digit5)) fingers = 5;
            if (fist) fingers = 0;

            // Q / E: girar con las dos manos.
            if (SimInput.Held(SimKey.Q)) TwoHandTurnDegrees = -90f * dt;
            if (SimInput.Held(SimKey.E)) TwoHandTurnDegrees = 90f * dt;

            bool thumbUp = SimInput.Held(SimKey.U);
            bool thumbDown = SimInput.Held(SimKey.J);

            hand.Id = -1;
            hand.Palm = new Vector3(
                Mathf.Lerp(TotemConfig.LeapMinX, TotemConfig.LeapMaxX, s.x),
                Mathf.Lerp(TotemConfig.LeapMinY, TotemConfig.LeapMaxY, s.y),
                simZ);
            hand.Normal = new Vector3(0f, -1f, 0f);
            hand.Grab = fist || thumbUp || thumbDown ? 1f : 0f;
            hand.ExtendedFingers = thumbUp || thumbDown ? 1 : fingers;
            hand.ThumbExtended = thumbUp || thumbDown;
            hand.ThumbDirection = thumbUp ? Vector3.up : (thumbDown ? Vector3.down : Vector3.zero);
            if (thumbUp || thumbDown) hand.Grab = 0.7f; // pulgar fuera: no cuenta como puño

            float zoom = 1f + 0.12f * SimInput.Scroll;
            if (SimInput.Held(SimKey.Z)) zoom *= 1f + 1.2f * dt;
            if (SimInput.Held(SimKey.X)) zoom /= 1f + 1.2f * dt;
            ZoomFactor = zoom;

            // Desplazamiento (clic derecho arrastrando o W/A/S/D → simula dos puños cerrados) y cambio de planta (R/T).
            Vector2 keyPan = Vector2.zero;
            if (!fist)
            {
                if (SimInput.Held(SimKey.D)) keyPan.x -= 0.55f * dt;
                if (SimInput.Held(SimKey.A)) keyPan.x += 0.55f * dt;
                if (SimInput.Held(SimKey.W)) keyPan.y -= 0.55f * dt;
                if (SimInput.Held(SimKey.S)) keyPan.y += 0.55f * dt;

                if (SimInput.Pressed(SimKey.R)) FloorStep = 1;
                else if (SimInput.Pressed(SimKey.T)) FloorStep = -1;
            }

            if (SimInput.RightButton)
            {
                TwoFists = true;
                if (simPanActive) TwoHandPanDelta += s - simPanLastScreen;
                simPanActive = true;
                simPanLastScreen = s;
            }
            else
            {
                simPanActive = false;
                if (keyPan.sqrMagnitude > 0f)
                {
                    TwoFists = true;
                    TwoHandPanDelta += keyPan;
                }
            }

            return true;
        }

        private void UpdateFist()
        {
            bool wasFist = Fist;
            Fist = wasFist ? Grab > TotemConfig.FistOff : Grab > TotemConfig.FistOn;
            if (Fist && !wasFist)
            {
                FistStarted = true;
                fistGestureUsed = false;
                fistStartTime = Time.unscaledTime;
                fistStartPalm = Palm;
                fistStartScreen = Screen;
            }
            if (!Fist && wasFist) FistReleased = true;

            if (!Fist)
            {
                LogoutProgress = 0f;
                PullProgress = 0f;
                return;
            }

            FistDragDelta = Screen.x - previousScreen.x;
            if (fistGestureUsed || FistGesturesBlocked)
            {
                LogoutProgress = 0f;
                PullProgress = 0f;
                return;
            }

            // Salir: bajar el puño despacio, sin moverse mucho a los lados.
            float drop = fistStartScreen.y - Screen.y;
            float side = Mathf.Abs(Screen.x - fistStartScreen.x);
            LogoutProgress = side < 0.15f ? Mathf.Clamp01(drop / TotemConfig.LogoutDrop) : 0f;
            if (side >= 0.15f)
            {
                // Se está arrastrando tarjetas: empieza de nuevo desde aquí.
                fistStartScreen = Screen;
                fistStartTime = Time.unscaledTime;
            }
            if (LogoutProgress >= 1f)
            {
                fistGestureUsed = true;
                if (Time.unscaledTime - fistStartTime >= TotemConfig.LogoutMinSeconds) LogoutTriggered = true;
            }

            // Tirar hacia ti (Z baja).
            float pull = fistStartPalm.z - Palm.z;
            PullProgress = Mathf.Clamp01(pull / TotemConfig.PullDistance);
            if (PullProgress >= 1f && !fistGestureUsed)
            {
                fistGestureUsed = true;
                PullTriggered = true;
            }
        }

        private void UpdateSwipe()
        {
            float now = Time.unscaledTime;
            if (Fist)
            {
                swipeHistory.Clear();
                return;
            }
            swipeHistory.Add(new Vector3(now, Screen.x, Screen.y));
            while (swipeHistory.Count > 0 && now - swipeHistory[0].x > TotemConfig.SwipeWindow) swipeHistory.RemoveAt(0);
            if (swipeHistory.Count < 2 || now - lastSwipe < TotemConfig.SwipeCooldown) return;
            Vector3 old = swipeHistory[0];
            float dx = Screen.x - old.y;
            float dy = Screen.y - old.z;
            if (Mathf.Abs(dx) > TotemConfig.SwipeDistance && Mathf.Abs(dy) < Mathf.Abs(dx) * 0.7f)
            {
                Swipe = dx > 0 ? 1 : -1;
                lastSwipe = now;
                swipeHistory.Clear();
            }
        }


        /// <summary>Texto corto para la barra de estado.</summary>
        public string SourceLabel
        {
            get
            {
                if (forceSimulator) return "Simulador (M para volver al Leap)";
                switch (Leap.Status)
                {
                    case LeapBridge.State.PluginMissing: return "Simulador · plugin Ultraleap no instalado";
                    case LeapBridge.State.NoService: return "Simulador · esperando al servicio Leap Motion";
                    case LeapBridge.State.NoSensor: return "Simulador · conecta el Leap Motion";
                    case LeapBridge.State.NoDevice: return UsingSimulator && Present ? "Simulador · Leap sin manos" : "Leap Motion · acerca la mano";
                    default: return UsingSimulator ? "Simulador" : "Leap Motion";
                }
            }
        }
    }
}
