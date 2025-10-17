using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class HexPiece : MonoBehaviour
    {
        [SerializeField] private MeshRenderer _renderer;

        private static readonly int _colorProp = Shader.PropertyToID("_Color");
        private static readonly int _emissionProp = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            if (_renderer == null) _renderer = GetComponentInChildren<MeshRenderer>();
            _mpb = new MaterialPropertyBlock();
            if (_renderer != null && _renderer.sharedMaterial != null)
                _renderer.sharedMaterial.EnableKeyword("_EMISSION");
        }

        public void SetColor(Color color)
        {
            if (_renderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(_colorProp, color);
            _mpb.SetColor(_emissionProp, color * 1.2f);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
