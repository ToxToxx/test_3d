using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using Cysharp.Threading.Tasks;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class Stack : MonoBehaviour
    {
        [Header("Init")]
        [SerializeField] private ColorId[] _colors = Array.Empty<ColorId>();
        [SerializeField] private HexPiece _piecePrefab;
        [SerializeField] private float _stepY = 0.25f;
        [SerializeField] private bool _buildOnAwake = true;

        [Header("Match / Cleanup")]
        [SerializeField] private bool _autoCollapse = true;
        [SerializeField] private int _collapseThreshold = 10;
        [SerializeField] private bool _deactivateWhenEmpty = true;

        [Header("Animation: transfer")]
        [SerializeField] private bool _animateTransfers = true;
        [SerializeField] private float _pieceMoveDuration = 0.10f;
        [SerializeField] private float _pieceStepDelay = 0.02f;
        [SerializeField] private Ease _pieceEase = Ease.InOutSine;
        [SerializeField] private float _arcHeight = 0.15f;

        [Header("Animation: collapse")]
        [SerializeField] private bool _animateCollapse = true;
        [SerializeField] private float _collapseDuration = 0.15f;
        [SerializeField] private float _collapseRise = 0.10f;
        [SerializeField] private float _collapseStepDelay = 0.01f;
        [SerializeField] private Ease _collapseEase = Ease.InBack;

        private readonly List<ColorId> _runtime = new List<ColorId>(32);
        private bool _collapseGuard;
        private bool _isCollapsing;
        private UniTask _lastAnimTask = UniTask.CompletedTask;
        private UniTask _collapseTask = UniTask.CompletedTask;

        public int Count => _runtime.Count;
        public bool IsCollapsing => _isCollapsing;
        public ColorId TopColorUnsafe => _runtime[_runtime.Count - 1];

        public event Action<Stack, ColorId> TopColorChanged;

        private void Awake()
        {
            if (_buildOnAwake && Application.isPlaying) Rebuild();
        }

        private void OnEnable() { StackMergeAgent.Nudge(this); }

        public void Rebuild()
        {

            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _runtime.Clear();

            for (int i = 0; i < _colors.Length; i++)
            {
                var id = _colors[i];
                var p = Instantiate(_piecePrefab, transform);
                p.name = $"Piece_{i:00}_{id}";
                p.transform.localPosition = new Vector3(0f, i * _stepY, 0f);
                p.transform.localRotation = Quaternion.identity;
                p.transform.localScale = Vector3.one;
                p.SetColorId(id);
                _runtime.Add(id);
            }

            RaiseTopChangedIfHasTop();
            EnsureState();
        }

        public bool TryPeekTop(out ColorId color)
        {
            if (_runtime.Count == 0) { color = default; return false; }
            color = _runtime[^1];
            return true;
        }

        public void PushTop(ColorId color)
        {
            if (_piecePrefab != null)
            {
                var p = Instantiate(_piecePrefab, transform);
                p.name = $"Piece_{_runtime.Count:00}_{color}";
                p.transform.localPosition = new Vector3(0f, _runtime.Count * _stepY, 0f);
                p.transform.localRotation = Quaternion.identity;
                p.transform.localScale = Vector3.one;
                p.SetColorId(color);
            }
            bool hadTop = _runtime.Count > 0;
            _runtime.Add(color);
            if (hadTop) TopColorChanged?.Invoke(this, _runtime[^1]); else RaiseTopChangedIfHasTop();
            EnsureState();
            StackMergeAgent.Nudge(this);
        }

        public bool TryPopTop(out ColorId color)
        {
            if (_runtime.Count == 0) { color = default; return false; }
            color = _runtime[^1];
            _runtime.RemoveAt(_runtime.Count - 1);
            if (transform.childCount > 0) Destroy(transform.GetChild(transform.childCount - 1).gameObject);
            RaiseTopChangedIfHasTop();
            EnsureState();
            StackMergeAgent.Nudge(this);
            return true;
        }

        public int TopRunLength(out ColorId color)
        {
            if (_runtime.Count == 0) { color = default; return 0; }
            color = _runtime[^1];
            int i = _runtime.Count - 1, cnt = 0;
            while (i >= 0 && EqualityComparer<ColorId>.Default.Equals(_runtime[i], color)) { cnt++; i--; }
            return cnt;
        }

        public int MoveTopRunDataOnlyTo(Stack dst)
        {
            if (dst == null || _runtime.Count == 0) return 0;
            var color = _runtime[^1];

            int moved = 0;
            while (_runtime.Count > 0 && EqualityComparer<ColorId>.Default.Equals(_runtime[^1], color))
            {
                _runtime.RemoveAt(_runtime.Count - 1);
                dst._runtime.Add(color);
                moved++;
            }

            RaiseTopChangedIfHasTop();
            dst.RaiseTopChangedIfHasTop();

            if (_animateTransfers && moved > 0 && VisualMergeAnimator.Instance != null)
            {
                _lastAnimTask = VisualMergeAnimator.Instance.TransferAsync(
                    this, dst, color, moved,
                    _pieceMoveDuration, _pieceStepDelay, _pieceEase, _arcHeight,
                    () =>
                    {
                        EnsureState();
                        dst.EnsureState();
                    });
            }
            else
            {
                RebuildVisualFromData();
                dst.RebuildVisualFromData();
                EnsureState();
                dst.EnsureState();
                _lastAnimTask = UniTask.CompletedTask;
            }
            return moved;
        }

        public UniTask WaitAnimationsAsync() => _lastAnimTask.Status == UniTaskStatus.Pending ? _lastAnimTask : UniTask.CompletedTask;
        public UniTask WaitCollapseAsync() => _collapseTask.Status == UniTaskStatus.Pending ? _collapseTask : UniTask.CompletedTask;

        public void RebuildVisualFromData()
        {
            if (_piecePrefab == null) return;
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            for (int i = 0; i < _runtime.Count; i++)
            {
                var id = _runtime[i];
                var p = Instantiate(_piecePrefab, transform);
                p.name = $"Piece_{i:00}_{id}";
                p.transform.localPosition = new Vector3(0f, i * _stepY, 0f);
                p.transform.localRotation = Quaternion.identity;
                p.transform.localScale = Vector3.one;
                p.SetColorId(id);
            }
        }

        public bool HasVisualPiece() => transform.childCount > 0;

        public Transform DetachTopPieceForAnimation()
        {
            if (transform.childCount == 0) return null;
            var t = transform.GetChild(transform.childCount - 1);
            t.SetParent(null, true);
            return t;
        }

        public void AttachPieceVisual(Transform piece)
        {
            if (piece == null) return;
            piece.SetParent(transform, true);
            int i = transform.childCount - 1;
            var local = new Vector3(0f, i * _stepY, 0f);
            piece.localPosition = local;
            piece.localRotation = Quaternion.identity;
            piece.localScale = Vector3.one;
            var hp = piece.GetComponent<HexPiece>();
            if (hp != null) hp.SetColorId(TopColorUnsafe);
            piece.name = $"Piece_{i:00}_{TopColorUnsafe}";
        }

        public Vector3 GetTopSlotWorldPos()
        {
            int idx = transform.childCount;
            var local = new Vector3(0f, idx * _stepY, 0f);
            return transform.TransformPoint(local);
        }

        internal Transform GetPieceTransformAtIndex(int runtimeIndex)
        {
            if (runtimeIndex < 0 || runtimeIndex >= transform.childCount) return null;
            return transform.GetChild(runtimeIndex);
        }

        public void EnsureState()
        {
            if (!_autoCollapse) { TryDeactivateIfEmpty(); return; }
            var removals = ComputeCollapseRemovals(_collapseThreshold);
            if (removals.Count == 0) { TryDeactivateIfEmpty(); return; }

            if (VisualMergeAnimator.Instance != null && _animateCollapse)
            {
                var indices = new List<int>();
                for (int r = 0; r < removals.Count; r++)
                    for (int i = 0; i < removals[r].count; i++)
                        indices.Add(removals[r].start + i);
                indices.Sort((a, b) => b.CompareTo(a));
                _isCollapsing = true;
                _collapseTask = VisualMergeAnimator.Instance.CollapseAsync(
                    this, indices, _collapseDuration, _collapseRise, _collapseEase, _collapseStepDelay,
                    async () =>
                    {
                        if (_collapseGuard) return;
                        _collapseGuard = true;
                        for (int k = 0; k < indices.Count; k++)
                            if (indices[k] >= 0 && indices[k] < _runtime.Count)
                                _runtime.RemoveAt(indices[k]);
                        RaiseTopChangedIfHasTop();
                        RebuildVisualFromData();
                        _collapseGuard = false;
                        _isCollapsing = false;
                        TryDeactivateIfEmpty();
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        EnsureState();
                        StackMergeAgent.Nudge(this);
                    });
            }
            else
            {
                removals.Sort((a, b) => b.start.CompareTo(a.start));
                for (int r = 0; r < removals.Count; r++)
                    if (removals[r].start >= 0 && removals[r].start + removals[r].count <= _runtime.Count)
                        _runtime.RemoveRange(removals[r].start, removals[r].count);
                RaiseTopChangedIfHasTop();
                RebuildVisualFromData();
                EnsureState();
                StackMergeAgent.Nudge(this);
            }
        }

        private void TryDeactivateIfEmpty()
        {
            if (_deactivateWhenEmpty && _runtime.Count == 0)
                gameObject.SetActive(false);
        }

        private List<(int start, int count)> ComputeCollapseRemovals(int threshold)
        {
            var result = new List<(int start, int count)>();
            if (threshold <= 0 || _runtime.Count < threshold) return result;
            int i = 0;
            while (i < _runtime.Count)
            {
                var color = _runtime[i];
                int j = i + 1;
                while (j < _runtime.Count && EqualityComparer<ColorId>.Default.Equals(_runtime[j], color)) j++;
                int runLen = j - i;
                if (runLen >= threshold)
                {
                    int toRemove = (runLen / threshold) * threshold;
                    int start = j - toRemove;
                    result.Add((start, toRemove));
                }
                i = j;
            }
            return result;
        }

        public HexCell GetHostCell() => GetComponentInParent<HexCell>(true);

        private void RaiseTopChangedIfHasTop()
        {
            if (_runtime.Count > 0) TopColorChanged?.Invoke(this, _runtime[^1]);
        }
    }

    internal static class AppPlayExt
    {
        public static bool isplaying(this Application _) => Application.isPlaying;
    }
}
