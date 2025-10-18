using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using Cysharp.Threading.Tasks;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class VisualMergeAnimator : MonoBehaviour
    {
        public static VisualMergeAnimator Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
        }

        public async UniTask TransferAsync(
            Stack from, Stack to, ColorId color, int count,
            float duration, float delayBetweenPieces, Ease ease, float arc,
            Action onDone)
        {
            for (int i = 0; i < count; i++)
            {
                var piece = from.DetachTopPieceForAnimation();
                if (piece == null) continue;
                var start = piece.position;
                var end = to.GetTopSlotWorldPos();
                var peakY = Mathf.Max(start.y, end.y) + arc;

                var seq = DOTween.Sequence();
                seq.Join(piece.DOMoveX(end.x, duration).SetEase(ease));
                seq.Join(piece.DOMoveZ(end.z, duration).SetEase(ease));
                seq.Join(DOTween.Sequence()
                    .Append(piece.DOMoveY(peakY, duration * 0.5f).SetEase(Ease.OutQuad))
                    .Append(piece.DOMoveY(end.y, duration * 0.5f).SetEase(Ease.InQuad))
                );

                await seq.AsyncWaitForCompletion();
                to.AttachPieceVisual(piece);
                if (delayBetweenPieces > 0f) await UniTask.Delay(TimeSpan.FromSeconds(delayBetweenPieces));
            }
            onDone?.Invoke();
        }

        public async UniTask CollapseAsync(
            Stack stack,
            List<int> runtimeIndices,
            float duration,
            float rise,
            Ease ease,
            float delayBetween,
            Func<UniTask> onDone)
        {
            for (int k = 0; k < runtimeIndices.Count; k++)
            {
                var idx = runtimeIndices[k];
                var t = stack.GetPieceTransformAtIndex(idx);
                if (t == null) continue;

                var start = t.position;
                var end = start + Vector3.up * rise;

                var seq = DOTween.Sequence();
                seq.Join(t.DOMove(end, duration * 0.5f).SetEase(Ease.OutQuad));
                seq.Join(t.DOScale(Vector3.zero, duration).SetEase(ease));
                await seq.AsyncWaitForCompletion();

                if (t != null) Destroy(t.gameObject);
                if (delayBetween > 0f) await UniTask.Delay(TimeSpan.FromSeconds(delayBetween));
            }
            if (onDone != null) await onDone.Invoke();
        }
    }
}
