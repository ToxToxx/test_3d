using System.Linq;
using UnityEngine;

namespace GameComponentArchitecture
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

        private Stack _stack;

        public HexCell[] Neighbors => _neighbors;
        public bool IsOccupied => _stack != null;
        public Vector3 SnapPosition => new Vector3(transform.position.x, transform.position.y + _snapYOffset, transform.position.z);

        private void Start()
        {
            if (_autoComputeOnStart) RecomputeNeighbors();
            _stack = GetComponentInChildren<Stack>(true);
            CheckStackEnabled();
            if (_stack != null) StackMergeAgent.NudgeAround(this);
        }

        private void Update()
        {
            CheckStackEnabled();
        }

        private void OnTransformChildrenChanged()
        {
            _stack = GetComponentInChildren<Stack>(true);
            CheckStackEnabled();
            if (_stack != null) StackMergeAgent.NudgeAround(this);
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

        public void DetachIf(Stack stack)
        {
            if (_stack != stack) return;
            _stack.transform.SetParent(null, true);
            _stack = null;
            StackMergeAgent.NudgeAround(this);
        }

        public bool TryAttach(Stack stack)
        {
            if (IsOccupied || stack == null) return false;
            if (!stack.gameObject.activeInHierarchy)
            {
                Destroy(stack.gameObject);
                StackMergeAgent.NudgeAround(this);
                return false;
            }
            _stack = stack;
            _stack.transform.SetParent(transform, true);
            var p = SnapPosition; p.y = stack.transform.position.y;
            _stack.transform.position = p;
            StackMergeAgent.Nudge(stack);
            StackMergeAgent.NudgeAround(this);
            return true;
        }

        private void CheckStackEnabled()
        {
            if (_stack == null) return;
            if (!_stack.gameObject.activeInHierarchy)
            {
                Destroy(_stack.gameObject);
                _stack = null;
                StackMergeAgent.NudgeAround(this);
            }
        }
    }
}
