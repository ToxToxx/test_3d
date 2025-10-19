using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class StackMergeAgent : MonoBehaviour
    {
        [SerializeField] private int _tickMs = 30;
        [SerializeField] private int _applyPerPulse = 32;

        private Stack _stack;
        private CancellationTokenSource _cts;
        private volatile bool _dirty;

        private static readonly Dictionary<Stack, StackMergeAgent> Agents = new Dictionary<Stack, StackMergeAgent>(256);

        private void Awake() { _stack = GetComponent<Stack>(); }

        private void OnEnable()
        {
            if (_stack == null) _stack = GetComponent<Stack>();
            if (_stack == null) { enabled = false; return; }

            Agents[_stack] = this;
            _dirty = true;

            _stack.TopColorChanged += OnTopChanged;

            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            _ = LoopAsync(_cts.Token);
        }

        private void OnDisable()
        {
            _cts?.Cancel();
            _cts = null;
            if (_stack != null) _stack.TopColorChanged -= OnTopChanged;
            if (_stack != null) Agents.Remove(_stack);
        }

        private void OnTopChanged(Stack s, ColorId _) { _dirty = true; NudgeNeighbors(s); }

        private async UniTask LoopAsync(CancellationToken token)
        {
            await UniTask.SwitchToMainThread(token);

            while (!token.IsCancellationRequested && this != null && gameObject.activeInHierarchy)
            {
                int budget = _applyPerPulse;
                bool did = false;

                while (budget-- > 0 && TryPickPair(out var donor, out var target))
                {
                    await ApplyOneAsync(donor, target, token);
                    did = true;
                }

                if (!did && !_dirty)
                    await UniTask.Delay(_tickMs, cancellationToken: token);
                else
                {
                    _dirty = false;
                    await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate, token);
                }
            }
        }

        private bool TryPickPair(out Stack donor, out Stack target)
        {
            donor = null; target = null;

            if (_stack == null || !_stack.gameObject.activeInHierarchy) return false;
            if (_stack.IsBusy) return false;
            if (!_stack.TryPeekTop(out var myTop)) return false;

            var host = _stack.GetHostCell();
            var cells = host != null ? host.Neighbors : null;
            if (cells == null || cells.Length == 0) return false;

            Stack bestOther = null;
            int bestOtherRun = -1;
            int bestOtherCount = -1;

            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (c == null) continue;

                var st = c.GetComponentInChildren<Stack>(true);
                if (st == null || st == _stack) continue;
                if (!st.gameObject.activeInHierarchy) continue;
                if (st.IsBusy) continue;
                if (!st.TryPeekTop(out var tTop)) continue;
                if (!EqualityComparer<ColorId>.Default.Equals(tTop, myTop)) continue;

                int run = st.TopRunLength(out _);
                int cnt = st.Count;

                if (run > bestOtherRun ||
                    (run == bestOtherRun && cnt > bestOtherCount) ||
                    (run == bestOtherRun && cnt == bestOtherCount && st.GetInstanceID() < (bestOther != null ? bestOther.GetInstanceID() : int.MaxValue)))
                {
                    bestOther = st;
                    bestOtherRun = run;
                    bestOtherCount = cnt;
                }
            }

            if (bestOther == null) return false;

            int myRun = _stack.TopRunLength(out _);
            int myCnt = _stack.Count;

            bool pushIntoOther =
                bestOtherRun > myRun ||
                (bestOtherRun == myRun && bestOtherCount >= myCnt) ||
                (bestOtherRun == myRun && bestOtherCount == myCnt && bestOther.GetInstanceID() < _stack.GetInstanceID());

            if (pushIntoOther)
            {
                if (!PairLock.TryLock(_stack, bestOther)) return false;
                donor = _stack; target = bestOther;
            }
            else
            {
                if (!PairLock.TryLock(bestOther, _stack)) return false;
                donor = bestOther; target = _stack;
            }

            return true;
        }

        private async UniTask ApplyOneAsync(Stack from, Stack to, CancellationToken token)
        {
            try
            {
                if (from == null || to == null) return;
                if (!from.gameObject.activeInHierarchy || !to.gameObject.activeInHierarchy) return;
                if (from.IsBusy || to.IsBusy) return;
                if (!from.TryPeekTop(out var color)) return;
                if (!to.TryPeekTop(out var tColor)) return;
                if (!EqualityComparer<ColorId>.Default.Equals(tColor, color)) return;

                MergeCombo.Bump();

                int moved = from.MoveTopRunDataOnlyTo(to);
                if (moved <= 0) return;

                await UniTask.Yield(PlayerLoopTiming.Update, token);

                _dirty = true;
                if (Agents.TryGetValue(to, out var agTo)) agTo._dirty = true;
                if (Agents.TryGetValue(from, out var agFrom)) agFrom._dirty = true;

                NudgeNeighbors(from);
                NudgeNeighbors(to);
            }
            finally
            {
                PairLock.Unlock(from, to);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        private static void NudgeNeighbors(Stack s)
        {
            var host = s != null ? s.GetHostCell() : null;
            var cells = host != null ? host.Neighbors : null;
            if (cells == null) return;

            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (c == null) continue;
                var st = c.GetComponentInChildren<Stack>(true);
                if (st == null) continue;
                if (Agents.TryGetValue(st, out var ag)) ag._dirty = true;
            }
        }

        public static void Nudge(Stack s)
        {
            if (s != null && Agents.TryGetValue(s, out var ag)) ag._dirty = true;
        }

        public static void NudgeAround(HexCell cell)
        {
            if (cell == null) return;

            var s = cell.GetComponentInChildren<Stack>(true);
            if (s != null && Agents.TryGetValue(s, out var a)) a._dirty = true;

            var ns = cell.Neighbors;
            if (ns == null) return;

            for (int i = 0; i < ns.Length; i++)
            {
                var c = ns[i];
                if (c == null) continue;
                var st = c.GetComponentInChildren<Stack>(true);
                if (st != null && Agents.TryGetValue(st, out var a2)) a2._dirty = true;
            }
        }

        private static class PairLock
        {
            private static readonly HashSet<ulong> Locks = new HashSet<ulong>();
            private static readonly object Gate = new object();

            public static bool TryLock(Stack a, Stack b)
            {
                if (a == null || b == null) return false;
                int ia = a.GetInstanceID();
                int ib = b.GetInstanceID();
                ulong key = ia < ib ? Pack((uint)ia, (uint)ib) : Pack((uint)ib, (uint)ia);

                lock (Gate)
                {
                    if (Locks.Contains(key)) return false;
                    Locks.Add(key);
                    return true;
                }
            }

            public static void Unlock(Stack a, Stack b)
            {
                if (a == null || b == null) return;
                int ia = a.GetInstanceID();
                int ib = b.GetInstanceID();
                ulong key = ia < ib ? Pack((uint)ia, (uint)ib) : Pack((uint)ib, (uint)ia);
                lock (Gate) { Locks.Remove(key); }
            }

            private static ulong Pack(uint lo, uint hi) => ((ulong)hi << 32) | lo;
        }
    }
}
