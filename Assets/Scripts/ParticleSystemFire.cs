using UnityEngine;

/// <summary>
/// 喷泉粒子系统 —— 对照课程 particleSystem.cpp (Nehe 教程) 第一版参数
/// 物理模型(和课程完全一致):
///   每个粒子: 位置 pos / 速度 vel / 重力 g / 生命值 life / 衰减 fade
///   每步: pos += vel / (slowdown * 300)
///         vel += g
///         life -= fade
///   life<0 时重生
/// 物理在 FixedUpdate 中跑。
/// </summary>
public class ParticleSystemFire : MonoBehaviour
{
    [Header("粒子参数(课程原工程数值)")]
    [Tooltip("最大粒子数 MAX_PARTICLES")] public int maxParticles = 1000;
    [Tooltip("速度衰减因子 slowdown")] public float slowdown = 2f;
    [Tooltip("发射点(脚本所在物体位置)")] public Vector3 emitOffset = Vector3.zero;
    [Tooltip("发射附加速度(课程 xspeed / yspeed)")] public Vector3 emitVelocity = Vector3.zero;
    [Tooltip("每个粒子每步叠加的重力(课程 yg=-0.8)")] public Vector3 gravityPerStep = new Vector3(0, -0.8f, 0);
    [Tooltip("粒子边长")] public float particleSize = 1f;

    [Header("颜色表(对照课程的 12 色彩虹)")]
    public Color[] colorTable = new Color[]
    {
        new Color(1.00f,0.50f,0.50f), new Color(1.00f,0.75f,0.50f),
        new Color(1.00f,1.00f,0.50f), new Color(0.75f,1.00f,0.50f),
        new Color(0.50f,1.00f,0.50f), new Color(0.50f,1.00f,0.75f),
        new Color(0.50f,1.00f,1.00f), new Color(0.50f,0.75f,1.00f),
        new Color(0.50f,0.50f,1.00f), new Color(0.75f,0.50f,1.00f),
        new Color(1.00f,0.50f,1.00f), new Color(1.00f,0.50f,0.75f),
    };
    [Tooltip("空格键切换颜色组(课程 col++)")] public bool spaceCycleColor = true;

    struct Particle
    {
        public bool active;
        public float life, fade;
        public Color color;
        public Vector3 pos;
        public Vector3 vel;
        public Vector3 g;
    }

    Particle[] particles;
    int colorIndex = 0;

    Mesh mesh;
    Vector3[] vertices;
    Color[] colors;
    int[] triangles;

    void Awake()
    {
        particles = new Particle[maxParticles];

        vertices = new Vector3[maxParticles * 4];
        colors = new Color[maxParticles * 4];
        triangles = new int[maxParticles * 6];
        for (int i = 0; i < maxParticles; i++)
        {
            int b = i * 4;
            triangles[b + 0] = b + 0; triangles[b + 1] = b + 1; triangles[b + 2] = b + 2;
            triangles[b + 3] = b + 2; triangles[b + 4] = b + 1; triangles[b + 5] = b + 3;
        }

        mesh = new Mesh { name = "ParticleMesh" };
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = triangles;

        var mf = gameObject.AddComponent<MeshFilter>();
        mf.mesh = mesh;

        var mr = gameObject.AddComponent<MeshRenderer>();
        var mat = new Material(Shader.Find("Particles/Standard Unlit"));
        mr.material = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // 初始化所有粒子(对照课程 init())
        for (int i = 0; i < maxParticles; i++)
        {
            particles[i].active = true;
            particles[i].life = 1f;
            particles[i].fade = Random.value * 0.1f / 10f + 0.003f;
            particles[i].color = colorTable[(i * 12) / maxParticles % 12];
            particles[i].pos = transform.position + emitOffset;
            // 课程: xi=(rand()%50-26)*10, yi=(rand()%50-25)*10, zi=(rand()%50-25)*10
            particles[i].vel = new Vector3(
                Random.Range(-260f, 240f),
                Random.Range(-250f, 250f),
                Random.Range(-250f, 250f));
            particles[i].g = gravityPerStep;
        }
    }

    void FixedUpdate()
    {
        if (spaceCycleColor && Input.GetKeyDown(KeyCode.Space))
        {
            colorIndex = (colorIndex + 1) % 12;
        }

        float step = 1f / (slowdown * 300f);   // 课程: /(slowdown*300)

        for (int i = 0; i < maxParticles; i++)
        {
            var p = particles[i];
            if (!p.active) continue;

            p.pos += p.vel * step;       // 位移
            p.vel += p.g;               // 累加重力
            p.life -= p.fade;           // 生命衰减

            if (p.life < 0f)            // 重生 (课程 if life<0)
            {
                p.life = 1f;
                p.fade = Random.value * 0.1f / 10f + 0.003f;
                p.pos = transform.position + emitOffset;
                // 课程: xi=xspeed+(rand()%60-32), yi=yspeed+(rand()%60-30), zi=(rand()%60-30)
                p.vel = emitVelocity + new Vector3(
                    Random.Range(-32f, 28f),
                    Random.Range(-30f, 30f),
                    Random.Range(-30f, 30f));
                p.color = colorTable[colorIndex];
            }

            particles[i] = p;
        }
    }

    void Update()
    {
        // 渲染: 把粒子数据同步到 mesh 顶点 (Quad 面向摄像机)
        Camera cam = Camera.main;
        for (int i = 0; i < maxParticles; i++)
        {
            var p = particles[i];
            int b = i * 4;

            Vector3 center = p.pos;
            float s = particleSize * 0.5f;

            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            Vector3 up = cam != null ? cam.transform.up : Vector3.up;

            vertices[b + 0] = center - right * s - up * s;
            vertices[b + 1] = center - right * s + up * s;
            vertices[b + 2] = center + right * s - up * s;
            vertices[b + 3] = center + right * s + up * s;

            Color c = p.color; c.a = p.life;
            colors[b + 0] = c; colors[b + 1] = c; colors[b + 2] = c; colors[b + 3] = c;
        }

        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.RecalculateBounds();
    }
}
