using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    [DisallowMultipleComponent]
    public sealed class HexGrid : MonoBehaviour
    {
        [SerializeField] private Transform _cellsRoot;
        [SerializeField] private bool _buildOnAwake = true;

        public static HexGrid Instance { get; private set; }

        private HexCell[] _cells;
        public HexCell[] Cells => _cells;
        public int Count => _cells?.Length ?? 0;

        private static readonly (int dq, int dr)[] AxialDirs = new (int, int)[6]
        {
            (+1, 0),
            (+1, -1),
            (0, -1),
            (-1, 0),
            (-1, +1),
            (0, +1)
        };

        private void Awake()
        {
            Instance = this;
            if (_buildOnAwake) Build();
        }

        public void Build()
        {
            if (_cellsRoot == null) _cellsRoot = transform;
            _cells = _cellsRoot.GetComponentsInChildren<HexCell>(false);

            for (int i = 0; i < _cells.Length; i++)
                _cells[i].Index = i;

            for (int i = 0; i < _cells.Length; i++)
            {
                var c = _cells[i];
                WorldToAxial(c.transform.position, out int q, out int r);
                c.Q = q; c.R = r;
            }

            var map = new Dictionary<long, int>(_cells.Length);
            for (int i = 0; i < _cells.Length; i++)
                map[Key(_cells[i].Q, _cells[i].R)] = i;

            for (int i = 0; i < _cells.Length; i++)
            {
                var cell = _cells[i];
                for (int d = 0; d < 6; d++)
                {
                    int qn = cell.Q + AxialDirs[d].dq;
                    int rn = cell.R + AxialDirs[d].dr;
                    int neighIndex = map.TryGetValue(Key(qn, rn), out int idx) ? idx : -1;
                    cell.SetNeighbor((HexDir)d, neighIndex);
                }
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private static long Key(int q, int r)
        {
            return ((long)q << 32) ^ (uint)r;
        }

        private void WorldToAxial(Vector3 pos, out int q, out int r)
        {
            float fq = (Mathf.Sqrt(3f) / 3f * pos.x - 1f / 3f * pos.z);
            float fr = (2f / 3f) * pos.z;
            CubeRound(fq, -fq - fr, fr, out int cq, out int cr);
            q = cq; r = cr;
        }

        private static void CubeRound(float x, float y, float z, out int q, out int r)
        {
            int rx = Mathf.RoundToInt(x);
            int ry = Mathf.RoundToInt(y);
            int rz = Mathf.RoundToInt(z);

            float x_diff = Mathf.Abs(rx - x);
            float y_diff = Mathf.Abs(ry - y);
            float z_diff = Mathf.Abs(rz - z);

            if (x_diff > y_diff && x_diff > z_diff) rx = -ry - rz;
            else if (y_diff > z_diff) ry = -rx - rz;
            else rz = -rx - ry;

            q = rx;
            r = rz;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public HexCell Get(int index) => (index >= 0 && index < _cells.Length) ? _cells[index] : null;
    }
}
