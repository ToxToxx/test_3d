using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class MergeEngine : MonoBehaviour
    {
        public static MergeEngine Instance { get; private set; }

        [Header("Scheduling")]
        [SerializeField] private int _maxWorkers = 3;
        [SerializeField] private int _applyPerFrame = 32;
        [SerializeField] private bool _debugLogs = false;

        private class Node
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
        private readonly List<Thread> _workers = new List<Thread>(8);
        private volatile bool _running;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (VisualMergeAnimator.Instance == null)
                new GameObject("VisualMergeAnimator").AddComponent<VisualMergeAnimator>();
            StartWorkers();
        }

        private void OnDestroy() => StopWorkers();

        public void Register(Stack s)
        {
            if (s == null) return;
            if (_idByStack.ContainsKey(s)) return;
            var id = s.EngineId;
            var node = new Node
            {
                id = id,
                stack = s,
                top = s.TopColor,
                count = s.Count,
                busy = 0
            };
            _nodesById[id] = node;
            _idByStack[s] = id;
            node.neighIds.Clear();
            var host = s.GetHostCell();
            var cells = host != null ? host.Neighbors : null;
            if (cells != null)
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    var c = cells[i];
                    if (c == null) continue;
                    var st = c.GetComponentInChildren<Stack>(true);
                    if (st == null || st == s) continue;
                    if (_idByStack.TryGetValue(st, out int nid))
                        node.neighIds.Add(nid);
                }
            }
            s.TopColorChanged += OnTopChangedMain;
            EnqueueWork(id);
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
            var s = cell.GetComponentInChildren<Stack>(true);
            if (s != null) EnqueueWorkSafe(s);
            var ns = cell.Neighbors;
            if (ns == null) return;
            for (int i = 0; i < ns.Length; i++)
            {
                var c = ns[i];
                if (c == null) continue;
                var st = c.GetComponentInChildren<Stack>(true);
                if (st != null) EnqueueWorkSafe(st);
            }
        }

        private void EnqueueWorkSafe(Stack s)
        {
            if (s != null && _idByStack.TryGetValue(s, out int id))
                EnqueueWork(id);
        }

        private void OnTopChangedMain(Stack s, ColorId _)
        {
            if (!_idByStack.TryGetValue(s, out int id)) return;
            if (!_nodesById.TryGetValue(id, out var node)) return;
            node.top = s.TopColor;
            node.count = s.Count;
            EnqueueWork(id);
            for (int i = 0; i < node.neighIds.Count; i++)
                EnqueueWork(node.neighIds[i]);
        }

        private void Update()
        {
            int budget = _applyPerFrame;
            while (budget-- > 0 && _applyQueue.TryDequeue(out var op))
            {
                if (!_nodesById.TryGetValue(op.fromId, out var from)) { ReleaseBusy(op.fromId, op.toId); continue; }
                if (!_nodesById.TryGetValue(op.toId, out var to)) { ReleaseBusy(op.fromId, op.toId); continue; }
                var fromStack = from.stack;
                var toStack = to.stack;
                if (fromStack == null || toStack == null || !fromStack.gameObject.activeInHierarchy || !toStack.gameObject.activeInHierarchy)
                {
                    ReleaseBusy(op.fromId, op.toId);
                    continue;
                }
                if (!fromStack.TryPeekTop(out var top) || top == ColorId.None || top != op.color)
                {
                    ReleaseBusy(op.fromId, op.toId);
                    continue;
                }
                int moved = fromStack.MoveTopRunDataOnlyTo(toStack);
                ReleaseBusy(op.fromId, op.toId);
                EnqueueWork(op.fromId);
                EnqueueWork(op.toId);
                for (int i = 0; i < from.neighIds.Count; i++) EnqueueWork(from.neighIds[i]);
                for (int i = 0; i < to.neighIds.Count; i++) EnqueueWork(to.neighIds[i]);
                if (_debugLogs && moved > 0)
                    Debug.Log($"[MergeEngine] Applied transfer {moved} '{op.color}' {fromStack.name} -> {toStack.name}");
            }
        }

        private void StartWorkers()
        {
            _running = true;
            int n = Mathf.Clamp(_maxWorkers, 1, SystemInfo.processorCount - 1);
            for (int i = 0; i < n; i++)
            {
                var th = new Thread(WorkerLoop) { IsBackground = true, Name = $"MergeWorker-{i}" };
                _workers.Add(th);
                th.Start();
            }
        }

        private void StopWorkers()
        {
            _running = false;
            foreach (var th in _workers)
            {
                try { th.Join(100); } catch { }
            }
            _workers.Clear();
        }

        private void WorkerLoop()
        {
            while (_running)
            {
                if (!_workQueue.TryDequeue(out int donorId))
                {
                    Thread.Sleep(1);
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
                    targetId = nid;
                    break;
                }
                if (targetId == -1)
                {
                    donor.busy = 0;
                    continue;
                }
                _applyQueue.Enqueue((donorId, targetId, donor.top));
            }
        }

        private void EnqueueWork(int id)
        {
            if (!_nodesById.ContainsKey(id)) return;
            _workQueue.Enqueue(id);
        }

        private void ReleaseBusy(int fromId, int toId)
        {
            if (_nodesById.TryGetValue(fromId, out var f)) f.busy = 0;
            if (_nodesById.TryGetValue(toId, out var t)) t.busy = 0;
        }
    }
}
