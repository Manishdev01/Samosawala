using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// Thin input wrapper so the prototype works with the new Input System,
    /// the legacy Input Manager, or "Both" (Unity 6 default) without extra setup.
    /// </summary>
    public static class GameInput
    {
        public static Vector2 Move
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var k = UnityEngine.InputSystem.Keyboard.current;
                if (k == null) return Vector2.zero;
                float x = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
                float y = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
                return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
#else
                return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
#endif
            }
        }

        /// <summary>Mouse look in degrees for this frame (before sensitivity multiplier).</summary>
        public static Vector2 Look
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
#else
                return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f;
#endif
            }
        }

        public static float Scroll
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m == null ? 0f : Mathf.Sign(m.scroll.ReadValue().y) * (Mathf.Abs(m.scroll.ReadValue().y) > 0.01f ? 1f : 0f);
#else
                float s = Input.mouseScrollDelta.y;
                return Mathf.Abs(s) > 0.01f ? Mathf.Sign(s) : 0f;
#endif
            }
        }

        public static bool GrabPressed
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                var k = UnityEngine.InputSystem.Keyboard.current;
                return (m != null && m.leftButton.wasPressedThisFrame) || (k != null && k.eKey.wasPressedThisFrame);
#else
                return Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.E);
#endif
            }
        }

        public static bool ThrowHeld
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null && m.rightButton.isPressed;
#else
                return Input.GetMouseButton(1);
#endif
            }
        }

        public static bool ThrowReleased
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null && m.rightButton.wasReleasedThisFrame;
#else
                return Input.GetMouseButtonUp(1);
#endif
            }
        }

        public static bool Sprint
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var k = UnityEngine.InputSystem.Keyboard.current;
                return k != null && k.leftShiftKey.isPressed;
#else
                return Input.GetKey(KeyCode.LeftShift);
#endif
            }
        }

        public static bool JumpPressed => Key(KeyCode.Space);
        public static bool RestartPressed => Key(KeyCode.R);
        public static bool EscapePressed => Key(KeyCode.Escape);

        public static bool AnyClick
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = UnityEngine.InputSystem.Mouse.current;
                return m != null && m.leftButton.wasPressedThisFrame;
#else
                return Input.GetMouseButtonDown(0);
#endif
            }
        }

        static bool Key(KeyCode code)
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return false;
            switch (code)
            {
                case KeyCode.Space: return k.spaceKey.wasPressedThisFrame;
                case KeyCode.R: return k.rKey.wasPressedThisFrame;
                case KeyCode.Escape: return k.escapeKey.wasPressedThisFrame;
                default: return false;
            }
#else
            return Input.GetKeyDown(code);
#endif
        }
    }
}
