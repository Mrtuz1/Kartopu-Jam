using UnityEngine;
using UnityEngine.Pool;

// Oyuncuyu spawn'lar, sonra kartoplarını yönetir:
//  - başlangıçta oyuncunun arkasında birkaç top,
//  - top sayısı aşamanın hedefinin altına düştükçe aralıklarla yenisi (ne kadar azsa o kadar sık),
//  - her çığdan sonra kısa bir dalga,
//  - yalnız sürünün arkasından gelirler (oyuncunun koştuğu yöne asla doğmazlar), catch-up ile yetişirler,
//  - toplar Destroy edilmez, havuzdan alınıp geri verilir (object pooling).
// Bu objenin konumu = oyuncunun doğacağı yer.
public class Spawner : MonoBehaviour
{
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private Momentum snowballPrefab; // Momentum scripti olan kartopu prefabı
    [SerializeField] private Collider floor;          // zemin: yüksekliği

    [Header("Başlangıç")]
    [SerializeField] private int count = 12;            // oyun başında doğan top sayısı
    [SerializeField] private int perRow = 6;            // başlangıçta bir sıradaki top sayısı
    [SerializeField] private float distanceBehind = 8f; // oyuncunun kaç birim arkası
    [SerializeField] private float spread = 1.6f;       // toplar arası boşluk (yan ve sıra arası)

    [Header("Dalga")]
    [SerializeField] private float maxInterval = 1.5f;  // eksik azken iki doğma arası
    [SerializeField] private float minInterval = 0.3f;  // eksik çokken iki doğma arası
    [SerializeField] private int ballsPerSpawn = 3;     // her doğmada kaç top gelsin
    [SerializeField] private int waveBalls = 2;         // çığdan sonra hedefe eklenen top
    [SerializeField] private float waveDuration = 14f;
    [SerializeField] private int bossTarget = 3;        // final sırasında sahnede kalan küçük top
    [SerializeField] private int maxBalls = 150;        // sahnedeki mutlak üst sınır; havuz bu kadar hazırlanır

    [Header("Doğma yeri")]
    [SerializeField] private float minSpawnDistance = 14f; // oyuncuya en yakın (küçük arenada kendiliğinden kısalır)

    public bool Paused { get; set; }

    private Transform player;
    private Rigidbody playerBody;
    private Vector3 heading = Vector3.forward; // oyuncunun son koştuğu yön
    private ObjectPool<Momentum> pool;
    private Camera cam;
    private float groundY;
    private float ballRadius = 0.5f;
    private float spawnTimer;
    private float recycleTimer;
    private float waveUntil = -1f;

    void Start()
    {
        if (playerPrefab == null || snowballPrefab == null || floor == null)
        {
            Debug.LogError("Spawner: playerPrefab, snowballPrefab ve floor alanlarını Inspector'dan doldur.", this);
            enabled = false;
            return;
        }

        cam = Camera.main;
        groundY = floor.bounds.max.y;

        CreatePool();
        SpawnPlayer();
        SpawnStartingSnowballs();
        // Çığ uyarısı ve kayma bitince dalga gelsin
        GameProgress.Instance.StepChanged += step => waveUntil = Time.time + 5.5f + waveDuration;
    }

    void CreatePool()
    {
        Transform holder = new GameObject("Snowballs").transform; // hiyerarşi dağılmasın

        pool = new ObjectPool<Momentum>(
            createFunc: () =>
            {
                Momentum ball = Instantiate(snowballPrefab, holder);
                ball.release = b => pool.Release(b);
                return ball;
            },
            actionOnGet: null, // konum verildikten sonra Spawn içinde açılır
            actionOnRelease: ball => ball.gameObject.SetActive(false),
            actionOnDestroy: ball => Destroy(ball.gameObject),
            defaultCapacity: maxBalls);

        // Oyun içinde takılma olmasın diye topları baştan yarat
        var temp = new Momentum[maxBalls];
        for (int i = 0; i < maxBalls; i++) temp[i] = pool.Get();

        Physics.SyncTransforms();
        Collider col = temp[0].GetComponent<Collider>();
        if (col != null) ballRadius = col.bounds.extents.y;

        for (int i = 0; i < maxBalls; i++) pool.Release(temp[i]);
    }

