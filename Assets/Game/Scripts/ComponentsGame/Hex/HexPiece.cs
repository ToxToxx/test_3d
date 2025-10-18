using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class HexPiece : MonoBehaviour
    {
        [SerializeField] private MeshRenderer _renderer;
        [SerializeField] private ColorPalette _palette;
        [SerializeField] private ColorId _colorId;
        [SerializeField] private float _emissionMul = 1.2f;

        private static readonly int _colorProp = Shader.PropertyToID("_Color");
        private static readonly int _emissionProp = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _mpb;

        public ColorId ColorId => _colorId;

        private void Awake()
        {
            if (_renderer == null) _renderer = GetComponentInChildren<MeshRenderer>();
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            Apply();
        }

        public void SetColorId(ColorId id)
        {
            _colorId = Validate(id);
            Apply();
        }

        private ColorId Validate(ColorId id)
        {
            if (_palette != null && _palette.TryGet(id, out _)) return id;
            if (_palette != null && _palette.TryGetFirstValid(out var fallbackId, out _)) return fallbackId;
            return id;
        }

        private void Apply()
        {
            if (_renderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            Color col;
            if (_palette != null && _palette.TryGet(_colorId, out var pcol)) col = pcol;
            else col = ResolveBuiltin(_colorId);

            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(_colorProp, col);
            _mpb.SetColor(_emissionProp, col * _emissionMul);
            _renderer.SetPropertyBlock(_mpb);
        }

        private static Color ResolveBuiltin(ColorId id)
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
                default: return Color.white;
            }
        }
    }
}
