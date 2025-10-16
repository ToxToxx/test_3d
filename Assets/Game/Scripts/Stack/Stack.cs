using System;
using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class Stack : MonoBehaviour
    {
        [Header("Setup")]
        [SerializeField] private ColorId[] _colors = Array.Empty<ColorId>();
        [SerializeField] private HexPiece _piecePrefab;
        [SerializeField] private float _stepY = 0.25f;
        [SerializeField] private bool _buildOnAwake = true;

        public ReadOnlySpan<ColorId> ColorsSpan => _colors;

        private void Awake()
        {
            if (_buildOnAwake && Application.isPlaying)
                Rebuild();
        }

        public void Rebuild()
        {
            if (!Application.isPlaying) return;
            if (_piecePrefab == null) return;

            ClearChildren();

            for (int i = 0; i < _colors.Length; i++)
            {
                var colorId = _colors[i];
                if (colorId == ColorId.None) continue;

                var piece = Instantiate(_piecePrefab, transform);
                piece.name = $"Piece_{i:00}_{colorId}";
                piece.transform.localPosition = new Vector3(0f, i * _stepY, 0f);
                piece.transform.localRotation = Quaternion.identity;
                piece.transform.localScale = Vector3.one;

                piece.SetColor(MapColor(colorId));
            }
        }

        private void ClearChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
                Destroy(transform.GetChild(i).gameObject);
        }

        private static Color MapColor(ColorId id)
        {
            switch (id)
            {
                case ColorId.Red: return new Color(1.00f, 0.00f, 0.00f);
                case ColorId.Green: return new Color(0.00f, 1.00f, 0.30f);
                case ColorId.Blue: return new Color(0.00f, 0.35f, 1.00f);
                case ColorId.Yellow: return new Color(1.00f, 0.95f, 0.00f);
                case ColorId.Purple: return new Color(0.85f, 0.00f, 1.00f);
                case ColorId.Orange: return new Color(1.00f, 0.40f, 0.00f);
                case ColorId.Cyan: return new Color(0.00f, 1.00f, 1.00f);
                case ColorId.White: return Color.white;
                case ColorId.Black: return Color.black;
                default: return new Color(1f, 1f, 1f, 0f);
            }
        }
    }
}
