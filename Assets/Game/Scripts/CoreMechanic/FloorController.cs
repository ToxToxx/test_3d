using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class FloorController : MonoBehaviour
    {
        [SerializeField] private Transform _root;
        [SerializeField] private GameObject _showWhenEmpty;
        [SerializeField] private int _probeMs = 150;

        [Header("Fade")]
        [SerializeField] private float _fadeDuration = 0.35f;
        [SerializeField] private AnimationCurve _fadeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [SerializeField] private bool _useUnscaledTime = true;

        private volatile bool _dirty;
        private CanvasGroup _cg;
        private CancellationTokenSource _fadeCts;

        private void Awake()
        {
            if (_root == null) _root = transform;
            _dirty = true;
            _ = LoopAsync(this.GetCancellationTokenOnDestroy());
        }

        private async UniTaskVoid LoopAsync(System.Threading.CancellationToken token)
        {
            await UniTask.SwitchToMainThread(token);
            while (!token.IsCancellationRequested && this != null && gameObject.activeInHierarchy)
            {
                if (_dirty)
                {
                    _dirty = false;
                    Evaluate();
                }
                await UniTask.Delay(_probeMs, cancellationToken: token);
            }
        }

        private void Evaluate()
        {
            bool any = false;
            var cells = _root ? _root.GetComponentsInChildren<HexCell>(true) : null;
            if (cells != null)
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    var c = cells[i];
                    if (!c) continue;
                    var s = c.GetComponentInChildren<Stack>(true);
                    if (s != null && s.gameObject.activeInHierarchy) { any = true; break; }
                }
            }
            SetVisibleSmooth(!any).Forget();
        }

        public void Notify()
        {
            _dirty = true;
        }

        public void ForceEvaluate()
        {
            _dirty = true;
            Evaluate();
        }

        public static void TryNotifyFrom(HexCell cell)
        {
            if (cell == null) return;
            var fc = cell.GetComponentInParent<FloorController>(true);
            if (fc != null) fc.Notify();
        }

        private async UniTask SetVisibleSmooth(bool visible)
        {
            if (_showWhenEmpty == null) return;

            if (_cg == null)
            {
                _cg = _showWhenEmpty.GetComponent<CanvasGroup>();
                if (_cg == null) _cg = _showWhenEmpty.AddComponent<CanvasGroup>();
                _cg.interactable = false;
                _cg.blocksRaycasts = false;
                if (!_showWhenEmpty.activeSelf) _cg.alpha = 0f;
            }

            _fadeCts?.Cancel();
            _fadeCts?.Dispose();
            _fadeCts = new CancellationTokenSource();
            var ct = _fadeCts.Token;

            if (visible)
            {
                if (!_showWhenEmpty.activeSelf) _showWhenEmpty.SetActive(true);
                await FadeAsync(_cg, _cg.alpha, 1f, _fadeDuration, _fadeCurve, _useUnscaledTime, ct);
            }
            else
            {
                await FadeAsync(_cg, _cg.alpha, 0f, _fadeDuration, _fadeCurve, _useUnscaledTime, ct);
                if (!ct.IsCancellationRequested) _showWhenEmpty.SetActive(false);
            }
        }

        private static async UniTask FadeAsync(CanvasGroup cg, float from, float to, float duration, AnimationCurve curve, bool unscaled, CancellationToken ct)
        {
            float dur = Mathf.Max(0f, duration);
            if (dur == 0f)
            {
                cg.alpha = to;
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
                return;
            }

            float t = 0f;
            while (t < dur && !ct.IsCancellationRequested)
            {
                float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                t += dt;
                float k = Mathf.Clamp01(t / dur);
                float w = curve != null ? curve.Evaluate(k) : k;
                cg.alpha = Mathf.LerpUnclamped(from, to, w);
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            if (!ct.IsCancellationRequested) cg.alpha = to;
        }
    }
}
