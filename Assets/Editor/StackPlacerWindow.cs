#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GameComponentArchitecture;

public sealed class StackPlacerWindow : EditorWindow
{
    enum Mode { Random, Sequence }

    [Serializable]
    public struct SeqItem { public ColorId color; public int count; }

    Mode mode = Mode.Random;

    public Stack stackPrefab;
    public bool clearExistingOnCell = true;

    public int minPieces = 1;
    public int maxPieces = 5;
    public int maxDistinctColors = 3;

    public int paletteSize = 7;
    public ColorId[] palette =
    {
        ColorId.Red, ColorId.Green, ColorId.Blue,
        ColorId.Yellow, ColorId.Purple, ColorId.Cyan, ColorId.Orange
    };

    public bool useSeed = false;
    public int seed = 0;

    public List<SeqItem> sequence = new List<SeqItem> { new SeqItem { color = ColorId.Red, count = 3 } };
    public float snapYOffset = 0.02f;

    [MenuItem("Tools/Game/Stack Placer")]
    static void Open() => GetWindow<StackPlacerWindow>("Stack Placer");

    void OnGUI()
    {
        stackPrefab = (Stack)EditorGUILayout.ObjectField("Stack Prefab", stackPrefab, typeof(Stack), false);
        clearExistingOnCell = EditorGUILayout.Toggle("Clear Existing On Cell", clearExistingOnCell);

        EditorGUILayout.Space(6);
        mode = (Mode)EditorGUILayout.EnumPopup("Mode", mode);

        if (mode == Mode.Random)
        {
            EditorGUILayout.LabelField("Random Settings", EditorStyles.boldLabel);
            minPieces = Mathf.Max(0, EditorGUILayout.IntField("Min Pieces", minPieces));
            maxPieces = Mathf.Max(minPieces, EditorGUILayout.IntField("Max Pieces", maxPieces));
            maxDistinctColors = Mathf.Max(1, EditorGUILayout.IntField("Max Distinct Colors", maxDistinctColors));

            paletteSize = Mathf.Clamp(EditorGUILayout.IntField("Palette Size", paletteSize), 1, 32);
            EnsurePaletteSize();
            for (int i = 0; i < palette.Length; i++)
                palette[i] = (ColorId)EditorGUILayout.EnumPopup($"Palette[{i}]", palette[i]);

            useSeed = EditorGUILayout.Toggle("Use Seed", useSeed);
            if (useSeed) seed = EditorGUILayout.IntField("Seed", seed);
        }
        else
        {
            EditorGUILayout.LabelField("Sequence", EditorStyles.boldLabel);
            for (int i = 0; i < sequence.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                var it = sequence[i];
                it.color = (ColorId)EditorGUILayout.EnumPopup(it.color, GUILayout.Width(160));
                it.count = Mathf.Max(1, EditorGUILayout.IntField(it.count));
                if (GUILayout.Button("–", GUILayout.Width(26))) { sequence.RemoveAt(i); GUI.FocusControl(null); break; }
                EditorGUILayout.EndHorizontal();
                if (i < sequence.Count) sequence[i] = it;
            }
            if (GUILayout.Button("+ Add"))
            {
                sequence.Add(new SeqItem { color = ColorId.Red, count = 1 });
                GUI.FocusControl(null);
            }
        }

        EditorGUILayout.Space(6);
        snapYOffset = EditorGUILayout.FloatField("Snap Y Offset (fallback)", snapYOffset);

        EditorGUILayout.Space(10);
        using (new EditorGUI.DisabledScope(stackPrefab == null))
        {
            if (GUILayout.Button("Place on Selected HexCell(s)")) PlaceOnSelection();
        }

        if (GUILayout.Button("Select All HexCells In Scene"))
        {
            var all = FindObjectsOfType<HexCell>(true);
            Selection.objects = Array.ConvertAll(all, x => (UnityEngine.Object)x.gameObject);
        }
    }

