# Tótem ETSIIT (Leap Motion)

Segunda práctica de *Nuevos Paradigmas de Interacción*: un tótem de información para el
vestíbulo de la ETSIIT. Es una pantalla grande vertical que se maneja sin tocarla, con la mano
sobre un **Leap Motion** (el original). Se enlaza con la app Android **ETSIIT Smart Campus**:
la ruta que se consulta en el tótem se manda al móvil con un QR o por la wifi.

Proyecto de **Unity 6.3 LTS**. No usa escenas ni prefabs montados a mano: al darle a *Play* se
crea toda la interfaz por código (`TotemApp`), así que no hay nada que se pueda desconfigurar
en el inspector.

## Qué hace

| Función | Cómo se usa |
| --- | --- |
| Cursor de la mano | La mano se ve siempre como un círculo. Encima, cinco puntos que se encienden con los dedos estirados. |
| Pulsar botones | Dejar el círculo quieto sobre el botón hasta que se llena el anillo (permanencia, 1,2 s). |
| Tutorial en reposo | Tras 30 s sin nadie (aviso a los 20 s) vuelve a la pantalla de inicio, que enseña los gestos en bucle. |
| Identificarse | Un **QR** que se escanea con el móvil (con la app o con la cámara; va por internet): entra con tu cuenta y el horario sale ya con tu curso y grupo (ver *Inicio de sesión con el móvil*). O **Entrar como invitado** dejando la mano encima; entonces el horario pregunta el curso. |
| Menú en tarjetas | Deslizar la mano rápido pasa una tarjeta; con el **puño cerrado** se arrastran despacio y al abrir la mano se quedan en la más cercana. |
| Horario | Los días en tarjetas del curso y grupo del usuario identificado (al invitado se le pregunta el curso con los dedos, 1-4); el cuatrimestre sale de la fecha (febrero-julio, el segundo). Al elegir una clase se abre el mapa con la ruta hasta su aula. |
| Elegir destino | Antes del mapa: «¿A dónde quieres ir?». Se escribe con una **ruleta de letras** (salen los sitios que coinciden) o se elige **Aulas** (ruleta de números: planta y número), **Lugares de interés**, **Cafetería** o **Comedor**. «Borrar» está junto al texto, no en el centro de la ruleta, para no borrar sin querer al pasar la mano. Las letras y números que no llevan a ningún sitio (p. ej. la planta 9) salen apagados y no se pueden marcar. |
| Mapa 3D | El **modelo 3D del recinto** (`Etsiit.stl`) con los edificios translúcidos y la ruta por dentro. **Puño cerrado sobre el mapa y mover la mano**: se arrastra (a los lados gira, arriba y abajo inclina; se suelta abriendo la mano). **Dos manos**: girarlas, o adelantar una y retrasar la otra, gira el mapa; separarlas o juntarlas hace zoom. Se puede cambiar a la ruta con ascensor. |
| Ruta al móvil | Junto al mapa sale directamente el **QR** con la ruta para la app. A la vez se anuncia por la wifi con un número de dos cifras, para recibirla sin escanear. |
| Salir | Cerrar el puño y **bajar la mano despacio** (una barra roja a la derecha marca el progreso). |
| Encuesta de salida | **Pulgar arriba o abajo** mantenido. Se guarda en `encuesta.csv` (carpeta `Application.persistentDataPath`). |
| Pedir ayuda | Tarjeta **«Pedir ayuda» → «Avisar ahora»** del menú: aviso a conserjería. |

### Pantalla vertical y resolución

Todo se diseña sobre un marco fijo de **1080 × 1920 (9:16)**. El lienzo usa *Scale With Screen
Size* en modo **Expand**, así que el marco siempre cabe entero y se escala sin deformarse:

- en el tótem (monitor vertical 1080 × 1920, 1440 × 2560 o 2160 × 3840) ocupa toda la pantalla;
- en un monitor apaisado (portátil) se ve centrado con el fondo a los lados, sin cortar nada;
- el mapa 3D se dibuja en una textura dentro de la interfaz, así que tampoco depende del monitor.

La build arranca en pantalla completa a la resolución nativa del monitor (`F` cambia entre
ventana y pantalla completa). Si el monitor está girado, Windows ya da la resolución vertical:
debe estar girado en *Configuración → Pantalla → Orientación: vertical*.

## Instalación

1. **Unity**: instalar Unity Hub y, desde él, **Unity 6.3 LTS** con el módulo *Windows Build
   Support (IL2CPP o Mono)*.
