using UnityEditor;
using UnityEngine;

public class RemoveDecorMeshColliders
{
    [MenuItem("Tools/MAP/Remove Mesh Colliders On Decor")]
    private static void RemoveDecorColliders()
    {
        GameObject mapObj = GameObject.Find("MAP");
        if (mapObj == null) return;

        string[] decorKeywords = { "vine", "torch", "sign" };
        MeshCollider[] colliders = mapObj.GetComponentsInChildren<MeshCollider>(true);
        int removed = 0;

        foreach (MeshCollider mc in colliders)
        {
            string lowerName = mc.gameObject.name.ToLower();
            foreach (string key in decorKeywords)
            {
                if (lowerName.Contains(key))
                {
                    Undo.DestroyObjectImmediate(mc);
                    removed++;
                    break;
                }
            }
        }

        EditorUtility.SetDirty(mapObj);
        Debug.Log($"장식 오브젝트 Mesh Collider {removed}개 제거 완료");
    }
}