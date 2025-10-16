using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class FreeStack : Stack
    {
        [SerializeField] private bool _autoTick;
        [SerializeField] private float _tickInterval = 0.05f;

        private readonly List<CellStack> _queue = new List<CellStack>(6);
        private int _head;
        private float _t;
        private bool _running;

        public void BeginMergeAt(HexCell hostCell)
        {
            _queue.Clear();
            _head = 0;
            _running = false;
            if (hostCell == null) return;

            var neighbors = hostCell.Neighbors;
            if (neighbors != null)
            {
                for (int i = 0; i < neighbors.Length; i++)
                {
                    var n = neighbors[i];
                    if (n == null) continue;

                    var cs = n.GetComponentInChildren<CellStack>(true);
                    if (cs == null) continue;

                    _queue.Add(cs);
                }
            }

            if (_queue.Count > 0 && Count > 0)
                _running = true;
        }

        public bool Step()
        {
            if (!_running) return false;
            if (Count == 0 || _queue.Count == 0)
            {
                _running = false;
                return false;
            }

            int checkedCount = 0;
            while (checkedCount < _queue.Count)
            {
                var consumer = _queue[_head];
                bool moved = false;

                while (Count > 0 && consumer != null && consumer.TryAcceptOneFrom(this))
                {
                    moved = true;
                    if (consumer.NeedComplete) break;
                    if (!TryPeekTop(out var top)) break;
                    if (top != consumer.NextNeed) break;
                }

                _head = (_head + 1) % _queue.Count;
                if (moved) return true;
                checkedCount++;
            }

            _running = false;
            return false;
        }

        private void Update()
        {
            if (!_autoTick || !_running) return;

            _t += Time.deltaTime;
            if (_t >= _tickInterval)
            {
                _t = 0f;
                Step();
            }
        }
    }
}
