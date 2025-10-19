using UnityEngine;

namespace GameComponentArchitecture
{
    public sealed class MouseInput : IInputSource
    {
        public bool Down(out Vector2 screenPos)
        {
            if (Input.GetMouseButtonDown(0))
            {
                screenPos = Input.mousePosition;
                return true;
            }
            screenPos = default;
            return false;
        }

        public bool Hold(out Vector2 screenPos)
        {
            if (Input.GetMouseButton(0))
            {
                screenPos = Input.mousePosition;
                return true;
            }
            screenPos = default;
            return false;
        }

        public bool Up(out Vector2 screenPos)
        {
            if (Input.GetMouseButtonUp(0))
            {
                screenPos = Input.mousePosition;
                return true;
            }
            screenPos = default;
            return false;
        }
    }
}
