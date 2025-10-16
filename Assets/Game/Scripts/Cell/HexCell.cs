using UnityEngine;

namespace Game
{
    public enum HexDir : byte { E = 0, NE = 1, NW = 2, W = 3, SW = 4, SE = 5 }

    [DisallowMultipleComponent]
    public sealed class HexCell : MonoBehaviour
    {
        [SerializeField] private float _snapYOffset = 0.02f;

        public int Q { get; internal set; }
        public int R { get; internal set; }
        public int Index { get; internal set; }

        private int _nE = -1;
        private int _nNE = -1;
        private int _nNW = -1;
        private int _nW = -1;
        private int _nSW = -1;
        private int _nSE = -1;

        private Transform _occupant;
        public bool IsOccupied => _occupant != null;
        public Transform Occupant => _occupant;
        public Vector3 SnapPosition => new Vector3(transform.position.x, transform.position.y + _snapYOffset, transform.position.z);

        public int GetNeighborIndex(HexDir dir)
        {
            switch (dir)
            {
                case HexDir.E: return _nE;
                case HexDir.NE: return _nNE;
                case HexDir.NW: return _nNW;
                case HexDir.W: return _nW;
                case HexDir.SW: return _nSW;
                case HexDir.SE: return _nSE;
                default: return -1;
            }
        }

        internal void SetNeighbor(HexDir dir, int index)
        {
            switch (dir)
            {
                case HexDir.E: _nE = index; break;
                case HexDir.NE: _nNE = index; break;
                case HexDir.NW: _nNW = index; break;
                case HexDir.W: _nW = index; break;
                case HexDir.SW: _nSW = index; break;
                case HexDir.SE: _nSE = index; break;
            }
        }

        public bool TryOccupy(Transform stack)
        {
            if (IsOccupied) return false;
            _occupant = stack;
            return true;
        }

        public void ReleaseIf(Transform stack)
        {
            if (_occupant == stack) _occupant = null;
        }
    }
}
