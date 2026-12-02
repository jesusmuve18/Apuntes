using UnityEngine;

namespace Totem
{
    /// <summary>
    /// Ajustes del tótem en un solo sitio. Si algo va al revés con el Leap Motion (eje, giro…),
    /// se cambia aquí.
    /// </summary>
    public static class TotemConfig
    {
        // --- Pantalla -------------------------------------------------------------------------
        /// <summary>Resolución de diseño: pantalla vertical 9:16. Todo se coloca en este marco.</summary>
        public static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        // --- Zona útil del Leap Motion (metros, en coordenadas de Unity) ------------------------
        // El sensor va tumbado mirando hacia arriba, delante de la pantalla.
        // X: izquierda/derecha, Y: altura sobre el sensor, Z: hacia la pantalla (+) o hacia ti (-).
        public const float LeapMinX = -0.16f;
        public const float LeapMaxX = 0.16f;
        public const float LeapMinY = 0.12f;
        public const float LeapMaxY = 0.40f;

        /// <summary>
        /// Servicio del Leap Motion v2 (primer Leap Motion, software 2.3.1) que se lee si no está el
        /// plugin de Ultraleap. Se cambia al arrancar con <c>-leapws &lt;url&gt;</c> (<c>off</c> lo desactiva).
        /// </summary>
        public const string LeapServiceUrl = "ws://127.0.0.1:6437/v6.json";

        /// <summary>Pon a true si al acercar la mano hacia ti el valor de Z sube en vez de bajar.</summary>
        public static readonly bool InvertLeapZ = false;

        /// <summary>Pon a true si al girar la muñeca el mapa gira al revés.</summary>
        public static readonly bool InvertRoll = false;

        /// <summary>Suavizado del cursor (0 = sin suavizar, 0.9 = muy suave).</summary>
        public const float CursorSmoothing = 0.55f;

        // --- Gestos ---------------------------------------------------------------------------
        public const float DwellSeconds = 1.2f;
        public const float FingerHoldSeconds = 1.3f;
        public const float ThumbHoldSeconds = 1.0f;

        /// <summary>Puño: se cierra por encima de este valor y se abre por debajo del segundo.</summary>
        public const float FistOn = 0.8f;
        public const float FistOff = 0.5f;

        /// <summary>Deslizamiento rápido: fracción del ancho recorrida en <see cref="SwipeWindow"/>.</summary>
        public const float SwipeDistance = 0.26f;
        public const float SwipeWindow = 0.28f;
        public const float SwipeCooldown = 0.6f;

        /// <summary>Salir: puño cerrado y bajar la mano esta fracción de la altura, sin prisa.</summary>
        public const float LogoutDrop = 0.30f;
        public const float LogoutMinSeconds = 0.8f;

        /// <summary>Tirar de la ruta hacia ti (metros) con el puño cerrado.</summary>
        public const float PullDistance = 0.07f;


        // --- Sesión ---------------------------------------------------------------------------
        public const float IdleSeconds = 30f;
        public const float IdleWarningSeconds = 20f;

        // --- Enlace con la app ----------------------------------------------------------------
        /// <summary>Prefijo del QR de ruta que entiende la app ETSIIT Smart Campus.</summary>
        public const string RouteQrPrefix = "etsiit-ruta:";

        /// <summary>Puerto UDP en el que la app escucha la ruta anunciada por la red local.</summary>
        public const int BeaconPort = 47474;
        /// <summary>Servicio público de avisos por el que el móvil avisa al tótem al escanear el QR de inicio de sesión.</summary>
        public const string LoginRelayBase = "https://ntfy.sh";

        /// <summary>
        /// Página que abre el QR de inicio de sesión (GitHub Pages, código en Tools/pagina-login): publica
        /// el aviso en ntfy.sh y enseña «Sesión iniciada» en el móvil en vez de la respuesta técnica de ntfy.
        /// </summary>
        public const string LoginPageUrl = "https://jugabe.dev/etsiit-totem-login/";

        // Cuenta de demostración con la que entra quien escanea el QR de inicio de sesión.
        public const int DemoYear = 1;
        public const char DemoGroup = 'A';
        public const int DemoSubgroup = 2;

        /// <summary>Cabecera del paquete: <c>ETSIIT-TOTEM/1 &lt;número&gt; &lt;ruta&gt;</c>.</summary>
        public const string BeaconHeader = "ETSIIT-TOTEM/1";

        /// <summary>Segundos entre envíos (unas tres veces por segundo).</summary>
        public const float BeaconInterval = 0.33f;

        /// <summary>Tiempo máximo anunciando una ruta, aunque la ventana del QR siga abierta.</summary>
        public const float BeaconSeconds = 60f;
    }

    /// <summary>
    /// Colores y tamaños de texto del tótem: la identidad visual compartida con la app.
    /// Fondo de tinta granate muy oscura con un degradado suave, texto blanco roto, un acento rojo
    /// apagado y un
    /// arena cálido para lo destacado. Todos los textos pasan de 4,5:1 sobre su fondo (la mayoría
    /// de 7:1) para leerse a metro y medio.
    /// </summary>
    public static class Palette
    {
        // Fondo y superficies (de más hondo a más cerca).
        public static readonly Color BackgroundTop = Hex(0x1E1516);
        public static readonly Color BackgroundBottom = Hex(0x100B0C);
        public static readonly Color Surface = Hex(0x281D1F);
        public static readonly Color SurfaceHigh = Hex(0x362729);
        public static readonly Color MapBackground = Hex(0x150F10);

        // Color con significado.
        public static readonly Color Accent = Hex(0xE0857C);     // rojo apagado: acción principal, selección
        public static readonly Color AccentWarm = Hex(0xE8B98E); // arena: destacado, destino
        public static readonly Color Danger = Hex(0xEE9F7F);     // óxido suave: salir, error (distinto del acento)
        public static readonly Color Success = Hex(0x9BC89F);    // verde suave: correcto, salida de la ruta

        // Texto.
        public static readonly Color Text = Hex(0xF3ECEB);
        public static readonly Color TextMuted = Hex(0xB39F9E);
        /// <summary>Texto oscuro para poner encima de los colores claros (acento, arena…).</summary>
        public static readonly Color Ink = Hex(0x1E0F0F);

        // Profundidad: sombras, filo de luz y velo de las ventanas.
        public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.45f);
        public static readonly Color ShadowAmbient = new Color(0f, 0f, 0f, 0.30f);
        public static readonly Color ShadowKey = new Color(0f, 0f, 0f, 0.42f);
        /// <summary>Filo claro de las tarjetas: más intenso arriba (luz cenital), casi nada abajo.</summary>
        public static readonly Color Edge = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color Scrim = Hex(0x0B0707, 0.80f);

        /// <summary>
        /// Opacidad de las superficies "de cristal" sin sombra (la barra de ayuda): dejan ver un poco
        /// las luces del fondo. Las tarjetas con sombra son opacas para que la sombra no las ensucie.
        /// </summary>
        public const float Glass = 0.78f;

        public const int Title = 76;
        public const int Heading = 56;
        public const int Body = 42;
        public const int Small = 32;

        public static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
