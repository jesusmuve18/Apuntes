using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Totem
{
    /// <summary>Una mano tal como la da el Leap Motion (metros, coordenadas de Unity).</summary>
    public struct RawHand
    {
        public int Id;
        public bool IsLeft;
        public Vector3 Palm;
        public Vector3 Velocity;
        public Vector3 Normal;
        public float Grab;
        public float Pinch;
        public int ExtendedFingers;
        public bool ThumbExtended;
        public Vector3 ThumbDirection;
    }

    /// <summary>
    /// De dónde salen las manos del sensor:
    /// <list type="bullet">
    /// <item>Si está el plugin de Ultraleap (Gemini, versiones 6 y 7), se usa por reflexión, así que
    /// el proyecto compila igual sin él.</item>
    /// <item>Si no, se lee el servicio de Leap Motion v2 (el software del primer Leap Motion) por su
    /// WebSocket local (<see cref="LeapServiceV2"/>).</item>
    /// </list>
    /// Mientras no hay mano del sensor, <see cref="HandInput"/> usa el simulador de ratón y teclado.
    /// </summary>
    public class LeapBridge
    {
        /// <summary>
        /// PluginMissing: ni plugin ni servicio v2. NoService: esperando al servicio v2.
        /// NoSensor: servicio v2 sin sensor conectado. NoDevice: sensor listo, sin manos.
        /// Tracking: hay manos.
        /// </summary>
        public enum State { PluginMissing, NoService, NoSensor, NoDevice, Tracking }

        private static readonly string[] ProviderTypes =
        {
            "Leap.LeapServiceProvider",
            "Leap.Unity.LeapServiceProvider",
        };

        private readonly Component provider;
        private readonly LeapServiceV2 service;
        private readonly PropertyInfo currentFrame;
        private readonly List<RawHand> hands = new List<RawHand>();
        private float lastHandTime = -100f;

        public State Status { get; private set; }
        public IList<RawHand> Hands { get { return hands; } }
        public string ProviderName { get; private set; }

        public LeapBridge(GameObject host)
        {
            // «-leapws <url>» en la línea de órdenes manda aunque esté el plugin: así se puede probar
            // con el servicio simulado (Tools/leap_v2_simulado.py) en cualquier equipo.
            string forced = CommandLineServiceUrl();
            Type type = forced != null && forced.Length > 0 ? null : FindType(ProviderTypes);
            if (type == null)
            {
                string url = ServiceUrl();
                if (url.Length == 0)
                {
                    Status = State.PluginMissing;
                    Debug.Log("[Totem] Sin plugin de Ultraleap ni servicio v2: se usa el simulador (ratón y teclado).");
                    return;
                }
                service = new LeapServiceV2(url);
                ProviderName = "servicio Leap v2";
                Status = State.NoService;
                Debug.Log("[Totem] Plugin de Ultraleap no instalado: se lee el servicio Leap Motion v2 en " + url);
                return;
            }
            ProviderName = type.FullName;
            provider = host.GetComponent(type);
            if (provider == null) provider = host.AddComponent(type);
            currentFrame = type.GetProperty("CurrentFrame", BindingFlags.Public | BindingFlags.Instance);
            Status = State.NoDevice;
            Debug.Log("[Totem] Usando " + type.FullName);
        }

        /// <summary>Dirección del servicio v2: <c>-leapws &lt;url&gt;</c> en la línea de órdenes o la de TotemConfig.</summary>
        private static string ServiceUrl()
        {
            string url = CommandLineServiceUrl();
            return url != null ? url : TotemConfig.LeapServiceUrl;
        }

        /// <summary>Valor de <c>-leapws</c> («» si es «off»); null si no se ha pasado.</summary>
        private static string CommandLineServiceUrl()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-leapws") return args[i + 1] == "off" ? "" : args[i + 1];
            return null;
        }

        public void Dispose()
        {
            if (service != null) service.Stop();
        }

        /// <summary>Lee las manos del último fotograma del sensor.</summary>
        public void Poll()
        {
            if (service != null)
            {
                service.Read(hands);
                if (service.Status == LeapServiceV2.Link.Connecting) Status = State.NoService;
                else if (service.Status == LeapServiceV2.Link.NoDevice) Status = State.NoSensor;
                else Status = service.SawHandRecently ? State.Tracking : State.NoDevice;
                return;
            }
            hands.Clear();
            if (provider == null || currentFrame == null) return;
            object frame = null;
            try
            {
                frame = currentFrame.GetValue(provider, null);
            }
            catch (Exception)
            {
                // El servicio aún no está listo.
            }
            if (frame == null) return;

            IEnumerable list = Get(frame, "Hands") as IEnumerable;
            if (list == null) return;
            foreach (object hand in list)
            {
                if (hand == null) continue;
                hands.Add(ReadHand(hand));
            }
            if (hands.Count > 0) lastHandTime = Time.unscaledTime;
            Status = Time.unscaledTime - lastHandTime < 5f ? State.Tracking : State.NoDevice;
        }

        private static RawHand ReadHand(object hand)
        {
            var h = new RawHand
            {
                Id = ToInt(Get(hand, "Id")),
                IsLeft = ToBool(Get(hand, "IsLeft")),
                Palm = ToVector(Get(hand, "PalmPosition")),
                Velocity = ToVector(Get(hand, "PalmVelocity")),
                Normal = ToVector(Get(hand, "PalmNormal")),
                Grab = ToFloat(Get(hand, "GrabStrength")),
                Pinch = ToFloat(Get(hand, "PinchStrength")),
            };
            IEnumerable fingers = (Get(hand, "Fingers") ?? Get(hand, "fingers")) as IEnumerable;
            if (fingers != null)
            {
                foreach (object finger in fingers)
                {
                    if (finger == null) continue;
                    bool extended = ToBool(Get(finger, "IsExtended"));
                    if (extended) h.ExtendedFingers++;
                    object type = Get(finger, "Type");
                    bool isThumb = type != null && Convert.ToInt32(type) == 0;
                    if (isThumb)
                    {
                        h.ThumbExtended = extended;
                        h.ThumbDirection = ToVector(Get(finger, "Direction"));
                    }
                }
            }
            return h;
        }

        private static Type FindType(string[] names)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (string name in names)
                {
                    Type t = asm.GetType(name, false);
                    if (t != null && typeof(Component).IsAssignableFrom(t)) return t;
                }
            }
            return null;
        }

        /// <summary>Valor de un campo o propiedad pública (las versiones del plugin usan ambos).</summary>
        private static object Get(object target, string name)
        {
            if (target == null) return null;
            Type t = target.GetType();
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            FieldInfo f = t.GetField(name, flags);
            if (f != null) return f.GetValue(target);
            PropertyInfo p = t.GetProperty(name, flags);
            if (p != null && p.GetIndexParameters().Length == 0)
            {
                try
                {
                    return p.GetValue(target, null);
                }
                catch (Exception)
                {
                    return null;
                }
            }
            return null;
        }

        private static Vector3 ToVector(object v)
        {
            if (v == null) return Vector3.zero;
            if (v is Vector3) return (Vector3)v;
            // Versiones antiguas: Leap.Vector con campos x, y, z.
            return new Vector3(ToFloat(Get(v, "x")), ToFloat(Get(v, "y")), ToFloat(Get(v, "z")));
        }

        private static float ToFloat(object v)
        {
            if (v == null) return 0f;
            try
            {
                return Convert.ToSingle(v);
            }
            catch (Exception)
            {
                return 0f;
            }
        }

        private static int ToInt(object v)
        {
            if (v == null) return 0;
            try
            {
                return Convert.ToInt32(v);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static bool ToBool(object v)
        {
            return v is bool && (bool)v;
        }
    }
}
