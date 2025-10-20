using UnityEngine;
using System;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[ExecuteInEditMode]
public sealed class CameraRenderTexture : MonoBehaviour
{
    [SerializeField] private Material _mat;

    [Header("Shader Props")]
    [SerializeField] private string _centerXProp = "_CenterX";
    [SerializeField] private string _centerYProp = "_CenterY";
    [SerializeField] private string _radiusProp = "_Radius";
    [SerializeField] private string _sharpProp = "_Sharpness";

    [Header("Mask Params")]
    [SerializeField] private float _centerX = 0.25f;
    [SerializeField] private float _centerY = 0.25f;
    [SerializeField] private float _startRadius = 0.1f;
    [SerializeField] private float _endRadius = 0.35f;
    [SerializeField] private float _sharpness = 1f;

    [Header("Animation")]
    [SerializeField] private float _duration = 0.6f;
    [SerializeField] private float _delay = 0f;
    [SerializeField] private bool _playOnEnable = true;
    [SerializeField] private AnimationCurve _curve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("FOV")]
    [SerializeField] private bool _animateFov = true;
    [SerializeField] private float _startFov = 60f;
    [SerializeField] private float _endFov = 60f;
    [SerializeField] private float _restoreDuration = 0.35f;

    public event Action<bool> OnAnimationCompleted;

    private int _idCenterX, _idCenterY, _idRadius, _idSharp;
    private float _time;
    private bool _playing;

    private float _rtStartRadius, _rtEndRadius, _rtStartFov, _rtEndFov, _rtDuration, _rtDelay;
    private Camera _cam;

    private void CacheIds()
    {
        _idCenterX = Shader.PropertyToID(_centerXProp);
        _idCenterY = Shader.PropertyToID(_centerYProp);
        _idRadius = Shader.PropertyToID(_radiusProp);
        _idSharp = Shader.PropertyToID(_sharpProp);
    }

    private void Awake() { _cam = GetComponent<Camera>(); }

    private void OnEnable()
    {
        if (_cam == null) _cam = GetComponent<Camera>();
        CacheIds();
        PushStaticProps();
        if (_mat) _mat.SetFloat(_idRadius, _startRadius);
        if (_animateFov) _cam.fieldOfView = _startFov;
        if (_playOnEnable) Play();
    }

    private void OnValidate()
    {
        if (_cam == null) _cam = GetComponent<Camera>();
        CacheIds();
        _centerX = Mathf.Clamp01(_centerX);
        _centerY = Mathf.Clamp01(_centerY);
        _sharpness = Mathf.Max(0.0001f, _sharpness);
        PushStaticProps();
        if (_mat) _mat.SetFloat(_idRadius, _playing ? _rtStartRadius : _endRadius);
        if (_animateFov) _cam.fieldOfView = _playing ? _rtStartFov : _endFov;
    }

    private void PushStaticProps()
    {
        if (_mat == null) return;
        _mat.SetFloat(_idCenterX, _centerX);
        _mat.SetFloat(_idCenterY, _centerY);
        _mat.SetFloat(_idSharp, _sharpness);
    }

    private void Update()
    {
        if (_mat == null) return;
        PushStaticProps();
        if (!_playing) return;

        _time += Application.isPlaying ? Time.unscaledDeltaTime : 0f;
        if (_time < _rtDelay) return;

        float t = _rtDuration > 0f ? Mathf.Clamp01((_time - _rtDelay) / _rtDuration) : 1f;
        float k = _curve != null ? _curve.Evaluate(t) : t;

        float r = Mathf.LerpUnclamped(_rtStartRadius, _rtEndRadius, k);
        _mat.SetFloat(_idRadius, r);

        if (_animateFov && _cam != null)
        {
            float f = Mathf.LerpUnclamped(_rtStartFov, _rtEndFov, k);
            _cam.fieldOfView = f;
        }

        if (t >= 1f)
        {
            _playing = false;
            bool zoomedIn = Mathf.Approximately(_rtEndRadius, _endRadius) && (!_animateFov || Mathf.Approximately(_rtEndFov, _endFov));
            OnAnimationCompleted?.Invoke(zoomedIn);
        }
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (_mat != null) Graphics.Blit(src, dst, _mat);
        else Graphics.Blit(src, dst);
    }

    public void Play()
    {
        float currentRadius = _mat ? _mat.GetFloat(_idRadius) : _startRadius;
        float currentFov = _cam ? _cam.fieldOfView : _startFov;
        BeginAnimation(currentRadius, _endRadius, _animateFov ? currentFov : 0f, _animateFov ? _endFov : 0f, _duration, _delay);
    }

    public void Stop() { _playing = false; }

    public void RestoreNormalSmooth()
    {
        float currentRadius = _mat ? _mat.GetFloat(_idRadius) : _endRadius;
        float currentFov = _cam ? _cam.fieldOfView : _endFov;
        BeginAnimation(currentRadius, _endRadius, _animateFov ? currentFov : 0f, _animateFov ? _endFov : 0f, _restoreDuration, 0f);
    }

    public void SetRadiusInstant(float radius)
    {
        _playing = false;
        if (_mat) _mat.SetFloat(_idRadius, radius);
    }

    public void SetRadiusSmooth(float radius, float duration)
    {
        float currentRadius = _mat ? _mat.GetFloat(_idRadius) : _endRadius;
        BeginAnimation(currentRadius, radius, _animateFov ? _cam.fieldOfView : 0f, _animateFov ? _cam.fieldOfView : 0f, Mathf.Max(0f, duration), 0f);
    }

    public void SetCenter(float x, float y)
    {
        _centerX = Mathf.Clamp01(x);
        _centerY = Mathf.Clamp01(y);
        PushStaticProps();
    }

    public void SetSharpness(float sharp)
    {
        _sharpness = Mathf.Max(0.0001f, sharp);
        PushStaticProps();
    }

    private void BeginAnimation(float radiusFrom, float radiusTo, float fovFrom, float fovTo, float duration, float delay)
    {
        _rtStartRadius = radiusFrom;
        _rtEndRadius = radiusTo;
        _rtStartFov = fovFrom;
        _rtEndFov = fovTo;
        _rtDuration = Mathf.Max(0f, duration);
        _rtDelay = Mathf.Max(0f, delay);
        _time = 0f;
        _playing = true;

        if (_mat) _mat.SetFloat(_idRadius, _rtStartRadius);
        if (_animateFov && _cam != null) _cam.fieldOfView = _rtStartFov;
    }
}
