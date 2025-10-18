using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public class Stack : MonoBehaviour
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

        [Header("Debug")]
        [SerializeField] private bool _debugLogs = false;

        // runtime данные стека (снизу -> вверх)
        private readonly List<ColorId> _runtime = new List<ColorId>(32);

        public int Count => _runtime.Count;
        public ColorId TopColor => _runtime.Count > 0 ? _runtime[^1] : ColorId.None;

        public event Action<Stack, ColorId> TopColorChanged;

        private bool _collapseGuard; // защита от повторного EnsureState в onDone анимации

        private void Awake()
        {
            if (_buildOnAwake && Application.isPlaying) Rebuild();
        }

        private void OnEnable() { MergeEngine.Instance?.Register(this); }
        private void OnDisable() { MergeEngine.Instance?.Unregister(this); }

        public virtual void Rebuild()
        {
            if (!Application.isPlaying || _piecePrefab == null) return;

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            _runtime.Clear();

            for (int i = 0; i < _colors.Length; i++)
            {
                var id = _colors[i];
                if (id == ColorId.None) continue;

                var p = Instantiate(_piecePrefab, transform);
                p.name = $"Piece_{i:00}_{id}";
                p.transform.localPosition = new Vector3(0f, i * _stepY, 0f);
                p.transform.localRotation = Quaternion.identity;
                p.transform.localScale = Vector3.one;
                p.SetColor(MapColor(id));

                _runtime.Add(id);
            }

            RaiseTopChanged();
            EnsureState();
            if (_debugLogs) Debug.Log($"[Stack:{name}] Rebuild cnt={Count} top={TopColor}");
        }

        public bool TryPeekTop(out ColorId color)
        {
            if (_runtime.Count == 0) { color = ColorId.None; return false; }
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
                p.SetColor(MapColor(color));
            }

            _runtime.Add(color);
            if (before != TopColor) RaiseTopChanged();
            EnsureState();
        }

        public bool TryPopTop(out ColorId color)
        {
            var before = TopColor;
            if (_runtime.Count == 0) { color = ColorId.None; return false; }

            color = _runtime[^1];
            _runtime.RemoveAt(_runtime.Count - 1);

            if (transform.childCount > 0)
                Destroy(transform.GetChild(transform.childCount - 1).gameObject);

            if (before != TopColor) RaiseTopChanged();
            EnsureState();
            return true;
        }

        public int TopRunLength(out ColorId color)
        {
            color = TopColor;
            if (color == ColorId.None) return 0;
            int i = _runtime.Count - 1, cnt = 0;
            while (i >= 0 && _runtime[i] == color) { cnt++; i--; }
            return cnt;
        }

        /// Переносит ВЕСЬ верхний РАН (данные сразу), визуал — через DOTween поштучно.
        public int MoveTopRunDataOnlyTo(Stack dst)
        {
            if (dst == null) return 0;
            var color = TopColor;
            if (color == ColorId.None) return 0;

            // ДАННЫЕ
            int moved = 0;
            while (_runtime.Count > 0 && _runtime[^1] == color)
            {
                _runtime.RemoveAt(_runtime.Count - 1);
                dst._runtime.Add(color);
                moved++;
            }

            // события верха — для MergeEngine
            RaiseTopChanged();
            dst.RaiseTopChanged();

            if (_animateTransfers && moved > 0 && VisualMergeAnimator.Instance != null)
            {
                VisualMergeAnimator.Instance.EnqueueTransfer(
                    from: this,
                    to: dst,
                    color: color,
                    count: moved,
                    duration: _pieceMoveDuration,
                    delayBetweenPieces: _pieceStepDelay,
                    ease: _pieceEase,
                    arc: _arcHeight,
                    onDone: () =>
                    {
                        // после окончания визуала — финализация (коллапсы/деактивация)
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
            }

            if (_debugLogs) Debug.Log($"[Stack:{name}] Moved {moved} '{color}' -> '{dst.name}' (anim={_animateTransfers})");
            return moved;
        }

        public void RebuildVisualFromData()
        {
            if (_piecePrefab == null) return;

            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);

            for (int i = 0; i < _runtime.Count; i++)
            {
                var id = _runtime[i];
                var p = Instantiate(_piecePrefab, transform);
                p.name = $"Piece_{i:00}_{id}";
                p.transform.localPosition = new Vector3(0f, i * _stepY, 0f);
                p.transform.localRotation = Quaternion.identity;
                p.transform.localScale = Vector3.one;
                p.SetColor(MapColor(id));
            }
        }

        // ==== ХЕЛПЕРЫ ДЛЯ АНИМАТОРА TRANSFER ====
        public bool HasVisualPiece() => transform.childCount > 0;

        public Transform DetachTopPieceForAnimation()
        {
            if (transform.childCount == 0) return null;
            var t = transform.GetChild(transform.childCount - 1);
            t.SetParent(null, true); // временно в корень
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
            piece.name = $"Piece_{i:00}_{TopColor}";
        }

        public Vector3 GetTopSlotWorldPos()
        {
            int idx = transform.childCount; // следующий «люк» сверху
            var local = new Vector3(0f, idx * _stepY, 0f);
            return transform.TransformPoint(local);
        }
        // ========================================

        // ==== ХЕЛПЕРЫ ДЛЯ АНИМАЦИИ COLLAPSE ====
        internal Transform GetPieceTransformAtIndex(int runtimeIndex)
        {
            if (runtimeIndex < 0 || runtimeIndex >= transform.childCount) return null;
            return transform.GetChild(runtimeIndex);
        }
        // ========================================

        /// Сканы/коллапсы + авто-деактивация (с анимацией POP10).
        public void EnsureState()
        {
            if (!_autoCollapse) { TryDeactivateIfEmpty(); return; }

            // 1) Собираем все раны и сколько нужно удалить кратно threshold.
            var removals = ComputeCollapseRemovals(_collapseThreshold);
            if (removals.Count == 0)
            {
                TryDeactivateIfEmpty();
                return;
            }

            if (_animateCollapse && VisualMergeAnimator.Instance != null)
            {
                // 2a) ВИЗУАЛ: анимация исчезновения для всех элементов (в порядке сверху-вниз красиво).
                // Сначала получаем точные runtime-индексы на текущий кадр.
                var indices = new List<int>();
                foreach (var rem in removals)
                {
                    // удаляем rem.count штук, начиная с rem.start
                    for (int i = 0; i < rem.count; i++)
                        indices.Add(rem.start + i);
                }

                // Сортируем по убыванию индекса, чтобы сверху вниз (визуально приятнее) и безопасно удалять позже.
                indices.Sort((a, b) => b.CompareTo(a));

                VisualMergeAnimator.Instance.EnqueueCollapse(
                    stack: this,
                    runtimeIndices: indices,
                    duration: _collapseDuration,
                    rise: _collapseRise,
                    ease: _collapseEase,
                    delayBetween: _collapseStepDelay,
                    onDone: () =>
                    {
                        if (_collapseGuard) return;
                        _collapseGuard = true;

                        // 3) ДАННЫЕ: удаляем из _runtime ПОСЛЕ анимации (с конца, чтобы индексы не смещались).
                        foreach (var idx in indices)
                        {
                            if (idx >= 0 && idx < _runtime.Count)
                                _runtime.RemoveAt(idx);
                        }

                        // уведомляем про смену верха, перестраиваем визуал остатка
                        RaiseTopChanged();
                        RebuildVisualFromData();

                        _collapseGuard = false;

                        // после удаления может образоваться новый матч → повторный EnsureState
                        EnsureState();
                    });
            }
            else
            {
                // 2b) БЕЗ АНИМАЦИИ: сразу чистим данные блоками (с конца).
                // Сортируем блоки по старту убыванию и удаляем диапазоны.
                removals.Sort((a, b) => b.start.CompareTo(a.start));
                foreach (var rem in removals)
                {
                    if (rem.start >= 0 && rem.start + rem.count <= _runtime.Count)
                        _runtime.RemoveRange(rem.start, rem.count);
                }

                RaiseTopChanged();
                RebuildVisualFromData();

                // рекурсивно — вдруг появились новые матчи после удаления
                EnsureState();
            }
        }

        private void TryDeactivateIfEmpty()
        {
            if (_deactivateWhenEmpty && _runtime.Count == 0)
                gameObject.SetActive(false);
        }

        // возвращает список диапазонов (start, count), которые надо удалить (кратно threshold) по всем ранам
        private List<(int start, int count)> ComputeCollapseRemovals(int threshold)
        {
            var result = new List<(int start, int count)>();
            if (threshold <= 0 || _runtime.Count < threshold) return result;

            int i = 0;
            while (i < _runtime.Count)
            {
                var color = _runtime[i];
                int j = i + 1;
                while (j < _runtime.Count && _runtime[j] == color) j++;
                int runLen = j - i;

                if (runLen >= threshold)
                {
                    int toRemove = (runLen / threshold) * threshold; // 10, 20, 30, ...
                    // удаляем с ВЕРХА этого рана (визуально ожидаемо). верх рана — индекс j-1
                    int start = j - toRemove; // так снимаем «сверху» рана
                    result.Add((start, toRemove));
                }

                i = j;
            }
            return result;
        }

        public HexCell GetHostCell() => GetComponentInParent<HexCell>(true);

        private void RaiseTopChanged() => TopColorChanged?.Invoke(this, TopColor);

        private static Color MapColor(ColorId id)
        {
            switch (id)
            {
                case ColorId.Red: return new Color(1f, 0f, 0f);
                case ColorId.Green: return new Color(0f, 1f, 0.3f);
                case ColorId.Blue: return new Color(0f, 0.35f, 1f);
                case ColorId.Yellow: return new Color(1f, 0.95f, 0f);
                case ColorId.Purple: return new Color(0.85f, 0f, 1f);
                case ColorId.Orange: return new Color(1f, 0.4f, 0f);
                case ColorId.Cyan: return new Color(0f, 1f, 1f);
                case ColorId.White: return Color.white;
                case ColorId.Black: return Color.black;
                default: return new Color(1f, 1f, 1f, 0f);
            }
        }
    }
}