2. **Software del Leap Motion**: **Ultraleap Hyperion (6.x)**, de la web de Ultraleap
   (*Downloads → Leap Motion Controller → Windows*). Antes hay que desinstalar cualquier versión
   anterior (2.3.1, Orion o la *Gemini Developer Preview 5.0*): el plugin del proyecto (7.3.0) no
   se entiende con la preview 5.0 y el tótem se queda en «Leap Service not connected». Tras
   instalarlo, el *Ultraleap Control Panel* debe ver la mano. Con el software antiguo 2.3.1 el
   tótem también funciona, sin plugin (ver *Leap Motion 1 con el software v2* más abajo).
3. **Abrir el proyecto**: en Unity Hub, *Add → Add project from disk* y elegir esta carpeta
   (`Totem`). La primera vez tarda unos minutos en importar. Al terminar se crea sola la escena
   `Assets/Totem/Totem.unity` y queda añadida a la build (también desde el menú
   *Totem → Preparar escena y ajustes*).
4. **Plugin de Ultraleap**: ya viene en `Packages/manifest.json` (**Ultraleap Tracking 7.3.0**,
   desde OpenUPM, junto con los módulos XR y el *Test Framework* que necesita), así que Unity lo
   descarga solo la primera vez. Sus ajustes (`Assets/Resources/Ultraleap Settings.asset`) los
   crea *Totem → Preparar escena y ajustes*; sin ellos el plugin falla al conectar en la build.
5. **Probar**: en la ventana *Game* elegir una resolución vertical (*+ → 1080 × 1920*) y darle a
   *Play*. La barra de abajo indica si se está usando el Leap Motion o el simulador.
6. **Build**: *File → Build Profiles → Windows → Build*.

Si al abrirlo Unity pide activar el nuevo *Input System*, se puede aceptar: el código funciona
con el sistema de entrada antiguo, con el nuevo o con los dos.

## Leap Motion 1 con el software v2

Con el software **Leap Motion 2.3.1** instalado (el que trae el primer Leap Motion) no hace falta
el plugin de Ultraleap: el servicio publica las manos en un WebSocket local,
`ws://127.0.0.1:6437/v6.json`, y el tótem lo lee directamente (`Input/LeapServiceV2.cs`).

1. Comprobar que el servicio está en marcha: en el *Leap Motion Control Panel* (icono junto al
   reloj) el sensor debe aparecer conectado y el *Diagnostic Visualizer* debe ver las manos.
2. En el panel, pestaña *General*, dejar marcadas **Allow Web Apps** (el WebSocket) y
   **Allow Background Apps** (para que lleguen las manos aunque el tótem no tenga el foco).
3. Abrir el tótem (editor o `Build/Totem.exe`). La barra de abajo dice:
   - *Simulador · esperando al servicio Leap Motion*: el servicio no está o no deja conectar;
   - *Simulador · conecta el Leap Motion*: el servicio sí, pero no hay sensor;
   - *Leap Motion · acerca la mano*: todo listo;
   - *Leap Motion*: está siguiendo la mano.

El tótem se reconecta solo si el servicio se reinicia o se enchufa el sensor más tarde. Las
coordenadas del servicio (milímetros, mano derecha) se pasan a las de Unity (metros, mano
izquierda), las mismas que da el plugin, así que los ajustes de `TotemConfig` sirven para los
dos. Con `-leapws <url>` se puede apuntar a otro servicio y con `-leapws off` desactivarlo.

### Probar sin el sensor: servicio simulado

`Tools/leap_v2_simulado.py` (Python 3, sin dependencias) imita ese servicio y manda una mano
inventada que repite una rutina: se mueve, enseña dedos, pasa una tarjeta deslizando y cierra el
puño. `-leapws` manda aunque el proyecto tenga el plugin de Ultraleap. Sirve para comprobar toda la cadena
sensor → tótem sin el dispositivo:

```
python Tools/leap_v2_simulado.py                  # ws://127.0.0.1:6440/v6.json
Build/Totem.exe -leapws ws://127.0.0.1:6440/v6.json
```

Con `--sin-sensor` imita el servicio en marcha sin sensor conectado. Se usa el puerto 6440
porque el 6437 lo ocupa el servicio real si está instalado.

## Probar sin el Leap Motion (simulador de ratón)

| Gesto | Ratón / teclado |
| --- | --- |
| Mover la mano | Mover el ratón |
| Puño | Clic izquierdo mantenido o `Espacio` |
| Dedos | Mantener `1`-`5` (`0` = ninguno) |
| Girar el mapa (dos manos) | `Q` / `E` |
| Arrastrar el mapa | Clic mantenido sobre el mapa y mover el ratón |
| Zoom (dos manos) | Rueda del ratón o `Z` / `X` |
| Pulgar arriba / abajo | `U` / `J` |
| Salir | Clic mantenido y bajar el ratón despacio |
| Escanear el QR de inicio de sesión | `L` |
| Otros | `H` datos de la mano · `F` pantalla completa · `M` forzar simulador · `Esc` reiniciar |

