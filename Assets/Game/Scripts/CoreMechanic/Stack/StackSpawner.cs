using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class StackSpawner : MonoBehaviour
    {
        [Header("Prefab")]
        [SerializeField] private Stack stackPrefab;

        [Header("Randomization")]
        [SerializeField] private int minPieces = 1;
        [SerializeField] private int maxPieces = 5;
        [SerializeField] private int maxDistinctColors = 3;
        [SerializeField]
        private ColorId[] palette =
        {
            ColorId.Red, ColorId.Green, ColorId.Blue,
            ColorId.Yellow, ColorId.Purple, ColorId.Cyan, ColorId.Orange
        };

        [Header("Respawn")]
        [SerializeField] private float respawnDelay = 0.5f;

        CancellationTokenSource _cts;
        bool _respawnScheduled;

        void Awake()
        {
            _cts = new CancellationTokenSource();
            if (CountChildStacks() == 0)
                SpawnNowAsync(_cts.Token).Forget();
            MonitorLoopAsync(_cts.Token).Forget();
        }

        void OnDisable() { _cts?.Cancel(); }
        void OnDestroy() { _cts?.Cancel(); }

        async UniTask MonitorLoopAsync(CancellationToken token)
        {
            await UniTask.SwitchToMainThread(token);
            while (!token.IsCancellationRequested)
            {
                if (!_respawnScheduled && CountChildStacks() == 0)
                {
                    _respawnScheduled = true;
                    RespawnRoutineAsync(token).Forget();
                }
                await UniTask.NextFrame(token);
            }
        }

        async UniTask RespawnRoutineAsync(CancellationToken token)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(respawnDelay), cancellationToken: token);
                if (token.IsCancellationRequested) return;
                if (CountChildStacks() == 0)
                    await SpawnNowAsync(token);
            }
            finally
            {
                _respawnScheduled = false;
            }
        }

        async UniTask SpawnNowAsync(CancellationToken token)
        {
            if (stackPrefab == null) return;

            int length = Mathf.Clamp(UnityEngine.Random.Range(minPieces, maxPieces + 1), 0, 1024);
            int distinct = Mathf.Clamp(maxDistinctColors, 1, Mathf.Max(1, palette?.Length ?? 1));

            var seq = await BuildSequenceAsync(palette, distinct, length, token);

            await UniTask.SwitchToMainThread(token);
            if (token.IsCancellationRequested) return;

            var inst = Instantiate(stackPrefab, transform.position, transform.rotation, transform);
            inst.gameObject.SetActive(true);

            for (int i = 0; i < seq.Count; i++)
                inst.PushTop(seq[i]);
        }

        static async UniTask<List<ColorId>> BuildSequenceAsync(ColorId[] srcPalette, int maxDistinct, int count, CancellationToken token)
        {
            return await UniTask.RunOnThreadPool(() =>
            {
                var rnd = new System.Random(unchecked(Environment.TickCount ^ Guid.NewGuid().GetHashCode()));

                var baseList = new List<ColorId>(Mathf.Max(1, srcPalette?.Length ?? 0));
                if (srcPalette != null && srcPalette.Length > 0)
                    baseList.AddRange(srcPalette);
                else
                    baseList.Add(ColorId.Red);

                for (int i = baseList.Count - 1; i > 0; i--)
                {
                    int j = rnd.Next(i + 1);
                    (baseList[i], baseList[j]) = (baseList[j], baseList[i]);
                }
                if (baseList.Count > maxDistinct)
                    baseList.RemoveRange(maxDistinct, baseList.Count - maxDistinct);

                var seq = new List<ColorId>(count);
                for (int i = 0; i < count; i++)
                {
                    if (token.IsCancellationRequested) break;
                    var c = baseList[rnd.Next(baseList.Count)];
                    seq.Add(c);
                }
                return seq;
            }, cancellationToken: token);
        }

        int CountChildStacks()
        {
            int c = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                var s = transform.GetChild(i).GetComponent<Stack>();
                if (s != null && s.gameObject.activeInHierarchy) c++;
            }
            return c;
        }
    }
}
