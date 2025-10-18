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

            Stack donor = this;

            while (true)
            {
                if (!donor.TryPeekTop(out var donorTop) || donorTop == ColorId.None)
                {
                    if (_debugLogs) Debug.Log($"[FreeStack:{name}] '{donor.name}' empty/top=None -> stop");
                    _waiting = false;
                    return;
                }

                UnsubscribeNeighbors();
                FillNeighborsFor(donor);

                Stack target = null;
                for (int i = 0; i < _neighbors.Count; i++)
                {
                    var n = _neighbors[i];
                    if (n == null || n.Count == 0) continue;
                    if (n.TopColor == donorTop) { target = n; break; }
                }

                if (target == null)
                {
                    if (_debugLogs) Debug.Log($"[FreeStack:{name}] No target for donor='{donor.name}' top={donorTop} -> WAIT");
                    _waiting = true;
                    SubscribeNeighbors();
                    return;
                }

                if (_debugLogs) Debug.Log($"[FreeStack:{name}] {donor.name} -> {target.name} move run '{donorTop}'");
                var moved = donor.MoveTopRunDataOnlyTo(target);
                if (moved <= 0)
                {
                    if (_debugLogs) Debug.Log($"[FreeStack:{name}] Move failed (moved=0) -> WAIT");
                    _waiting = true;
                    SubscribeNeighbors();
                    return;
                }
                donor = target;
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

        private void FillNeighborsFor(Stack donor)
        {
            _neighbors.Clear();

            var host = donor != null ? donor.GetHostCell() : null;
            var cells = host != null ? host.Neighbors : null;
            if (cells == null) return;

            for (int i = 0; i < cells.Length; i++)
            {
                var c = cells[i];
                if (c == null) continue;

                var st = c.GetComponentInChildren<Stack>(true);
                if (st == null || st == donor) continue;

                _neighbors.Add(st);
            }

            if (_debugLogs)
            {
                for (int i = 0; i < _neighbors.Count; i++)
                {
                    var n = _neighbors[i];
                    Debug.Log($"[FreeStack:{name}] ChainNeighbors[{i}]='{n.name}', cnt={n.Count}, top={n.TopColor}");
                }
            }
        }

    }
}
