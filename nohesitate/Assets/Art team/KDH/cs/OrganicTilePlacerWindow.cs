#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public class OrganicTilePlacerWindow : EditorWindow
{
    enum BuildMode
    {
        FloorGrid,        // 새 바닥 그리드 생성 (가로 X × 세로 Z)
        WallGrid,         // 새 벽면 그리드 생성 (가로 길이 × 층 높이)
        PillarRow,        // 새 기둥 열 생성 (일정 간격 배치 + 수직 다단 적층)
        ReplaceSelected   // 씬에서 선택한 기존 오브젝트들을 군집 패턴으로 교체
    }

    BuildMode mode = BuildMode.FloorGrid;

    // 4가지 변형 에셋 슬롯
    GameObject normalTile;        // 1. 기본 (Normal) *
    GameObject crackedTile;       // 2. 부서짐/금간 (Cracked)
    GameObject mossyTile;         // 3. 이끼 낀 (Mossy)
    GameObject crackedMossyTile;  // 4. 부서짐 + 이끼 (Cracked + Mossy)

    // 바닥 / 벽 크기 설정
    int countX = 12;              // 가로 칸 수
    int countZ = 12;              // 세로(또는 벽 높이) 칸 수

    // 기둥 전용 배치 설정
    int pillarCount = 5;              // 배치할 기둥 개수
    float pillarSpacing = 4.0f;       // 기둥 중심 간 간격 (m)
    int stackCount = 2;               // 수직 적층 단 수 (높이 쌓기)
    bool randomPillarRotate90 = true; // 기둥 단별 90° 랜덤 회전 (균열/이끼 반복 방지)
    bool autoSyncToSelectedWall = true; // 선택한 벽의 위치·길이·높이에 자동 맞춤
    float wallSurfaceOffset = 0f;     // 벽 중심에서 앞/뒤로 이동 (실내 쪽으로 돌출 조절)

    // 공통 기준 위치 및 방향
    Vector3 startOrigin = Vector3.zero;
    float directionYaw = 0f;      // 배치 방향 (0, 90, 180, -90)

    // 자연스러운 혼합 & 뭉침(군집화) 설정
    [Range(0f, 1f)] float mossRatio = 0.35f;        // 전체 이끼 비율
    [Range(0f, 1f)] float crackRatio = 0.25f;       // 전체 파손 비율
    [Range(1.5f, 15f)] float clumpSize = 5.0f;      // 뭉침(군집) 덩어리 크기
    [Range(0f, 0.5f)] float edgeScatter = 0.18f;    // 군집 경계면 섞임 정도

    int seed = 100;

    // 방금 생성한 오브젝트 추적
    GameObject lastGenerated;
    BuildMode lastGeneratedMode;

    const string FloorBaseName = "Generated_Organic_Floor";
    const string WallBaseName = "Generated_Organic_Wall";
    const string PillarBaseName = "Generated_Organic_Pillars";

    [MenuItem("Tools/Organic Tile Placer")]
    public static void ShowWindow()
    {
        GetWindow<OrganicTilePlacerWindow>("Organic Tile Placer");
    }

    void OnSelectionChange()
    {
        Repaint();
    }

    void OnGUI()
    {
        GUILayout.Label("자연스러운 이끼·파손 군집 배치 도구", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        mode = (BuildMode)EditorGUILayout.EnumPopup("작업 모드", mode);

        EditorGUILayout.Space(6);
        GUILayout.Label("1. 변형 에셋 등록 (타일 또는 기둥 4종)", EditorStyles.boldLabel);

        normalTile = (GameObject)EditorGUILayout.ObjectField("기본 (Normal) *", normalTile, typeof(GameObject), true);
        crackedTile = (GameObject)EditorGUILayout.ObjectField("부서짐 / 금간 (Cracked)", crackedTile, typeof(GameObject), true);
        mossyTile = (GameObject)EditorGUILayout.ObjectField("이끼 낀 (Mossy)", mossyTile, typeof(GameObject), true);
        crackedMossyTile = (GameObject)EditorGUILayout.ObjectField("부서짐 + 이끼", crackedMossyTile, typeof(GameObject), true);

        EditorGUILayout.Space(8);
        GUILayout.Label("2. 비율 및 뭉침(군집) 설정", EditorStyles.boldLabel);

        mossRatio = EditorGUILayout.Slider("이끼 비율", mossRatio, 0f, 1f);
        crackRatio = EditorGUILayout.Slider("파손(금간) 비율", crackRatio, 0f, 1f);
        clumpSize = EditorGUILayout.Slider("뭉침 덩어리 크기 (클수록 넓게 군집)", clumpSize, 1.5f, 15f);
        edgeScatter = EditorGUILayout.Slider("경계면 섞임 정도", edgeScatter, 0f, 0.5f);

        EditorGUILayout.BeginHorizontal();
        seed = EditorGUILayout.IntField("패턴 시드 (Seed)", seed);
        if (GUILayout.Button("다른 모양 뽑기", GUILayout.Width(105)))
        {
            seed = Random.Range(1, 99999);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);

        if (mode == BuildMode.FloorGrid || mode == BuildMode.WallGrid)
        {
            GUILayout.Label("3. 배치 크기 · 위치 · 방향 통일", EditorStyles.boldLabel);
            countX = EditorGUILayout.IntSlider("가로 칸 수", countX, 1, 100);
            countZ = EditorGUILayout.IntSlider(mode == BuildMode.FloorGrid ? "세로 칸 수" : "높이(층) 칸 수", countZ, 1, 100);

            DrawOriginAndDirectionFields();

            EditorGUILayout.Space(10);
            GUI.backgroundColor = new Color(0.42f, 0.85f, 0.55f);
            string createLabel = (mode == BuildMode.FloorGrid)
                ? "새 바닥 추가 생성 (기존 바닥 유지)"
                : "새 벽 추가 생성 (기존 벽 유지)";
            if (GUILayout.Button(createLabel, GUILayout.Height(38)))
            {
                GenerateGrid(overwriteLast: false);
            }
            GUI.backgroundColor = Color.white;

            DrawOverwriteLastButton();
        }
        else if (mode == BuildMode.PillarRow)
        {
            GUILayout.Label("3. 기둥 간격 · 수직 적층 · 벽 맞춤 설정", EditorStyles.boldLabel);

            autoSyncToSelectedWall = EditorGUILayout.Toggle("선택한 벽에 자동 위치 맞춤", autoSyncToSelectedWall);

            bool hasWall = TryResolveSelectedWall(out string wallLabel, out Bounds wallBounds);
            if (autoSyncToSelectedWall)
            {
                if (hasWall)
                {
                    EditorGUILayout.HelpBox(
                        $"대상 벽 감지됨: {wallLabel}\n" +
                        $"크기: 가로 {Mathf.Max(wallBounds.size.x, wallBounds.size.z):F1}m × 높이 {wallBounds.size.y:F1}m",
                        MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "Scene 뷰 또는 Hierarchy에서 기둥을 세울 벽(또는 벽 타일 1개)을 선택해 주세요.",
                        MessageType.Warning);
                }
            }

            pillarCount = EditorGUILayout.IntSlider("기둥 개수", pillarCount, 1, 60);

            if (autoSyncToSelectedWall && hasWall)
            {
                // 선택된 벽 기준으로 간격과 적층 단 수를 실시간 동기화하여 표시
                ApplyWallBoundsToSettings(wallBounds);
                GUI.enabled = false;
                EditorGUILayout.FloatField("자동 계산된 기둥 간격 (m)", pillarSpacing);
                GUI.enabled = true;
                stackCount = EditorGUILayout.IntSlider("수직 쌓기 단 수 (높이)", stackCount, 1, 10);
                wallSurfaceOffset = EditorGUILayout.Slider("벽면 앞/뒤 오프셋 (m)", wallSurfaceOffset, -2.0f, 2.0f);
            }
            else
            {
                pillarSpacing = EditorGUILayout.Slider("기둥 간 간격 (m)", pillarSpacing, 0.5f, 30f);
                stackCount = EditorGUILayout.IntSlider("수직 쌓기 단 수 (높이)", stackCount, 1, 10);
                DrawOriginAndDirectionFields();
            }

            randomPillarRotate90 = EditorGUILayout.Toggle("기둥 단별 90° 랜덤 회전 (무늬 반복 방지)", randomPillarRotate90);

            EditorGUILayout.Space(10);
            GUI.backgroundColor = new Color(0.42f, 0.85f, 0.55f);
            if (GUILayout.Button("새 기둥 열 추가 생성 (기존 기둥 유지)", GUILayout.Height(38)))
            {
                if (autoSyncToSelectedWall && !hasWall)
                {
                    EditorUtility.DisplayDialog(
                        "벽 선택 필요",
                        "Scene 뷰나 Hierarchy에서 기둥을 배치할 벽을 먼저 선택해 주세요.\n(수동 좌표로 배치하려면 '선택한 벽에 자동 위치 맞춤' 체크를 해제하세요.)",
                        "확인");
                }
                else
                {
                    GenerateGrid(overwriteLast: false);
                }
            }
            GUI.backgroundColor = Color.white;

            DrawOverwriteLastButton();
        }
        else
        {
            GUILayout.Label("3. 기존 배치 오브젝트 일괄 변환", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Hierarchy에서 이미 배치된 바닥·벽·기둥들이나 그 부모 오브젝트를 선택한 뒤 아래 버튼을 누르면,\n" +
                "원래 방향과 바닥 아랫면 높이를 그대로 유지한 채 군집 패턴으로 교체합니다.",
                MessageType.Info);

            EditorGUILayout.Space(8);
            GUI.backgroundColor = new Color(1f, 0.82f, 0.35f);
            if (GUILayout.Button("선택한 기존 오브젝트들을 군집 패턴으로 교체", GUILayout.Height(38)))
            {
                ReplaceSelectedTiles();
            }
            GUI.backgroundColor = Color.white;
        }
    }

    void DrawOriginAndDirectionFields()
    {
        EditorGUILayout.BeginHorizontal();
        startOrigin = EditorGUILayout.Vector3Field("시작 기준 좌표", startOrigin);
        if (Selection.activeTransform != null && !EditorUtility.IsPersistent(Selection.activeGameObject) &&
            GUILayout.Button("선택 위치", GUILayout.Width(72)))
        {
            startOrigin = Selection.activeTransform.position;
        }
        EditorGUILayout.EndHorizontal();

        directionYaw = EditorGUILayout.Slider("배치 방향 (Y각도)", directionYaw, -180f, 180f);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("빠른 방향:", GUILayout.Width(65));
        if (GUILayout.Button("0°")) directionYaw = 0f;
        if (GUILayout.Button("90°")) directionYaw = 90f;
        if (GUILayout.Button("180°")) directionYaw = 180f;
        if (GUILayout.Button("-90°")) directionYaw = -90f;
        EditorGUILayout.EndHorizontal();
    }

    void DrawOverwriteLastButton()
    {
        if (lastGenerated != null && lastGeneratedMode == mode)
        {
            EditorGUILayout.Space(4);
            GUI.backgroundColor = new Color(0.45f, 0.75f, 1.0f);
            if (GUILayout.Button($"방금 만든 '{lastGenerated.name}'만 다른 모양으로 다시 뽑기", GUILayout.Height(30)))
            {
                seed = Random.Range(1, 99999);
                GenerateGrid(overwriteLast: true);
            }
            GUI.backgroundColor = Color.white;
        }
    }

    // Scene 뷰에서 벽 타일 1개만 클릭해도 부모 벽 컨테이너 전체를 찾아내고, 여러 타일 선택 시 합산 바운드를 반환
    bool TryResolveSelectedWall(out string wallLabel, out Bounds wallBounds)
    {
        wallLabel = "";
        wallBounds = default;

        var selected = Selection.gameObjects;
        if (selected == null || selected.Length == 0) return false;

        var validSceneObjs = new List<GameObject>();
        foreach (var go in selected)
        {
            if (go == null || EditorUtility.IsPersistent(go)) continue;
            if (go.name.StartsWith(PillarBaseName) || go.name.StartsWith(FloorBaseName)) continue;
            if (lastGenerated != null && (go == lastGenerated || go.transform.IsChildOf(lastGenerated.transform))) continue;
            validSceneObjs.Add(go);
        }

        if (validSceneObjs.Count == 0) return false;

        // 1개를 선택한 경우: 자식 타일이라면 상위 벽 컨테이너로 자동 승격
        if (validSceneObjs.Count == 1)
        {
            GameObject target = validSceneObjs[0];
            Transform parent = target.transform.parent;

            if (parent != null && target.GetComponent<MeshRenderer>() != null)
            {
                string pLower = parent.name.ToLowerInvariant();
                bool isNamedWall = parent.name.StartsWith(WallBaseName) || pLower.Contains("wall") || parent.name.Contains("벽");

                if (isNamedWall)
                {
                    target = parent.gameObject;
                }
                else if (parent.childCount >= 3 && TryGetCombinedBounds(parent.gameObject, out Bounds pb))
                {
                    float maxH = Mathf.Max(pb.size.x, pb.size.z);
                    float minH = Mathf.Min(pb.size.x, pb.size.z);
                    // 평면적인 벽 형태(한쪽 두께가 얇고 높이가 있음)일 때만 부모 전체를 벽으로 인식
                    if (maxH > 0.5f && minH < maxH * 0.35f && pb.size.y > 0.5f)
                    {
                        target = parent.gameObject;
                    }
                }
            }

            if (!TryGetCombinedBounds(target, out wallBounds)) return false;
            wallLabel = target.name;
            return true;
        }

        // 여러 타일을 직접 드래그 선택했을 때 전체 영역 합산
        bool hasAny = false;
        foreach (var go in validSceneObjs)
        {
            if (!TryGetCombinedBounds(go, out Bounds b)) continue;
            if (!hasAny)
            {
                wallBounds = b;
                hasAny = true;
            }
            else
            {
                wallBounds.Encapsulate(b);
            }
        }

        if (!hasAny) return false;
        wallLabel = $"{validSceneObjs.Count}개 선택된 벽 타일 묶음";
        return true;
    }

    void ApplyWallBoundsToSettings(Bounds wb)
    {
        float pillarRadius = 0.5f;
        float pillarHeight = 0f;
        if (normalTile != null && TryGetCombinedBounds(normalTile, out Bounds pb))
        {
            pillarRadius = Mathf.Max(pb.extents.x, pb.extents.z);
            pillarHeight = pb.size.y;
        }

        if (wb.size.x >= wb.size.z)
        {
            directionYaw = 0f;
            float span = Mathf.Max(0f, wb.size.x - pillarRadius * 2f);
            float startX = (pillarCount > 1) ? (wb.min.x + pillarRadius) : wb.center.x;
            startOrigin = new Vector3(startX, wb.min.y, wb.center.z + wallSurfaceOffset);
            pillarSpacing = (pillarCount > 1) ? Mathf.Max(0.1f, span / (pillarCount - 1)) : 0f;
        }
        else
        {
            directionYaw = -90f;
            float span = Mathf.Max(0f, wb.size.z - pillarRadius * 2f);
            float startZ = (pillarCount > 1) ? (wb.min.z + pillarRadius) : wb.center.z;
            startOrigin = new Vector3(wb.center.x + wallSurfaceOffset, wb.min.y, startZ);
            pillarSpacing = (pillarCount > 1) ? Mathf.Max(0.1f, span / (pillarCount - 1)) : 0f;
        }

        if (pillarHeight > 0.1f && !overwriteStackManual)
        {
            // 사용자가 단 수를 직접 바꿀 수 있도록 현재 값이 기본값일 때만 자동 추천
        }
    }

    bool overwriteStackManual = false;

    void GenerateGrid(bool overwriteLast)
    {
        if (normalTile == null)
        {
            EditorUtility.DisplayDialog("알림", "'기본 (Normal)' 슬롯에 원본 오브젝트를 넣어주세요.", "확인");
            return;
        }

        if (mode == BuildMode.PillarRow && autoSyncToSelectedWall && !overwriteLast)
        {
            if (TryResolveSelectedWall(out _, out Bounds wb))
            {
                ApplyWallBoundsToSettings(wb);
            }
        }

        Quaternion unifiedRot = Quaternion.Euler(0f, directionYaw, 0f);
        if (!TryGetRotatedBounds(normalTile, unifiedRot, out Bounds refBounds))
        {
            EditorUtility.DisplayDialog("알림", "등록된 오브젝트에 메시 렌더러가 없습니다.", "확인");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate Organic Modular Assets");

        string targetName;
        Vector3 spawnOrigin = startOrigin;
        Transform targetParent = null;
        int siblingIndex = -1;

        if (overwriteLast && lastGenerated != null)
        {
            targetName = lastGenerated.name;
            spawnOrigin = lastGenerated.transform.position;
            targetParent = lastGenerated.transform.parent;
            siblingIndex = lastGenerated.transform.GetSiblingIndex();
            Undo.DestroyObjectImmediate(lastGenerated);
        }
        else
        {
            string baseName = (mode == BuildMode.FloorGrid) ? FloorBaseName
                            : (mode == BuildMode.WallGrid) ? WallBaseName
                            : PillarBaseName;
            targetName = GetUniqueContainerName(baseName);
        }

        GameObject container = new GameObject(targetName);
        if (targetParent != null) container.transform.SetParent(targetParent, false);
        container.transform.position = spawnOrigin;
        if (siblingIndex >= 0) container.transform.SetSiblingIndex(siblingIndex);
        Undo.RegisterCreatedObjectUndo(container, "Create Organic Container");

        float stepX = Mathf.Max(0.1f, refBounds.size.x);
        float stepY = Mathf.Max(0.1f, refBounds.size.y);
        float stepZ = Mathf.Max(0.1f, refBounds.size.z);

        Vector3 lineRight = unifiedRot * Vector3.right;

        Random.InitState(seed);
        float mossOffsetX = Random.Range(0f, 1000f);
        float mossOffsetZ = Random.Range(0f, 1000f);
        float crackOffsetX = Random.Range(0f, 1000f);
        float crackOffsetZ = Random.Range(0f, 1000f);

        int totalCreated = 0;

        if (mode == BuildMode.PillarRow)
        {
            float spacingInUnits = Mathf.Max(0.5f, pillarSpacing / stepX);

            for (int ix = 0; ix < pillarCount; ix++)
            {
                Vector3 columnBasePos = spawnOrigin + lineRight * (ix * pillarSpacing);

                for (int iy = 0; iy < stackCount; iy++)
                {
                    Vector3 targetBottomCenter = columnBasePos + Vector3.up * (iy * stepY);

                    GameObject chosen = PickVariant(
                        ix * spacingInUnits,
                        iy,
                        mossOffsetX, mossOffsetZ,
                        crackOffsetX, crackOffsetZ);

                    Quaternion segRot = randomPillarRotate90
                        ? Quaternion.Euler(0f, directionYaw + Random.Range(0, 4) * 90f, 0f)
                        : unifiedRot;

                    SpawnBottomAlignedTile(
                        chosen,
                        targetBottomCenter,
                        segRot,
                        normalTile.transform.localScale,
                        container.transform,
                        $"Pillar_{ix + 1:D2}_Floor_{iy + 1}");
                    totalCreated++;
                }
            }
        }
        else
        {
            for (int ix = 0; ix < countX; ix++)
            {
                for (int iz = 0; iz < countZ; iz++)
                {
                    Vector3 targetBottomCenter;

                    if (mode == BuildMode.FloorGrid)
                    {
                        targetBottomCenter = spawnOrigin + new Vector3(
                            (ix + 0.5f) * stepX,
                            0f,
                            (iz + 0.5f) * stepZ
                        );
                    }
                    else
                    {
                        targetBottomCenter = spawnOrigin
                            + lineRight * ((ix + 0.5f) * stepX)
                            + Vector3.up * (iz * stepY);
                    }

                    GameObject chosen = PickVariant(
                        ix, iz,
                        mossOffsetX, mossOffsetZ,
                        crackOffsetX, crackOffsetZ);

                    SpawnBottomAlignedTile(
                        chosen,
                        targetBottomCenter,
                        unifiedRot,
                        normalTile.transform.localScale,
                        container.transform,
                        $"Tile_{ix}_{iz}");
                    totalCreated++;
                }
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        lastGenerated = container;
        lastGeneratedMode = mode;
        Selection.activeGameObject = container;

        Debug.Log($"[Organic Tile Placer] '{targetName}' (총 {totalCreated}개 오브젝트) 생성 완료.");
    }

    static string GetUniqueContainerName(string baseName)
    {
        int idx = 1;
        while (true)
        {
            string candidate = $"{baseName}_{idx:D2}";
            if (GameObject.Find(candidate) == null)
                return candidate;
            idx++;
        }
    }

    void ReplaceSelectedTiles()
    {
        if (normalTile == null)
        {
            EditorUtility.DisplayDialog("알림", "'기본 (Normal)' 슬롯에 원본 오브젝트를 넣어주세요.", "확인");
            return;
        }

        if (Selection.gameObjects.Length == 0)
        {
            EditorUtility.DisplayDialog("알림", "Hierarchy에서 교체할 기존 오브젝트(또는 부모 오브젝트)를 선택해주세요.", "확인");
            return;
        }

        var targets = new List<GameObject>();
        var visited = new HashSet<GameObject>();

        foreach (var go in Selection.gameObjects)
        {
            if (go.GetComponent<MeshRenderer>() == null && go.transform.childCount > 0)
            {
                for (int i = 0; i < go.transform.childCount; i++)
                {
                    GameObject child = go.transform.GetChild(i).gameObject;
                    if (child.activeInHierarchy && visited.Add(child))
                        targets.Add(child);
                }
            }
            else if (visited.Add(go))
            {
                targets.Add(go);
            }
        }

        if (targets.Count == 0) return;

        TryGetCombinedBounds(normalTile, out Bounds refBounds);
        float tileSize = Mathf.Max(0.2f, Mathf.Max(refBounds.size.x, refBounds.size.z));

        Random.InitState(seed);
        float mossOffsetX = Random.Range(0f, 1000f);
        float mossOffsetZ = Random.Range(0f, 1000f);
        float crackOffsetX = Random.Range(0f, 1000f);
        float crackOffsetZ = Random.Range(0f, 1000f);

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Replace With Organic Assets");

        for (int i = 0; i < targets.Count; i++)
        {
            GameObject oldGo = targets[i];
            if (!TryGetCombinedBounds(oldGo, out Bounds oldBounds)) continue;

            float nx = oldBounds.center.x / tileSize;
            float nz = (oldBounds.center.z + oldBounds.center.y) / tileSize;

            GameObject chosen = PickVariant(
                nx, nz,
                mossOffsetX, mossOffsetZ,
                crackOffsetX, crackOffsetZ);

            Vector3 targetBottomCenter = new Vector3(oldBounds.center.x, oldBounds.min.y, oldBounds.center.z);

            GameObject replacement = SpawnBottomAlignedTile(
                chosen,
                targetBottomCenter,
                oldGo.transform.rotation,
                oldGo.transform.localScale,
                oldGo.transform.parent,
                chosen.name + "_" + i);

            replacement.transform.SetSiblingIndex(oldGo.transform.GetSiblingIndex());
            Undo.RegisterCreatedObjectUndo(replacement, "Replace Asset");
            Undo.DestroyObjectImmediate(oldGo);
        }

        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log($"[Organic Tile Placer] 선택한 {targets.Count}개의 오브젝트가 단차 없이 교체되었습니다.");
    }

    GameObject PickVariant(
        float gridX, float gridZ,
        float mossOffX, float mossOffZ,
        float crackOffX, float crackOffZ)
    {
        float freq = 1f / Mathf.Max(1f, clumpSize);

        float mNoise = Mathf.PerlinNoise(gridX * freq + mossOffX, gridZ * freq + mossOffZ);
        float cNoise = Mathf.PerlinNoise(gridX * freq + crackOffX, gridZ * freq + crackOffZ);

        mNoise += Random.Range(-edgeScatter, edgeScatter);
        cNoise += Random.Range(-edgeScatter, edgeScatter);

        bool hasMoss = (mossRatio > 0.001f) && (mNoise >= (1f - mossRatio));
        bool hasCrack = (crackRatio > 0.001f) && (cNoise >= (1f - crackRatio));

        if (hasMoss && hasCrack)
        {
            if (crackedMossyTile != null) return crackedMossyTile;
            if (mossyTile != null && crackedTile != null)
                return (mNoise - (1f - mossRatio)) >= (cNoise - (1f - crackRatio)) ? mossyTile : crackedTile;
            if (mossyTile != null) return mossyTile;
            if (crackedTile != null) return crackedTile;
            return normalTile;
        }

        if (hasMoss && mossyTile != null) return mossyTile;
        if (hasCrack && crackedTile != null) return crackedTile;
        return normalTile;
    }

    static GameObject SpawnBottomAlignedTile(
        GameObject source, Vector3 targetBottomCenter, Quaternion targetRot,
        Vector3 targetScale, Transform parent, string objName)
    {
        GameObject instance;
        if (PrefabUtility.IsPartOfPrefabAsset(source))
            instance = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        else
            instance = Instantiate(source, parent);

        instance.SetActive(true);
        instance.name = objName;
        instance.transform.rotation = targetRot;
        instance.transform.localScale = targetScale;
        instance.transform.position = targetBottomCenter;

        if (TryGetCombinedBounds(instance, out Bounds instBounds))
        {
            Vector3 currentBottomCenter = new Vector3(
                instBounds.center.x,
                instBounds.min.y,
                instBounds.center.z
            );
            instance.transform.position += (targetBottomCenter - currentBottomCenter);
        }

        return instance;
    }

    static bool TryGetRotatedBounds(GameObject go, Quaternion rot, out Bounds bounds)
    {
        if (PrefabUtility.IsPartOfPrefabAsset(go))
        {
            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(go);
            temp.transform.rotation = rot;
            bool ok = TryGetCombinedBounds(temp, out bounds);
            DestroyImmediate(temp);
            return ok;
        }

        Quaternion origRot = go.transform.rotation;
        go.transform.rotation = rot;
        bool result = TryGetCombinedBounds(go, out bounds);
        go.transform.rotation = origRot;
        return result;
    }

    static bool TryGetCombinedBounds(GameObject go, out Bounds combined)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            combined = new Bounds(go.transform.position, Vector3.one);
            return false;
        }

        combined = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            combined.Encapsulate(renderers[i].bounds);
        }
        return true;
    }
}
#endif