"""
Servicio de Leap Motion v2 simulado, para probar el tótem sin el sensor.

Imita el WebSocket del software Leap Motion 2.3.1 (protocolo v6, JSON) y manda una mano
inventada que repite una rutina: se mueve por la pantalla, enseña el código 1-1-2 con los
dedos (curso 1, grupo A, subgrupo 2), desliza, cierra el puño y gira la muñeca.

Uso (solo Python 3, sin dependencias):

    python leap_v2_simulado.py            # escucha en ws://127.0.0.1:6440/v6.json
    python leap_v2_simulado.py --port 6440 --sin-sensor   # servicio sin sensor conectado

y el tótem se arranca apuntando a él:

    Totem.exe -leapws ws://127.0.0.1:6440/v6.json

(El puerto real del servicio, 6437, lo ocupa el propio Leap Motion si está instalado.)
"""
import argparse
import base64
import hashlib
import json
import math
import socket
import threading
import time

GUID = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"
FPS = 60

# Rutina: (duración en s, qué hace la mano). Se repite en bucle.
RUTINA = [
    (4.0, "circulo"),      # mano abierta moviéndose: el cursor sigue la mano
    (1.5, "fuera"),        # sin mano
    (2.0, "abierta"),      # mano abierta en el centro
    (2.2, "dedos1"),       # 1 dedo mantenido -> primera cifra
    (1.0, "abierta"),
    (2.2, "dedos1"),       # 1 -> grupo A
    (1.0, "abierta"),
    (2.2, "dedos2"),       # 2 -> subgrupo 2
    (3.0, "abierta"),
    (1.2, "derecha"),      # va despacio hacia la derecha...
    (0.35, "barrido"),     # ...y barre rápido a la izquierda: pasa de tarjeta
    (2.0, "abierta"),
    (2.0, "puno"),         # puño
    (4.0, "muneca"),       # gira la muñeca
]


def ws_frame(text):
    data = text.encode()
    n = len(data)
    if n < 126:
        head = bytes([0x81, n])
    elif n < 65536:
        head = bytes([0x81, 126]) + n.to_bytes(2, "big")
    else:
        head = bytes([0x81, 127]) + n.to_bytes(8, "big")
    return head + data


