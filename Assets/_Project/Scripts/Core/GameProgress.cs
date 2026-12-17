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

    // Zorluk yalnız kovalamacayı değiştirir; boss her zorlukta aynı
    [Header("Zorluk: aşama başına top hedefi (Kolay = yukarıdaki ballTarget)")]
    [SerializeField] private int[] mediumBalls = { 24, 30, 32, 34, 36, 38 };
    [SerializeField] private int[] hardBalls = { 28, 36, 40, 44, 48, 52 };
    [SerializeField] private int[] waveBonus = { 0, 2, 6 }; // çığ dalgasına eklenen top: Kolay, Orta, Zor

    // Kolay'da top sayısı kısılmaz (kartopu etkisi kalsın); toplar yavaşlar, vuruş hafifler
    [Header("Kolay: yalnız kovalamacada")]
    [SerializeField, Range(0.5f, 1f)] private float easyBallSpeed = 0.85f;  // kartopu hız sınırı çarpanı
    [SerializeField, Range(0.1f, 1f)] private float easyDamage = 0.65f;     // vuruşta hız kaybı çarpanı
    [SerializeField, Range(1f, 3f)] private float easyRecovery = 1.5f;      // toparlanma hızı çarpanı

    // Sunum hızlı geçsin diye Kolay kısa turdur. Toplar aynı davranır; yalnız seviye eşikleri küçük.
    [Header("Kolay kısa tur: boss'a çabuk ulaşılsın")]
    [Tooltip("Her seviye için en büyük topta gereken kartopu sayısı; sonuncusu boss'u getirir.")]
    [SerializeField] private int[] easyBallsPerLevel = { 1, 2, 3, 4, 5, 6, 8 };

    private bool shortRun; // Update'te tazelenir (zorluk menüde seçilir)
    public int LevelCount => shortRun ? easyBallsPerLevel.Length : MaxTier;
    public int SizeOfLevel(int level) => shortRun ? easyBallsPerLevel[Mathf.Clamp(level, 1, LevelCount) - 1] : SizeOfTier(level);

    int LevelOf(int size)
    {
        int level = 1;
        while (level < LevelCount && size >= SizeOfLevel(level + 1)) level++;
        return level;
    }

    private static readonly string[] DifficultyNames = { "EASY", "MEDIUM", "HARD" };
    private const string DifficultyKey = "zorluk";

    // 0 = Kolay, 1 = Orta, 2 = Zor (menüde seçilir, saklanır)
    public static int Difficulty
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, 0), 0, DifficultyNames.Length - 1); }
        set { PlayerPrefs.SetInt(DifficultyKey, value); PlayerPrefs.Save(); }
    }

    public static string DifficultyName => DifficultyNames[Difficulty];

    // Bu aşamada sahnede olması istenen top sayısı (zorluğa göre)
    public int BallTarget
    {
        get
        {
            int i = Mathf.Clamp(Step, 1, stages.Length) - 1;
            int[] list = Difficulty == 1 ? mediumBalls : Difficulty == 2 ? hardBalls : null;
            return list != null && i < list.Length ? list[i] : Current.ballTarget;
        }
    }

    public int WaveBonus => waveBonus[Difficulty];

    private bool easyChase; // Update'te tazelenir: her top her fizik adımında PlayerPrefs okumasın
    public float BallSpeedScale => easyChase ? easyBallSpeed : 1f;
    public float DamageScale => easyChase ? easyDamage : 1f;
    public float RecoveryScale => easyChase ? easyRecovery : 1f;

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
        shortRun = Difficulty == 0;
        int tier = LevelOf(size);
        if (tier <= Tier) return;

        Tier = tier;
        stallTimer = 0f;

        if (tier >= LevelCount)
        {
            // Kısa turda da boss aynı olsun: arena aşaması ve sürü (dolayısıyla oyuncu) hızı tam turdaki gibi
            Step = stages.Length;
            if (shortRun && HerdDirector.Instance != null) HerdDirector.Instance.SkipAhead(Last.herdSpeed);
            State = Phase.Cinematic;
            FinalReached?.Invoke();
            return;
        }

        Hud.Banner("LEVEL " + tier + "!", 2f);
        if (!Advance(tier)) Sfx.Play(Sfx.Id.TierUp); // çığ geliyorsa bildirim sesi onun güm'üdür
    }

    // false: arena zaten bu aşamada, çığ gelmiyor
    bool Advance(int step)
    {
        step = Mathf.Min(step, stages.Length);
        if (step <= Step) return false;
        Step = step;
        stallTimer = 0f;
        StepChanged?.Invoke(step);
        return true;
    }

    void Update()
    {
        shortRun = Difficulty == 0;
        easyChase = State == Phase.Chase && shortRun;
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