Para ir directo a una pantalla (pruebas y demostraciones): `Totem.exe -pantalla login`, o
`destinos`, `aulas`, `lugares`, `horario` o `mapa` (estas ya con la cuenta de demostración).

## Ajustes del sensor

Todo está en `Assets/Totem/Scripts/TotemConfig.cs`:

- **zona útil** de la mano sobre el sensor (`LeapMinX`… `LeapMaxY`, en metros);
- `InvertLeapZ` si al girar con las dos manos el mapa gira al revés (depende de cómo esté colocado el sensor);
- tiempos de permanencia, distancia del deslizamiento, del gesto de salir, etc.

Con `H` se ven en pantalla los valores que lee el sensor (posición, agarre, dedos, giro…), útil
para ajustar estos números con el Leap Motion delante.

### Modelo 3D del mapa

El mapa usa el modelo de volúmenes del recinto `Assets/Resources/Totem/Etsiit.bytes` (es el STL
binario `Etsiit.stl` con otra extensión, para que Unity lo cargue como `TextAsset`) y lo rehace al
abrir el mapa (`Map/Map3D.cs`):

- **Parcela**: la placa base del STL se descarta. Se dibuja el mismo triángulo, pero con cada lado
  desplazado lo justo para que todos los edificios queden dentro, con esquinas redondeadas, losas,
  un borde de césped y canto.
- **Edificios**: texturas hechas por código (`Map/MapTextures.cs`) con los materiales de los
  planos: ladrillo con ventanas en el ala de aulas, blanco roto con la banda azul en el resto,
  hormigón en la torre de la escalera y cubiertas grises; la luz va calculada en los colores.
- **Árboles** de pocos polígonos en lo libre (sin tapar edificios ni la ruta).
- Dos sombreadores propios en `Assets/Resources/Totem/Shaders` (están en `Resources` para que la
  build los incluya): `MapSolid` para la maqueta (opaca, con profundidad y algo de niebla al fondo)
  y `MapOverlay` para la ruta, los puntos y las etiquetas, que se dibujan siempre por encima.

La ruta no sale de los planos sino de `model_nodes.json`: la posición de cada nodo de `graph.json`
sobre el modelo (unidades del STL, Z arriba) y la altura del suelo de cada planta (el ala de aulas
mide 6,81 = 3 plantas, así que la segunda está a 4,6). Se encajó a partir de los planos (torre
redonda = escalera, patio del edificio A, extremos del ala de aulas). Si se cambia el modelo, hay
que revisar esas posiciones.

## Enlace con la app Android

- **Ruta al móvil**: el QR contiene `etsiit-ruta:<origen>><destino>` y, si es la ruta accesible,
  `:ascensor` al final (por ejemplo `etsiit-ruta:entrada>aula_2_2:ascensor`). Los identificadores
  son los de `indoor/graph.json` de la app, que es el mismo fichero que usa el tótem
  (`Assets/Resources/Totem/graph.json`), igual que el horario (`timetable.json`) y los planos.
- En la app, el acceso **Leer QR del tótem** del inicio abre el lector; al leer un QR
  `etsiit-ruta:` abre la ruta interior con ese origen, destino y variante (escalera o ascensor).
  El acceso **Recibir del tótem** recibe esa misma ruta por la wifi (ver *Enlace por red*).

El QR lo genera el propio tótem (`QrEncoder.cs`, modo byte, corrección M, versiones 1-10), sin
librerías externas.

### Inicio de sesión con el móvil

La pantalla *Identifícate* enseña un QR con un enlace a una página de inicio de sesión,
`https://jugabe.dev/etsiit-totem-login/?c=etsiit-totem-<16 hex>` (GitHub Pages; su código está en
`Tools/pagina-login/index.html`). La página publica el aviso «entrar» en ese canal aleatorio del
servicio público de avisos **ntfy.sh** y enseña «Sesión iniciada en el tótem»; el tótem, suscrito
al canal (`Net/LoginRelay.cs`), entra con la **cuenta de demostración** (1.º A, subgrupo A2; se cambia en `TotemConfig`:
`DemoYear`, `DemoGroup`, `DemoSubgroup`). Como el aviso va por internet, el móvil y el tótem **no
tienen que estar en la misma red**: vale con datos móviles en el móvil y eduroam en el PC.

