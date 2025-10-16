using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public class Stack : MonoBehaviour
    {
        [SerializeField] protected ColorId[] _colors = Array.Empty<ColorId>();
        [SerializeField] protected HexPiece _piecePrefab;
        [SerializeField] protected float _stepY = 0.25f;
        [SerializeField] protected bool _buildOnAwake = true;

        protected readonly List<ColorId> _runtime = new List<ColorId>(32);
        public int Count => _runtime.Count;

        protected virtual void Awake()
        {
            if (_buildOnAwake && Application.isPlaying)
                Rebuild();
        }

        public virtual void Rebuild()
        {
            if (!Application.isPlaying) return;
            if (_piecePrefab == null) return;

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
        }

        public bool TryPeekTop(out ColorId color)
        {
            if (_runtime.Count == 0)
            {
                color = ColorId.None;
                return false;
            }
            color = _runtime[_runtime.Count - 1];
            return true;
        }

        public bool TryPopTop(out ColorId color)
        {
            if (_runtime.Count == 0)
            {
                color = ColorId.None;
                return false;
            }

            color = _runtime[_runtime.Count - 1];
            _runtime.RemoveAt(_runtime.Count - 1);

            if (transform.childCount > 0)
                Destroy(transform.GetChild(transform.childCount - 1).gameObject);

            return true;
        }

        public void PushTop(ColorId color)
        {
            if (_piecePrefab == null) return;

            var piece = Instantiate(_piecePrefab, transform);
            var y = _runtime.Count * _stepY;
            piece.name = $"Piece_{_runtime.Count:00}_{color}";
            piece.transform.localPosition = new Vector3(0f, y, 0f);
            piece.transform.localRotation = Quaternion.identity;
            piece.transform.localScale = Vector3.one;
            piece.SetColor(MapColor(color));

            _runtime.Add(color);
        }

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
