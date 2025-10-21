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
        [SerializeField] private float _pieceMoveDuration = 0.80f;
        [SerializeField] private float _pieceStepDelay = 0.10f;
        [SerializeField] private Ease _pieceEase = Ease.InOutSine;
        [SerializeField] private float _arcHeight = 0.15f;
        [SerializeField] private float _minMoveDuration = 0.40f;

        [Header("Animation: collapse")]
        [SerializeField] private bool _animateCollapse = true;
        [SerializeField] private float _collapseDuration = 0.80f;
        [SerializeField] private float _collapseRise = 0.10f;
        [SerializeField] private float _collapseStepDelay = 0.06f;
        [SerializeField] private Ease _collapseEase = Ease.InBack;
        [SerializeField] private float _minCollapseDuration = 0.35f;

        private readonly List<ColorId> _runtime = new List<ColorId>(32);

        private UniTask _lastAnimTask = UniTask.CompletedTask;
        private UniTask _collapseTask = UniTask.CompletedTask;
        private bool _animPending;
        private bool _collapsePending;
        private bool _isCollapsing;
        private bool _collapseGuard;

        public int Count => _runtime.Count;
        public bool IsCollapsing => _isCollapsing;
        public bool IsBusy => _isCollapsing || _animPending || _collapsePending;

        public event Action<Stack, ColorId> TopColorChanged;

        private void Awake()
        {
            if (_buildOnAwake && Application.isPlaying) Rebuild();
        }

        private void OnEnable()
        {
            StackMergeAgent.Nudge(this);
        }

        public void Rebuild()
        {
            if (!Application.isPlaying || _piecePrefab == null) return;

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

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
            RaiseTopChanged();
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
            var before = TopColor;
            if (_piecePrefab != null)
            {
                var p = Instantiate(_piecePrefab, transform);
                p.name = $"Piece_{_runtime.Count:00}_{color}";
                p.transform.localPosition = new Vector3(0f, _runtime.Count * _stepY, 0f);
                p.transform.localRotation = Quaternion.identity;
                p.transform.localScale = Vector3.one;
                p.SetColorId(color);
            }
            _runtime.Add(color);
            if (!EqualityComparer<ColorId>.Default.Equals(before, TopColor)) RaiseTopChanged();
            EnsureState();
            StackMergeAgent.Nudge(this);
        }

        public bool TryPopTop(out ColorId color)
        {
            var before = TopColor;
            if (_runtime.Count == 0) { color = default; return false; }
            color = _runtime[^1];
            _runtime.RemoveAt(_runtime.Count - 1);
            if (transform.childCount > 0) Destroy(transform.GetChild(transform.childCount - 1).gameObject);
            if (!EqualityComparer<ColorId>.Default.Equals(before, TopColor)) RaiseTopChanged();
            EnsureState();
            StackMergeAgent.Nudge(this);
            return true;
        }

        public int TopRunLength(out ColorId color)
        {
            color = TopColor;
            if (_runtime.Count == 0) return 0;
            int i = _runtime.Count - 1, cnt = 0;
            while (i >= 0 && EqualityComparer<ColorId>.Default.Equals(_runtime[i], color)) { cnt++; i--; }
            return cnt;
        }

        public int MoveTopRunDataOnlyTo(Stack dst)
        {
            if (dst == null) return 0;
            var color = TopColor;
            if (_runtime.Count == 0) return 0;

            int moved = 0;
            while (_runtime.Count > 0 && EqualityComparer<ColorId>.Default.Equals(_runtime[^1], color))
            {
                _runtime.RemoveAt(_runtime.Count - 1);
                dst._runtime.Add(color);
                moved++;
            }

            RaiseTopChanged();
            dst.RaiseTopChanged();

            if (_animateTransfers && moved > 0 && VisualMergeAnimator.Instance != null)
            {
                float mul = MergeCombo.DurationMultiplier();
                float dur = Mathf.Max(_minMoveDuration, _pieceMoveDuration * mul);
                float stepDelay = Mathf.Max(0f, _pieceStepDelay * mul);

                _animPending = true;
                _lastAnimTask = VisualMergeAnimator.Instance.TransferAsync(
                    this, dst, color, moved,
                    dur, stepDelay, _pieceEase, _arcHeight);

                TrackAnim(_lastAnimTask, dst);
            }
            else
            {
                RebuildVisualFromData();
                dst.RebuildVisualFromData();
                EnsureState();
                dst.EnsureState();
                _animPending = false;
                _lastAnimTask = UniTask.CompletedTask;
            }

            return moved;
        }

        public UniTask WaitAnimationsAsync() => _animPending ? _lastAnimTask : UniTask.CompletedTask;
        public bool IsCollapsingFlag() => _isCollapsing;
        public UniTask WaitCollapseAsync() => _collapsePending ? _collapseTask : UniTask.CompletedTask;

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

        public bool HasVisualPiece() => this && transform.childCount > 0;

        public Transform DetachTopPieceForAnimation()
        {
            if (!this || transform.childCount == 0) return null;
            var t = transform.GetChild(transform.childCount - 1);
            t.SetParent(null, true);
            return t;
        }

        public void AttachPieceVisual(Transform piece)
        {
            if (!this || piece == null) return;
            piece.SetParent(transform, true);
            int i = transform.childCount - 1;
            var local = new Vector3(0f, i * _stepY, 0f);
            piece.localPosition = local;
            piece.localRotation = Quaternion.identity;
            piece.localScale = Vector3.one;
            piece.name = $"Piece_{i:00}_{TopColor}";
        }

        public Vector3 GetTopSlotWorldPos()
        {
            int idx = transform.childCount;
            var local = new Vector3(0f, idx * _stepY, 0f);
            return transform.TransformPoint(local);
        }

        internal Transform GetPieceTransformAtIndex(int runtimeIndex)
        {
            if (!this) return null;
            if (runtimeIndex < 0 || runtimeIndex >= transform.childCount) return null;
            return transform.GetChild(runtimeIndex);
        }

        public void EnsureState()
        {
            if (!this || gameObject == null) return;

            if (!_autoCollapse) { TryDeactivateIfEmpty(); return; }
            var removals = ComputeCollapseRemovals(_collapseThreshold);
            if (removals.Count == 0) { TryDeactivateIfEmpty(); return; }

            if (VisualMergeAnimator.Instance != null && _animateCollapse)
            {
                var indices = new List<int>();
                foreach (var rem in removals)
                    for (int i = 0; i < rem.count; i++)
                        indices.Add(rem.start + i);
                indices.Sort((a, b) => b.CompareTo(a));

                float mul = MergeCombo.DurationMultiplier();
                float dur = Mathf.Max(_minCollapseDuration, _collapseDuration * mul);
                float stepDelay = Mathf.Max(0f, _collapseStepDelay * mul);

                _isCollapsing = true;
                _collapsePending = true;
                _collapseTask = VisualMergeAnimator.Instance.CollapseAsync(
                    this, indices, dur, _collapseRise, _collapseEase, stepDelay,
                    async () =>
                    {
                        if (!this || gameObject == null) return;
                        if (_collapseGuard) return;
                        _collapseGuard = true;

                        for (int i = 0; i < indices.Count; i++)
                        {
                            var idx = indices[i];
                            if (idx >= 0 && idx < _runtime.Count)
                                _runtime.RemoveAt(idx);
                        }

                        RaiseTopChanged();
                        RebuildVisualFromData();
                        _collapseGuard = false;
                        _isCollapsing = false;
                        TryDeactivateIfEmpty();
                        await UniTask.Yield(PlayerLoopTiming.Update);
                        if (this && gameObject != null) EnsureState();
                        StackMergeAgent.Nudge(this);
                    });
                TrackCollapse(_collapseTask);
            }
            else
            {
                removals.Sort((a, b) => b.start.CompareTo(a.start));
                foreach (var rem in removals)
                    if (rem.start >= 0 && rem.start + rem.count <= _runtime.Count)
                        _runtime.RemoveRange(rem.start, rem.count);
                RaiseTopChanged();
                RebuildVisualFromData();
                EnsureState();
                StackMergeAgent.Nudge(this);
            }
        }

        private void TryDeactivateIfEmpty()
        {
            if (!this || gameObject == null) return;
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

        public HexCell GetHostCell() => this ? GetComponentInParent<HexCell>(true) : null;

        private void RaiseTopChanged() => TopColorChanged?.Invoke(this, TopColor);

        public ColorId TopColor => _runtime.Count > 0 ? _runtime[^1] : default;

        private async UniTaskVoid TrackAnim(UniTask t, Stack other)
        {
            try { await t; }
            finally
            {
                if (this && gameObject != null) EnsureState();
                if (other && other.gameObject != null) other.EnsureState();
                if (this && gameObject != null)
                {
                    _animPending = false;
                    StackMergeAgent.Nudge(this);
                    var host = GetHostCell();
                    if (host) StackMergeAgent.NudgeAround(host);
                }
            }
        }

        private async UniTaskVoid TrackCollapse(UniTask t)
        {
            try { await t; }
            finally
            {
                if (this && gameObject != null)
                {
                    _collapsePending = false;
                    StackMergeAgent.Nudge(this);
                    var host = GetHostCell();
                    if (host) StackMergeAgent.NudgeAround(host);
                }
            }
        }

        public Vector3 GetSlotWorldPosByIndex(int index)
        {
            var local = new Vector3(0f, index * _stepY, 0f);
            return transform.TransformPoint(local);
        }
    }
}
