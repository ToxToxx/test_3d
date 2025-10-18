using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class VisualMergeAnimator : MonoBehaviour
    {
        public static VisualMergeAnimator Instance { get; private set; }

        private readonly Queue<IEnumerator> _jobs = new Queue<IEnumerator>();
        private bool _running;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
        }

        // ======== TRANSFER ========
        public void EnqueueTransfer(
            Stack from, Stack to, ColorId color, int count,
            float duration, float delayBetweenPieces, Ease ease, float arc,
            Action onDone)
        {
            _jobs.Enqueue(TransferRoutine(from, to, count, duration, delayBetweenPieces, ease, arc, onDone));
            if (!_running) StartCoroutine(Run());
        }

        private IEnumerator TransferRoutine(Stack from, Stack to, int count, float duration, float delay, Ease ease, float arc, Action onDone)
        {
            for (int i = 0; i < count; i++)
            {
                var piece = from.DetachTopPieceForAnimation();
                if (piece == null) continue;

                var start = piece.position;
                var end = to.GetTopSlotWorldPos();
                float peakY = Mathf.Max(start.y, end.y) + arc;

                var seq = DOTween.Sequence();
                seq.Join(piece.DOMoveX(end.x, duration).SetEase(ease));
                seq.Join(piece.DOMoveZ(end.z, duration).SetEase(ease));
                seq.Join(DOTween.Sequence()
                    .Append(piece.DOMoveY(peakY, duration * 0.5f).SetEase(Ease.OutQuad))
                    .Append(piece.DOMoveY(end.y, duration * 0.5f).SetEase(Ease.InQuad))
                );

                yield return seq.WaitForCompletion();

                to.AttachPieceVisual(piece);

                if (delay > 0f) yield return new WaitForSeconds(delay);
            }

            onDone?.Invoke();
        }

        // ======== COLLAPSE (POP10) ========
        public void EnqueueCollapse(
            Stack stack,
            List<int> runtimeIndices,     // индексы runtime (и визуала) для удаления
            float duration,
            float rise,
            Ease ease,
            float delayBetween,
            Action onDone)
        {
            _jobs.Enqueue(CollapseRoutine(stack, runtimeIndices, duration, rise, ease, delayBetween, onDone));
            if (!_running) StartCoroutine(Run());
        }

        private IEnumerator CollapseRoutine(Stack stack, List<int> indices, float duration, float rise, Ease ease, float delayBetween, Action onDone)
        {
            // удаляем по одному индексу (они уже отсортированы по убыванию)
            foreach (var idx in indices)
            {
                var t = stack.GetPieceTransformAtIndex(idx);
                if (t == null) continue;

                var start = t.position;
                var end = start + Vector3.up * rise;

                var seq = DOTween.Sequence();
                seq.Join(t.DOMove(end, duration * 0.5f).SetEase(Ease.OutQuad));
                seq.Join(t.DOScale(Vector3.zero, duration).SetEase(ease));

                yield return seq.WaitForCompletion();

                if (t != null) Destroy(t.gameObject);

                if (delayBetween > 0f) yield return new WaitForSeconds(delayBetween);
            }

            onDone?.Invoke();
        }

        // ======== JOB RUNNER ========
        private IEnumerator Run()
        {
            _running = true;
            while (_jobs.Count > 0)
            {
                var job = _jobs.Dequeue();
                yield return StartCoroutine(job);
                yield return null;
            }
            _running = false;
        }
    }
}
