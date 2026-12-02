using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Totem
{
    /// <summary>
    /// Anuncia la ruta por la red local para que la app la reciba sin escanear el QR.
    ///
    /// Mientras la ventana del QR está abierta (y como mucho <see cref="TotemConfig.BeaconSeconds"/>)
    /// manda unas veces por segundo un paquete UDP de difusión al puerto
    /// <see cref="TotemConfig.BeaconPort"/> con el texto <c>ETSIIT-TOTEM/1 &lt;número&gt; &lt;ruta&gt;</c>.
    /// El número (10-99) sale grande en pantalla para que el usuario compruebe en el móvil que la
    /// ruta recibida es la de este tótem y no la de otro cercano.
    ///
    /// Se llama desde el bucle de <see cref="TotemApp"/>; el envío UDP no bloquea, así que no hace
    /// falta un hilo aparte. Si no hay red no pasa nada: se marca <see cref="NetworkError"/> y el QR
    /// sigue sirviendo.
    /// </summary>
    public class RouteBeacon
    {
        private static readonly System.Random Rng = new System.Random();

        private UdpClient client;
        private byte[] packet;
        private readonly List<IPEndPoint> targets = new List<IPEndPoint>();
        private float nextSend;
        private float until;
        private bool warned;

        /// <summary>Número de comprobación del anuncio actual (10-99).</summary>
        public int Pin { get; private set; }

        /// <summary>Si se está anunciando una ruta ahora mismo.</summary>
        public bool Active { get { return client != null; } }

        /// <summary>Si no se ha podido abrir la red o ha fallado algún envío.</summary>
        public bool NetworkError { get; private set; }

        /// <summary>Si el último anuncio terminó por tiempo (no porque se cerrara la ventana).</summary>
        public bool Expired { get; private set; }

        /// <summary>Paquetes enviados en el anuncio actual (para el modo de depuración).</summary>
        public int SentCount { get; private set; }

        /// <summary>Texto exacto del paquete: <c>ETSIIT-TOTEM/1 47 etsiit-ruta:entrada&gt;aula_2_2</c>.</summary>
        public static string BuildPacket(int pin, string payload)
        {
            return TotemConfig.BeaconHeader + " " + pin + " " + payload;
        }

        /// <summary>Empieza a anunciar la ruta y devuelve el número que hay que enseñar.</summary>
        public int Start(string payload)
        {
            Stop();
            Pin = Rng.Next(10, 100);
            Expired = false;
            NetworkError = false;
            SentCount = 0;
            packet = Encoding.UTF8.GetBytes(BuildPacket(Pin, payload));
            until = Time.unscaledTime + TotemConfig.BeaconSeconds;
            nextSend = 0f;

            try
            {
                client = new UdpClient(AddressFamily.InterNetwork);
                client.EnableBroadcast = true;
            }
            catch (Exception e)
            {
                Fail("no se ha podido abrir el socket UDP: " + e.Message);
                CloseClient();
                return Pin;
            }

            targets.Clear();
            targets.Add(new IPEndPoint(IPAddress.Broadcast, TotemConfig.BeaconPort));
            AddDirectedBroadcasts();
            Debug.Log("[Totem] Anunciando la ruta por la red (número " + Pin + ", " + targets.Count + " destinos)");
            return Pin;
        }

        /// <summary>Envía el paquete cuando toca. Llamar en cada fotograma.</summary>
        public void Tick()
        {
            if (client == null) return;
            float now = Time.unscaledTime;
            if (now > until)
            {
                Stop();
                Expired = true;
                return;
            }
            if (now < nextSend) return;
            nextSend = now + TotemConfig.BeaconInterval;

            bool anySent = false;
            for (int i = 0; i < targets.Count; i++)
            {
                try
                {
                    client.Send(packet, packet.Length, targets[i]);
                    anySent = true;
                }
                catch (Exception e)
                {
                    // Una interfaz sin red no debe impedir enviar por las demás.
                    if (!warned) Debug.LogWarning("[Totem] Fallo al anunciar la ruta en " + targets[i] + ": " + e.Message);
                    warned = true;
                }
            }
            if (anySent) SentCount++;
            NetworkError = !anySent;
        }

        /// <summary>Deja de anunciar (al cerrar la ventana del QR, al salir o al cerrar el tótem).</summary>
        public void Stop()
        {
            if (client != null) Debug.Log("[Totem] Fin del anuncio de la ruta (" + SentCount + " envíos)");
            CloseClient();
        }

        private void CloseClient()
        {
            if (client == null) return;
            try
            {
                client.Close();
            }
            catch (Exception)
            {
                // Al cerrar no hay nada más que hacer.
            }
            client = null;
        }

        private void Fail(string message)
        {
            NetworkError = true;
            if (!warned) Debug.LogWarning("[Totem] Sin red para anunciar la ruta: " + message);
            warned = true;
        }

        /// <summary>
        /// Añade la difusión dirigida de cada red IPv4 activa (p. ej. 192.168.1.255). En Windows, la
        /// difusión general (255.255.255.255) solo sale por una de las tarjetas; así llega también
        /// por la wifi si el equipo tiene además cable o una red virtual.
        /// </summary>
        private void AddDirectedBroadcasts()
        {
            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface nic = interfaces[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    UnicastIPAddressInformationCollection addresses;
                    try { addresses = nic.GetIPProperties().UnicastAddresses; }
                    catch (Exception) { continue; } // Una tarjeta rara no debe dejar sin las demás.
                    foreach (UnicastIPAddressInformation info in addresses)
                    {
                        IPAddress maskAddress;
                        try { maskAddress = info.IPv4Mask; }
                        catch (Exception) { continue; } // En Mono puede fallar con algunas interfaces.
                        if (info.Address.AddressFamily != AddressFamily.InterNetwork || maskAddress == null) continue;
                        byte[] ip = info.Address.GetAddressBytes();
                        byte[] mask = maskAddress.GetAddressBytes();
                        if (ip.Length != 4 || mask.Length != 4) continue;
                        if (ip[0] == 169 && ip[1] == 254) continue; // Sin DHCP: no hay red de verdad.
                        if (mask[0] == 0) continue;
                        byte[] broadcast = new byte[4];
                        for (int b = 0; b < 4; b++) broadcast[b] = (byte)(ip[b] | ~mask[b]);
                        IPEndPoint target = new IPEndPoint(new IPAddress(broadcast), TotemConfig.BeaconPort);
                        if (!targets.Contains(target)) targets.Add(target);
                    }
                }
            }
            catch (Exception e)
            {
                // Hay plataformas sin la lista de interfaces: basta con la difusión general.
                Debug.LogWarning("[Totem] No se han podido listar las redes: " + e.Message);
            }
        }
    }
}
