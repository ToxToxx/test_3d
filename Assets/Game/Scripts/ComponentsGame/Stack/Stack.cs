using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public class Stack : MonoBehaviour
    {
        [Header("Init")]
        [SerializeField] protected ColorId[] _colors = Array.Empty<ColorId>();
        [SerializeField] protected HexPiece _piecePrefab;
        [SerializeField] protected float _stepY = 0.25f;
        [SerializeField] protected bool _buildOnAwake = true;

        [Header("Match / Cleanup")]
        [SerializeField] private bool _autoCollapse = true;      
        [SerializeField] private int _collapseThreshold = 10;    
        [SerializeField] private bool _deactivateWhenEmpty = true;

        [Header("Debug")]
        [SerializeField] protected bool _debugLogs = true;

        protected readonly List<ColorId> _runtime = new List<ColorId>(32);

        public int Count => _runtime.Count;
        public ColorId TopColor => (_runtime.Count > 0) ? _runtime[_runtime.Count - 1] : ColorId.None;

        public event Action<Stack, ColorId> TopColorChanged;

        protected virtual void Awake()
        {
            if (_buildOnAwake && Application.isPlaying) Rebuild();
        }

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

                var piece = Instantiate(_piecePrefab, transform);
                piece.name = $"Piece_{i:00}_{id}";
                piece.transform.localPosition = new Vector3(0f, i * _stepY, 0f);
                piece.transform.localRotation = Quaternion.identity;
                piece.transform.localScale = Vector3.one;
                piece.SetColor(MapColor(id));

                _runtime.Add(id);
            }

            RaiseTopChanged();
            if (_debugLogs) Debug.Log($"[Stack:{name}] Rebuild, count={Count}, top={TopColor}");

            EnsureState(); 
        }

        public bool TryPeekTop(out ColorId color)
        {
            if (_runtime.Count == 0) { color = ColorId.None; return false; }
            color = _runtime[_runtime.Count - 1];
            return true;
        }

        public bool TryPopTop(out ColorId color)
        {
            var before = TopColor;
            if (_runtime.Count == 0) { color = ColorId.None; return false; }
            color = _runtime[_runtime.Count - 1];
            _runtime.RemoveAt(_runtime.Count - 1);
            if (transform.childCount > 0) Destroy(transform.GetChild(transform.childCount - 1).gameObject);
            if (before != TopColor) RaiseTopChanged();
            if (_debugLogs) Debug.Log($"[Stack:{name}] Pop -> {color}, new top={TopColor}, cnt={Count}");

            EnsureState();
            return true;
        }

        public void PushTop(ColorId color)
        {
            var before = TopColor;
            if (_piecePrefab != null)
            {
                var piece = Instantiate(_piecePrefab, transform);
                var y = _runtime.Count * _stepY;
                piece.name = $"Piece_{_runtime.Count:00}_{color}";
                piece.transform.localPosition = new Vector3(0f, y, 0f);
                piece.transform.localRotation = Quaternion.identity;
                piece.transform.localScale = Vector3.one;
                piece.SetColor(MapColor(color));
            }
            _runtime.Add(color);
            if (before != TopColor) RaiseTopChanged();
            if (_debugLogs) Debug.Log($"[Stack:{name}] Push <- {color}, new top={TopColor}, cnt={Count}");

            EnsureState();
        }

        public int TopRunLength(out ColorId color)
        {
            color = TopColor;
            if (color == ColorId.None) return 0;
            int i = _runtime.Count - 1, cnt = 0;
            while (i >= 0 && _runtime[i] == color) { cnt++; i--; }
            return cnt;
        }

        public int MoveTopRunDataOnlyTo(Stack dst)
        {
            if (dst == null) return 0;
            var color = TopColor;
            if (color == ColorId.None) return 0;

            int moved = 0;
            while (_runtime.Count > 0 && _runtime[_runtime.Count - 1] == color)
            {
                _runtime.RemoveAt(_runtime.Count - 1);
                dst._runtime.Add(color);
                moved++;
            }

            RaiseTopChanged();
            dst.RaiseTopChanged();

            RebuildVisualFromData();
            dst.RebuildVisualFromData();

            if (_debugLogs) Debug.Log($"[Stack:{name}] Moved {moved} '{color}' -> '{dst.name}'. SrcCnt={Count}, DstCnt={dst.Count}, SrcTop={TopColor}, DstTop={dst.TopColor}");

            EnsureState();
            dst.EnsureState();

            return moved;
        }

        public void RebuildVisualFromData()
        {
            if (_piecePrefab == null) return;
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            for (int i = 0; i < _runtime.Count; i++)
            {
                var id = _runtime[i];
                var piece = Instantiate(_piecePrefab, transform);
                piece.name = $"Piece_{i:00}_{id}";
                piece.transform.localPosition = new Vector3(0f, i * _stepY, 0f);
                piece.transform.localRotation = Quaternion.identity;
                piece.transform.localScale = Vector3.one;
                piece.SetColor(MapColor(id));
            }
        }

        protected void RaiseTopChanged()
        {
            TopColorChanged?.Invoke(this, TopColor);
            if (_debugLogs) Debug.Log($"[Stack:{name}] TopColorChanged -> {TopColor}");
        }

        private int CollapseAllRuns(int threshold)
        {
            if (!_autoCollapse || threshold <= 0 || _runtime.Count < threshold) return 0;

            int removedTotal = 0;
            int i = 0;
            while (i < _runtime.Count)
            {
                var color = _runtime[i];
                int j = i + 1;
                while (j < _runtime.Count && _runtime[j] == color) j++;
                int runLen = j - i;

                if (runLen >= threshold)
                {
                    int toRemove = (runLen / threshold) * threshold; 
                    _runtime.RemoveRange(i, toRemove);
                    removedTotal += toRemove;

                    continue;
                }

                i = j; 
            }

            if (removedTotal > 0)
            {
                RaiseTopChanged();
                RebuildVisualFromData();
                if (_debugLogs) Debug.Log($"[Stack:{name}] CollapseAllRuns removed={removedTotal} (threshold={threshold}), newCnt={Count}, top={TopColor}");
            }

            return removedTotal;
        }

        public void EnsureState()
        {
            int removed = CollapseAllRuns(_collapseThreshold);

            if (_deactivateWhenEmpty && _runtime.Count == 0)
            {
                if (_debugLogs) Debug.Log($"[Stack:{name}] Became empty -> SetActive(false)");
                gameObject.SetActive(false);
            }
        }

        public HexCell GetHostCell() => GetComponentInParent<HexCell>(true);

        protected static Color MapColor(ColorId id)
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
