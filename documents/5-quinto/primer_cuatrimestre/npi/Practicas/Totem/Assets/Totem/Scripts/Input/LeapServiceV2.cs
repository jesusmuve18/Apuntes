using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Totem
{
    /// <summary>
    /// Lee las manos del servicio de Leap Motion v2 (el software «Leap Motion Orion/2.3.1» que va con
    /// el primer Leap Motion Controller) por su WebSocket local, <c>ws://127.0.0.1:6437/v6.json</c>.
    /// No hace falta ningún plugin ni DLL: el servicio manda cada fotograma en JSON.
    ///
    /// Un hilo aparte recibe los mensajes y guarda solo el último; el hilo principal lo interpreta en
    /// <see cref="Read"/>. Si el servicio no está o se cae, se reintenta cada pocos segundos.
    /// Para probar sin sensor se puede arrancar con <c>-leapws ws://127.0.0.1:6440/v6.json</c>
    /// contra un servicio simulado.
    /// </summary>
    public class LeapServiceV2
    {
        public enum Link { Connecting, NoDevice, Ready }

        private readonly Uri uri;
        private readonly object gate = new object();
        private string latestFrame;
        private bool frameIsNew;
        private volatile bool running = true;
        private volatile bool connected;
        private volatile bool deviceAttached = true;
        private float lastFrameTime = -100f;
        private float lastHandTime = -100f;
        private readonly Thread thread;
        private string lastError;

        public Link Status { get; private set; }
        public string Url { get { return uri.ToString(); } }
        public string ServiceVersion { get; private set; }

        public LeapServiceV2(string url)
        {
            uri = new Uri(url);
            Status = Link.Connecting;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Name = "Leap v2";
            thread.Start();
        }

        public void Stop()
        {
            running = false;
        }

        /// <summary>Rellena <paramref name="hands"/> con el último fotograma recibido.</summary>
        public void Read(List<RawHand> hands)
        {
            string json = null;
            lock (gate)
            {
                if (frameIsNew)
                {
                    json = latestFrame;
                    frameIsNew = false;
                }
            }

            float now = Time.unscaledTime;
            if (json != null)
            {
                lastFrameTime = now;
                Parse(json, hands);
                if (hands.Count > 0) lastHandTime = now;
            }
            else if (now - lastFrameTime > 0.25f)
            {
                hands.Clear(); // Sin fotogramas recientes: no hay mano.
            }

            if (!connected) Status = Link.Connecting;
            else if (!deviceAttached || now - lastFrameTime > 1f) Status = Link.NoDevice;
            else Status = Link.Ready;
        }

        public bool SawHandRecently { get { return Time.unscaledTime - lastHandTime < 5f; } }

        private void Parse(string json, List<RawHand> hands)
        {
            V2Frame frame;
            try
            {
                frame = JsonUtility.FromJson<V2Frame>(json);
            }
            catch (Exception)
            {
                return;
            }
            if (frame == null || frame.hands == null) return;

            hands.Clear();
            for (int i = 0; i < frame.hands.Length; i++)
            {
                V2Hand src = frame.hands[i];
                RawHand h = new RawHand();
                h.Id = src.id;
                h.IsLeft = src.type == "left";
                h.Palm = ToUnity(src.palmPosition, 0.001f);
                h.Velocity = ToUnity(src.palmVelocity, 0.001f);
                h.Normal = ToUnity(src.palmNormal, 1f);
                h.Grab = src.grabStrength;
                h.Pinch = src.pinchStrength;
                if (frame.pointables != null)
                {
                    for (int p = 0; p < frame.pointables.Length; p++)
                    {
                        V2Pointable f = frame.pointables[p];
                        if (f.handId != src.id || f.tool) continue;
                        if (f.extended) h.ExtendedFingers++;
                        if (f.type == 0)
                        {
                            h.ThumbExtended = f.extended;
                            h.ThumbDirection = ToUnity(f.direction, 1f);
                        }
                    }
                }
                hands.Add(h);
            }
        }

        /// <summary>
        /// Del sistema del Leap (milímetros, mano derecha: x a la derecha, y arriba, z hacia el
        /// usuario) al de Unity que usa el plugin (metros, mano izquierda: z hacia delante).
        /// </summary>
        private static Vector3 ToUnity(float[] v, float scale)
        {
            if (v == null || v.Length < 3) return Vector3.zero;
            return new Vector3(v[0] * scale, v[1] * scale, -v[2] * scale);
        }

        // ---------------------------------------------------------------- hilo de red

        private void Run()
        {
            byte[] buffer = new byte[64 * 1024];
            StringBuilder message = new StringBuilder();
            while (running)
            {
                ClientWebSocket socket = new ClientWebSocket();
                try
                {
                    socket.ConnectAsync(uri, CancellationToken.None).Wait(3000);
                    if (socket.State != WebSocketState.Open) throw new Exception("sin conexión");
                    connected = true;
                    lastError = null;
                    Debug.Log("[Totem] Conectado al servicio Leap v2 en " + uri);
                    // Recibir fotogramas aunque el tótem no tenga el foco del sistema.
                    Send(socket, "{\"background\": true}");
                    Send(socket, "{\"focused\": true}");
                    Send(socket, "{\"enableGestures\": false}");

                    while (running && socket.State == WebSocketState.Open)
                    {
                        message.Length = 0;
                        WebSocketReceiveResult result;
                        do
                        {
                            var task = socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                            // Sin sensor el servicio no manda nada: se espera sin cortar la conexión.
                            while (!task.Wait(500))
                                if (!running) return;
                            result = task.Result;
                            if (result.MessageType == WebSocketMessageType.Close) throw new Exception("cerrado");
                            message.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                        } while (!result.EndOfMessage);
                        Handle(message.ToString());
                    }
                }
                catch (Exception e)
                {
                    // Servicio parado o conexión caída: se reintenta. Solo se avisa una vez por motivo.
                    Exception inner = e is AggregateException && e.InnerException != null ? e.InnerException : e;
                    string why = inner.GetType().Name + ": " + inner.Message;
                    if (why != lastError) Debug.Log("[Totem] Leap v2 sin conexión (" + why + "); se reintenta.");
                    lastError = why;
                }
                finally
                {
                    connected = false;
                    try { socket.Dispose(); } catch (Exception) { }
                }
                if (running) Thread.Sleep(2000);
            }
        }

        private void Handle(string text)
        {
            if (text.IndexOf("\"hands\"", StringComparison.Ordinal) >= 0)
            {
                lock (gate)
                {
                    latestFrame = text;
                    frameIsNew = true;
                }
                deviceAttached = true;
                return;
            }
            if (text.IndexOf("\"serviceVersion\"", StringComparison.Ordinal) >= 0)
            {
                try { ServiceVersion = JsonUtility.FromJson<V2Version>(text).serviceVersion; } catch (Exception) { }
                return;
            }
            if (text.IndexOf("deviceEvent", StringComparison.Ordinal) >= 0)
            {
                // {"event":{"type":"deviceEvent","state":{"attached":false,...}}}
                deviceAttached = text.IndexOf("\"attached\":true", StringComparison.Ordinal) >= 0
                                 || text.IndexOf("\"attached\": true", StringComparison.Ordinal) >= 0;
            }
        }

        private static void Send(ClientWebSocket socket, string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, CancellationToken.None).Wait(1000);
        }

        // ---------------------------------------------------------------- formato JSON (protocolo v6)

#pragma warning disable 0649
        [Serializable]
        private class V2Version
        {
            public string serviceVersion;
        }

        [Serializable]
        private class V2Frame
        {
            public V2Hand[] hands;
            public V2Pointable[] pointables;
        }

        [Serializable]
        private class V2Hand
        {
            public int id;
            public string type;
            public float[] palmPosition;
            public float[] palmNormal;
            public float[] palmVelocity;
            public float grabStrength;
            public float pinchStrength;
        }

        [Serializable]
        private class V2Pointable
        {
            public int id;
            public int handId;
            public int type;
            public bool extended;
            public bool tool;
            public float[] direction;
        }
#pragma warning restore 0649
    }
}
