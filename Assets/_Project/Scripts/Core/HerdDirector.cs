using UnityEngine;

// Sürünün ortak değerleri:
//  - ortak sürü hızı: arena aşamasıyla basamak basamak, aşama içinde de yavaşça artar (oyuncu hızı buna bağlı),
//  - sürü merkezi ve ortalama uzaklık. Her top kendisi hesaplamasın diye
//    fizik adımında bir kez burada hesaplanır (n² yerine n).
[DefaultExecutionOrder(-50)] // toplardan önce çalışsın
public class HerdDirector : MonoBehaviour
{
    public static HerdDirector Instance { get; private set; }

    [Header("Sürü hızı (aşama değerleri GameProgress'te)")]
    public float startSpeed = 7f;
    public float driftPerSecond = 0.006f;  // zamanla küçük ek artış
    public float maxDrift = 1f;
    public float maxHerdSpeed = 13.5f;
    public float speedChangeRate = 0.5f;   // aşama değişince hız bu kadar/sn yaklaşır

    [Header("Oyuncu hızı (sürüden yavaş, yakalanabilelim)")]
    [Range(0.5f, 1f)] public float playerSpeedRatio = 0.95f;
    public float playerMaxSpeed = 14f;

    public Transform Target { get; set; } // oyuncu (Spawner atar)
    public Vector3 Centroid { get; private set; }
    public float AverageDistance { get; private set; }
    public float Elapsed => Time.time - startTime;

    public float HerdSpeed { get; private set; }
    public float PlayerSpeed => Mathf.Min(HerdSpeed * playerSpeedRatio, playerMaxSpeed);
    public float SpeedScale => HerdSpeed / startSpeed; // 1 = oyun başı

    private float startTime;

    void OnEnable()
    {
        Instance = this;
        startTime = Time.time;
        HerdSpeed = startSpeed;
    }

    void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    // Kovalamaca atlanırsa (kısa tur, F8) sürü ve oyuncu hızı tam turun sonundaki gibi olsun: boss değişmesin
    public void SkipAhead(float stageSpeed)
    {
        if (driftPerSecond > 0f) startTime = Time.time - maxDrift / driftPerSecond;
        HerdSpeed = Mathf.Min(stageSpeed + maxDrift, maxHerdSpeed);
    }

    void FixedUpdate()
    {
        float stage = GameProgress.Instance != null ? GameProgress.Instance.Current.herdSpeed : startSpeed;
        float goal = Mathf.Min(stage + Mathf.Min(driftPerSecond * Elapsed, maxDrift), maxHerdSpeed);
        HerdSpeed = Mathf.MoveTowards(HerdSpeed, goal, speedChangeRate * Time.fixedDeltaTime);

        var balls = Momentum.Active;
        if (balls.Count == 0) return;

        Vector3 sum = Vector3.zero;
        float distance = 0f;

        for (int i = 0; i < balls.Count; i++)
        {
            Vector3 p = balls[i].rb.position;
            sum += p;

            if (Target != null)
            {
                Vector3 to = Target.position - p;
                to.y = 0f;
                distance += to.magnitude;
            }
        }

        Centroid = sum / balls.Count;
        AverageDistance = distance / balls.Count;
    }
}
