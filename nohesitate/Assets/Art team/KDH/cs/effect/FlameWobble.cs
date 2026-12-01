using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class FlameWobble : MonoBehaviour
{
    public enum Axis { X, Y, Z }

    [Header("모델 방향")]
    [Tooltip("불꽃이 위로 솟는 방향의 메시 축. 아랫부분이 고정되지 않고 옆이 고정되면 바꿔 보세요")]
    public Axis upAxis = Axis.Y;

    [Header("웨이브 타이밍")]
    [Tooltip("초당 물결이 도는 횟수")]
    public float speed = 1.5f;
    [Tooltip("초당 갱신 횟수. 0이면 부드럽게, 8~14면 끊기는 복셀 느낌")]
    public float stepsPerSecond = 12f;

    [Header("웨이브 모양")]
    [Tooltip("끝부분에서 옆으로 흔들리는 최대 크기 (불꽃 폭 기준 비율)")]
    [Range(0f, 0.6f)] public float amplitude = 0.2f;
    [Tooltip("불꽃 높이 안에 들어가는 물결 개수. 클수록 꼬불꼬불해짐")]
    [Range(0.2f, 3f)] public float waveCount = 1.2f;
    [Tooltip("클수록 아랫부분이 단단히 고정되고 끝부분만 흔들림")]
    [Range(0.5f, 4f)] public float basePin = 1.6f;
    [Tooltip("0이면 규칙적, 1이면 흔들림 크기가 불규칙하게 변함")]
    [Range(0f, 1f)] public float randomness = 0.5f;
    [Tooltip("끝부분이 살짝 위아래로 움직이는 정도. 0이면 없음")]
    [Range(0f, 0.2f)] public float tipLift = 0.03f;

    [Header("밝기(투명도) 깜빡임")]
    [Range(0f, 1f)] public float alphaMin = 0.55f;
    [Range(0f, 1f)] public float alphaMax = 0.9f;

    [Header("선택: 포인트 라이트 동기화")]
    [Tooltip("지정하면 불꽃과 같은 타이밍으로 라이트도 깜빡입니다. 이 경우 TorchFlicker 컴포넌트는 꺼 두세요")]
    public Light syncLight;
    public float lightMin = 1.4f;
    public float lightMax = 2.6f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    MeshFilter mf;
    Mesh mesh;
    Vector3[] orig, work;
    float minUp, height, width;
    float seed1, seed2, seed3;

    Renderer rend;
    MaterialPropertyBlock mpb;
    Color baseColor = Color.white;

    void Awake()
    {
        mf = GetComponent<MeshFilter>();
        var src = mf.sharedMesh;
        if (src == null)
        {
            Debug.LogError("FlameWobble: MeshFilter에 메시가 없습니다.", this);
            enabled = false;
            return;
        }
        if (!src.isReadable)
        {
            Debug.LogError("FlameWobble: 메시의 Read/Write가 꺼져 있습니다. " +
                           "Project에서 불꽃 모델을 선택 → Model 탭 → Read/Write 체크 → Apply 하세요.", this);
            enabled = false;
            return;
        }

        // 횃불마다 독립된 메시 복사본을 사용
        mesh = Instantiate(src);
        mesh.name = src.name + " (wave)";
        mesh.MarkDynamic();
        mf.mesh = mesh;

        orig = src.vertices;
        work = new Vector3[orig.Length];

        int a = (int)upAxis;
        Bounds b = src.bounds;
        minUp = b.min[a];
        height = Mathf.Max(0.0001f, b.size[a]);
        width = Mathf.Max(b.size[(a + 1) % 3], b.size[(a + 2) % 3]);

        seed1 = Random.value * 100f;
        seed2 = Random.value * 100f;
        seed3 = Random.value * 6.2831f;

        rend = GetComponent<Renderer>();
        mpb = new MaterialPropertyBlock();
        if (rend != null && rend.sharedMaterial != null && rend.sharedMaterial.HasProperty(BaseColorId))
            baseColor = rend.sharedMaterial.GetColor(BaseColorId);
    }

    void Update()
    {
        // 시간을 일정 간격으로 끊어서 복셀처럼 뚝뚝 변하게 함
        float t = stepsPerSecond > 0f
            ? Mathf.Floor(Time.time * stepsPerSecond) / stepsPerSecond
            : Time.time;
        float time = t * speed;
        float angle = time * 6.2831853f;

        // 흔들림 크기가 시간에 따라 불규칙하게 변함 (평균 1)
        float lean = Mathf.Lerp(1f, Mathf.PerlinNoise(seed1, time * 0.5f) * 2f, randomness);
        float lift = (Mathf.PerlinNoise(seed2, time * 0.7f) - 0.5f) * 2f * tipLift * height;

        int a = (int)upAxis;
        int p1 = (a + 1) % 3;
        int p2 = (a + 2) % 3;
        float amp = amplitude * width * lean;
        float k = waveCount * 6.2831853f;

        for (int i = 0; i < orig.Length; i++)
        {
            Vector3 v = orig[i];
            float h = Mathf.Clamp01((v[a] - minUp) / height);   // 0 = 아랫부분, 1 = 끝
            float w = Mathf.Pow(h, basePin);                    // 아래는 고정, 위로 갈수록 크게 움직임

            // 서로 위상이 다른 두 파동으로 앞뒤/좌우를 흔들어 빙글 도는 느낌을 만듦
            float s1 = Mathf.Sin(angle - h * k + seed3);
            float s2 = Mathf.Sin(angle * 0.77f - h * k * 1.2f + seed3 + 1.5708f);

            v[p1] += s1 * amp * w;
            v[p2] += s2 * amp * w;
            v[a] += lift * w;
            work[i] = v;
        }

        mesh.vertices = work;
        mesh.RecalculateBounds();

        // 밝기(투명도) 깜빡임
        float glow = Mathf.PerlinNoise(seed1 + 30.1f, time * 1.3f);
        if (rend != null)
        {
            rend.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, new Color(baseColor.r, baseColor.g, baseColor.b,
                                                Mathf.Lerp(alphaMin, alphaMax, glow)));
            rend.SetPropertyBlock(mpb);
        }

        if (syncLight != null)
            syncLight.intensity = Mathf.Lerp(lightMin, lightMax, glow);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}