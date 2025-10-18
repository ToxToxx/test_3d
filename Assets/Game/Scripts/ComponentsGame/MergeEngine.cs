using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using Cysharp.Threading.Tasks;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class MergeEngine : MonoBehaviour
    {/*
        public static MergeEngine Instance { get; private set; }

        [SerializeField] private int workers = 3;
        [SerializeField] private int applyPerFrame = 48;
        [SerializeField] private int heartbeatMs = 50;

        private sealed class Node
        {
            public int id;
            public Stack stack;
            public volatile ColorId top;
            public volatile int count;
            public readonly List<int> neighIds = new List<int>(6);
            public int busy;
        }

        private readonly Dictionary<int, Node> _nodesById = new Dictionary<int, Node>(256);
        private readonly Dictionary<Stack, int> _idByStack = new Dictionary<Stack, int>(256);
        private readonly ConcurrentQueue<int> _workQueue = new ConcurrentQueue<int>();
        private readonly ConcurrentQueue<(int fromId, int toId, ColorId color)> _applyQueue = new ConcurrentQueue<(int, int, ColorId)>();

        private CancellationTokenSource _cts;
        private UniTask _applyLoopTask;
        private UniTask _heartbeatTask;
        private readonly List<UniTask> _workerTasks = new List<UniTask>(8);

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (VisualMergeAnimator.Instance == null)
                new GameObject("VisualMergeAnimator").AddComponent<VisualMergeAnimator>();

            _cts = new CancellationTokenSource();
            StartWorkers();
            _applyLoopTask = ApplyLoopAsync(_cts.Token);
            _heartbeatTask = HeartbeatAsync(_cts.Token);
        }

        private void OnDestroy()
        {
            _cts?.Cancel();
            _workerTasks.Clear();
        }

        public void Register(Stack s)
        {
            if (s == null || _idByStack.ContainsKey(s)) return;

            var id = s.EngineId;
            var node = new Node { id = id, stack = s, top = s.TopColor, count = s.Count, busy = 0 };
            _nodesById[id] = node;
            _idByStack[s] = id;

            RefreshNeighborsMainThread(node);

            s.TopColorChanged += OnTopChangedMain;
            Enqueue(id);
        }

        public void Unregister(Stack s)
        {
            if (s == null) return;
            if (!_idByStack.TryGetValue(s, out int id)) return;
            s.TopColorChanged -= OnTopChangedMain;
            _idByStack.Remove(s);
            _nodesById.Remove(id);
        }

        public void StartFrom(HexCell cell)
        {
            if (cell == null) return;
            var s = cell.AttachedStack;
            if (s != null) EnqueueSafe(s);
            var ns = cell.Neighbors;
            if (ns == null) return;
            for (int i = 0; i < ns.Length; i++)
            {
                var c = ns[i];
                if (c == null) continue;
                var st = c.AttachedStack;
                if (st != null) EnqueueSafe(st);
            }
        }

        private void EnqueueSafe(Stack s)
        {
            if (s != null && _idByStack.TryGetValue(s, out int id)) Enqueue(id);
        }

        private void OnTopChangedMain(Stack s, ColorId _)
        {
            if (!_idByStack.TryGetValue(s, out int id)) return;
            if (!_nodesById.TryGetValue(id, out var node)) return;
            node.top = s.TopColor;
            node.count = s.Count;
            RefreshNeighborsMainThread(node);
            Enqueue(id);
            for (int i = 0; i < node.neighIds.Count; i++) Enqueue(node.neighIds[i]);
        }

        private void Enqueue(int id)
        {
            if (!_nodesById.ContainsKey(id)) return;
            _workQueue.Enqueue(id);
        }

        private void StartWorkers()
        {
            int n = Mathf.Clamp(workers, 1, SystemInfo.processorCount - 1);
            for (int i = 0; i < n; i++)
                _workerTasks.Add(WorkerLoopAsync(_cts.Token));
        }

        private async UniTask ReleaseBusyAsync(int fromId, int toId)
        {
            if (_nodesById.TryGetValue(fromId, out var f)) f.busy = 0;
            if (_nodesById.TryGetValue(toId, out var t)) t.busy = 0;
            await UniTask.Yield();
        }

        private void RefreshNeighborsMainThread(Node node)
        {
            node.neighIds.Clear();
            if (node.stack == null) return;
            var host = node.stack.GetHostCell();
            var cells = host != null ? host.Neighbors : null;
            if (cells == null) return;

            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (c == null) continue;
                var st = c.AttachedStack;
                if (st == null || st == node.stack) continue;
                if (_idByStack.TryGetValue(st, out int nid))
                    node.neighIds.Add(nid);
            }
        }

        private async UniTask WorkerLoopAsync(CancellationToken token)
        {
            await UniTask.SwitchToThreadPool();
            while (!token.IsCancellationRequested)
            {
                if (!_workQueue.TryDequeue(out int donorId))
                {
                    await UniTask.Delay(1, cancellationToken: token);
                    continue;
                }

                if (!_nodesById.TryGetValue(donorId, out var donor)) continue;

                if (donor.count <= 0 || donor.top == ColorId.None) continue;
                if (Interlocked.CompareExchange(ref donor.busy, 1, 0) != 0) continue;

                int targetId = -1;
                for (int i = 0; i < donor.neighIds.Count; i++)
                {
                    int nid = donor.neighIds[i];
                    if (!_nodesById.TryGetValue(nid, out var n)) continue;
                    if (n.count <= 0) continue;
                    if (n.top != donor.top) continue;
                    if (Interlocked.CompareExchange(ref n.busy, 1, 0) != 0) continue;
                    targetId = nid; break;
                }

                if (targetId == -1)
                {
                    donor.busy = 0;
                    continue;
                }

                _applyQueue.Enqueue((donorId, targetId, donor.top));
            }
        }

        private async UniTask ApplyLoopAsync(CancellationToken token)
        {
            await UniTask.SwitchToMainThread(token);
            while (!token.IsCancellationRequested)
            {
                int budget = applyPerFrame;
                while (budget-- > 0 && _applyQueue.TryDequeue(out var op))
                {
                    if (!_nodesById.TryGetValue(op.fromId, out var from) || !_nodesById.TryGetValue(op.toId, out var to))
                    {
                        await ReleaseBusyAsync(op.fromId, op.toId);
                        continue;
                    }

                    var fromStack = from.stack;
                    var toStack = to.stack;
                    if (fromStack == null || toStack == null ||
                        !fromStack.gameObject.activeInHierarchy || !toStack.gameObject.activeInHierarchy)
                    {
                        await ReleaseBusyAsync(op.fromId, op.toId);
                        continue;
                    }

                    if (!fromStack.TryPeekTop(out var top) || top == ColorId.None ||
                        top != op.color || fromStack.IsCollapsing || toStack.IsCollapsing)
                    {
                        await ReleaseBusyAsync(op.fromId, op.toId);
                        continue;
                    }

                    int moved = fromStack.MoveTopRunDataOnlyTo(toStack);
                    await UniTask.WhenAll(fromStack.WaitAnimationsAsync(), toStack.WaitAnimationsAsync());

                    if (_nodesById.TryGetValue(op.fromId, out var fnode))
                    {
                        fnode.top = fromStack.TopColor;
                        fnode.count = fromStack.Count;
                        RefreshNeighborsMainThread(fnode);
                    }
                    if (_nodesById.TryGetValue(op.toId, out var tnode))
                    {
                        tnode.top = toStack.TopColor;
                        tnode.count = toStack.Count;
                        RefreshNeighborsMainThread(tnode);
                    }

                    await ReleaseBusyAsync(op.fromId, op.toId);

                    Enqueue(op.fromId);
                    Enqueue(op.toId);
                    if (_nodesById.TryGetValue(op.fromId, out var fn))
                        for (int i = 0; i < fn.neighIds.Count; i++) Enqueue(fn.neighIds[i]);
                    if (_nodesById.TryGetValue(op.toId, out var tn))
                        for (int i = 0; i < tn.neighIds.Count; i++) Enqueue(tn.neighIds[i]);
                }

                await UniTask.NextFrame(token);
            }
        }

        private async UniTask HeartbeatAsync(CancellationToken token)
        {
            await UniTask.SwitchToThreadPool();
            while (!token.IsCancellationRequested)
            {
                foreach (var kv in _nodesById)
                    _workQueue.Enqueue(kv.Key);
                await UniTask.Delay(heartbeatMs, cancellationToken: token);
            }
        }*/
    }
}
