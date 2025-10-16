using System.Linq;
using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class HexCell : MonoBehaviour
    {
        [Header("Snap")]
        [SerializeField] private float _snapYOffset = 0.02f;

        [Header("Neighbors Auto-Detect")]
        [SerializeField] private LayerMask _cellLayer;
        [SerializeField] private float _neighborSearchRadius = 1.2f; 
        [SerializeField] private int _maxNeighbors = 6;
        [SerializeField] private bool _autoComputeOnStart = true;

        [SerializeField] private HexCell[] _neighbors;

        private Transform _occupant;

        private Stack _stack;
        public bool IsOccupied => _occupant != null;
        public Transform Occupant => _occupant;
        public HexCell[] Neighbors => _neighbors;
        public Vector3 SnapPosition => new Vector3(transform.position.x, transform.position.y + _snapYOffset, transform.position.z);

        private void Start()
        {
            if (_autoComputeOnStart) RecomputeNeighbors();
        }

        public void RecomputeNeighbors()
        {
            var pos = transform.position;
            var hits = Physics.OverlapSphere(pos, _neighborSearchRadius, _cellLayer);

            _neighbors = hits
                .Select(h => h.GetComponentInParent<HexCell>())
                .Where(c => c != null && c != this)
                .OrderBy(c => (c.transform.position - pos).sqrMagnitude)
                .Take(_maxNeighbors)
                .ToArray();
        }

        public static void RecomputeAllInScene(LayerMask cellLayer, float radius, int maxNeighbors = 6)
        {
            var all = FindObjectsOfType<HexCell>();
            foreach (var c in all)
            {
                c._cellLayer = cellLayer;
                c._neighborSearchRadius = radius;
                c._maxNeighbors = maxNeighbors;
                c.RecomputeNeighbors();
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

        public void DetachIf(Stack stack)
        {
            if (_stack != stack) return;
            _stack.transform.SetParent(null, true);
            _stack = null;
        }

        public bool TryAttach(Stack stack)
        {
            if (IsOccupied || stack == null) return false;
            _stack = stack;
            _stack.transform.SetParent(transform, true);
            var p = SnapPosition; p.y = stack.transform.position.y;
            _stack.transform.position = p;
            return true;
        }

        public void SetOccupant(Transform stack) => _occupant = stack;
    }
}
