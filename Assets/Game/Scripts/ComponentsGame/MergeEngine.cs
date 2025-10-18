using System.Collections.Generic;
using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class MergeEngine : MonoBehaviour
    {
        public static MergeEngine Instance { get; private set; }

        [SerializeField] private int _stepsPerFrame = 64;
        [SerializeField] private bool _debugLogs = false;

        private readonly Queue<Stack> _queue = new Queue<Stack>(256);
        private readonly HashSet<Stack> _inQueue = new HashSet<Stack>();
        private readonly HashSet<Stack> _allStacks = new HashSet<Stack>();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            enabled = true;

            // гарантируем, что есть VisualMergeAnimator
            if (VisualMergeAnimator.Instance == null)
                new GameObject("VisualMergeAnimator").AddComponent<VisualMergeAnimator>();
        }

        public void Register(Stack s)
        {
            if (s == null) return;
            if (_allStacks.Add(s))
            {
                s.TopColorChanged += OnTopChanged;
                Enqueue(s);
                var ns = GetNeighborStacks(s);
                for (int i = 0; i < ns.Count; i++) Enqueue(ns[i]);
            }
        }

        public void Unregister(Stack s)
        {
            if (s == null) return;
            if (_allStacks.Remove(s))
            {
                s.TopColorChanged -= OnTopChanged;
                _inQueue.Remove(s);
            }
        }

        public void StartFrom(HexCell cell)
        {
            if (cell == null) return;
            var s = cell.GetComponentInChildren<Stack>(true);
            if (s != null) Enqueue(s);
            var ns = cell.Neighbors;
            if (ns != null)
            {
                for (int i = 0; i < ns.Length; i++)
                {
                    var c = ns[i];
                    if (c == null) continue;
                    var nst = c.GetComponentInChildren<Stack>(true);
                    if (nst != null) Enqueue(nst);
                }
            }
        }

        private void OnTopChanged(Stack s, ColorId _)
        {
            Enqueue(s);
            var ns = GetNeighborStacks(s);
            for (int i = 0; i < ns.Count; i++) Enqueue(ns[i]);
        }

        private void Enqueue(Stack s)
        {
            if (s == null || !s.gameObject.activeInHierarchy) return;
            if (_inQueue.Add(s)) _queue.Enqueue(s);
        }

        private List<Stack> GetNeighborStacks(Stack donor)
        {
            var list = new List<Stack>(6);
            var host = donor != null ? donor.GetHostCell() : null;
            var cells = host != null ? host.Neighbors : null;
            if (cells == null) return list;

            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (c == null) continue;
                var st = c.GetComponentInChildren<Stack>(true);
                if (st == null || st == donor) continue;
                list.Add(st);
            }
            return list;
        }

        private void Update()
        {
            int steps = _stepsPerFrame;
            while (steps-- > 0 && _queue.Count > 0)
            {
                var donor = _queue.Dequeue();
                _inQueue.Remove(donor);
                if (donor == null || !donor.gameObject.activeInHierarchy) continue;

                if (!donor.TryPeekTop(out var top) || top == ColorId.None) continue;

                var neighbors = GetNeighborStacks(donor);
                Stack target = null;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    var n = neighbors[i];
                    if (n == null || n.Count == 0) continue;
                    if (n.TopColor == top) { target = n; break; }
                }

                if (target == null) continue;

                int moved = donor.MoveTopRunDataOnlyTo(target);
                if (_debugLogs && moved > 0)
                    Debug.Log($"[MergeEngine] {donor.name} -> {target.name} moved {moved} '{top}'");

                if (moved > 0)
                {
                    Enqueue(donor);
                    Enqueue(target);
                    var dn = GetNeighborStacks(donor);
                    for (int i = 0; i < dn.Count; i++) Enqueue(dn[i]);
                    var tn = GetNeighborStacks(target);
                    for (int i = 0; i < tn.Count; i++) Enqueue(tn[i]);
                }
            }
        }
    }
}
