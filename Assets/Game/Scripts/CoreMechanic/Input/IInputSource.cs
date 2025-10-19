using UnityEngine;

namespace GameComponentArchitecture
{
    public interface IInputSource
    {
        bool Down(out Vector2 screenPos);
        bool Hold(out Vector2 screenPos);
        bool Up(out Vector2 screenPos);
    }
}
