using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[ExecuteInEditMode]
public sealed class CameraRenderTexture : MonoBehaviour
{
    [SerializeField] private Material _mat;

    [SerializeField] private string _centerXProp = "_CenterX";
    [SerializeField] private string _centerYProp = "_CenterY";
    [SerializeField] private string _radiusProp = "_Radius";
    [SerializeField] private string _sharpProp = "_Sharpness";

    [SerializeField] private float _centerX = 0.25f;
    [SerializeField] private float _centerY = 0.25f;
    [SerializeField] private float _startRadius = 0.1f;
    [SerializeField] private float _endRadius = 0.35f;
    [SerializeField] private float _sharpness = 1f;

    [SerializeField] private float _duration = 0.6f;
    [SerializeField] private float _delay = 0f;
    [SerializeField] private bool _playOnEnable = true;
    [SerializeField] private AnimationCurve _curve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    int _idCenterX, _idCenterY, _idRadius, _idSharp;
    float _time;
    bool _playing;

    void CacheIds()
    {
        _idCenterX = Shader.PropertyToID(_centerXProp);
        _idCenterY = Shader.PropertyToID(_centerYProp);
        _idRadius = Shader.PropertyToID(_radiusProp);
        _idSharp = Shader.PropertyToID(_sharpProp);
    }

    void OnEnable()
    {
        CacheIds();
        PushStaticProps();
        if (_mat) _mat.SetFloat(_idRadius, _startRadius);
        if (_playOnEnable) Play();
    }

    void OnValidate()
    {
        CacheIds();
        _centerX = Mathf.Clamp01(_centerX);
        _centerY = Mathf.Clamp01(_centerY);
        _sharpness = Mathf.Max(0.0001f, _sharpness);
        PushStaticProps();
        if (_mat) _mat.SetFloat(_idRadius, _playing ? _startRadius : _endRadius);
    }

    void PushStaticProps()
    {
        if (_mat == null) return;
        _mat.SetFloat(_idCenterX, _centerX);
        _mat.SetFloat(_idCenterY, _centerY);
        _mat.SetFloat(_idSharp, _sharpness);
    }

    void Update()
    {
        if (_mat == null) return;
        PushStaticProps();
        if (!_playing) return;
        _time += Application.isPlaying ? Time.unscaledDeltaTime : 0f;
        if (_time < _delay) return;
        float t = _duration > 0f ? Mathf.Clamp01((_time - _delay) / _duration) : 1f;
        float k = _curve != null ? _curve.Evaluate(t) : t;
        float r = Mathf.LerpUnclamped(_startRadius, _endRadius, k);
        _mat.SetFloat(_idRadius, r);
        if (t >= 1f) _playing = false;
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (_mat != null) Graphics.Blit(src, dst, _mat);
        else Graphics.Blit(src, dst);
    }

    public void Play()
    {
        _time = 0f;
        _playing = true;
        if (_mat) _mat.SetFloat(_idRadius, _startRadius);
    }

    public void Stop()
    {
        _playing = false;
    }

    public void SetRadiusInstant(float radius)
    {
        _playing = false;
        if (_mat) _mat.SetFloat(_idRadius, radius);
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
}
