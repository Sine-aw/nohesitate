using UnityEditor;
using UnityEngine;

public class AddMeshCollidersToMap
{
    [MenuItem("Tools/MAP/Add Mesh Colliders To Children")]
    private static void AddColliders()
    {
        GameObject mapObj = GameObject.Find("MAP");
        if (mapObj == null)
        {
            Debug.LogWarning("Hierarchy에서 'MAP' 오브젝트를 찾지 못했습니다.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(mapObj, "Add Mesh Colliders To MAP");

        MeshCollider rootCollider = mapObj.GetComponent<MeshCollider>();
        if (rootCollider != null)
        {
            Undo.DestroyObjectImmediate(rootCollider);
        }

        MeshFilter[] filters = mapObj.GetComponentsInChildren<MeshFilter>(true);
        int addedCount = 0;

        foreach (MeshFilter mf in filters)
        {
            if (mf.sharedMesh == null) continue;

            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc == null)
            {
                mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                addedCount++;
            }

            mc.sharedMesh = mf.sharedMesh;
            mc.convex = false;
            mc.isTrigger = false;
        }

        EditorUtility.SetDirty(mapObj);
        Debug.Log($"완료: 'MAP' 하위 메쉬 {addedCount}개에 Mesh Collider를 적용했습니다.");
    }
}