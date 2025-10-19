using UnityEngine;
using UnityEngine.UI;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(Image))]
    public sealed class TutorialHand : MonoBehaviour
    {
        [Header("Move Settings")]
        [SerializeField] private float _moveLerp = 10f;
        [SerializeField] private float _bobAmplitude = 8f;
        [SerializeField] private float _bobSpeed = 2f;
        [SerializeField] private float _pulseScale = 1.1f;
        [SerializeField] private float _pulseSpeed = 6f;

        private RectTransform _rect;
        private Image _image;
        private Vector2 _targetPos;
        private float _bobT;
        private float _pulseT;
        private bool _visible;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _image = GetComponent<Image>();
            SetVisible(false);
        }

        private void Update()
        {
            if (!_visible) return;

            _rect.anchoredPosition = Vector2.Lerp(
                _rect.anchoredPosition,
                _targetPos,
                1f - Mathf.Exp(-_moveLerp * Time.unscaledDeltaTime)
            );

            _bobT += Time.unscaledDeltaTime * _bobSpeed;
            _pulseT += Time.unscaledDeltaTime * _pulseSpeed;

            float bob = Mathf.Sin(_bobT) * _bobAmplitude * Time.unscaledDeltaTime;
            float scale = Mathf.Lerp(1f, _pulseScale, (Mathf.Sin(_pulseT) + 1f) * 0.5f);

            var pos = _rect.anchoredPosition;
            pos.y += bob;
            _rect.anchoredPosition = pos;
            _rect.localScale = new Vector3(scale, scale, 1f);
        }

        private void SetVisible(bool v)
        {
            _visible = v;
            if (_image != null) _image.enabled = v;
        }

        public void ShowAt(Vector2 canvasPos)
        {
            _targetPos = canvasPos;
            SetVisible(true);
        }

        public void Hide()
        {
            SetVisible(false);
        }
    }
}
