using UnityEngine;

namespace GameComponentArchitecture
{
    public readonly struct DragStart
    {
        public readonly Transform Target;
        public readonly Vector2 Screen;
        public readonly Vector3 World;
        public readonly float BaseY;
        public DragStart(Transform t, Vector2 s, Vector3 w, float by) { Target = t; Screen = s; World = w; BaseY = by; }
    }

    public readonly struct DragUpdate
    {
        public readonly Transform Target;
        public readonly Vector2 Screen;
        public readonly Vector3 World;
        public DragUpdate(Transform t, Vector2 s, Vector3 w) { Target = t; Screen = s; World = w; }
    }

    public readonly struct DragEnd
    {
        public readonly Transform Target;
        public readonly Vector2 Screen;
        public readonly Vector3 World;
        public DragEnd(Transform t, Vector2 s, Vector3 w) { Target = t; Screen = s; World = w; }
    }
}
