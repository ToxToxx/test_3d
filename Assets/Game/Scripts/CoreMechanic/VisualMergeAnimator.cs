using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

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
            if (from == null || to == null) return;

            for (int i = 0; i < count; i++)
            {
                if (from == null || to == null) return;
                if (!from || !to) return;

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
                    .Append(piece.DOMoveY(end.y, duration * 0.5f).SetEase(Ease.InQuad)));

                await seq.AsyncWaitForCompletion();

                if (piece == null || to == null || !to) return;

                piece.position = to.GetTopSlotWorldPos();
                to.AttachPieceVisual(piece);

                onDone?.Invoke();

                if (delayBetweenPieces > 0f)
                    await UniTask.Delay(TimeSpan.FromSeconds(delayBetweenPieces));
            }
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
            if (stack == null || !stack) return;
            if (runtimeIndices == null || runtimeIndices.Count == 0)
            {
                if (StackVFX.Instance != null) await StackVFX.Instance.PlayAtAsync(stack.transform.position);
                if (onDone != null) await onDone();
                return;
            }

            for (int k = 0; k < runtimeIndices.Count; k++)
            {
                if (stack == null || !stack) return;

                var idx = runtimeIndices[k];
                var t = stack.GetPieceTransformAtIndex(idx);
                if (t == null) continue;

                var start = t.position;
                var end = start + Vector3.up * rise;

                var seq = DOTween.Sequence();
                seq.Join(t.DOMove(end, duration * 0.5f).SetEase(Ease.OutQuad));
                seq.Join(t.DOScale(Vector3.zero, duration).SetEase(ease));

                var r = t.GetComponentInChildren<Renderer>();
                MaterialPropertyBlock mpb = null;
                if (r != null)
                {
                    mpb = new MaterialPropertyBlock();
                    r.GetPropertyBlock(mpb);
                    var sc = mpb.GetColor("_Color");
                    var ec = new Color(sc.r, sc.g, sc.b, 0f);
                    seq.Join(DOTween.To(
                        () => mpb.GetColor("_Color"),
                        c => { mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb); },
                        ec,
                        duration).SetEase(Ease.InSine));
                }

                await seq.AsyncWaitForCompletion();

                if (t != null) Destroy(t.gameObject);
                if (delayBetween > 0f)
                    await UniTask.Delay(TimeSpan.FromSeconds(delayBetween));
            }

            if (stack != null && stack)
            {
                if (StackVFX.Instance != null) await StackVFX.Instance.PlayAtAsync(stack.transform.position);
                if (onDone != null) await onDone();
            }
        }
    }
}
