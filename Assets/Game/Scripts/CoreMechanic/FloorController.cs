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

        private volatile bool _dirty;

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
                if (_dirty) { _dirty = false; Evaluate(); }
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
            if (_showWhenEmpty) _showWhenEmpty.SetActive(!any);
        }

        public void Notify() { _dirty = true; }
        public void ForceEvaluate() { _dirty = true; Evaluate(); }

        public static void TryNotifyFrom(HexCell cell)
        {
            if (cell == null) return;
            var fc = cell.GetComponentInParent<FloorController>(true);
            if (fc != null) fc.Notify();
        }
    }
}
