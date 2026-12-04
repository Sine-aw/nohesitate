using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class MazeWallReplacer : EditorWindow
{
    private GameObject newWallPrefab;
    private float wallSpacing = 2.0f;
    private float sliceHeightRatio = 0.5f;
    private float wallYOffset = 0f;
    private bool hideOriginal = true;

    [MenuItem("Tools/MAP/Replace Maze Walls With Prefab")]
    public static void ShowWindow() => GetWindow<MazeWallReplacer>("Maze Wall Replacer");

    private void OnGUI()
    {
        GUILayout.Label("선택한 미로 청크 모양대로 새 벽 프리팹 배치", EditorStyles.boldLabel);
        newWallPrefab = (GameObject)EditorGUILayout.ObjectField("새 벽 Prefab", newWallPrefab, typeof(GameObject), false);
        wallSpacing = EditorGUILayout.FloatField("벽 간격 (m)", wallSpacing);
        sliceHeightRatio = EditorGUILayout.Slider("단면 추출 높이 비율", sliceHeightRatio, 0.1f, 0.9f);
        wallYOffset = EditorGUILayout.FloatField("새 벽 Y 높이 보정", wallYOffset);
        hideOriginal = EditorGUILayout.Toggle("기존 미로 청크 비활성화", hideOriginal);

        if (GUILayout.Button("선택 오브젝트 기준으로 벽 생성") && newWallPrefab != null)
            ReplaceSelected();
    }

    private void ReplaceSelected()
    {
        GameObject parent = new GameObject("Replaced_Maze_Walls");
        Undo.RegisterCreatedObjectUndo(parent, "Replace Maze Walls");

        HashSet<Vector2Int> placedCells = new HashSet<Vector2Int>();
        int count = 0;

        foreach (GameObject go in Selection.gameObjects)
        {
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Mesh mesh = mf.sharedMesh;
                Transform tr = mf.transform;
                Bounds b = mf.GetComponent<Renderer>() ? mf.GetComponent<Renderer>().bounds : mesh.bounds;
                float sliceY = Mathf.Lerp(b.min.y, b.max.y, sliceHeightRatio);

                Vector3[] verts = mesh.vertices;
                int[] tris = mesh.triangles;

                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 v0 = tr.TransformPoint(verts[tris[i]]);
                    Vector3 v1 = tr.TransformPoint(verts[tris[i + 1]]);
                    Vector3 v2 = tr.TransformPoint(verts[tris[i + 2]]);

                    if (TrySliceTriangle(v0, v1, v2, sliceY, out Vector3 pA, out Vector3 pB))
                    {
                        Vector3 seg = pB - pA;
                        seg.y = 0;
                        float len = seg.magnitude;
                        if (len < 0.05f) continue;

                        Vector3 dir = seg.normalized;
                        Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 90f, 0);
                        int steps = Mathf.Max(1, Mathf.RoundToInt(len / wallSpacing));

                        for (int s = 0; s < steps; s++)
                        {
                            float t = (s + 0.5f) / steps;
                            Vector3 pos = Vector3.Lerp(pA, pB, t);
                            pos.y = b.min.y + wallYOffset;

                            Vector2Int cell = new Vector2Int(
                                Mathf.RoundToInt(pos.x / (wallSpacing * 0.45f)),
                                Mathf.RoundToInt(pos.z / (wallSpacing * 0.45f))
                            );
                            if (!placedCells.Add(cell)) continue;

                            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(newWallPrefab, parent.transform);
                            inst.transform.SetPositionAndRotation(pos, rot);
                            count++;
                        }
                    }
                }
            }
            if (hideOriginal) Undo.RecordObject(go, "Hide Original Maze");
            if (hideOriginal) go.SetActive(false);
        }
        Debug.Log($"새 벽 프리팹 {count}개 배치 완료");
    }

    private bool TrySliceTriangle(Vector3 a, Vector3 b, Vector3 c, float y, out Vector3 p1, out Vector3 p2)
    {
        p1 = p2 = Vector3.zero;
        List<Vector3> pts = new List<Vector3>(2);
        CheckEdge(a, b, y, pts);
        CheckEdge(b, c, y, pts);
        CheckEdge(c, a, y, pts);
        if (pts.Count == 2) { p1 = pts[0]; p2 = pts[1]; return true; }
        return false;
    }

    private void CheckEdge(Vector3 a, Vector3 b, float y, List<Vector3> pts)
    {
        if ((a.y <= y && b.y >= y) || (a.y >= y && b.y <= y))
        {
            if (Mathf.Approximately(a.y, b.y)) return;
            float t = (y - a.y) / (b.y - a.y);
            pts.Add(Vector3.Lerp(a, b, t));
        }
    }
}