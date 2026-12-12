using System;
using UnityEngine;

// Oyunun akışı: tier (oluşturulan en büyük top), arena aşaması, final ve kazanma.
//  - Birleşmeyle yeni bir tier'a ilk kez ulaşılınca arena bir aşama ilerler (çığ).
//  - Uzun süre yeni tier açılamazsa aşama yine ilerler (en fazla bir adım önden), oyun tıkanmasın.
//  - 7. tier: final (BossFight).
[DefaultExecutionOrder(-100)]
public class GameProgress : MonoBehaviour
{
    [Serializable]
    public class Stage
    {
        public float arenaSize;  // kare arenanın kenarı
        public int ballTarget;   // sahnede olması istenen top sayısı
        public int obstacles;
        public float herdSpeed;
    }

    public enum Phase { Chase, Cinematic, Boss, Won }

    public const int MaxTier = 7;
    // Bir tier'a ulaşmak için topta birleşmiş küçük top sayısı
    private static readonly int[] TierSizes = { 1, 2, 4, 7, 11, 16, 24 };

    public static GameProgress Instance { get; private set; }
    public static int MaxBallSize => TierSizes[MaxTier - 1];
    public static int SizeOfTier(int tier) => TierSizes[Mathf.Clamp(tier, 1, MaxTier) - 1];

    public static int TierOf(int size)
    {
        int tier = 1;
        while (tier < MaxTier && size >= TierSizes[tier]) tier++;
        return tier;
    }

    // Sinematik ve kazanma sırasında oyun donar: girdi, kartopları, hasar
    public static bool Frozen => Instance != null && (Instance.State == Phase.Cinematic || Instance.State == Phase.Won);

    [Header("Aşamalar (1. aşamadan 6. aşamaya)")]
    [SerializeField] private Stage[] stages =
    {
        new Stage { arenaSize = 72f, ballTarget = 20, obstacles = 40, herdSpeed = 7f },
        new Stage { arenaSize = 64f, ballTarget = 26, obstacles = 34, herdSpeed = 8f },
        new Stage { arenaSize = 56f, ballTarget = 26, obstacles = 28, herdSpeed = 9f },
        new Stage { arenaSize = 48f, ballTarget = 22, obstacles = 22, herdSpeed = 10f },
        new Stage { arenaSize = 42f, ballTarget = 20, obstacles = 17, herdSpeed = 11f },
        new Stage { arenaSize = 36f, ballTarget = 18, obstacles = 13, herdSpeed = 12f },
    };
    [Tooltip("Bu kadar saniye yeni tier açılmazsa arena yine daralır.")]
    [SerializeField] private float stallSeconds = 45f;

    public Phase State { get; private set; } = Phase.Chase;
    public int Tier { get; private set; } = 1;
    public int Step { get; private set; } = 1;
    public int StageCount => stages.Length;
    public Stage Current => stages[Mathf.Clamp(Step, 1, stages.Length) - 1];
    public Stage Last => stages[stages.Length - 1];
    public float RunTime { get; private set; } // kazanma ekranındaki süre

    public event Action<int> StepChanged; // yeni aşama: çığ
    public event Action FinalReached;

    private float stallTimer;

    void Awake() { Instance = this; }

    void OnDestroy() { if (Instance == this) Instance = null; }

    // Momentum iki topu birleştirince çağırır
    public void ReportMerge(int size)
    {
        if (State != Phase.Chase) return;
        int tier = TierOf(size);
        if (tier <= Tier) return;

        Tier = tier;
        stallTimer = 0f;

        if (tier >= MaxTier)
        {
            State = Phase.Cinematic;
            FinalReached?.Invoke();
            return;
        }

        Hud.Banner("TIER " + tier + "!", 2f);
        Sfx.Play(Sfx.Id.TierUp);
        Advance(tier);
    }

    void Advance(int step)
    {
        step = Mathf.Min(step, stages.Length);
        if (step <= Step) return;
        Step = step;
        stallTimer = 0f;
        StepChanged?.Invoke(step);
    }

    void Update()
    {
        if (State == Phase.Chase || State == Phase.Boss) RunTime += Time.deltaTime;
        if (State != Phase.Chase) return;

        stallTimer += Time.deltaTime;
        if (stallTimer < stallSeconds) return;
        stallTimer = 0f;
        if (Step <= Tier) Advance(Step + 1);
    }

    public void SetPhase(Phase phase) { State = phase; }

#if UNITY_EDITOR
    // Test kısayolu (F8, bkz. BossFight): kovalamacayı atlayıp finale geç
    public void DebugFinal()
    {
        Step = stages.Length;
        ReportMerge(MaxBallSize);
    }
#endif
}
