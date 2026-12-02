using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Totem
{
    /// <summary>
    /// Inicio de sesión con el móvil por internet, sin red local común: el tótem enseña un QR con
    /// un enlace a una página (<see cref="TotemConfig.LoginPageUrl"/>) con un canal aleatorio del
    /// servicio público de avisos ntfy.sh. Al abrirla con la cámara del móvil, la página publica el
    /// aviso «entrar» en ese canal y enseña «Sesión iniciada»; con la app, es la app quien lo publica.
    /// El tótem está suscrito al canal y entra con la cuenta de demostración en cuanto le llega. El móvil puede ir por datos y el PC por eduroam.
    ///
    /// El canal cambia cada vez que se enseña el QR, así que uno viejo no sirve. Por el servicio
    /// solo pasa el nombre aleatorio del canal y la palabra «entrar»: ningún dato personal.
    /// Es una simulación: quien lo escanee entra siempre con la misma cuenta.
    /// </summary>
    public class LoginRelay
    {
        private static readonly System.Random Rng = new System.Random();

        private string topic;
        private long since;
        private UnityWebRequest request;
        private float retryAt = -1f;
        private bool scanned;

        /// <summary>Enlace que va en el QR.</summary>
        public string Url { get; private set; }

        /// <summary>True mientras hay suscripción abierta con el servicio.</summary>
        public bool Connected { get; private set; }

        /// <summary>Último problema de conexión (vacío si va bien).</summary>
        public string Problem { get; private set; }

        public void Start()
        {
            Stop();
            var sb = new StringBuilder("etsiit-totem-");
            for (int i = 0; i < 16; i++) sb.Append("0123456789abcdef"[Rng.Next(16)]);
            topic = sb.ToString();
            since = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 5;
            Url = TotemConfig.LoginPageUrl + "?c=" + topic;
            Problem = "";
            scanned = false;
            Subscribe();
            Debug.Log("[Totem] Inicio de sesión por QR en " + Url);
        }

        /// <summary>Hay que llamarlo cada fotograma: reconecta si se corta.</summary>
        public void Tick()
        {
            if (topic == null) return;
            if (request != null && request.isDone)
            {
                Connected = false;
                Problem = request.result == UnityWebRequest.Result.Success ? "" : request.error;
                if (Problem.Length > 0) Debug.Log("[Totem] Aviso de inicio de sesión sin conexión: " + Problem);
                request.Dispose();
                request = null;
                retryAt = Time.unscaledTime + 3f;
            }
            if (request == null && retryAt > 0f && Time.unscaledTime > retryAt) Subscribe();
        }

        /// <summary>True una sola vez cuando alguien ha abierto el enlace del QR.</summary>
        public bool ConsumeScan()
        {
            if (!scanned) return false;
            scanned = false;
            return true;
        }

        public void Stop()
        {
            topic = null;
            Url = null;
            Connected = false;
            retryAt = -1f;
            if (request != null)
            {
                request.Abort();
                request.Dispose();
                request = null;
            }
        }

        private void Subscribe()
        {
            retryAt = -1f;
            // Flujo de avisos en JSON, uno por línea; «since» recupera los que llegaran mientras
            // se reconectaba.
            string url = TotemConfig.LoginRelayBase + "/" + topic + "/json?since=" + since;
            request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET);
            request.downloadHandler = new LineHandler(OnLine);
            request.timeout = 0; // conexión larga
            request.SendWebRequest();
            Connected = true;
        }

        private void OnLine(string line)
        {
            // {"id":"…","time":…,"event":"message","topic":"etsiit-totem-…","message":"entrar"}
            if (line.IndexOf("\"event\":\"message\"", StringComparison.Ordinal) < 0) return;
            if (line.IndexOf("\"message\":\"entrar\"", StringComparison.Ordinal) < 0) return;
            if (topic == null || line.IndexOf(topic, StringComparison.Ordinal) < 0) return;
            scanned = true;
        }

        /// <summary>Va partiendo en líneas lo que llega del flujo (sin esperar a que termine).</summary>
        private class LineHandler : DownloadHandlerScript
        {
            private readonly Action<string> onLine;
            private readonly StringBuilder pending = new StringBuilder();

            public LineHandler(Action<string> onLine) : base(new byte[4096])
            {
                this.onLine = onLine;
            }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (data == null || dataLength <= 0) return true;
                pending.Append(Encoding.UTF8.GetString(data, 0, dataLength));
                int nl;
                while ((nl = IndexOfNewline()) >= 0)
                {
                    string line = pending.ToString(0, nl).Trim();
                    pending.Remove(0, nl + 1);
                    if (line.Length > 0) onLine(line);
                }
                return true;
            }

            private int IndexOfNewline()
            {
                for (int i = 0; i < pending.Length; i++)
                    if (pending[i] == '\n') return i;
                return -1;
            }
        }
    }
}
