using UnityEngine;

namespace GameComponentArchitecture
{
    [CreateAssetMenu(fileName = "ColorPalette", menuName = "Game/ColorPalette")]
    public sealed class ColorPalette : ScriptableObject
    {
        [System.Serializable]
        public struct Entry { public ColorId Id; public Color Color; }

        [SerializeField] private Entry[] _entries = System.Array.Empty<Entry>();

        public bool TryGet(ColorId id, out Color color)
        {
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Id.Equals(id)) { color = _entries[i].Color; return true; }
            }
            color = default;
            return false;
        }

        public bool TryGetFirstValid(out ColorId id, out Color color)
        {
            for (int i = 0; i < _entries.Length; i++)
            {
                id = _entries[i].Id;
                color = _entries[i].Color;
                return true;
            }
            id = default;
            color = Color.white;
            return false;
        }
    }
}
