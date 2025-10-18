using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameComponentArchitecture.EditorTools
{
    public sealed class HexGridHoneycombWindow : EditorWindow
    {
        public enum Orientation { PointyTop, FlatTop }
        public enum Shape { HexRadius, Rectangle }

        Transform parent;
        GameObject cellPrefab;
        Orientation orientation = Orientation.PointyTop;
        Shape shape = Shape.HexRadius;

        int hexRadius = 3;
        int width = 6;
        int height = 5;

        float radius = 1f;
        float gap = 0f;
        float yLevel = 0f;
        Vector2 offsetXZ = Vector2.zero;
        bool clearExisting = true;
        bool recomputeNeighbors = true;

        [MenuItem("Tools/Game/Generate Hex Grid — Honeycomb (Centered XZ)")]
        static void Open() => GetWindow<HexGridHoneycombWindow>("Hex Honeycomb");

        void OnGUI()
        {
            parent = (Transform)EditorGUILayout.ObjectField("Parent", parent, typeof(Transform), true);
            cellPrefab = (GameObject)EditorGUILayout.ObjectField("Cell Prefab", cellPrefab, typeof(GameObject), false);

            orientation = (Orientation)EditorGUILayout.EnumPopup("Orientation", orientation);
            shape = (Shape)EditorGUILayout.EnumPopup("Shape", shape);

            if (shape == Shape.HexRadius) hexRadius = EditorGUILayout.IntSlider("Hex Radius R", hexRadius, 1, 64);
            else { width = Mathf.Max(1, EditorGUILayout.IntField("Width (q)", width)); height = Mathf.Max(1, EditorGUILayout.IntField("Height (r)", height)); }

            radius = Mathf.Max(0.0001f, EditorGUILayout.FloatField("Hex Radius (world)", radius));
            gap = EditorGUILayout.FloatField("Gap Multiplier", gap);
            yLevel = EditorGUILayout.FloatField("Y Level", yLevel);
            offsetXZ = EditorGUILayout.Vector2Field("Offset XZ", offsetXZ);
            clearExisting = EditorGUILayout.Toggle("Clear Existing", clearExisting);
            recomputeNeighbors = EditorGUILayout.Toggle("Recompute Neighbors", recomputeNeighbors);

            using (new EditorGUI.DisabledScope(radius <= 0f || (shape == Shape.Rectangle && (width <= 0 || height <= 0))))
                if (GUILayout.Button("Generate")) Generate();
        }

        void Generate()
        {
            if (parent == null)
            {
                var root = new GameObject("HexGridRoot");
                Undo.RegisterCreatedObjectUndo(root, "Create HexGridRoot");
                parent = root.transform;
            }

            if (clearExisting)
                for (int i = parent.childCount - 1; i >= 0; i--)
                    Undo.DestroyObjectImmediate(parent.GetChild(i).gameObject);

            var axial = new List<(int q, int r)>(128);
            if (shape == Shape.HexRadius) CollectHex(axial, hexRadius);
            else CollectRect(axial, width, height);

            float s = radius;
            float mul = 1f + Mathf.Max(0f, gap);

            var centers = new List<Vector3>(axial.Count);
            for (int i = 0; i < axial.Count; i++)
            {
                var a = axial[i];
                Vector2 p = orientation == Orientation.PointyTop
                    ? AxialToWorld_Pointy(a.q, a.r, s)
                    : AxialToWorld_Flat(a.q, a.r, s);
                p *= mul;
                centers.Add(new Vector3(p.x, yLevel, p.y));
            }

            var center = BoundsCenter(centers);
            var created = new List<GameObject>(centers.Count);

            for (int i = 0; i < centers.Count; i++)
            {
                var pos = centers[i] - center + new Vector3(offsetXZ.x, 0f, offsetXZ.y);

                GameObject cell;
                if (cellPrefab != null)
                    cell = (GameObject)PrefabUtility.InstantiatePrefab(cellPrefab, parent);
                else
                    cell = new GameObject("HexCell");

                Undo.RegisterCreatedObjectUndo(cell, "Create Hex Cell");
                cell.transform.SetParent(parent, true);
                cell.transform.position = pos;
                cell.name = $"HexCell ({axial[i].q},{axial[i].r})";
                created.Add(cell);
            }

            if (recomputeNeighbors)
            {
                var cells = parent.GetComponentsInChildren<HexCell>(true);
                foreach (var c in cells) c.RecomputeNeighbors();
            }

            Selection.activeTransform = parent;
            EditorUtility.SetDirty(parent.gameObject);
            SceneView.RepaintAll();
        }

        static void CollectHex(List<(int q, int r)> outAxial, int R)
        {
            outAxial.Clear();
            for (int q = -R; q <= R; q++)
            {
                int r1 = Mathf.Max(-R, -q - R);
                int r2 = Mathf.Min(R, -q + R);
                for (int r = r1; r <= r2; r++) outAxial.Add((q, r));
            }
        }

        static void CollectRect(List<(int q, int r)> outAxial, int w, int h)
        {
            outAxial.Clear();
            for (int r = 0; r < h; r++)
                for (int q = 0; q < w; q++)
                    outAxial.Add((q, r));
        }

        static Vector2 AxialToWorld_Pointy(int q, int r, float s)
        {
            float x = s * Mathf.Sqrt(3f) * (q + 0.5f * r);
            float z = s * 1.5f * r;
            return new Vector2(x, z);
        }

        static Vector2 AxialToWorld_Flat(int q, int r, float s)
        {
            float x = s * 1.5f * q;
            float z = s * Mathf.Sqrt(3f) * (r + 0.5f * q);
            return new Vector2(x, z);
        }

        static Vector3 BoundsCenter(List<Vector3> pts)
        {
            if (pts.Count == 0) return Vector3.zero;
            var min = pts[0]; var max = pts[0];
            for (int i = 1; i < pts.Count; i++)
            {
                min = Vector3.Min(min, pts[i]);
                max = Vector3.Max(max, pts[i]);
            }
            return (min + max) * 0.5f;
        }
    }
}