- **Con la cámara del móvil**: abre la página y ya está.
- **Con la app**: *Leer QR del tótem* reconoce este QR, publica el aviso ella misma y enseña
  «Sesión iniciada en el tótem».
- Si se cambia la dirección de la página, hay que cambiarla en `TotemConfig.LoginPageUrl` y en
  `TotemLoginLink.kt` de la app.
- Hace falta **internet en el PC y en el móvil**. Si el tótem no llega al servicio, lo dice en
  pantalla y se puede entrar como invitado.
- Es una simulación: no hay cuentas de verdad y quien lo escanee entra con esa misma cuenta. El
  canal cambia cada vez que se enseña el QR, así que uno viejo ya no vale. Por ntfy.sh solo pasa
  el nombre aleatorio del canal y la palabra «entrar», ningún dato personal.
- La pantalla espera 2 minutos sin mano antes de volver a la de bienvenida (mientras se saca el
  móvil). En el simulador, la tecla `L` hace como si se escaneara.

### Enlace por red

Mientras se ve el QR de la ruta junto al mapa (y como mucho 60 s), el tótem anuncia la misma ruta por
la red local (`Net/RouteBeacon.cs`), así que el móvil la puede recibir sin escanear nada:

- **Paquete**: UDP de difusión al puerto **47474** (a `255.255.255.255` y a la difusión de cada
  red del equipo, p. ej. `192.168.1.255`), unas tres veces por segundo. Es texto UTF-8:
  `ETSIIT-TOTEM/1 <número> <ruta>`, por ejemplo
  `ETSIIT-TOTEM/1 47 etsiit-ruta:entrada>aula_2_2:ascensor`. El puerto, la cabecera, el ritmo y el
  tiempo máximo están en `TotemConfig`.
- **Número de comprobación**: cada vez que se abre el QR sale un número al azar del 10 al 99, grande
  en pantalla. En la app, *Recibir del tótem* enseña el número y la ruta recibidos y solo la abre
  cuando el usuario pulsa *Abrir ruta*; si el número no coincide (otro tótem cerca), *No es mi
  número* sigue buscando.
- **Misma wifi**: el tótem y el móvil tienen que estar en la misma red. La primera vez que se abre
  la build, **Windows pregunta si se permite el acceso a la red** al tótem: hay que aceptarlo (al
  menos en redes privadas) o el firewall bloquea los paquetes.
- **Redes de la universidad**: muchas wifi como eduroam aíslan a los clientes y no dejan pasar la
  difusión. Por eso el QR sigue siempre en pantalla como alternativa; si no hay red, debajo del
  número aparece «Sin red: usa el QR».

## Diseño

El tótem y la app comparten identidad visual: minimalista, con colores tranquilos y algo de
profundidad. Todo está definido una vez (`Palette` en `TotemConfig.cs` y las piezas de
`UI/UiKit.cs`; en la app, el tema de `ui/theme`), así que una pantalla nueva hereda el aspecto
sin hacer nada.

**Fuente.** [Geist](https://github.com/vercel/geist-font) v1.9.2 (Regular, Medium, SemiBold,
Bold y Geist Mono Medium) en `Assets/Resources/Totem/Fonts`, con su licencia **SIL Open Font
License 1.1** al lado (`OFL.txt`). El `Text` de uGUI solo admite una fuente por texto, así que
cada peso es un `Font` aparte (`UiKit.FontOf(Weight.…)`): el texto «en negrita» usa Geist Bold y,
a partir de 60 px, SemiBold; nunca la negrita sintética. Las horas y el reloj van en Geist Mono.
Si faltan los ficheros se usa la fuente integrada de Unity.

**Paleta** (`Palette`), con contraste de al menos 4,5:1 para leerse a metro y medio:

| Token | Color | Uso |
| --- | --- | --- |
| `BackgroundTop` / `BackgroundBottom` | `#1E1516` → `#100B0C` | fondo de tinta granate en degradado |
| `Surface` / `SurfaceHigh` | `#281D1F` / `#362729` | tarjetas y botones secundarios |
| `MapBackground` | `#150F10` | fondo del mapa 3D |
| `Accent` | `#E0857C` | rojo apagado: acción principal, selección, foco |
| `AccentWarm` | `#E8B98E` | arena: destacado, destino de la ruta |
| `Success` / `Danger` | `#9BC89F` / `#EE9F7F` | correcto / salir o error (óxido, para no confundirse con el acento) |
| `Text` / `TextMuted` | `#F3ECEB` / `#B39F9E` | texto principal y secundario |
| `Ink` | `#1E0F0F` | texto oscuro sobre el rojo o el arena |
| `ShadowAmbient` / `ShadowKey` / `Edge` / `Scrim` | negro 30 % / negro 42 % / blanco 10 % / tinta 80 % | profundidad y velo de las ventanas |

