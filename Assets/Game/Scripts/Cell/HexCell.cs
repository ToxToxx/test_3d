using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class HexCell : MonoBehaviour
    {
        [SerializeField] private float _snapYOffset = 0.02f;
        private Transform _occupant;

        public bool IsOccupied => _occupant != null;
        public Transform Occupant => _occupant;
        public Vector3 SnapPosition => new Vector3(transform.position.x, transform.position.y + _snapYOffset, transform.position.z);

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
