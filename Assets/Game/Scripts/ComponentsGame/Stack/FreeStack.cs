using System.Collections.Generic;
using UnityEngine;

namespace GameComponentArchitecture
{
    [DisallowMultipleComponent]
    public sealed class FreeStack : Stack
    {
        [Header("Lock by layer (root only)")]
        [SerializeField] private bool _changeRootLayerOnBegin = true;
        [SerializeField] private int _placedLayer = 0;

        private readonly List<Stack> _neighbors = new List<Stack>(6);
        private bool _waiting;

        private void OnDisable() => UnsubscribeNeighbors();

        public void ApplyPlacedLayer()
        {
            if (_changeRootLayerOnBegin)
                gameObject.layer = _placedLayer; // только рут
        }

        public void BeginMergeAt(HexCell hostCell)
        {
            ApplyPlacedLayer();

            UnsubscribeNeighbors();
            _neighbors.Clear();

            if (_debugLogs) Debug.Log($"[FreeStack:{name}] BeginMergeAt -> cell='{hostCell?.name}', myTop={TopColor}");

            if (hostCell != null && hostCell.Neighbors != null)
            {
                foreach (var cell in hostCell.Neighbors)
                {
                    if (cell == null) continue;
                    var st = cell.GetComponentInChildren<Stack>(true);
                    if (st == null || st == this) continue;
                    _neighbors.Add(st);
                }
            }

            if (_debugLogs)
            {
                for (int i = 0; i < _neighbors.Count; i++)
                {
                    var n = _neighbors[i];
                    Debug.Log($"[FreeStack:{name}] Neighbor[{i}]='{n.name}', cnt={n.Count}, top={n.TopColor}");
                }
            }

            TryProcessChain();
            if (_waiting) SubscribeNeighbors();
        }

        private void TryProcessChain()
        {
            _waiting = false;

            while (true)
            {
                var myTop = TopColor;
                if (myTop == ColorId.None)
                {
                    if (_debugLogs) Debug.Log($"[FreeStack:{name}] Empty -> stop");
                    _waiting = false;
                    return;
                }

                Stack target = null;
                for (int i = 0; i < _neighbors.Count; i++)
                {
                    var n = _neighbors[i];
                    if (n == null || n.Count == 0) continue;
                    if (n.TopColor == myTop) { target = n; break; }
                }

                if (target == null)
                {
                    if (_debugLogs) Debug.Log($"[FreeStack:{name}] No target for top={myTop} -> WAIT");
                    _waiting = true;
                    return;
                }

                if (_debugLogs) Debug.Log($"[FreeStack:{name}] Transfer top run '{myTop}' -> '{target.name}'");
                var moved = MoveTopRunDataOnlyTo(target);
                if (moved <= 0)
                {
                    if (_debugLogs) Debug.Log($"[FreeStack:{name}] Move failed (moved=0) -> WAIT");
                    _waiting = true;
                    return;
                }
            }
        }

        private void OnNeighborTopChanged(Stack who, ColorId newTop)
        {
            if (!_waiting) return;
            var myTop = TopColor;
            if (myTop == ColorId.None) { _waiting = false; return; }

            if (_debugLogs) Debug.Log($"[FreeStack:{name}] NeighborTopChanged from '{who?.name}' -> {newTop}, myTop={myTop}");

            if (newTop != myTop) return;

            UnsubscribeNeighbors();
            TryProcessChain();
            if (_waiting) SubscribeNeighbors();
        }

        private void SubscribeNeighbors()
        {
            for (int i = 0; i < _neighbors.Count; i++)
            {
                var n = _neighbors[i];
                if (n == null) continue;
                n.TopColorChanged += OnNeighborTopChanged;
            }
            if (_debugLogs) Debug.Log($"[FreeStack:{name}] Subscribed to neighbors' TopColorChanged");
        }

        private void UnsubscribeNeighbors()
        {
            for (int i = 0; i < _neighbors.Count; i++)
            {
                var n = _neighbors[i];
                if (n == null) continue;
                n.TopColorChanged -= OnNeighborTopChanged;
            }
        }
    }
}
