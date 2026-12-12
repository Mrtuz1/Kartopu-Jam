using UnityEngine;
using UnityEngine.Pool;

// Oyuncuyu spawn'lar, sonra kartoplarını yönetir:
//  - başlangıçta oyuncunun arkasında birkaç top,
//  - top sayısı hedefin altına düştükçe aralıklarla yenisi (ne kadar azsa o kadar sık),
//  - arada bir kreşendo: hedef birden yükselir, toplar peş peşe gelir; her seferinde daha büyük,
//  - toplar Destroy edilmez, havuzdan alınıp geri verilir (object pooling).
// Bu objenin konumu = oyuncunun doğacağı yer.
public class Spawner : MonoBehaviour
{
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private Momentum snowballPrefab; // Momentum scripti olan kartopu prefabı
    [SerializeField] private Collider floor;          // zemin: doğma alanı ve yüksekliği

    [Header("Başlangıç")]
    [SerializeField] private int count = 12;            // oyun başında doğan top sayısı
    [SerializeField] private int perRow = 6;            // başlangıçta bir sıradaki top sayısı
    [SerializeField] private float distanceBehind = 8f; // oyuncunun kaç birim arkası
    [SerializeField] private float spread = 1.6f;       // toplar arası boşluk (yan ve sıra arası)

    [Header("Dalga")]
    [SerializeField] private int startTarget = 20;      // başta sahnede olmasını istediğimiz top sayısı
    [SerializeField] private int maxTarget = 100;       // kreşendo dışındaki hedefin tavanı
    [SerializeField] private float secondsPerExtraBall = 4f; // hedef sayı bu kadar saniyede bir artar
    [SerializeField] private float maxInterval = 1.5f;  // eksik azken iki doğma arası
    [SerializeField] private float minInterval = 0.3f;  // eksik çokken iki doğma arası
    [SerializeField] private int ballsPerSpawn = 3;     // her doğmada kaç top gelsin

    [Header("Kreşendo")]
    [Min(1f)] [SerializeField] private float crescendoEvery = 60f; // bu kadar saniyede bir başlar
    [SerializeField] private float crescendoDuration = 15f;
    [SerializeField] private int crescendoBalls = 20;   // hedefe eklenen top; her seferinde bir kat daha (20, 40, 60...)
    [SerializeField] private int maxBalls = 150;        // sahnedeki mutlak üst sınır; havuz bu kadar hazırlanır

    [Header("Doğma yeri (her zaman ekran dışı)")]
    [SerializeField] private float minSpawnDistance = 16f;
    [SerializeField] private float maxSpawnDistance = 45f;
    [SerializeField] private float despawnDistance = 60f; // çok geride kalan top havuza döner

    private Transform player;
    private ObjectPool<Momentum> pool;
    private Camera cam;
    private float groundY;
    private float ballRadius = 0.5f;
    private float spawnTimer;
    private float recycleTimer;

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

    void Spawn(Vector3 position)
    {
        Momentum ball = pool.Get();
        ball.transform.position = position;
        ball.gameObject.SetActive(true);
        ball.ResetState(position, player);
    }

    void Update()
    {
        if (player == null || pool == null) return; // pool: oyun açıkken yeniden derlenirse boşalır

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
        float elapsed = HerdDirector.Instance.Elapsed;
        int target = Mathf.Min(startTarget + (int)(elapsed / secondsPerExtraBall), maxTarget);

        int wave = (int)(elapsed / crescendoEvery); // kaçıncı kreşendo (0 = henüz yok)
        bool crescendo = wave > 0 && elapsed - wave * crescendoEvery < crescendoDuration;
        if (crescendo) target = Mathf.Min(target + wave * crescendoBalls, maxBalls);

        int alive = Momentum.Active.Count;

        if (alive >= target)
        {
            spawnTimer = 0f;
            return;
        }

        // Ne kadar az top kaldıysa o kadar sık doğar; kreşendoda en sık aralık ve iki kat top
        float missing = 1f - alive / (float)target;
        float interval = crescendo ? minInterval : Mathf.Lerp(maxInterval, minInterval, missing);

        spawnTimer += Time.deltaTime;
        if (spawnTimer < interval) return;

        int batch = Mathf.Min(crescendo ? ballsPerSpawn * 2 : ballsPerSpawn, target - alive);
        int spawned = 0;
        for (int i = 0; i < batch; i++)
        {
            if (!TryFindSpawnPoint(out Vector3 pos)) break;
            Spawn(pos);
            Physics.SyncTransforms(); // sıradaki top aynı noktaya doğmasın
            spawned++;
        }

        spawnTimer = spawned > 0 ? 0f : interval - 0.2f; // yer yoksa kısa süre sonra tekrar dene
    }

    // Ekran dışında, engelsiz, mümkünse sürünün olduğu tarafta bir nokta
    bool TryFindSpawnPoint(out Vector3 point)
    {
        Bounds map = floor.bounds;
        float margin = ballRadius + 1f;

        float baseAngle = Random.Range(0f, 360f);
        if (Momentum.Active.Count > 0)
        {
            Vector3 toHerd = HerdDirector.Instance.Centroid - player.position;
            baseAngle = Mathf.Atan2(toHerd.x, toHerd.z) * Mathf.Rad2Deg;
        }

        for (int attempt = 0; attempt < 24; attempt++)
        {
            float cone = attempt < 12 ? 60f : 180f; // bulamazsa her yöne bak
            float angle = baseAngle + Random.Range(-cone, cone);
            Vector3 p = player.position
                        + Quaternion.Euler(0f, angle, 0f) * Vector3.forward
                        * Random.Range(minSpawnDistance, maxSpawnDistance);
            p.y = groundY + ballRadius;

            if (p.x < map.min.x + margin || p.x > map.max.x - margin) continue;
            if (p.z < map.min.z + margin || p.z > map.max.z - margin) continue;
            if (IsOnScreen(p)) continue;
            if (Physics.CheckSphere(p + Vector3.up * 0.05f, ballRadius, ~0, QueryTriggerInteraction.Ignore)) continue;

            point = p;
            return true;
        }

        point = default;
        return false;
    }

    bool IsOnScreen(Vector3 position)
    {
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(position);
        return v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    // Sürüden çok kopan ya da haritadan düşen toplar havuza döner, dalga sistemi yakından yenisini doğurur
    void RecycleStragglers()
    {
        for (int i = Momentum.Active.Count - 1; i >= 0; i--)
        {
            Momentum ball = Momentum.Active[i];
            Vector3 p = ball.transform.position;
            bool fell = p.y < groundY - 5f;
            bool tooFar = Vector3.Distance(p, player.position) > despawnDistance && !IsOnScreen(p);
            if (fell || tooFar) ball.Despawn();
        }
    }
}
