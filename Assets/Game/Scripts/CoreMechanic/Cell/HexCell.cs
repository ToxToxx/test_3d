using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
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

        [Header("Probe")]
        [SerializeField] private int _probeMs = 50;

        [SerializeField] private HexCell[] _neighbors;

        private Stack _stack;
        private CancellationTokenSource _cts;
        private NeighborInfo[] _snapshot;
        private bool _needProbeNow;

        public HexCell[] Neighbors => _neighbors;
        public bool IsOccupied => _stack != null;
        public Vector3 SnapPosition => new Vector3(transform.position.x, transform.position.y + _snapYOffset, transform.position.z);
        public event Action<HexCell, NeighborInfo[]> NeighborsChanged;

        private void Start()
        {
            if (_autoComputeOnStart) RecomputeNeighbors();
            _stack = GetComponentInChildren<Stack>(true);
            CheckStackEnabled();
            if (_stack != null) StackMergeAgent.NudgeAround(this);
            if (_cts != null) _cts.Cancel();
            _cts = new CancellationTokenSource();
            _ = ProbeLoopAsync(_cts.Token);
        }

        private void OnDisable()
        {
            if (_cts != null) { _cts.Cancel(); _cts = null; }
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
            _needProbeNow = true;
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
            ResizeSnapshot();
            _needProbeNow = true;
        }

        public void DetachIf(Stack stack)
        {
            if (_stack != stack) return;
            _stack.transform.SetParent(null, true);
            _stack = null;
            FloorController.TryNotifyFrom(this);
            StackMergeAgent.NudgeAround(this);
            _needProbeNow = true;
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
            _needProbeNow = true;
            FloorController.TryNotifyFrom(this);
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
                _needProbeNow = true;
                FloorController.TryNotifyFrom(this);
            }
        }

        private async UniTask ProbeLoopAsync(CancellationToken token)
        {
            await UniTask.SwitchToMainThread(token);
            ResizeSnapshot();
            while (!token.IsCancellationRequested && this != null && gameObject.activeInHierarchy)
            {
                bool changed = ProbeOnce();
                if (changed)
                {
                    NeighborsChanged?.Invoke(this, _snapshot);
                    StackMergeAgent.NudgeAround(this);
                }

                if (_needProbeNow)
                {
                    _needProbeNow = false;
                    continue;
                }

                if (_probeMs > 0) await UniTask.Delay(_probeMs, cancellationToken: token);
                else await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        private void ResizeSnapshot()
        {
            int n = _neighbors != null ? _neighbors.Length : 0;
            if (_snapshot == null || _snapshot.Length != n) _snapshot = new NeighborInfo[n];
        }

        private bool ProbeOnce()
        {
            if (_neighbors == null || _neighbors.Length == 0) return false;
            bool anyChanged = false;
            for (int i = 0; i < _neighbors.Length; i++)
            {
                var cell = _neighbors[i];
                var s = cell ? cell.GetComponentInChildren<Stack>(true) : null;

                bool hasStack = s != null && s.gameObject.activeInHierarchy;
                int count = hasStack ? s.Count : 0;
                bool hasTop = false;
                ColorId top = default;
                bool busy = false;

                if (hasStack)
                {
                    hasTop = s.TryPeekTop(out top);
                    busy = s.IsCollapsing || s.WaitAnimationsAsync().Status == UniTaskStatus.Pending || s.WaitCollapseAsync().Status == UniTaskStatus.Pending;
                }

                var info = new NeighborInfo
                {
                    Cell = cell,
                    Stack = s,
                    HasStack = hasStack,
                    Count = count,
                    HasTop = hasTop,
                    Top = hasTop ? top : default,
                    IsBusy = busy
                };

                if (!NeighborInfo.Equals(ref _snapshot[i], ref info))
                {
                    _snapshot[i] = info;
                    anyChanged = true;
                }
            }
            return anyChanged;
        }

        public NeighborInfo[] GetSnapshot() => _snapshot;
    }

    public struct NeighborInfo
    {
        public HexCell Cell;
        public Stack Stack;
        public bool HasStack;
        public int Count;
        public bool HasTop;
        public ColorId Top;
        public bool IsBusy;

        public static bool Equals(ref NeighborInfo a, ref NeighborInfo b)
        {
            return a.Cell == b.Cell &&
                   a.Stack == b.Stack &&
                   a.HasStack == b.HasStack &&
                   a.Count == b.Count &&
                   a.HasTop == b.HasTop &&
                   (!a.HasTop || a.Top.Equals(b.Top)) &&
                   a.IsBusy == b.IsBusy;
        }
    }
}
