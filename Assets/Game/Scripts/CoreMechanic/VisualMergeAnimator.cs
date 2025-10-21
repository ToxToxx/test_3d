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

        [Header("Transfer Style")]
        [SerializeField] private float _takeoffScale = 1.08f;
        [SerializeField] private float _landSquash = 0.9f;
        [SerializeField] private float _squashDuration = 0.08f;
        [SerializeField] private float _tiltDeg = 10f;
        [SerializeField] private float _spinTurns = 0.6f;
        [SerializeField] private float _randomYaw = 25f;
        [SerializeField] private float _rollMinDeg = 15f;   // минимальный угол банка по Z
        [SerializeField] private float _rollMaxDeg = 35f;   // максимальный угол банка по Z

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
        }

        public async Cysharp.Threading.Tasks.UniTask TransferAsync(
      Stack from, Stack to, ColorId color, int count,
      float duration, float delayBetweenPieces, DG.Tweening.Ease ease, float arc)
        {
            if (from == null || !from || to == null || !to) return;

            for (int i = 0; i < count; i++)
            {
                if (from == null || !from || to == null || !to) return;

                var piece = from.DetachTopPieceForAnimation();
                if (piece == null) continue;

                var baseScale = piece.localScale;
                var start = piece.position;
                int landingIndex = to.transform.childCount;
                var end = to.GetSlotWorldPosByIndex(landingIndex);
                float peakY = Mathf.Max(start.y, end.y) + arc;

                // направление — просто чтобы понять сторону вращения
                Vector3 dir = end - start;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward; else dir.Normalize();
                float sideSign = Mathf.Sign(Vector3.SignedAngle(Vector3.forward, dir, Vector3.up));
                if (sideSign == 0f) sideSign = 1f;

                // поворот по Z: полный переворот на другую сторону (0 → ±180)
                float targetRoll = 180f * sideSign;

                piece.rotation = Quaternion.identity;

                var seq = DOTween.Sequence();

                // движение по дуге
                seq.Join(piece.DOMoveX(end.x, duration).SetEase(ease));
                seq.Join(piece.DOMoveZ(end.z, duration).SetEase(ease));
                seq.Join(DOTween.Sequence()
                    .Append(piece.DOMoveY(peakY, duration * 0.5f).SetEase(Ease.OutCubic))
                    .Append(piece.DOMoveY(end.y, duration * 0.5f).SetEase(Ease.InCubic)));

                // ЧИСТЫЙ флип по Z на другую сторону
                seq.Join(piece.DOLocalRotate(new Vector3(0f, 0f, targetRoll), duration, RotateMode.FastBeyond360)
                    .SetEase(Ease.InOutSine));

                await seq.AsyncWaitForCompletion();

                if (piece == null || to == null || !to) return;

                // фиксируем позицию и возвращаем в нормальное состояние
                piece.position = to.GetTopSlotWorldPos();
                piece.rotation = Quaternion.identity;
                piece.localScale = baseScale;

                await piece.DOScale(
                        new Vector3(baseScale.x * _landSquash, baseScale.y * (2f - _landSquash), baseScale.z * _landSquash),
                        _squashDuration).SetEase(Ease.OutQuad).AsyncWaitForCompletion();
                await piece.DOScale(baseScale, _squashDuration).SetEase(Ease.OutQuad).AsyncWaitForCompletion();

                to.AttachPieceVisual(piece);

                if (delayBetweenPieces > 0f)
                    await Cysharp.Threading.Tasks.UniTask.Delay(System.TimeSpan.FromSeconds(delayBetweenPieces));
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
                if (StackVFX.Instance != null) StackVFX.Instance.PlayAt(stack.transform.position);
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
                if (StackVFX.Instance != null) StackVFX.Instance.PlayAt(stack.transform.position);
                if (onDone != null) await onDone();
            }
        }
    }
}