    void SpawnPlayer()
    {
        GameObject p = Instantiate(playerPrefab, transform.position, transform.rotation);
        Collider col = p.GetComponent<Collider>();
        Physics.SyncTransforms();

        // Collider'ın alt kenarı zemine değsin
        if (col != null)
        {
            Vector3 pos = p.transform.position;
            pos.y = groundY + (pos.y - col.bounds.min.y);
            p.transform.position = pos;
        }
        player = p.transform;
        playerBody = p.GetComponent<Rigidbody>();
        heading = Flat(player.forward).normalized;
        HerdDirector.Instance.Target = player;

        // Kamera oyuncuyu takip etsin
        CamFollow follow = FindFirstObjectByType<CamFollow>();
        if (follow != null) follow.SetPlayer(p);
    }

    void SpawnStartingSnowballs()
    {
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(player.right, Vector3.up).normalized;
        Vector3 back = player.position - forward * distanceBehind;

        int rowSize = Mathf.Max(1, perRow);
        for (int i = 0; i < count; i++)
        {
            // Sıralar halinde diz: her sıra oyuncunun sağ-soluna ortalanır, sonraki sıra daha geride
            int row = i / rowSize;
            int inRow = Mathf.Min(rowSize, count - row * rowSize);
            float offset = (i % rowSize - (inRow - 1) / 2f) * spread;
            Vector3 pos = back + right * offset - forward * (row * spread);
            pos.y = groundY + ballRadius;
            Spawn(pos);
        }
    }

    Momentum Spawn(Vector3 position)
    {
        Momentum ball = pool.Get();
        ball.transform.position = position;
        ball.gameObject.SetActive(true);
        ball.ResetState(position, player);
        return ball;
    }

    // Boss'un saçtığı küçük toplar
    public void SpawnDebris(Vector3 center, int amount)
    {
        for (int i = 0; i < amount && Momentum.Active.Count < maxBalls; i++)
        {
            float angle = 360f / amount * i + Random.Range(-30f, 30f);
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 p = Arena.Instance.Clamp(center + dir * 3f, ballRadius + 0.2f);
            p.y = groundY + 2f;
            Momentum ball = Spawn(p);
            ball.Stun(1.2f); // saçılınca hemen saldırmasın
            ball.rb.linearVelocity = dir * 5f + Vector3.up * 5f;
        }
    }

    void Update()
    {
        if (player == null || pool == null) return; // pool: oyun açıkken yeniden derlenirse boşalır
        if (Paused || GameProgress.Frozen) return;

        // Yumuşatılmış koşu yönü: vuruşta geri savrulmak yönü bir anda ters çevirmesin
        Vector3 v = Flat(playerBody.linearVelocity);
        if (v.sqrMagnitude > 9f)
            heading = Vector3.Slerp(heading, v.normalized, 1f - Mathf.Exp(-4f * Time.deltaTime));

        SpawnWave();

        recycleTimer += Time.deltaTime;
        if (recycleTimer >= 1f)
        {
            recycleTimer = 0f;
            RecycleStragglers();
        }
    }

    void SpawnWave()
    {
        GameProgress progress = GameProgress.Instance;
        bool boss = progress.State == GameProgress.Phase.Boss;
        bool wave = !boss && Time.time < waveUntil && Time.time > waveUntil - waveDuration;

        int target = boss ? bossTarget : progress.BallTarget + (wave ? waveBalls + progress.WaveBonus : 0);
        target = Mathf.Min(target, maxBalls);
        int alive = Momentum.Active.Count;

        if (alive >= target)
        {
            spawnTimer = 0f;
            return;
        }

        // Ne kadar az top kaldıysa o kadar sık doğar; dalgada en sık aralık ve iki kat top
        float missing = 1f - alive / (float)target;
        float interval = wave ? minInterval : Mathf.Lerp(maxInterval, minInterval, missing);
        if (boss) interval = 3f;

        spawnTimer += Time.deltaTime;
        if (spawnTimer < interval) return;

        int batch = Mathf.Min(wave ? ballsPerSpawn * 2 : ballsPerSpawn, target - alive);
        int spawned = 0;
        for (int i = 0; i < batch; i++)
        {
            if (!TryFindSpawnPoint(out Vector3 pos)) break;
            Momentum ball = Spawn(pos);
            // Sıfırdan kalkmasın: sürü hızıyla gelsin, gerisini catch-up halleder
            ball.rb.linearVelocity = Flat(player.position - pos).normalized * HerdDirector.Instance.HerdSpeed;
            Physics.SyncTransforms(); // sıradaki top aynı noktaya doğmasın
            spawned++;
        }

        spawnTimer = spawned > 0 ? 0f : interval - 0.2f; // yer yoksa kısa süre sonra tekrar dene
    }