La app usa la misma familia como esquema Material 3 claro y oscuro (el oscuro con el mismo
fondo de tinta), sin color dinámico del sistema, para que se vea igual que el tótem.

**Profundidad.** Cada tarjeta (`UiKit.Card`) lleva una sombra de ambiente ancha y tenue, una
sombra directa más marcada y un filo de luz arriba (`CardDepth`). El lienzo es de superposición
(sin perspectiva), así que en vez de girar las tarjetas en 3D se usa paralaje: la tarjeta se
acerca unos píxeles a la mano y su sombra se aleja, como si la mano fuera la luz. Las luces del
fondo también se mueven en paralaje con la mano, con una viñeta que centra la mirada.

**Movimiento.** Animaciones cortas y suaves, en tiempo real (`UI/Tween.cs`, sin paquetes):

- cambio de pantalla: fundido, sube 40 px y se asienta desde el 97 % (≈0,4 s);
- tarjetas que entran escalonadas de arriba abajo (55 ms entre una y otra);
- botones: se levantan al pasar por encima (escala y sombra), se hunden mientras se llena el
  anillo y dan un destello al activarse; el cursor suelta una onda al confirmar;
- carrusel con muelle amortiguado; la página actual se alarga en una pastilla;
- cifras de la identificación que dan un saltito al escribirse;
- avisos que suben con fundido y ventanas que aparecen acercándose;
- reposo: el saludo flota, los consejos se funden al cambiar y la llamada a la acción «respira».

Minimalismo es menos cosas en pantalla, no más efectos: nada parpadea ni rebota de más, y lo
importante (texto, botones) no se mueve mientras se lee.

## Organización del código

```
Totem/
├── Packages/manifest.json        ← paquetes (uGUI, Input System) y registro de OpenUPM
├── ProjectSettings/              ← versión de Unity (el resto lo genera Unity)
└── Assets/
    ├── Resources/Totem/          ← graph.json, timetable.json y planos (copiados de la app),
    │                               Etsiit.bytes (el modelo STL) y model_nodes.json (la ruta sobre él)
    └── Totem/
        ├── Editor/TotemSetup.cs  ← crea la escena y ajusta la build (ventana vertical)
        └── Scripts/
            ├── TotemApp.cs       ← arranque, marco 9:16, cabecera, avisos, sesión y navegación
            ├── TotemConfig.cs    ← ajustes, colores y tamaños de letra
            ├── CampusData.cs     ← lectura de los JSON de la app y sesión del usuario
            ├── QrEncoder.cs      ← codificador QR
            ├── Net/RouteBeacon.cs ← anuncio de la ruta por la red local (UDP 47474)
            ├── Net/LoginRelay.cs ← inicio de sesión con el QR (aviso por ntfy.sh)
            ├── Destinations.cs   ← catálogo de destinos: aulas del horario y lugares de interés
            ├── Input/
            │   ├── LeapBridge.cs ← de dónde salen las manos: plugin de Ultraleap o servicio v2
            │   ├── LeapServiceV2.cs ← lectura del servicio Leap Motion 2.3.1 por WebSocket
            │   ├── HandInput.cs  ← mano, puño, dedos, giro y gestos (deslizar, salir, girar con dos manos)
            │   └── SimInput.cs   ← ratón y teclado para el simulador
            ├── UI/               ← piezas de interfaz, cursor, botones de permanencia,
            │                       carrusel de tarjetas, selección por dedos/pulgar e iconos
            ├── Map/Map3D.cs      ← modelo 3D (lee el STL), la ruta encima y la cámara que orbita
            └── Screens/          ← una clase por pantalla: inicio/tutorial, identificación,
                                    menú, horario, elegir destino (ruletas), mapa y encuesta
```

`LeapBridge` busca el componente `LeapServiceProvider` del plugin por su nombre (en la versión 6
está en `Leap.Unity` y en la 7 en `Leap`), así que el proyecto compila con cualquiera de las dos
y también sin el plugin; si no lo encuentra, lee el servicio v2. `Tools/leap_v2_simulado.py`
imita ese servicio para probar sin sensor.

## Pendiente

- Funciones propuestas para una segunda fase: monedero y menú del comedor, cita en secretaría,
  buscador de personal con rueda de letras y agenda de eventos.
