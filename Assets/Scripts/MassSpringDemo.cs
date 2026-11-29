using UnityEngine;

/// <summary>
/// 物理公式模拟演示 —— 对照课程 Physics1.h
/// 包含三个演示:
///   A. ConstantVelocity     匀速直线运动
///   B. MotionUnderGravitation 抛体运动(重力下)
///   C. MassConnectedWithSpring 质点+弹簧(简谐运动)
/// 物理流程与课程 Mass::simulate 完全一致:
///   vel += (force/m) * dt
///   pos += vel * dt
/// 按数字键 1/2/3 在三种模式间切换
/// </summary>
public class MassSpringDemo : MonoBehaviour
{
    public enum DemoMode { ConstantVelocity, Projectile, Spring }

    [Header("通用")]
    public DemoMode mode = DemoMode.Spring;
    public GameObject massSpherePrefab;     // 留空则自动生成一个球体
    public float sphereSize = 0.4f;

    [Header("B. 抛体运动")]
    public Vector3 projectileStart = new Vector3(-10, 0, 0);
    public Vector3 projectileVelocity = new Vector3(10, 15, 0);
    public Vector3 gravity = new Vector3(0, -9.81f, 0);

    [Header("C. 弹簧连接")]
    public Vector3 springConnection = new Vector3(0, -5, 0);
    public float springConstant = 10f;

    // 状态
    float m = 1f;
    Vector3 pos;
    Vector3 vel;
    Vector3 force;

    GameObject sphere;
    LineRenderer trail;

    void Start()
    {
        if (massSpherePrefab != null)
            sphere = Instantiate(massSpherePrefab);
        else
        {
            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.localScale = Vector3.one * sphereSize;
        }

        // 拖尾渲染
        trail = gameObject.AddComponent<LineRenderer>();
        trail.positionCount = 200;
        trail.startWidth = 0.05f;
        trail.endWidth = 0.05f;
        trail.useWorldSpace = true;
        trail.material = new Material(Shader.Find("Unlit/Color"));
        trail.material.color = Color.yellow;

        ResetDemo();
    }

    void ResetDemo()
    {
        switch (mode)
        {
            case DemoMode.ConstantVelocity:
                pos = Vector3.zero;
                vel = new Vector3(1, 0, 0);
                break;
            case DemoMode.Projectile:
                pos = projectileStart;
                vel = projectileVelocity;
                break;
            case DemoMode.Spring:
                pos = springConnection + new Vector3(10, 0, 0);
                vel = Vector3.zero;
                break;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) { mode = DemoMode.ConstantVelocity; ResetDemo(); }
        if (Input.GetKeyDown(KeyCode.Alpha2)) { mode = DemoMode.Projectile; ResetDemo(); }
        if (Input.GetKeyDown(KeyCode.Alpha3)) { mode = DemoMode.Spring; ResetDemo(); }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // Step 1: init() 力清零
        force = Vector3.zero;

        // Step 2: solve() 算力
        switch (mode)
        {
            case DemoMode.ConstantVelocity:
                // 不受力
                break;
            case DemoMode.Projectile:
                force += gravity * m;                       // F = m*g
                break;
            case DemoMode.Spring:
                Vector3 springVec = pos - springConnection;
                force += -springVec * springConstant;       // F = -k*x
                force += gravity * m;                        // 顺便叠加重力
                break;
        }

        // Step 3: simulate(dt) 欧拉积分
        vel += (force / m) * dt;
        pos += vel * dt;

        // 同步到显示
        sphere.transform.position = pos;

        // 简单拖尾: 把历史位置写入 LineRenderer
        ShiftTrail(pos);
    }

    Vector3[] trailBuf = new Vector3[200];
    int trailCount = 0;
    void ShiftTrail(Vector3 p)
    {
        if (trailCount < 200)
            trailBuf[trailCount++] = p;
        else
        {
            for (int i = 0; i < 199; i++) trailBuf[i] = trailBuf[i + 1];
            trailBuf[199] = p;
        }
        for (int i = 0; i < 200; i++)
            trail.SetPosition(i, trailBuf[i]);
    }

    void OnDrawGizmos()
    {
        if (mode == DemoMode.Spring && Application.isPlaying == false)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(springConnection, 0.2f);
            Gizmos.DrawLine(springConnection, springConnection + new Vector3(10, 0, 0));
        }
    }
}