def handshake(conn):
    req = b""
    while b"\r\n\r\n" not in req:
        chunk = conn.recv(1024)
        if not chunk:
            raise ConnectionError
        req += chunk
    key = ""
    for line in req.decode(errors="replace").split("\r\n"):
        if line.lower().startswith("sec-websocket-key:"):
            key = line.split(":", 1)[1].strip()
    accept = base64.b64encode(hashlib.sha1((key + GUID).encode()).digest()).decode()
    conn.sendall(("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                  "Sec-WebSocket-Accept: %s\r\n\r\n" % accept).encode())


def estado(t):
    """Paso de la rutina y tiempo dentro de él."""
    total = sum(d for d, _ in RUTINA)
    t %= total
    for dur, nombre in RUTINA:
        if t < dur:
            return nombre, t / dur
        t -= dur
    return RUTINA[-1][1], 1.0


def mano(nombre, k):
    """Devuelve (posición mm, dedos extendidos, puño 0-1, ángulo de muñeca) o None sin mano."""
    x, y, z = 0.0, 250.0, 0.0
    dedos, puno, giro = 5, 0.0, 0.0
    if nombre == "fuera":
        return None
    if nombre == "circulo":
        a = k * 2 * math.pi
        x, y = 110 * math.cos(a), 250 + 90 * math.sin(a)
    elif nombre.startswith("dedos"):
        dedos = int(nombre[-1])
    elif nombre == "derecha":
        x = 90 * k
    elif nombre == "barrido":
        x = 90 - 220 * k
    elif nombre == "puno":
        dedos, puno = 0, 1.0
    elif nombre == "muneca":
        giro = 50 * math.sin(k * 2 * math.pi)
    return (x, y, z), dedos, puno, giro


def fotograma(fid, t, prev, sin_sensor):
    if sin_sensor:
        return None, prev
    nombre, k = estado(t)
    m = mano(nombre, k)
    hands, pointables = [], []
    if m is not None:
        (x, y, z), dedos, puno, giro = m
        vel = [0.0, 0.0, 0.0]
        if prev is not None:
            vel = [(x - prev[0]) * FPS, (y - prev[1]) * FPS, (z - prev[2]) * FPS]
        g = math.radians(giro)
        normal = [math.sin(g), -math.cos(g), 0.0]
        hands.append({
            "id": 7, "type": "right", "confidence": 1.0, "timeVisible": t,
            "palmPosition": [x, y, z], "stabilizedPalmPosition": [x, y, z],
            "palmVelocity": vel, "palmNormal": normal, "direction": [0.0, 0.0, -1.0],
            "sphereCenter": [x, y + 40, z], "sphereRadius": 80.0,
            "grabStrength": puno, "pinchStrength": 0.0, "palmWidth": 85.0,
        })
        # Tipos: 0 pulgar, 1 índice, 2 corazón, 3 anular, 4 meñique.
        extendidos = {5: {0, 1, 2, 3, 4}, 4: {1, 2, 3, 4}, 3: {1, 2, 3}, 2: {1, 2}, 1: {1}, 0: set()}[dedos]
        for tipo in range(5):
            ext = tipo in extendidos
            direccion = [0.0, 0.0, -1.0] if ext else [0.0, -0.8, 0.2]
            if tipo == 0:
                direccion = [-0.7, 0.1, -0.7] if ext else [0.3, -0.5, -0.2]
            pointables.append({
                "id": 70 + tipo, "handId": 7, "type": tipo, "extended": ext, "tool": False,
                "direction": direccion, "tipPosition": [x + (tipo - 2) * 20, y, z - 60],
                "length": 50.0, "width": 18.0,
            })
        prev = (x, y, z)
    else:
        prev = None
    frame = {
        "id": fid, "timestamp": int(t * 1e6), "currentFrameRate": FPS,
        "hands": hands, "pointables": pointables, "gestures": [],
        "interactionBox": {"center": [0, 200, 0], "size": [235, 235, 147]},
        "r": [[1, 0, 0], [0, 1, 0], [0, 0, 1]], "s": 1, "t": [0, 0, 0],
    }
    return json.dumps(frame), prev


def atender(conn, addr, sin_sensor):
    print("Conectado:", addr)
    try:
        handshake(conn)
        conn.sendall(ws_frame(json.dumps({"serviceVersion": "2.3.1+simulado", "version": 6})))
        conn.sendall(ws_frame(json.dumps({"event": {"type": "deviceEvent", "state": {
            "attached": not sin_sensor, "streaming": not sin_sensor, "id": "SIMULADO", "type": "Peripheral"}}})))
        # Se leen y se ignoran los mensajes del cliente (background, focused...).
        conn.setblocking(False)
        inicio = time.time()
        fid, prev = 0, None
        ultimo = ""
        while True:
            try:
                if conn.recv(4096) == b"":
                    break
            except BlockingIOError:
                pass
            t = time.time() - inicio
            texto, prev = fotograma(fid, t, prev, sin_sensor)
            if texto is not None:
                conn.sendall(ws_frame(texto))
                fid += 1
            nombre = estado(t)[0]
            if nombre != ultimo:
                print("  %5.1f s  %s" % (t, nombre))
                ultimo = nombre
            time.sleep(1.0 / FPS)
    except (ConnectionError, OSError):
        pass
    finally:
        conn.close()
        print("Desconectado:", addr)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--port", type=int, default=6440)
    p.add_argument("--sin-sensor", action="store_true", help="servicio en marcha pero sin sensor conectado")
    a = p.parse_args()
    srv = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    srv.bind(("127.0.0.1", a.port))
    srv.listen(2)
    print("Leap Motion v2 simulado en ws://127.0.0.1:%d/v6.json%s" % (a.port, " (sin sensor)" if a.sin_sensor else ""))
    while True:
        conn, addr = srv.accept()
        threading.Thread(target=atender, args=(conn, addr, a.sin_sensor), daemon=True).start()


if __name__ == "__main__":
    main()
