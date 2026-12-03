using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Randomly scatters hanging vines, stalactites, and ceiling props onto ceiling meshes or a defined area.
/// Automatically aligns the TOP surface of MagicaVoxel .obj/.vox models flush against the ceiling underside.
/// Menu: Tools > Ceiling Scatter Tool
/// </summary>
public class CeilingScatterTool : EditorWindow
{
    [System.Serializable]
    public class ScatterItem
    {
        public GameObject prefabOrSceneObject;
        [Range(0.1f, 10f)]
        public float weight = 1f;
    }

    public enum PlacementMode
    {
        CeilingTargetObject, // Raycast against a ceiling parent/mesh (respects ceiling holes!)
        ManualBoxArea        // Scatter inside an X/Z box at a fixed ceiling Y height
    }

    // Placement Mode & Target
    private PlacementMode mode = PlacementMode.CeilingTargetObject;
    private GameObject ceilingTarget;
    private Vector3 areaCenter = new Vector3(0f, 3.52f, 3.84f);
    private Vector2 areaSizeXZ = new Vector2(4.48f, 7.68f);

    // Scatter Items
    private List<ScatterItem> items = new List<ScatterItem>();

    // Distribution & Variation Settings
    private int spawnCount = 35;
    private float minDistance = 0.55f;
    private bool snapRotation90 = true;
    private Vector2 scaleRange = new Vector2(0.85f, 1.15f);
    private float ceilingEmbedOffset = 0.01f; // Slightly embeds top cap into ceiling to avoid gaps
    private bool setTwoSidedShadows = true;
    private bool clearPreviousBeforeSpawn = true;

    private Vector2 scrollPos;
    private const string CONTAINER_NAME = "Ceiling_Scattered_Props";

