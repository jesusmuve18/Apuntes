using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Totem
{
    /// <summary>Teclas que usa el simulador de mano (para probar sin Leap Motion).</summary>
    public enum SimKey
    {
        Space, Digit0, Digit1, Digit2, Digit3, Digit4, Digit5,
        Q, E, U, J, L, Z, X, H, F, M, W, A, S, D, R, T, Up, Down, Left, Right, Escape,
    }

    /// <summary>
    /// Ratón y teclado tanto con el gestor de entrada clásico como con el Input System nuevo,
    /// según lo que tenga activado el proyecto (Player Settings > Active Input Handling).
    /// </summary>
    public static class SimInput
    {
        public static bool MousePresent
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.mousePresent;
#elif ENABLE_INPUT_SYSTEM
                return Mouse.current != null;
#else
                return false;
#endif
            }
        }

        public static Vector2 MousePosition
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.mousePosition;
#elif ENABLE_INPUT_SYSTEM
                return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
                return Vector2.zero;
#endif
            }
        }

        public static bool LeftButton
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButton(0);
#elif ENABLE_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
                return false;
#endif
            }
        }

        public static bool RightButton
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButton(1);
#elif ENABLE_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
                return false;
#endif
            }
        }

        /// <summary>Giro de la rueda en "muescas" (positivo hacia delante).</summary>
        public static float Scroll
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.mouseScrollDelta.y;
#elif ENABLE_INPUT_SYSTEM
                if (Mouse.current == null) return 0f;
                // Desde Input System 1.9 la rueda llega normalizada (±1 por muesca); antes, en ±120.
                float y = Mouse.current.scroll.ReadValue().y;
                return Mathf.Abs(y) > 10f ? y / 120f : y;
#else
                return 0f;
#endif
            }
        }

        public static bool Held(SimKey key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(ToKeyCode(key));
#elif ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            return Keyboard.current[ToKey(key)].isPressed;
#else
            return false;
#endif
        }

        public static bool Pressed(SimKey key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(ToKeyCode(key));
#elif ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            return Keyboard.current[ToKey(key)].wasPressedThisFrame;
#else
            return false;
#endif
        }

        /// <summary>True mientras esté pulsado Ctrl izquierdo o derecho.</summary>
        public static bool CtrlHeld
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
#elif ENABLE_INPUT_SYSTEM
                return Keyboard.current != null
                    && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);
#else
                return false;
#endif
            }
        }

        /// <summary>Hay alguna tecla o botón pulsado (para saber si alguien usa el simulador).</summary>
        public static bool AnyActivity
        {
            get
            {
#if ENABLE_LEGACY_INPUT_MANAGER
                return Input.anyKey;
#elif ENABLE_INPUT_SYSTEM
                return (Keyboard.current != null && Keyboard.current.anyKey.isPressed) || LeftButton || RightButton;
#else
                return false;
#endif
            }
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        private static KeyCode ToKeyCode(SimKey key)
        {
            switch (key)
            {
                case SimKey.Space: return KeyCode.Space;
                case SimKey.Digit0: return KeyCode.Alpha0;
                case SimKey.Digit1: return KeyCode.Alpha1;
                case SimKey.Digit2: return KeyCode.Alpha2;
                case SimKey.Digit3: return KeyCode.Alpha3;
                case SimKey.Digit4: return KeyCode.Alpha4;
                case SimKey.Digit5: return KeyCode.Alpha5;
                case SimKey.Q: return KeyCode.Q;
                case SimKey.E: return KeyCode.E;
                case SimKey.U: return KeyCode.U;
                case SimKey.J: return KeyCode.J;
                case SimKey.L: return KeyCode.L;
                case SimKey.Z: return KeyCode.Z;
                case SimKey.X: return KeyCode.X;
                case SimKey.H: return KeyCode.H;
                case SimKey.F: return KeyCode.F;
                case SimKey.M: return KeyCode.M;
                case SimKey.W: return KeyCode.W;
                case SimKey.A: return KeyCode.A;
                case SimKey.S: return KeyCode.S;
                case SimKey.D: return KeyCode.D;
                case SimKey.R: return KeyCode.R;
                case SimKey.T: return KeyCode.T;
                case SimKey.Up: return KeyCode.UpArrow;
                case SimKey.Down: return KeyCode.DownArrow;
                case SimKey.Left: return KeyCode.LeftArrow;
                case SimKey.Right: return KeyCode.RightArrow;
                default: return KeyCode.Escape;
            }
        }
#elif ENABLE_INPUT_SYSTEM
        private static Key ToKey(SimKey key)
        {
            switch (key)
            {
                case SimKey.Space: return Key.Space;
                case SimKey.Digit0: return Key.Digit0;
                case SimKey.Digit1: return Key.Digit1;
                case SimKey.Digit2: return Key.Digit2;
                case SimKey.Digit3: return Key.Digit3;
                case SimKey.Digit4: return Key.Digit4;
                case SimKey.Digit5: return Key.Digit5;
                case SimKey.Q: return Key.Q;
                case SimKey.E: return Key.E;
                case SimKey.U: return Key.U;
                case SimKey.J: return Key.J;
                case SimKey.L: return Key.L;
                case SimKey.Z: return Key.Z;
                case SimKey.X: return Key.X;
                case SimKey.H: return Key.H;
                case SimKey.F: return Key.F;
                case SimKey.M: return Key.M;
                case SimKey.W: return Key.W;
                case SimKey.A: return Key.A;
                case SimKey.S: return Key.S;
                case SimKey.D: return Key.D;
                case SimKey.R: return Key.R;
                case SimKey.T: return Key.T;
                case SimKey.Up: return Key.UpArrow;
                case SimKey.Down: return Key.DownArrow;
                case SimKey.Left: return Key.LeftArrow;
                case SimKey.Right: return Key.RightArrow;
                default: return Key.Escape;
            }
        }
#endif
    }
}
