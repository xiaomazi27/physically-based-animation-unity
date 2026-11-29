using UnityEngine;

/// <summary>
/// 绳索模拟 —— 完全对照课程《柔体模拟(绳索)》的 RopeSimulation 类
/// 物理模型：N 个质点(mass)，相邻质点之间用弹簧(Spring)连接
///   弹力:  F = -k * (r - restLength) * dir
///   阻尼:  F = -c * (v1 - v2)
/// 每帧流程: init()(力清零) -> solve()(算力) -> simulate(dt)(欧拉积分)
/// 作者: 对照 Erkin Tunca 的 nehe.gamedev.net 教程(课程原工程 Physics2.h)
/// </summary>
public class RopeSimulation : MonoBehaviour
{
    [Header("绳索参数(与课程构造函数一一对应)")]
    [Tooltip("质点数 numOfMasses")] public int numOfMasses = 80;
    [Tooltip("每个质点质量 m (kg)")] public float mass = 0.05f;
    [Tooltip("弹性系数 springConstant")] public float springConstant = 500f;
    [Tooltip("弹簧松弛长度 springLength (m)")] public float springLength = 0.05f;
    [Tooltip("弹簧阻尼系数 springFrictionConstant")] public float springDamping = 0.2f;
    [Tooltip("重力加速度")] public Vector3 gravity = new Vector3(0, -9.81f, 0);
    [Tooltip("空气阻力系数 airFrictionConstant")] public float airFriction = 0.02f;
    [Tooltip("地面反作用系数 groundRepulsionConstant")] public float groundRepulsion = 20f;
    [Tooltip("地面摩擦系数 groundFrictionConstant")] public float groundFriction = 0.2f;
    [Tooltip("地面缓冲系数 groundAbsorptionConstant")] public float groundAbsorption = 2f;
    [Tooltip("地面高度 groundHeight")] public float groundHeight = 0f;
    [Tooltip("【推荐】把场景里的地面 Plane 拖到这里，脚本会自动用它的 Y 位置作为地面高度")] public Transform groundTransform;

    [Header("数值稳定")]
    [Tooltip("每帧物理子步数。Unity 默认 dt=0.02s，拆成 N 步后每步 dt/N，避免弹簧爆炸")]
    public int substeps = 10;
    [Tooltip("质点最大速度限制(防止数值爆炸飞出去)")] public float maxSpeed = 20f;

    [Header("场景")]
    [Tooltip("绳索固定点(锚点)。留空则自动生成")] public Transform anchorPoint;
    [Tooltip("绳索初始水平展开长度 = numOfMasses * springLength")] public bool startHorizontal = true;
    [Tooltip("绳索节点可视化的直径(相对世界单位)")] public float nodeRadius = 0.03f;
    [Tooltip("拖拽: 鼠标左键拖拽最近的节点")] public bool mouseDrag = true;
    [Tooltip("拖拽选中的最大距离")] public float dragPickRadius = 1f;

    [Header("渲染")]
    public Material lineMaterial;
    public Color lineColor = new Color(0.8f, 0.5f, 0.2f, 1f);

    // ---- 内部数据结构 ----
    class Mass
    {
        public float m;
        public Vector3 pos;
        public Vector3 vel;
        public Vector3 force;       // 每帧 init() 清零
        public bool pinned;         // 固定点(质量为 0 的特例)
    }

    class Spring
    {
        public Mass a, b;
        public float k, rest, c;
        public Spring(Mass a, Mass b, float k, float rest, float c)
        { this.a = a; this.b = b; this.k = k; this.rest = rest; this.c = c; }
    }

    Mass[] masses;
    Spring[] springs;

    LineRenderer lineRenderer;
    GameObject[] nodeSpheres;   // 用小球可视化每个质点
    int draggedIndex = -1;

    void Awake()
    {
        // --- 创建锚点 ---
        if (anchorPoint == null)
        {
            var go = new GameObject("RopeAnchor");
            go.transform.position = new Vector3(0f, 4f, 0f);
            anchorPoint = go.transform;
        }

        // --- 初始化质点(对照课程构造函数中的循环) ---
        masses = new Mass[numOfMasses];
        for (int i = 0; i < numOfMasses; i++)
        {
            masses[i] = new Mass { m = mass };
            if (startHorizontal)
                masses[i].pos = anchorPoint.position + new Vector3(i * springLength, 0, 0);
            else
                masses[i].pos = anchorPoint.position + new Vector3(0, -i * springLength, 0);
        }
        masses[0].pinned = true;    // 第一个质点钉在墙上

        // --- 创建弹簧 ---
        springs = new Spring[numOfMasses - 1];
        for (int i = 0; i < numOfMasses - 1; i++)
            springs[i] = new Spring(masses[i], masses[i + 1], springConstant, springLength, springDamping);

        // --- 可视化 ---
        SetupLineRenderer();
        SetupNodeSpheres();
    }

    void SetupLineRenderer()
    {
        lineRenderer = gameObject.AddComponent<LineRenderer>();
        lineRenderer.positionCount = numOfMasses;
        lineRenderer.startWidth = nodeRadius * 2f;
        lineRenderer.endWidth = nodeRadius * 2f;
        lineRenderer.useWorldSpace = true;
        if (lineMaterial != null)
            lineRenderer.material = lineMaterial;
        else
        {
            // 运行时创建一个 Unlit 材质，无需用户手动准备
            lineRenderer.material = new Material(Shader.Find("Unlit/Color"));
            lineRenderer.material.color = lineColor;
        }

        // 立刻给所有顶点填一个默认位置，避免 "Invalid AABB" 报错
        for (int i = 0; i < numOfMasses; i++)
            lineRenderer.SetPosition(i, masses[i].pos);
    }

