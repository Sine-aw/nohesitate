using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Creates the Cave-Ruin Volumetric God Ray, Blue Sky SpotLight, Floating Dust Motes,
/// and Warm Lava Bounce Lights in your existing scene.
/// Menu: Tools > Cave Light Effect Builder
/// </summary>
public class CaveLightEffectBuilder : EditorWindow
{
    // Light & God Ray Parameters
    private Color skyLightColor = new Color(0.45f, 0.72f, 1.0f, 1.0f);
    private float spotIntensity = 6.5f;
    private float spotAngle = 55f;
    private float beamLength = 4.2f;
    private float topRadius = 0.45f;
    private float bottomRadius = 1.05f;
    private Vector3 beamTiltEuler = new Vector3(14f, -15f, 8f);
    private float rayOpacity = 0.22f;

    // Extras
    private bool includeDustMotes = true;
    private bool includeLavaBounceLights = true;
    private Color lavaLightColor = new Color(1.0f, 0.44f, 0.10f, 1.0f);
    private float lavaLightIntensity = 2.6f;

    private const string ROOT_NAME = "Cave_SkyLight_Effect";

    [MenuItem("Tools/Cave Light Effect Builder")]
    public static void ShowWindow()
    {
        var win = GetWindow<CaveLightEffectBuilder>("Cave Light Effect");
        win.minSize = new Vector2(360, 470);
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("천장 틈새 푸른 빛줄기 (God Ray) 생성기", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "현재 씬 뷰(Scene View)가 바라보는 위치에 [푸른 Spot Light + 3겹 반투명 빛줄기 + 부유 먼지 파티클 + 하단 용암 반사광]을 한 번에 생성합니다.",
            MessageType.Info);

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("1. 상단 푸른 채광 & 빛줄기 설정", EditorStyles.boldLabel);
        skyLightColor = EditorGUILayout.ColorField("빛 색상 (Sky Blue)", skyLightColor);
        spotIntensity = EditorGUILayout.Slider("Spot Light 밝기", spotIntensity, 1f, 20f);
        spotAngle = EditorGUILayout.Slider("Spot Light 퍼짐 각도", spotAngle, 20f, 95f);
        beamLength = EditorGUILayout.Slider("빛줄기 길이 (m)", beamLength, 1.5f, 12f);
        topRadius = EditorGUILayout.Slider("위쪽 구멍 반경 (m)", topRadius, 0.15f, 2.5f);
        bottomRadius = EditorGUILayout.Slider("아래쪽 퍼짐 반경 (m)", bottomRadius, 0.3f, 4.5f);
        rayOpacity = EditorGUILayout.Slider("빛줄기 진하기 (Opacity)", rayOpacity, 0.05f, 0.65f);
        beamTiltEuler = EditorGUILayout.Vector3Field("빛 기울기 각도 (Rotation)", beamTiltEuler);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("2. 공기감 & 용암 색 대비 옵션", EditorStyles.boldLabel);
        includeDustMotes = EditorGUILayout.ToggleLeft("빛줄기 속 떠다니는 먼지 파티클 추가", includeDustMotes);
        includeLavaBounceLights = EditorGUILayout.ToggleLeft("하단 용암 주황색 반사광(Point Light) 추가", includeLavaBounceLights);
        if (includeLavaBounceLights)
        {
            EditorGUI.indentLevel++;
            lavaLightColor = EditorGUILayout.ColorField("용암 빛 색상", lavaLightColor);
            lavaLightIntensity = EditorGUILayout.Slider("용암 빛 밝기", lavaLightIntensity, 0.5f, 8f);
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(14);
        GUI.backgroundColor = new Color(0.42f, 0.74f, 1.0f);
        if (GUILayout.Button("Create Light Effect at Scene View", GUILayout.Height(38)))
        {
            CreateLightEffect();
        }

        GUI.backgroundColor = new Color(0.85f, 0.85f, 0.65f);
        if (GUILayout.Button("선택한 천장/벽 오브젝트 그림자 양면(Two Sided) 적용", GUILayout.Height(28)))
        {
            ApplyTwoSidedShadowsToSelection();
        }
        GUI.backgroundColor = Color.white;
    }

    private void CreateLightEffect()
    {
        // Spawn at current SceneView pivot (or selected object position)
        Vector3 spawnPos = Vector3.zero;
        if (Selection.activeTransform != null)
        {
            spawnPos = Selection.activeTransform.position;
        }
        else if (SceneView.lastActiveSceneView != null)
        {
            spawnPos = SceneView.lastActiveSceneView.pivot;
        }

        GameObject root = new GameObject(ROOT_NAME);
        Undo.RegisterCreatedObjectUndo(root, "Create Cave Light Effect");
        root.transform.position = spawnPos;
        root.transform.rotation = Quaternion.Euler(beamTiltEuler);

        // 1. Directional Spot Light pouring downward through ceiling gap
        GameObject spotGo = new GameObject("Blue_Sky_SpotLight");
        spotGo.transform.SetParent(root.transform, false);
        spotGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        spotGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        Light spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = skyLightColor;
        spot.intensity = spotIntensity;
        spot.range = beamLength * 1.65f;
        spot.spotAngle = spotAngle;
        spot.shadows = LightShadows.Soft;
        spot.shadowBias = 0.02f;

        // 2. Multi-layered God Ray Shafts (Outer soft cone + 2 inner streaks)
        Material rayMat = CreateAdditiveRayMaterial();

        CreateRayShaftMesh(root.transform, "GodRay_OuterBeam", rayMat,
            Vector3.zero, Quaternion.identity,
            topRadius, bottomRadius, beamLength, rayOpacity * 0.75f);

        CreateRayShaftMesh(root.transform, "GodRay_InnerStreak_A", rayMat,
            new Vector3(-topRadius * 0.28f, 0f, topRadius * 0.15f), Quaternion.Euler(1.5f, 0f, -1.2f),
            topRadius * 0.48f, bottomRadius * 0.55f, beamLength * 0.96f, rayOpacity * 1.15f);

        CreateRayShaftMesh(root.transform, "GodRay_InnerStreak_B", rayMat,
            new Vector3(topRadius * 0.30f, 0f, -topRadius * 0.18f), Quaternion.Euler(-1.2f, 0f, 1.8f),
            topRadius * 0.42f, bottomRadius * 0.48f, beamLength * 0.92f, rayOpacity);

        // 3. Floating Dust Motes inside the light beam
        if (includeDustMotes)
        {
            CreateDustParticleSystem(root.transform);
        }

        // 4. Warm Lava Bounce Lights near bottom of the beam
        if (includeLavaBounceLights)
        {
            CreateLavaBounceLight(root.transform, "Lava_WarmBounce_1", new Vector3(-0.8f, -beamLength * 0.78f, 0.6f));
            CreateLavaBounceLight(root.transform, "Lava_WarmBounce_2", new Vector3(0.9f, -beamLength * 0.78f, -0.7f));
        }

        Selection.activeGameObject = root;
        Debug.Log("[CaveLightEffectBuilder] 푸른 빛줄기 효과가 생성되었습니다. 위치와 회전값을 천장 구멍에 맞춰 조절하세요.");
    }

    private void CreateRayShaftMesh(Transform parent, string name, Material mat,
        Vector3 localPos, Quaternion localRot, float rTop, float rBot, float length, float alpha)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        int segments = 28;
        Mesh mesh = new Mesh { name = name + "_Mesh" };
        Vector3[] verts = new Vector3[(segments + 1) * 2];
        Color[] colors = new Color[verts.Length];
        int[] tris = new int[segments * 6];

        Color cTop = new Color(skyLightColor.r, skyLightColor.g, skyLightColor.b, alpha);
        Color cBot = new Color(skyLightColor.r, skyLightColor.g, skyLightColor.b, 0f);

        for (int i = 0; i <= segments; i++)
        {
            float ang = ((float)i / segments) * Mathf.PI * 2f;
            float cos = Mathf.Cos(ang);
            float sin = Mathf.Sin(ang);

            // Subtle angular intensity variation so the beam looks like natural light streaks
            float streakMod = 0.75f + 0.25f * Mathf.Sin(ang * 3f + 0.8f);

            verts[i * 2] = new Vector3(cos * rTop, 0f, sin * rTop);
            verts[i * 2 + 1] = new Vector3(cos * rBot, -length, sin * rBot);

            colors[i * 2] = new Color(cTop.r, cTop.g, cTop.b, cTop.a * streakMod);
            colors[i * 2 + 1] = cBot;

            if (i < segments)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t] = b;
                tris[t + 1] = b + 1;
                tris[t + 2] = b + 2;

                tris[t + 3] = b + 2;
                tris[t + 4] = b + 1;
                tris[t + 5] = b + 3;
            }
        }

        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mf.sharedMesh = mesh;
    }

    private void CreateDustParticleSystem(Transform parent)
    {
        GameObject psGo = new GameObject("LightBeam_DustMotes");
        psGo.transform.SetParent(parent, false);
        psGo.transform.localPosition = new Vector3(0f, -beamLength * 0.45f, 0f);

        ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 6f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
        main.startColor = new Color(
            Mathf.Lerp(skyLightColor.r, 1f, 0.45f),
            Mathf.Lerp(skyLightColor.g, 1f, 0.45f),
            1f,
            0.55f);
        main.maxParticles = 140;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 22f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;
        shape.angle = 14f;
        shape.radius = topRadius * 0.9f;
        shape.length = beamLength * 0.85f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = grad;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.06f;
        noise.frequency = 0.4f;

        var renderer = psGo.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = CreateParticleMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void CreateLavaBounceLight(Transform parent, string name, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        Light pt = go.AddComponent<Light>();
        pt.type = LightType.Point;
        pt.color = lavaLightColor;
        pt.intensity = lavaLightIntensity;
        pt.range = 4.5f;
        pt.shadows = LightShadows.None;
    }

    private Material CreateAdditiveRayMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Additive");

        Material mat = new Material(shader) { name = "CaveGodRay_Additive_Mat" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);   // Double-sided
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        return mat;
    }

    private Material CreateParticleMaterial()
    {
        Material mat = CreateAdditiveRayMaterial();
        mat.name = "CaveDustMote_Mat";

        // Procedural soft circular glow texture so dust motes never look like squares
        int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half);
                float a = Mathf.Pow(1f - d, 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        mat.mainTexture = tex;
        return mat;
    }

    private void ApplyTwoSidedShadowsToSelection()
    {
        int count = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            foreach (MeshRenderer mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                Undo.RecordObject(mr, "Set Two Sided Shadows");
                mr.shadowCastingMode = ShadowCastingMode.TwoSided;
                count++;
            }
        }
        Debug.Log($"[CaveLightEffectBuilder] 선택한 오브젝트 하위 {count}개 메쉬의 그림자를 Two Sided로 변경했습니다.");
    }
}
