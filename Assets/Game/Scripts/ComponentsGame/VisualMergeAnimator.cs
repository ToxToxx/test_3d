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

        private readonly Queue<Job> _jobs = new Queue<Job>();
        private bool _running;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DOTween.Init(false, true, LogBehaviour.ErrorsOnly);
        }

        private struct Job
        {
            public Stack from;
            public Stack to;
            public ColorId color;
            public int count;
            public float duration;
            public float delayBetweenPieces;
            public Ease ease;
            public float arc;
            public Action onDone;
        }

        public void EnqueueTransfer(Stack from, Stack to, ColorId color, int count,
                                    float duration, float delayBetweenPieces, Ease ease, float arc,
                                    Action onDone)
        {
            _jobs.Enqueue(new Job
            {
                from = from,
                to = to,
                color = color,
                count = count,
                duration = duration,
                delayBetweenPieces = delayBetweenPieces,
                ease = ease,
                arc = arc,
                onDone = onDone
            });

            if (!_running) StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _running = true;

            while (_jobs.Count > 0)
            {
                var job = _jobs.Dequeue();

                for (int i = 0; i < job.count; i++)
                {
                    // взять верхнюю визуальную плитку у донора (данные уже перекинуты)
                    var piece = job.from.DetachTopPieceForAnimation();

                    // если визуала нет (например, уже синкали) — просто скипаем анимацию этой плитки
                    if (piece == null)
                        continue;

                    var start = piece.position;
                    var end = job.to.GetTopSlotWorldPos();

                    // простая дуга по Y
                    var peakY = Mathf.Max(start.y, end.y) + job.arc;

                    // набор твинов на одну плитку
                    var seq = DOTween.Sequence();
                    seq.Join(piece.DOMoveX(end.x, job.duration).SetEase(job.ease));
                    seq.Join(piece.DOMoveZ(end.z, job.duration).SetEase(job.ease));
                    // дугой по Y: вверх до пика и вниз — двумя полутвинами
                    seq.Join(DOTween.Sequence()
                        .Append(piece.DOMoveY(peakY, job.duration * 0.5f).SetEase(Ease.OutQuad))
                        .Append(piece.DOMoveY(end.y, job.duration * 0.5f).SetEase(Ease.InQuad))
                    );

                    yield return seq.WaitForCompletion();

                    // пристегнуть к получателю и нормализовать трансформ
                    job.to.AttachPieceVisual(piece);

                    if (job.delayBetweenPieces > 0f)
                        yield return new WaitForSeconds(job.delayBetweenPieces);
                }

                job.onDone?.Invoke();
                yield return null;
            }

            _running = false;
        }
    }
}