    void EnsurePaletteSize()
    {
        if (palette == null || palette.Length != paletteSize)
        {
            var old = palette ?? Array.Empty<ColorId>();
            var arr = new ColorId[paletteSize];
            for (int i = 0; i < arr.Length; i++)
                arr[i] = i < old.Length ? old[i] : ColorId.Red;
            palette = arr;
        }
    }

    void PlaceOnSelection()
    {
        var cells = CollectSelectedCells();
        if (cells.Count == 0)
        {
            EditorUtility.DisplayDialog("Stack Placer", "Выбери хотя бы один HexCell.", "OK");
            return;
        }

        var rnd = useSeed ? new System.Random(seed) : new System.Random();

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        foreach (var c in cells) PlaceOnCell(c, rnd);
        Undo.CollapseUndoOperations(group);
    }

    List<HexCell> CollectSelectedCells()
    {
        var res = new List<HexCell>(Selection.gameObjects.Length);
        foreach (var go in Selection.gameObjects)
        {
            if (!go) continue;
            var cell = go.GetComponent<HexCell>() ?? go.GetComponentInParent<HexCell>();
            if (cell && !res.Contains(cell)) res.Add(cell);
        }
        return res;
    }

    void PlaceOnCell(HexCell cell, System.Random rnd)
    {
        if (!cell) return;

        if (clearExistingOnCell)
        {
            var old = cell.GetComponentInChildren<Stack>(true);
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
        }

        var inst = (Stack)PrefabUtility.InstantiatePrefab(stackPrefab, cell.transform);
        Undo.RegisterCreatedObjectUndo(inst.gameObject, "Create Stack");
        inst.transform.SetParent(cell.transform, true);

        Vector3 basePos = cell.transform.position + new Vector3(0, snapYOffset, 0);
        var snapProp = typeof(HexCell).GetProperty("SnapPosition");
        if (snapProp != null && snapProp.PropertyType == typeof(Vector3))
            basePos = (Vector3)snapProp.GetValue(cell);

        inst.transform.position = basePos;
        inst.transform.localRotation = Quaternion.identity;

        var seq = mode == Mode.Random ? BuildRandomSequence(rnd) : BuildSequenceFromUI();
        ApplyColorsToStack(inst, seq);

        inst.name = $"Stack_{cell.name}";
        EditorUtility.SetDirty(inst.gameObject);
        EditorUtility.SetDirty(cell.gameObject);
    }

    List<ColorId> BuildSequenceFromUI()
    {
        var list = new List<ColorId>();
        for (int i = 0; i < sequence.Count; i++)
            for (int k = 0; k < sequence[i].count; k++)
                list.Add(sequence[i].color);
        return list;
    }

    List<ColorId> BuildRandomSequence(System.Random rnd)
    {
        int len = Mathf.Clamp(UnityEngine.Random.Range(minPieces, maxPieces + 1), 0, 1024);

        var baseList = new List<ColorId>(palette);
        for (int i = baseList.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (baseList[i], baseList[j]) = (baseList[j], baseList[i]);
        }
        int distinct = Mathf.Clamp(maxDistinctColors, 1, baseList.Count);
        if (baseList.Count > distinct) baseList.RemoveRange(distinct, baseList.Count - distinct);

        var seq = new List<ColorId>(len);
        for (int i = 0; i < len; i++) seq.Add(baseList[rnd.Next(baseList.Count)]);
        return seq;
    }

    void ApplyColorsToStack(Stack s, List<ColorId> seq)
    {
        var so = new SerializedObject(s);
        var prop = so.FindProperty("_colors");
        prop.arraySize = seq.Count;
        for (int i = 0; i < seq.Count; i++)
            prop.GetArrayElementAtIndex(i).enumValueIndex = (int)seq[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        for (int i = s.transform.childCount - 1; i >= 0; i--)
            Undo.DestroyObjectImmediate(s.transform.GetChild(i).gameObject);

        for (int i = 0; i < seq.Count; i++)
            s.PushTop(seq[i]);
    }
}
#endif
