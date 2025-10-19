using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class LogoAppearTween : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private bool _playOnEnable = true;

        [Header("Intro")]
        [SerializeField] private float _delay = 0.1f;
        [SerializeField] private float _fadeDuration = 0.4f;
        [SerializeField] private float _scaleDuration = 0.8f;
        [SerializeField] private float _startScale = 0.2f;
        [SerializeField] private float _endScale = 1f;
        [SerializeField] private float _spinDegrees = 360f;
        [SerializeField] private float _spinDuration = 0.9f;
        [SerializeField] private float _punchStrength = 0.08f;
        [SerializeField] private float _punchDuration = 0.25f;

        private Sequence _seq;
        private Vector3 _baseScale;
        private Vector3 _baseEuler;

        private void Awake()
        {
            if (_rect == null) _rect = (RectTransform)transform;
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _baseScale = _rect.localScale;
            _baseEuler = _rect.localEulerAngles;
        }

        private void OnEnable()
        {
            if (_playOnEnable) Play();
        }

        private void OnDisable()
        {
            Stop();
            ResetState();
        }

        public void Play()
        {
            Stop();
            ResetState();

            _seq = DOTween.Sequence();
            _seq.SetUpdate(false);
            _seq.SetDelay(_delay);

            _seq.Append(_group.DOFade(1f, _fadeDuration).SetEase(Ease.OutSine));
            _seq.Join(_rect.DOScale(_endScale * _baseScale, _scaleDuration).From(_startScale * _baseScale).SetEase(Ease.OutBack));
            _seq.Join(_rect.DOLocalRotate(_baseEuler + new Vector3(0f, 0f, _spinDegrees), _spinDuration, RotateMode.FastBeyond360).From(_baseEuler).SetEase(Ease.OutCubic));
            _seq.Append(_rect.DOPunchScale(Vector3.one * _punchStrength, _punchDuration, 8, 0.5f));
        }

        public void Stop()
        {
            if (_seq != null && _seq.IsActive())
            {
                _seq.Kill();
                _seq = null;
            }
        }

        public void ResetState()
        {
            _rect.localScale = _startScale * _baseScale;
            _rect.localEulerAngles = _baseEuler;
            _group.alpha = 0f;
        }
    }
}
