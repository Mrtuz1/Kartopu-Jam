using UnityEngine;

// Sürünün ortak değerleri:
//  - zamanla artan ortak sürü hızı (oyuncu hızı da buna bağlı),
//  - sürü merkezi ve ortalama uzaklık. Her top kendisi hesaplamasın diye
//    fizik adımında bir kez burada hesaplanır (n² yerine n).
[DefaultExecutionOrder(-50)] // toplardan önce çalışsın
public class HerdDirector : MonoBehaviour
{
    public static HerdDirector Instance { get; private set; }

    [Header("Sürü hızı (zamanla artar)")]
    public float startSpeed = 12f;

    public float speedPerSecond = 0.035f; // 3 dakikada yaklaşık +6
    public float maxHerdSpeed = 13f;

    [Header("Oyuncu hızı (sürüden yavaş, yakalanabilelim)")]
    [Range(0.5f, 1f)] public float playerSpeedRatio = 0.8f;
    public float playerMaxSpeed = 10f;

    public Transform Target { get; set; } // oyuncu (Spawner atar)
    public Vector3 Centroid { get; private set; }
    public float AverageDistance { get; private set; }
    public float Elapsed => Time.time - startTime;

    public float HerdSpeed => Mathf.Min(startSpeed + speedPerSecond * Elapsed + bonusSpeed, maxHerdSpeed);
    public float PlayerSpeed => Mathf.Min(HerdSpeed * playerSpeedRatio, playerMaxSpeed);

    private float startTime;
    private float bonusSpeed;

    // Skor / birleşme kodu hızı ekstra artırmak isterse
    public void AddSpeedBonus(float amount) { bonusSpeed += amount; }

    void OnEnable()
    {
        Instance = this;
        startTime = Time.time;
        bonusSpeed = 0f;
    }

    void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    void FixedUpdate()
    {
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