    void SetupNodeSpheres()
    {
        nodeSpheres = new GameObject[numOfMasses];
        for (int i = 0; i < numOfMasses; i++)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "Mass_" + i;
            Object.DestroyImmediate(s.GetComponent<Collider>());
            s.transform.localScale = Vector3.one * nodeRadius * 2f;
            nodeSpheres[i] = s;
        }
    }

    // ---------------- 物理三步曲 ----------------
    void InitForces()
    {
        for (int i = 0; i < numOfMasses; i++) masses[i].force = Vector3.zero;
    }

    void SolveForces()
    {
        // 如果拖了地面物体进来，用它的 Y 位置作为地面高度
        float gh = groundTransform != null ? groundTransform.position.y : groundHeight;

        // 1) 弹簧力 (对照 Spring::solve)
        foreach (var sp in springs)
        {
            Vector3 diff = sp.a.pos - sp.b.pos;
            float r = diff.magnitude;
            Vector3 force = Vector3.zero;
            if (r > 1e-6f)
            {
                Vector3 dir = diff / r;
                force += dir * (r - sp.rest) * (-sp.k);   // 弹力 F = -k*(r-rest)*dir
            }
            force += -(sp.a.vel - sp.b.vel) * sp.c;       // 阻尼 F = -c*(v1-v2)
            sp.a.force += force;
            sp.b.force += -force;
        }

        // 2) 每个质点的公共力 (对照 RopeSimulation::solve)
        for (int i = 0; i < numOfMasses; i++)
        {
            var ms = masses[i];
            if (ms.pinned) continue;

            ms.force += gravity * ms.m;                          // 万有引力 F = m*g
            ms.force += -ms.vel * airFriction;                   // 空气阻力

            if (ms.pos.y < gh)                                   // 地面碰撞
            {
                Vector3 v = ms.vel; v.y = 0;
                ms.force += -v * groundFriction;                 // 地面摩擦

                v = ms.vel; v.x = 0; v.z = 0;
                if (v.y < 0)
                    ms.force += -v * groundAbsorption;           // 垂直缓冲

                Vector3 repel = new Vector3(0, groundRepulsion, 0) * (gh - ms.pos.y);
                ms.force += repel;                              // 地面反力
            }
        }
    }

    void Simulate(float dt)
    {
        for (int i = 0; i < numOfMasses; i++)
        {
            var ms = masses[i];
            if (ms.pinned) continue;
            if (i == draggedIndex) continue;   // 被拖拽的质点跳过物理积分，像锚点一样固定

            // 欧拉积分(对照 Mass::simulate)
            ms.vel += (ms.force / ms.m) * dt;
            ms.pos += ms.vel * dt;
        }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime / Mathf.Max(1, substeps);

        // 把子步拆开做，保证弹簧数值稳定
        for (int s = 0; s < substeps; s++)
        {
            InitForces();
            SolveForces();
            Simulate(dt);

            // 固定点同步: masses[0].pos = anchorPoint.position
            masses[0].pos = anchorPoint.position;
            masses[0].vel = Vector3.zero;

            // 限速(兜底，防止数值爆炸)
            for (int i = 1; i < numOfMasses; i++)
            {
                // NaN 保护: 一旦数值变 NaN, 立刻重置到锚点附近, 避免整条绳子废掉
                if (float.IsNaN(masses[i].pos.x) || float.IsNaN(masses[i].vel.x))
                {
                    masses[i].pos = anchorPoint.position + new Vector3(i * springLength, 0, 0);
                    masses[i].vel = Vector3.zero;
                    continue;
                }
                if (masses[i].vel.magnitude > maxSpeed)
                    masses[i].vel = masses[i].vel.normalized * maxSpeed;
            }
        }

        // 拖拽处理
        if (mouseDrag) HandleMouseDrag();
    }

    void Update()
    {
        // 把物理结果同步到可视化对象
        for (int i = 0; i < numOfMasses; i++)
        {
            nodeSpheres[i].transform.position = masses[i].pos;
            lineRenderer.SetPosition(i, masses[i].pos);
        }
    }

    // ---------------- 鼠标拖拽 ----------------
    void HandleMouseDrag()
    {
        if (Input.GetMouseButtonDown(0))
        {
            // 找到离摄像机射线最近的节点
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            float best = dragPickRadius;
            draggedIndex = -1;
            for (int i = 0; i < numOfMasses; i++)
            {
                float d = DistanceToRay(masses[i].pos, ray);
                if (d < best) { best = d; draggedIndex = i; }
            }
        }
        else if (Input.GetMouseButtonUp(0))
        {
            draggedIndex = -1;
        }

        if (draggedIndex >= 0 && draggedIndex != 0)
        {
            // 把节点拖到鼠标所在的水平面(过节点高度)上
            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, masses[draggedIndex].pos);
            if (plane.Raycast(ray, out float dist))
            {
                Vector3 target = ray.GetPoint(dist);
                // 关键修复: 直接把位置设到 target, 速度清零
                // 不再写 vel = delta/fixedDeltaTime (那会瞬间给质点几百 m/s 导致爆炸)
                masses[draggedIndex].pos = target;
                masses[draggedIndex].vel = Vector3.zero;
            }
        }
    }

    static float DistanceToRay(Vector3 p, Ray ray)
    {
        Vector3 proj = Vector3.Project(p - ray.origin, ray.direction);
        return Vector3.Distance(p, ray.origin + proj);
    }
}
