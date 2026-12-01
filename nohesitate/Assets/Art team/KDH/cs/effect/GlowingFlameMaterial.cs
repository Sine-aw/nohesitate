#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public static class GlowingFlameMaterial
{
    const string Dir = "Assets/Materials";
    const float Alpha = 0.75f;   // 낮출수록 더 반투명, 높일수록 더 밝고 진함

    [MenuItem("Tools/Apply Glowing Flame Material (Selected)")]
    static void Apply()
    {
        if (Selection.gameObjects.Length == 0)
        {
            Debug.LogWarning("불꽃 오브젝트(또는 TorchFX)를 먼저 선택하세요.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Dir))
            AssetDatabase.CreateFolder("Assets", "Materials");

        int count = 0;
        foreach (var go in Selection.gameObjects)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                bool isParticle = r is ParticleSystemRenderer;
                Texture tex = GetTexture(r.sharedMaterial);

                Material mat = GetOrCreate(tex, isParticle);

                Undo.RecordObject(r, "Apply Glowing Flame Material");
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                EditorUtility.SetDirty(r);
                count++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"가산 블렌딩 불꽃 머티리얼 {count}개 적용 완료");
    }

    static Texture GetTexture(Material src)
    {
        if (src == null) return null;
        if (src.HasProperty("_BaseMap")) return src.GetTexture("_BaseMap");
        return src.mainTexture;
    }

    static Material GetOrCreate(Texture tex, bool isParticle)
    {
        string texName = tex != null ? tex.name : "NoTex";
        string kind = isParticle ? "Particle" : "Mesh";
        string path = $"{Dir}/Flame_Glow_{kind}_{texName}.mat";

        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            string shaderName = isParticle
                ? "Universal Render Pipeline/Particles/Unlit"
                : "Universal Render Pipeline/Unlit";
            Shader sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogError($"{shaderName} 셰이더를 찾을 수 없습니다. URP 프로젝트인지 확인하세요.");
                return null;
            }
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (tex != null && mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", tex);

        SetAdditive(mat, Alpha);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // URP 머티리얼을 Transparent + Additive로 설정
    static void SetAdditive(Material m, float alpha)
    {
        m.SetFloat("_Surface", 1f);   // 0 = Opaque, 1 = Transparent
        m.SetFloat("_Blend", 2f);     // 0 = Alpha, 1 = Premultiply, 2 = Additive, 3 = Multiply
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
    }
}
#endif