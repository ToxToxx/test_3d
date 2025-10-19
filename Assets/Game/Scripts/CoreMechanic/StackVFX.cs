using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class StackVFX : MonoBehaviour
    {
        public static StackVFX Instance { get; private set; }

        [SerializeField] private ParticleSystem _vfxPrefab;
        [SerializeField] private int _prewarm = 8;
        [SerializeField] private Vector3 _offset = new Vector3(0f, 0.05f, 0f);
        [SerializeField] private float _fallbackDuration = 0.8f;

        private readonly Queue<ParticleSystem> _pool = new Queue<ParticleSystem>();
        private Transform _root;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _root = transform;
            Prewarm(_prewarm);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Prewarm(int count)
        {
            if (_vfxPrefab == null) return;
            for (int i = 0; i < count; i++)
            {
                var ps = Instantiate(_vfxPrefab, _root);
                ps.gameObject.SetActive(false);
                _pool.Enqueue(ps);
            }
        }

        public async UniTask PlayAfterCollapseAsync(Stack stack)
        {
            if (stack == null || !stack) return;
            await stack.WaitCollapseAsync();
            await PlayAtAsync(stack.transform.position + _offset);
        }

        public void PlayAfterCollapse(Stack stack)
        {
            _ = PlayAfterCollapseAsync(stack);
        }

        public async UniTask PlayAtAsync(Vector3 worldPosition)
        {
            var ps = Rent();
            if (ps == null) return;
            ps.transform.position = worldPosition;
            ps.gameObject.SetActive(true);
            ps.Clear(true);
            ps.Play(true);
            var main = ps.main;
            float dur = _fallbackDuration;
            if (main.duration > 0f)
            {
                float life = main.startLifetime.mode == ParticleSystemCurveMode.TwoConstants
                    ? main.startLifetime.constantMax
                    : main.startLifetime.constant;
                dur = Mathf.Max(dur, main.duration + life);
            }
            await UniTask.Delay((int)(dur * 1000f));
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.gameObject.SetActive(false);
            Return(ps);
        }

        public void PlayAt(Vector3 worldPosition)
        {
            _ = PlayAtAsync(worldPosition);
        }

        private ParticleSystem Rent()
        {
            if (_pool.Count > 0) return _pool.Dequeue();
            if (_vfxPrefab == null) return null;
            var ps = Instantiate(_vfxPrefab, _root);
            ps.gameObject.SetActive(false);
            return ps;
        }

        private void Return(ParticleSystem ps)
        {
            if (ps == null) return;
            _pool.Enqueue(ps);
        }
    }
}
