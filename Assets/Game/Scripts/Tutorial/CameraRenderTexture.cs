using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[ExecuteInEditMode]
public sealed class CameraRenderTexture : MonoBehaviour
{
    [SerializeField] private Material _mat;
    [SerializeField] private string _radiusProp = "_Radius";
    [SerializeField] private float _startRadius = 0.1f;
    [SerializeField] private float _endRadius = 0.35f;
    [SerializeField] private float _duration = 0.6f;
    [SerializeField] private float _delay = 0f;
    [SerializeField] private bool _playOnEnable = true;
    [SerializeField] private AnimationCurve _curve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    float _time;
    bool _playing;

    void OnEnable()
    {
        if (_mat) _mat.SetFloat(_radiusProp, _startRadius);
        if (_playOnEnable) Play();
    }

    void Update()
    {
        if (!_playing) return;
        _time += Application.isPlaying ? Time.unscaledDeltaTime : 0f;
        if (_time < _delay) return;
        float t = _duration > 0f ? Mathf.Clamp01((_time - _delay) / _duration) : 1f;
        float k = _curve != null ? _curve.Evaluate(t) : t;
        float r = Mathf.LerpUnclamped(_startRadius, _endRadius, k);
        if (_mat) _mat.SetFloat(_radiusProp, r);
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
        if (_mat) _mat.SetFloat(_radiusProp, _startRadius);
    }

    public void Stop()
    {
        _playing = false;
    }

    public void SetRadiusInstant(float radius)
    {
        _playing = false;
        if (_mat) _mat.SetFloat(_radiusProp, radius);
    }
}