    // Sürünün arkasında bir nokta: önce oyuncudan sürüye bakınca ötesi, orada yer yoksa oyuncunun
    // geride bıraktığı taraf. Koştuğu yöne asla doğmaz; uygun yer yoksa biraz bekler.
    bool TryFindSpawnPoint(out Vector3 point)
    {
        Arena arena = Arena.Instance;
        float margin = ballRadius + 0.3f;
        float near = Mathf.Clamp(arena.Half * 0.65f, 10f, minSpawnDistance);

        Vector3 toHerd = Flat(HerdDirector.Instance.Centroid - player.position);
        bool hasHerd = Momentum.Active.Count > 0 && toHerd.sqrMagnitude > 4f;

        for (int pass = 0; pass < 2; pass++)
        {
            if (pass == 0 && !hasHerd) continue;
            Vector3 back = pass == 0 ? toHerd.normalized : -heading;

            for (int attempt = 0; attempt < 24; attempt++)
            {
                bool strict = attempt < 12; // önce dar açı ve ekran dışı
                float cone = strict ? 30f : 65f;
                Vector3 dir = Quaternion.Euler(0f, Random.Range(-cone, cone), 0f) * back;
                if (Vector3.Dot(dir, heading) > 0f) continue; // önde

                float edge = DistanceToEdge(dir, margin);
                if (edge < near) continue;

                float from = pass == 0 ? Mathf.Max(near, Mathf.Min(toHerd.magnitude + 4f, edge)) : near;
                Vector3 p = player.position + dir * Random.Range(from, Mathf.Min(edge, from + 8f));
                p.y = groundY + ballRadius;

                bool visible = IsOnScreen(p);
                if ((strict && visible) || !arena.Contains(p, margin) || !IsClear(p)) continue;

                if (visible)
                {
                    // Görünen yerde birden belirmesin: kar püskürterek yukarıdan insin
                    SnowFX.Burst(p + Vector3.up * 2f, 8);
                    p += Vector3.up * 3f;
                }
                point = p;
                return true;
            }
        }

        point = default;
        return false;
    }

    // Oyuncudan bu yönde dağa kadar olan mesafe
    float DistanceToEdge(Vector3 dir, float margin)
    {
        Arena arena = Arena.Instance;
        float half = arena.Half - margin;
        Vector3 rel = player.position - arena.Center;
        float distance = float.MaxValue;
        if (Mathf.Abs(dir.x) > 0.001f) distance = Mathf.Min(distance, ((dir.x > 0f ? half : -half) - rel.x) / dir.x);
        if (Mathf.Abs(dir.z) > 0.001f) distance = Mathf.Min(distance, ((dir.z > 0f ? half : -half) - rel.z) / dir.z);
        return distance;
    }

    bool IsClear(Vector3 p)
    {
        // Havadan inen top da sayılsın: üst üste doğmasınlar
        return !Physics.CheckCapsule(p + Vector3.up * 0.05f, p + Vector3.up * 3f, ballRadius, ~0, QueryTriggerInteraction.Ignore);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    bool IsOnScreen(Vector3 position)
    {
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(position);
        return v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    // Arenadan taşan ya da haritadan düşen toplar havuza döner, dalga sistemi yenisini doğurur
    void RecycleStragglers()
    {
        for (int i = Momentum.Active.Count - 1; i >= 0; i--)
        {
            Momentum ball = Momentum.Active[i];
            Vector3 p = ball.transform.position;
            bool fell = p.y < groundY - 5f;
            bool outside = !Arena.Instance.Contains(p, -1.5f);
            if (!fell && !outside) continue;

            if (ball.Tier <= 2) ball.Despawn();
            else
            {
                // Büyük top ilerleme demek: silme, içeri al
                Vector3 back = Arena.Instance.Clamp(p, 2f);
                back.y = groundY + 2f;
                ball.rb.position = back;
                ball.rb.linearVelocity = Vector3.zero;
            }
        }
    }
}
