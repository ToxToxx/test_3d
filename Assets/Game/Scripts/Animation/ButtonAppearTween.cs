using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class ButtonAppearTween : MonoBehaviour
    {
        [SerializeField] private RectTransform _rect;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Selectable _selectable;
        [SerializeField] private bool _playOnEnable = true;

        [Header("Intro")]
        [SerializeField] private float _delay = 0.15f;
        [SerializeField] private float _slideDistance = 120f;
        [SerializeField] private float _slideDuration = 0.55f;
        [SerializeField] private float _fadeDuration = 0.35f;

        [Header("Squash & Bounce")]
        [SerializeField] private float _squashInScaleX = 1.12f;
        [SerializeField] private float _squashInScaleY = 0.88f;
        [SerializeField] private float _squashDuration = 0.12f;
        [SerializeField] private float _bounceOvershoot = 1.06f;
        [SerializeField] private float _bounceDuration = 0.18f;

        [Header("Idle Pulse")]
        [SerializeField] private bool _idlePulse = true;
        [SerializeField] private float _pulseScale = 1.02f;
        [SerializeField] private float _pulseDuration = 0.9f;

        private Sequence _seq;
        private Tween _idleT;
        private Vector2 _basePos;
        private Vector3 _baseScale;

        private void Awake()
        {
            if (_rect == null) _rect = (RectTransform)transform;
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            if (_selectable == null) _selectable = GetComponent<Selectable>();
            _basePos = _rect.anchoredPosition;
            _baseScale = _rect.localScale;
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
            if (_selectable != null) _selectable.interactable = false;

            _seq = DOTween.Sequence();
            _seq.SetUpdate(false);
            _seq.SetDelay(_delay);
            _seq.Append(_group.DOFade(1f, _fadeDuration).SetEase(Ease.OutSine));
            _seq.Join(_rect.DOAnchorPosY(_basePos.y, _slideDuration).SetEase(Ease.OutBack));
            _seq.Append(_rect.DOScale(new Vector3(_squashInScaleX, _squashInScaleY, 1f), _squashDuration).SetEase(Ease.OutCubic));
            _seq.Append(_rect.DOScale(_bounceOvershoot * _baseScale, _bounceDuration).SetEase(Ease.OutBack));
            _seq.Append(_rect.DOScale(_baseScale, _bounceDuration * 0.8f).SetEase(Ease.OutCubic));
            _seq.OnComplete(OnCompleteIntro);
        }

        public void Stop()
        {
            if (_seq != null && _seq.IsActive())
            {
                _seq.Kill();
                _seq = null;
            }
            if (_idleT != null && _idleT.IsActive())
            {
                _idleT.Kill();
                _idleT = null;
            }
        }

        public void ResetState()
        {
            _rect.anchoredPosition = new Vector2(_basePos.x, _basePos.y - _slideDistance);
            _rect.localScale = _baseScale;
            _group.alpha = 0f;
            if (_selectable != null) _selectable.interactable = false;
        }

        private void OnCompleteIntro()
        {
            if (_selectable != null) _selectable.interactable = true;
            if (_idlePulse) StartIdlePulse();
        }

        private void StartIdlePulse()
        {
            _idleT = _rect.DOScale(_pulseScale * _baseScale, _pulseDuration).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }
    }
}
