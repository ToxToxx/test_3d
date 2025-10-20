using UnityEngine;
using UnityEngine.UI;
using UniRx;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform), typeof(Image))]
    public sealed class TutorialHand : MonoBehaviour
    {
        [Header("Positions (Canvas)")]
        [SerializeField] private Vector2 _stackHandPos;
        [SerializeField] private Vector2 _cellHandPos;

        [Header("Camera FX Toggle")]
        [SerializeField] private CameraRenderTexture _cameraFx;

        [Header("Motion")]
        [SerializeField] private float _moveLerp = 10f;
        [SerializeField] private float _bobAmplitude = 8f;
        [SerializeField] private float _bobSpeed = 2f;
        [SerializeField] private float _pulseScale = 1.1f;
        [SerializeField] private float _pulseSpeed = 6f;

        private readonly BoolReactiveProperty _isShown = new BoolReactiveProperty(false);
        public IReadOnlyReactiveProperty<bool> IsShownStream => _isShown;

        private RectTransform _rect;
        private Image _image;
        private Vector2 _targetPos;
        private float _bobT;
        private float _pulseT;
        private bool _visible;
        private bool _ready;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _image = GetComponent<Image>();
            SetVisible(false);
            _ready = false;
            if (_cameraFx != null) _cameraFx.OnAnimationCompleted += OnCameraAnimCompleted;
        }

        private void OnDestroy()
        {
            if (_cameraFx != null) _cameraFx.OnAnimationCompleted -= OnCameraAnimCompleted;
        }

        private void OnCameraAnimCompleted(bool zoomedIn)
        {
            _ready = zoomedIn;
            if (_ready) ShowStack();
            else SetVisible(false);
        }

        private void Update()
        {
            if (!_visible) return;

            _rect.anchoredPosition = Vector2.Lerp(
                _rect.anchoredPosition, _targetPos,
                1f - Mathf.Exp(-_moveLerp * Time.unscaledDeltaTime));

            _bobT += Time.unscaledDeltaTime * _bobSpeed;
            _pulseT += Time.unscaledDeltaTime * _pulseSpeed;

            var pos = _rect.anchoredPosition;
            pos.y += Mathf.Sin(_bobT) * _bobAmplitude * Time.unscaledDeltaTime;
            _rect.anchoredPosition = pos;

            float s = Mathf.Lerp(1f, _pulseScale, (Mathf.Sin(_pulseT) + 1f) * 0.5f);
            _rect.localScale = new Vector3(s, s, 1f);
        }

        private void SetVisible(bool v)
        {
            _visible = v;
            if (_image != null) _image.enabled = v;
            _isShown.Value = v;
        }

        public void ShowStack()
        {
            if (!_ready) return;
            _targetPos = _stackHandPos;
            SetVisible(true);
            if (_cameraFx) _cameraFx.enabled = true;
        }

        public void ShowCell()
        {
            if (!_ready) return;
            _targetPos = _cellHandPos;
            SetVisible(true);
            if (_cameraFx) _cameraFx.enabled = true;
        }

        public void Hide()
        {
            SetVisible(false);
            if (_cameraFx) _cameraFx.enabled = false;
        }
    }
}