    [MenuItem("Tools/Ceiling Scatter Tool")]
    public static void ShowWindow()
    {
        var win = GetWindow<CeilingScatterTool>("Ceiling Scatter");
        win.minSize = new Vector2(380, 560);
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("천장 랜덤 배치 툴 (덩굴 · 종유석 스캐터)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "MagicaVoxel(.obj) 오브젝트의 윗면(최상단 바운드)을 자동으로 계산해 천장 밑면에 딱 맞춰 아래로 매달리게 배치합니다.",
            MessageType.Info);

        // 1. Target Ceiling Setup
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("1. 배치할 천장 영역 지정", EditorStyles.boldLabel);
        mode = (PlacementMode)EditorGUILayout.EnumPopup("배치 기준 모드", mode);

        if (mode == PlacementMode.CeilingTargetObject)
        {
            ceilingTarget = (GameObject)EditorGUILayout.ObjectField(
                new GUIContent("천장 오브젝트 / 부모", "천장 타일들이 들어있는 부모 오브젝트나 천장 메쉬를 드래그하세요."),
                ceilingTarget, typeof(GameObject), true);

            if (ceilingTarget == null)
            {
                EditorGUILayout.HelpBox("하이어라키에서 천장 오브젝트(또는 천장 그룹)를 위 칸에 드래그해 주세요.", MessageType.Warning);
            }
        }
        else
        {
            areaCenter = EditorGUILayout.Vector3Field("천장 중심 좌표 (Y = 천장 밑면)", areaCenter);
            areaSizeXZ = EditorGUILayout.Vector2Field("가로 × 세로 범위 (X, Z 크기)", areaSizeXZ);
        }

        // 2. Objects List
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("2. 랜덤 배치할 오브젝트 목록 (씬 오브젝트 / 프리팹 모두 가능)", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("선택한 오브젝트 일괄 추가", GUILayout.Height(24)))
        {
            AddSelectedObjectsToList();
        }
        if (GUILayout.Button("+ 빈 칸 추가", GUILayout.Width(95), GUILayout.Height(24)))
        {
            items.Add(new ScatterItem());
        }
        if (GUILayout.Button("목록 비우기", GUILayout.Width(85), GUILayout.Height(24)))
        {
            items.Clear();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        for (int i = 0; i < items.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            items[i].prefabOrSceneObject = (GameObject)EditorGUILayout.ObjectField(
                items[i].prefabOrSceneObject, typeof(GameObject), true);

            EditorGUILayout.LabelField("비율", GUILayout.Width(28));
            items[i].weight = EditorGUILayout.Slider(items[i].weight, 0.1f, 10f, GUILayout.Width(110));

            if (GUILayout.Button("X", GUILayout.Width(24)))
            {
                items.RemoveAt(i);
                i--;
            }
            EditorGUILayout.EndHorizontal();
        }

        if (items.Count == 0)
        {
            EditorGUILayout.HelpBox("씬에 꺼내둔 덩굴/종유석 오브젝트들을 드래그로 선택한 뒤 [선택한 오브젝트 일괄 추가]를 누르세요.", MessageType.None);
        }

        // 3. Distribution & Randomness Settings
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("3. 밀도 · 간격 · 랜덤 변형 설정", EditorStyles.boldLabel);
        spawnCount = EditorGUILayout.IntSlider("배치 개수 (Spawn Count)", spawnCount, 1, 200);
        minDistance = EditorGUILayout.Slider("최소 간격 (겹침 방지, m)", minDistance, 0.1f, 3.0f);
        snapRotation90 = EditorGUILayout.ToggleLeft("90° 단위로만 회전 (복셀 그리드 각도 유지)", snapRotation90);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("랜덤 크기 배율 (Min ~ Max)", GUILayout.Width(165));
        scaleRange.x = EditorGUILayout.FloatField(scaleRange.x, GUILayout.Width(55));
        EditorGUILayout.LabelField("~", GUILayout.Width(14));
        scaleRange.y = EditorGUILayout.FloatField(scaleRange.y, GUILayout.Width(55));
        EditorGUILayout.EndHorizontal();

        ceilingEmbedOffset = EditorGUILayout.Slider("천장 밀착 깊이 보정 (m)", ceilingEmbedOffset, -0.05f, 0.10f);
        setTwoSidedShadows = EditorGUILayout.ToggleLeft("생성된 덩굴/종유석 그림자 양면(Two Sided) 자동 적용", setTwoSidedShadows);
        clearPreviousBeforeSpawn = EditorGUILayout.ToggleLeft("다시 생성할 때 이전 배치물 자동 교체", clearPreviousBeforeSpawn);

        // 4. Action Buttons
        EditorGUILayout.Space(14);
        GUI.backgroundColor = new Color(0.42f, 0.80f, 0.52f);
        if (GUILayout.Button("천장에 랜덤 배치하기 (Scatter)", GUILayout.Height(38)))
        {
            ScatterOnCeiling();
        }

        GUI.backgroundColor = new Color(0.92f, 0.52f, 0.48f);
        if (GUILayout.Button("배치된 오브젝트 모두 삭제", GUILayout.Height(26)))
        {
            ClearScattered();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.EndScrollView();
    }

    private void AddSelectedObjectsToList()
    {
        GameObject[] selected = Selection.gameObjects;
        if (selected == null || selected.Length == 0)
        {
            Debug.LogWarning("[CeilingScatterTool] 먼저 씬 뷰나 하이어라키에서 배치할 오브젝트들을 선택해 주세요.");
            return;
        }

        int added = 0;
        foreach (GameObject go in selected)
        {
            if (go == ceilingTarget) continue;
            bool exists = items.Exists(x => x.prefabOrSceneObject == go);
            if (!exists)
            {
                items.Add(new ScatterItem { prefabOrSceneObject = go, weight = 1f });
                added++;
            }
        }
        Debug.Log($"[CeilingScatterTool] {added}개 오브젝트를 목록에 추가했습니다.");
    }

    private void ClearScattered()
    {
        Transform parent = ceilingTarget != null ? ceilingTarget.transform.Find(CONTAINER_NAME) : null;
        if (parent == null)
        {
            GameObject globalFound = GameObject.Find(CONTAINER_NAME);
            if (globalFound != null) parent = globalFound.transform;
        }

        if (parent != null)
        {
            Undo.DestroyObjectImmediate(parent.gameObject);
        }
    }

    private void ScatterOnCeiling()
    {
        List<ScatterItem> validItems = items.FindAll(x => x != null && x.prefabOrSceneObject != null && x.weight > 0f);
        if (validItems.Count == 0)
        {
            EditorUtility.DisplayDialog("오브젝트 없음", "배치할 덩굴이나 종유석 오브젝트를 목록에 1개 이상 추가해 주세요.", "확인");
            return;
        }

        if (mode == PlacementMode.CeilingTargetObject && ceilingTarget == null)
        {
            EditorUtility.DisplayDialog("천장 미지정", "배치 기준 모드에서 [천장 오브젝트 / 부모]를 지정해 주세요.", "확인");
            return;
        }

        if (clearPreviousBeforeSpawn)
        {
            ClearScattered();
        }

        // Create container object
        GameObject container = new GameObject(CONTAINER_NAME);
        Undo.RegisterCreatedObjectUndo(container, "Scatter Ceiling Props");
        if (mode == PlacementMode.CeilingTargetObject && ceilingTarget != null)
        {
            container.transform.SetParent(ceilingTarget.transform, true);
        }

        // Temporarily attach MeshColliders if ceiling meshes lack colliders so raycasting always hits accurately
        List<Collider> tempColliders = new List<Collider>();
        List<Collider> targetColliders = new List<Collider>();
        Bounds searchBounds = new Bounds(areaCenter, new Vector3(areaSizeXZ.x, 1f, areaSizeXZ.y));

        try
        {
            if (mode == PlacementMode.CeilingTargetObject)
            {
                MeshFilter[] filters = ceilingTarget.GetComponentsInChildren<MeshFilter>(true);
                bool hasBounds = false;

                foreach (MeshFilter mf in filters)
                {
                    if (mf.sharedMesh == null) continue;
                    MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        if (!hasBounds)
                        {
                            searchBounds = mr.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            searchBounds.Encapsulate(mr.bounds);
                        }
                    }

                    Collider col = mf.GetComponent<Collider>();
                    if (col == null)
                    {
                        MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                        tempColliders.Add(mc);
                        targetColliders.Add(mc);
                    }
                    else
                    {
                        targetColliders.Add(col);
                    }
                }

                if (!hasBounds)
                {
                    EditorUtility.DisplayDialog("메쉬 없음", "지정한 천장 오브젝트 하위에 MeshRenderer가 없습니다.", "확인");
                    Undo.DestroyObjectImmediate(container);
                    return;
                }

                Physics.SyncTransforms();
            }

            List<Vector2> placedXZ = new List<Vector2>();
            int placedCount = 0;
            int maxAttempts = spawnCount * 35;

            float minScale = Mathf.Min(scaleRange.x, scaleRange.y);
            float maxScale = Mathf.Max(scaleRange.x, scaleRange.y);

            for (int attempt = 0; attempt < maxAttempts && placedCount < spawnCount; attempt++)
            {
                float rx = Random.Range(searchBounds.min.x + 0.15f, searchBounds.max.x - 0.15f);
                float rz = Random.Range(searchBounds.min.z + 0.15f, searchBounds.max.z - 0.15f);
                Vector2 candidateXZ = new Vector2(rx, rz);

                // Enforce minimum spacing to avoid clumping
                bool tooClose = false;
                for (int p = 0; p < placedXZ.Count; p++)
                {
                    if (Vector2.Distance(candidateXZ, placedXZ[p]) < minDistance)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                float ceilingUndersideY = areaCenter.y;

                if (mode == PlacementMode.CeilingTargetObject)
                {
                    // Cast upward from below the ceiling to find the exact underside of ceiling tiles
                    float rayStartY = searchBounds.min.y - 1.5f;
                    float rayDist = (searchBounds.max.y - rayStartY) + 2.0f;
                    Ray upRay = new Ray(new Vector3(rx, rayStartY, rz), Vector3.up);

                    RaycastHit[] hits = Physics.RaycastAll(upRay, rayDist);
                    float lowestCeilingHitY = float.MaxValue;
                    bool hitCeiling = false;

                    for (int h = 0; h < hits.Length; h++)
                    {
                        if (targetColliders.Contains(hits[h].collider))
                        {
                            if (hits[h].point.y < lowestCeilingHitY)
                            {
                                lowestCeilingHitY = hits[h].point.y;
                                hitCeiling = true;
                            }
                        }
                    }

                    // If there is a hole in the ceiling here, skip so vines don't float in mid-air
                    if (!hitCeiling) continue;
                    ceilingUndersideY = lowestCeilingHitY;
                }

                // Pick weighted random object
                GameObject source = PickWeightedItem(validItems);
                GameObject inst = SpawnInstance(source, container.transform);
                inst.name = $"{source.name}_Ceil_{placedCount + 1:D2}";

                // Apply random Y rotation & scale
                float rotY = snapRotation90 ? (Random.Range(0, 4) * 90f) : Random.Range(0f, 360f);
                float scaleMult = Random.Range(minScale, maxScale);

                inst.transform.position = new Vector3(rx, ceilingUndersideY, rz);
                inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                inst.transform.localScale = source.transform.localScale * scaleMult;

                // Snap the TOP surface of the object (bounds.max.y) flush against the ceiling underside
                Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds b = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++)
                    {
                        b.Encapsulate(renderers[r].bounds);
                    }

                    float deltaY = (ceilingUndersideY + ceilingEmbedOffset) - b.max.y;
                    inst.transform.position += new Vector3(0f, deltaY, 0f);
                }

                if (setTwoSidedShadows)
                {
                    foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        mr.shadowCastingMode = ShadowCastingMode.TwoSided;
                    }
                }

                placedXZ.Add(candidateXZ);
                placedCount++;
            }

            Selection.activeGameObject = container;
            Debug.Log($"[CeilingScatterTool] 천장에 총 {placedCount}개의 오브젝트를 랜덤 배치했습니다.");
        }
        finally
        {
            // Clean up temporary colliders
            for (int i = 0; i < tempColliders.Count; i++)
            {
                if (tempColliders[i] != null)
                {
                    DestroyImmediate(tempColliders[i]);
                }
            }
        }
    }

    private GameObject PickWeightedItem(List<ScatterItem> list)
    {
        float totalWeight = 0f;
        for (int i = 0; i < list.Count; i++) totalWeight += list[i].weight;

        float roll = Random.Range(0f, totalWeight);
        float accum = 0f;
        for (int i = 0; i < list.Count; i++)
        {
            accum += list[i].weight;
            if (roll <= accum) return list[i].prefabOrSceneObject;
        }
        return list[list.Count - 1].prefabOrSceneObject;
    }

    private GameObject SpawnInstance(GameObject source, Transform parent)
    {
        GameObject inst = null;
        if (PrefabUtility.IsPartOfPrefabAsset(source))
        {
            inst = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        }
        if (inst == null)
        {
            inst = Instantiate(source, parent);
        }
        return inst;
    }
}
