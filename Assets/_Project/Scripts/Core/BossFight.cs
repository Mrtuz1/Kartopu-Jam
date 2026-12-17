using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Final: 7. tier oluşunca önce sinematik (toplar tek dev topa birleşir, dash ile geçilir), sonra üç faz:
//  1) Hücum: dev top nişan alıp düz atılır. Arenaya bir bina çıkar; hücumu 3 kez binaya çarptır.
//  2) Sıçrama: küçülüp havaya sıçrar; gölgesi seni izleyerek büyür, en büyük olduğunda iner.
//     Üstüne inerse çok yavaşlatır; ağacın üstüne indirirsen canı azalır (3 kez).
//  3) Kaçış: üç küçük topa bölünür ve senden kaçar; engellere çarpmadan yakalayıp patlat.
public class BossFight : MonoBehaviour
{
    [SerializeField] private InputActionAsset actions;
    [SerializeField] private GameObject snowballPrefab;    // boss'un görünümü buradan kopyalanır
    [SerializeField] private GameObject buildingPrefab;    // faz 1 hedefi (Breakable'lı iglo)
    [SerializeField] private GameObject treePrefab;        // faz 2 hedefi
    [SerializeField] private GameObject[] obstaclePrefabs; // faz 3 engelleri
    [SerializeField] private Material aimMaterial;         // nişan şeridi
    [SerializeField] private Material buildingMaterial;    // hedef binalar karda seçilsin
    [SerializeField] private Material faceMaterial;        // göz ve kaşlar
    [SerializeField] private Material shadowMaterial;      // faz 2 gölgesi (saydam)
    [SerializeField] private float cameraDistance = 31f;

    [Header("Faz 1: hücum")]
    [SerializeField] private float bossSize = 6f;
    [SerializeField] private int dashHits = 3;        // kaç kez binaya çarpmalı
    [SerializeField] private float chargeSpeed = 17f;
    [SerializeField] private float aimTime = 1.3f;
    [SerializeField] private float steering = 9f;     // hücumda dönebildiği açı (derece/sn)
    [SerializeField] private int damageLevel = 3;     // oyuncuya çarpınca hangi seviye top gibi vurur
    [SerializeField] private float blastRadius = 8f;  // binaya ya da dağa çarpınca bu alan savrulur (dash ile kaçılır)
    [SerializeField] private float blastSlow = 0.3f;  // patlamaya yakalanınca hız kaybı

    [Header("Faz 2: sıçrama")]
    [SerializeField] private float jumpSize = 4.5f;
    [SerializeField] private int treeHits = 3;        // kaç kez ağaca inmeli
    [SerializeField] private int treeCount = 6;
    [SerializeField] private float treeColliderScale = 1.25f; // görselden biraz geniş: tutturmak kolaylaşsın
    [SerializeField] private float shadowTime = 2.4f; // gölge bu sürede büyür, sonunda iner
    [SerializeField] private float lockTime = 0.55f;  // son bu kadar saniye gölge yerinde durur: kaçma fırsatı
    [SerializeField] private float crushSlow = 0.4f;  // üstüne inerse hız kaybı

    [Header("Faz 3: kaçış")]
    [SerializeField] private int preyCount = 3;
    [SerializeField] private float preySize = 2f;
    [Range(0.5f, 1f)] [SerializeField] private float fleeSpeed = 0.86f; // oyuncu hızına oran
    [SerializeField] private float fleeAcceleration = 72f;             // oyuncudan çok daha çevik
    [SerializeField] private int obstacleCount = 14;
    [SerializeField] private float bumpSlow = 0.15f;  // engele çarpınca hız kaybı

    [Header("Tırmanma")]
    [SerializeField] private float speedUpPerHit = 0.18f; // fazda her vuruşta boss bu kadar hızlanır

    private enum Mood { Idle, Aim, Charge, Stunned, Crouch, Jump, Shadow }

    private const float HitMargin = 0.3f;   // boss yarıçapının dışında bu kadarı da vurur
    private const float CrouchTime = 0.6f;
    private const float JumpTime = 0.4f;
    private const float FallTime = 0.3f;
    private const float FlightHeight = 16f;

    private int phase; // 1..3 (0 = henüz başlamadı)
    private int hits;  // bu fazda boss'a indirilen vuruş
    private Mood mood;
    private float timer;
    private float span; // süren hareketin toplam süresi
    private Mesh aimMesh;
    private Material eyes;
    private readonly List<Vector3> aimVertices = new List<Vector3>();
    private readonly List<Color> aimColors = new List<Color>();
    private readonly List<int> aimTriangles = new List<int>();

    // Her canda o faz hızlanır: 0, 1, 2 vuruşta 1,00 / 1,18 / 1,36
    private float Pace => 1f + speedUpPerHit * hits;

    private Transform boss;
    private Rigidbody body;
    private SphereCollider shell;
    private Transform visual;
    private Transform face; // yuvarlanmaz, gittiği yöne bakar
    private Transform aimStrip;
    private Transform blastMark;  // çarpma alanının yerdeki işareti
    private Mesh blastMesh;
    private Vector3 blastCenter;  // çizilen alanın ortası: hasar da buradan
    private Transform shadow;
    private float aimDrawnAt, blastDrawnAt; // şerit ve patlama alanı yalnız yeni pozda çizilir
    private Material shadowInstance;
    private float diameter;
    private float height;     // zeminden yükseklik (sıçrama)
    private float squash;     // 0 = küre, 1 = iyice basık
    private Vector3 position; // boss'un zemindeki yeri
    private Vector3 direction;
    private Quaternion roll = Quaternion.identity;

    private Breakable building;
    private readonly List<Breakable> trees = new List<Breakable>();
    private readonly List<Vector3> placed = new List<Vector3>(); // faz 3 engel yerleri
    private readonly List<BossPrey> preys = new List<BossPrey>();
    private float preyStart = -1f;

    private Controls controls;
    private Rigidbody playerBody;
    private SnowballDamage damage;
    private Spawner spawner;
    private CamFollow cam;
    private InputAction skipAction;
    private bool skip;

    void Start()
    {
        GameProgress.Instance.FinalReached += () => StartCoroutine(Cinematic());
        if (actions != null) skipAction = actions.FindAction("Player/Dash", true);
    }

    // ---- Sinematik ----

    IEnumerator Cinematic()
    {
        yield return null; // birleşmeyi bildiren fizik geri çağrısı bitsin

        Arena arena = Arena.Instance;
        spawner = FindFirstObjectByType<Spawner>();
        cam = FindFirstObjectByType<CamFollow>();
        Transform player = HerdDirector.Instance.Target;
        controls = player.GetComponent<Controls>();
        playerBody = player.GetComponent<Rigidbody>();
        damage = player.GetComponent<SnowballDamage>();

        float finalHalf = GameProgress.Instance.Last.arenaSize * 0.5f;
        skip = false;
        float skipFrom = Time.time + 0.6f;
        StartCoroutine(WatchSkip(skipFrom));

        Hud.Letterbox(true);
        spawner.Paused = true;
        FindFirstObjectByType<PickupSpawner>().ClearAll();
        FindFirstObjectByType<ObstacleSpawner>().ClearAll();
        playerBody.linearVelocity = Vector3.zero;
        playerBody.isKinematic = true;
        arena.ShrinkTo(finalHalf, false);

        Vector3 center = arena.Center;
        cam.Frame(center, 36f);
        Sfx.Avalanche();
        yield return Wait(1f);

        // Tüm toplar merkeze uçar, dev top büyür
        var balls = new List<Momentum>(Momentum.Active);
        var starts = new Vector3[balls.Count];
        for (int i = 0; i < balls.Count; i++)
        {
            starts[i] = balls[i].transform.position;
            balls[i].rb.isKinematic = true;
            balls[i].GetComponent<Collider>().enabled = false;
        }

        diameter = 0.5f;
        CreateBoss(center);

        for (float t = 0f; t < 2.6f && !skip; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / 2.6f);
            for (int i = 0; i < balls.Count; i++)
            {
                Vector3 p = Vector3.Lerp(starts[i], center + Vector3.up * 2f, u * u);
                p.y += Mathf.Sin(u * Mathf.PI) * 4f;
                balls[i].transform.position = p;
            }
            SetSize(Mathf.Lerp(0.5f, bossSize, u));
            roll = Quaternion.AngleAxis(220f * Time.deltaTime, Vector3.up) * roll;
            Place();
            cam.Shake(0.15f, 0.1f);
            yield return null;
        }

        for (int i = 0; i < balls.Count; i++)
        {
            balls[i].rb.isKinematic = false;
            balls[i].GetComponent<Collider>().enabled = true;
            balls[i].Despawn();
        }
        SetSize(bossSize);
        Place();
        for (int i = 0; i < 10; i++) SnowFX.Burst(position + Random.insideUnitSphere * 3f, 12);
        Sfx.Play(Sfx.Id.Smash);
        cam.Shake(0.6f, 0.5f);

        // Oyuncu güneye
        Vector3 spot = center + Vector3.back * 10f;
        spot.y = playerBody.position.y;
        playerBody.position = spot;
        player.position = spot;

        Hud.Banner("PHASE 1 · MAKE IT CHARGE INTO A BUILDING!", 4f);
        yield return Wait(2.2f);

        Hud.Letterbox(false);
        playerBody.isKinematic = false;
        damage.Restore();
        phase = 1;
        hits = 0;
        GameProgress.Instance.SetPhase(GameProgress.Phase.Boss);
        spawner.Paused = false;

        yield return new WaitForSeconds(0.8f);
        StartAim();
    }

    // Dash tuşu sinematiği hızlandırır
    IEnumerator WatchSkip(float from)
    {
        while (GameProgress.Instance.State == GameProgress.Phase.Cinematic)
        {
            if (Time.time > from && skipAction != null && skipAction.WasPressedThisFrame()) skip = true;
            yield return null;
        }
    }

    IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds && !skip; t += Time.deltaTime) yield return null;
    }

    // ---- Boss gövdesi ----

    void CreateBoss(Vector3 center)
    {
        var go = new GameObject("Boss");
        boss = go.transform;
        position = center;
        direction = Vector3.back;
        height = 0f;
        squash = 0f;

        shell = go.AddComponent<SphereCollider>();
        shell.radius = 0.5f;
        body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        visual = CreateSnow(boss);
        // Yoğrulma izi boss'la birlikte büyümesin, dağdaki boyda kalsın (yoksa dev top pürüzsüz görünür)
        var skin = visual.GetComponent<MeshRenderer>();
        var clay = new Material(skin.sharedMaterial);
        clay.SetFloat("_DetailScale", 0.45f * bossSize);
        clay.SetFloat("_Bump", 0.75f);
        skin.sharedMaterial = clay;
        face = CreateFace(boss, true);

        var strip = new GameObject("BossAim");
        aimStrip = strip.transform;
        aimMesh = new Mesh();
        aimMesh.MarkDynamic();
        strip.AddComponent<MeshFilter>().sharedMesh = aimMesh;
        var renderer = strip.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = new Material(shadowMaterial) { color = Color.white }; // saydam; rengi köşeler verir
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        strip.SetActive(false);

        var mark = new GameObject("BossBlast");
        blastMark = mark.transform;
        blastMesh = new Mesh();
        blastMesh.MarkDynamic();
        mark.AddComponent<MeshFilter>().sharedMesh = blastMesh;
        var markRenderer = mark.AddComponent<MeshRenderer>();
        markRenderer.sharedMaterial = renderer.sharedMaterial;
        markRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mark.SetActive(false);

        SetSize(diameter);
        Place();
    }

    // Kartopunun görünümü (mesh + malzeme)
    Transform CreateSnow(Transform parent)
    {
        Transform source = snowballPrefab.GetComponentInChildren<MeshFilter>().transform;
        var child = new GameObject("Visual");
        child.transform.SetParent(parent, false);
        child.transform.localScale = source == snowballPrefab.transform ? Vector3.one : source.localScale;
        child.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        child.AddComponent<MeshRenderer>().sharedMaterial = source.GetComponent<MeshRenderer>().sharedMaterial;
        Stepped.Add(child.transform, false, true); // dönüp ilerlerken dokusu da kaynar
        return child.transform;
    }

    // İki kil göz ve kaş: kızgın (iç uçlar aşağıda) ya da korkmuş (iç uçlar yukarıda)
    Transform CreateFace(Transform parent, bool angry)
    {
        var root = new GameObject("Face").transform;
        root.SetParent(parent, false);
        Stepped.Add(root);
        float tilt = angry ? 24f : -24f;
        for (int side = -1; side <= 1; side += 2)
        {
            AddPart(root, PrimitiveType.Sphere, new Vector3(0.15f * side, 0.19f, 0.43f), new Vector3(0.12f, 0.15f, 0.09f), Quaternion.identity);
            AddPart(root, PrimitiveType.Capsule, new Vector3(0.16f * side, angry ? 0.31f : 0.34f, 0.4f), new Vector3(0.055f, 0.12f, 0.055f), Quaternion.Euler(0f, 0f, 90f + tilt * side));
        }
        return root;
    }

    void AddPart(Transform parent, PrimitiveType type, Vector3 at, Vector3 scale, Quaternion rotation)
    {
        var part = GameObject.CreatePrimitive(type);
        Destroy(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = at;
        part.transform.localRotation = rotation;
        part.transform.localScale = scale;
        if (eyes == null)
        {
            eyes = new Material(faceMaterial);
            eyes.SetFloat("_SeeThrough", 0f); // oyuncu dibine girince göz ve kaş noktalanmasın
        }
        part.GetComponent<MeshRenderer>().sharedMaterial = eyes;
    }

    void SetSize(float size)
    {
        diameter = size;
        boss.localScale = new Vector3(size * (1f + 0.2f * squash), size * (1f - 0.3f * squash), size * (1f + 0.2f * squash));
    }

    Vector3 BossCenter => position + Vector3.up * (boss.localScale.y * 0.5f + height);

    void Place()
    {
        Vector3 p = BossCenter;
        boss.position = p;
        body.position = p;
        visual.rotation = roll;
        face.rotation = Quaternion.LookRotation(direction);
    }

    void ShowBoss(bool on)
    {
        visual.gameObject.SetActive(on);
        face.gameObject.SetActive(on);
    }

    // Sıçrarken kendi güneş gölgesi kapanır: yerde yalnız hedef gölge kalsın
    void CastShadow(bool on)
    {
        var mode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach (var r in boss.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = mode;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ---- Döngü ----

    // Dövüşte kamera bütün arenayı görür, oyuncuya doğru hafifçe kayar
    void Update()
    {
#if UNITY_EDITOR
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) DebugSkip();
#endif
        if (phase == 0 || GameProgress.Instance.State != GameProgress.Phase.Boss) return;
        cam.Frame(Vector3.Lerp(Arena.Instance.Center, playerBody.position, 0.3f), cameraDistance);
    }

    void FixedUpdate()
    {
        if (phase == 0 || GameProgress.Instance.State != GameProgress.Phase.Boss) return;
        if (phase == 3) { Hunt(); return; }
        if (boss == null) return;

        float dt = Time.fixedDeltaTime;
        float radius = diameter * 0.5f;
        Vector3 toPlayer = Flat(playerBody.position - position);
        timer -= dt;

        switch (mood)
        {
            case Mood.Aim:
                // Son anda yön kilitlenir: kaçma fırsatı
                if (timer > 0.4f && toPlayer.sqrMagnitude > 0.1f) direction = toPlayer.normalized;
                ShowAim(radius);
                if (timer <= 0f)
                {
                    mood = Mood.Charge;
                    timer = 2.6f;
                    aimStrip.gameObject.SetActive(false);
                    Sfx.Play(Sfx.Id.Charge);
                }
                break;

            case Mood.Charge:
                Charge(radius, toPlayer, dt);
                break;

            case Mood.Stunned:
                if (timer <= 0f)
                {
                    if (phase == 1) StartAim();
                    else StartCrouch();
                }
                break;

            case Mood.Crouch:
                squash = Mathf.Clamp01(1f - timer / span);
                SetSize(diameter);
                if (timer <= 0f) StartJump();
                break;

            case Mood.Jump:
                float up = Mathf.Clamp01(1f - timer / span);
                height = FlightHeight * up * up;
                if (height > 8f) ShowBoss(false);
                if (timer <= 0f) StartShadow();
                break;

            case Mood.Shadow:
                TrackShadow(radius, dt);
                break;
        }

        if (boss == null) return;
        body.MovePosition(BossCenter);
        visual.rotation = roll;
        face.rotation = Quaternion.LookRotation(direction);
    }

    void StartStun(float seconds)
    {
        mood = Mood.Stunned;
        timer = seconds;
        aimStrip.gameObject.SetActive(false);
        blastMark.gameObject.SetActive(false);
    }

    // ---- Faz 1: hücum ----

    void StartAim()
    {
        if (building == null) SpawnBuilding();
        mood = Mood.Aim;
        span = timer = aimTime / Pace;
    }

    void Charge(float radius, Vector3 toPlayer, float dt)
    {
        if (Vector3.Dot(direction, toPlayer) > 0f)
            direction = Vector3.RotateTowards(direction, toPlayer.normalized, steering * Pace * Mathf.Deg2Rad * dt, 0f);

        float step = chargeSpeed * Pace * dt;
        Vector3 next = position + direction * step;
        if (phase == 1) MarkBlast(position + direction * PathLength(radius, out _), 1f);

        if (IsBuildingAt(next, radius)) HitBuilding();
        else if (!Arena.Instance.Contains(next, radius))
        {
            SnowFX.Burst(position + direction * radius + Vector3.up, 24);
            Sfx.Play(Sfx.Id.Thud);
            cam.Shake(0.3f, 0.3f);
            if (phase == 1) Blast();
            StartStun(1f);
        }
        else
        {
            position = next;
            roll = Quaternion.AngleAxis(step / radius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, direction)) * roll;
            if (timer <= 0f) StartStun(0.8f);
            if (Flat(playerBody.position - position).magnitude < radius + HitMargin) damage.Hit(damageLevel, position);
        }
    }

    // Hücum yolunda hazır duran tek bina; oyuncunun yerini değiştirmesi gereken bir noktada yükselir
    void SpawnBuilding()
    {
        Arena arena = Arena.Instance;
        Vector3 player = Flat(playerBody.position - arena.Center);
        Vector3 me = Flat(position - arena.Center);
        Vector3 spot = Vector3.zero;

        for (int attempt = 0; attempt < 60; attempt++)
        {
            Vector2 ring = Random.insideUnitCircle.normalized * Random.Range(7f, arena.Half - 5f);
            spot = new Vector3(ring.x, 0f, ring.y);
            if ((spot - player).magnitude < 7f || (spot - me).magnitude < diameter * 0.5f + 5f) continue;
            if (attempt < 40 && Vector3.Angle(spot - me, player - me) < 35f) continue; // hazır siper olmasın
            break;
        }

        building = SpawnTarget(buildingPrefab, arena.Center + spot, buildingMaterial);
    }

    Breakable SpawnTarget(GameObject prefab, Vector3 point, Material material)
    {
        GameObject go = Instantiate(prefab, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        if (material != null)
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = material;
        var breakable = go.GetComponent<Breakable>();
        breakable.isBuilding = true; // küçük toplar yıkamaz
        breakable.Rise();
        return breakable;
    }

    bool IsBuildingAt(Vector3 ground, float radius)
    {
        if (building == null) return false;
        foreach (Collider c in Physics.OverlapSphere(ground + Vector3.up * radius, radius * 0.9f, ~0, QueryTriggerInteraction.Ignore))
            if (c.GetComponent<Breakable>() == building) return true;
        return false;
    }

    void HitBuilding()
    {
        building.Demolish();
        building = null;
        hits++;
        Sfx.BossHits++;
        Impact();
        Blast();

        if (hits >= dashHits)
        {
            StartCoroutine(ToJumpPhase());
            return;
        }

        position = Arena.Instance.Clamp(position - direction * 1.5f, diameter * 0.5f);
        spawner.SpawnDebris(position, 1);
        Hud.Banner("HIT!  " + (dashHits - hits) + " LEFT", 1.5f);
        StartStun(1.7f / Pace);
    }

    void Impact()
    {
        cam.Shake(0.7f, 0.6f);
        for (int i = 0; i < 8; i++) SnowFX.Burst(position + Vector3.up * 2f + Random.insideUnitSphere * diameter * 0.5f, 10);
    }

    void ClearBalls()
    {
        foreach (Momentum ball in new List<Momentum>(Momentum.Active)) ball.Despawn();
    }

    // Hücumun kaç birim sonra duracağı. onTarget: yol binaya çıkıyor
    float PathLength(float radius, out bool onTarget)
    {
        float length = 0.5f;
        onTarget = false;
        while (length < 40f)
        {
            Vector3 p = position + direction * length;
            if (IsBuildingAt(p, radius)) { onTarget = true; break; }
            if (!Arena.Instance.Contains(p, radius)) break;
            length += 0.5f;
        }
        return length;
    }

    // Yerdeki yuvarlak alan: hücum burada bitecek, içinde durma. strength: belirginlik
    void MarkBlast(Vector3 center, float strength)
    {
        blastCenter = center; // hasar her karede güncel yerden
        if (blastMark.gameObject.activeSelf && blastDrawnAt == Claymation.Now) return;
        blastDrawnAt = Claymation.Now;
        blastMark.gameObject.SetActive(true);
        blastMark.position = center + Vector3.up * 0.04f;

        const int sides = 48;
        Color tint = new Color(0.9f, 0.07f, 0.08f).linear;
        Color middle = tint, inner = tint, edge = tint;
        middle.a = Mathf.Min(1f, 0.08f * strength);
        inner.a = Mathf.Min(1f, 0.3f * strength);
        edge.a = Mathf.Min(1f, 0.85f * strength);

        aimVertices.Clear();
        aimColors.Clear();
        aimTriangles.Clear();
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            float b = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 from = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * blastRadius;
            Vector3 to = new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * blastRadius;
            float rim = 1f - 0.3f / blastRadius;
            AimQuad(Vector3.zero, Vector3.zero, to * rim, from * rim, middle, inner);
            AimQuad(from * rim, to * rim, to, from, edge, edge);
        }
        blastMesh.Clear();
        blastMesh.SetVertices(aimVertices);
        blastMesh.SetColors(aimColors);
        blastMesh.SetTriangles(aimTriangles, 0);
    }

    // Çarpma patlaması: işaretli alandaki oyuncu savrulur
    void Blast()
    {
        cam.Shake(0.8f, 0.5f);
        Sfx.Play(Sfx.Id.Smash);
        SnowFX.Blast(blastCenter, blastRadius);
        StartCoroutine(Flash());
        if (Flat(playerBody.position - blastCenter).magnitude <= blastRadius) damage.Crush(blastCenter, blastSlow);
    }

    // Patlayan alan bir an parlayıp söner: neresinin vurulduğu görünsün
    IEnumerator Flash()
    {
        const float seconds = 0.4f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            MarkBlast(blastCenter, Mathf.Lerp(2.2f, 0f, t / seconds));
            yield return null;
        }
        blastMark.gameObject.SetActive(false);
    }

    // Boss'un gideceği yolu bulur ve çizer; genişlik vuruş alanıyla birebir aynı
    void ShowAim(float radius)
    {
        bool onTarget;
        float length = PathLength(radius, out onTarget);
        if (phase == 1) MarkBlast(position + direction * length, Mathf.Lerp(0.55f, 1f, 1f - timer / span));
        DrawAim(radius * 0.6f, length + radius, radius + HitMargin, timer <= 0.4f, onTarget, 1f - timer / span);
    }

    // Soluk şerit, iki kenar çizgisi ve ileri akan oklar. Yön kilitlenince yanıp söner;
    // yol binaya çıkıyorsa altın rengine döner.
    void DrawAim(float start, float end, float half, bool locked, bool onTarget, float charge)
    {
        if (aimStrip.gameObject.activeSelf && aimDrawnAt == Claymation.Now) return;
        aimDrawnAt = Claymation.Now;
        aimStrip.gameObject.SetActive(true);
        aimStrip.position = position + Vector3.up * 0.06f;
        aimStrip.rotation = Quaternion.LookRotation(direction);
        aimVertices.Clear();
        aimColors.Clear();
        aimTriangles.Clear();

        Color tint = (onTarget ? new Color(1f, 0.7f, 0.05f) : new Color(0.9f, 0.07f, 0.08f)).linear;
        float glow = locked ? 0.9f + 0.1f * Mathf.Sin(Claymation.Now * 35f) : Mathf.Lerp(0.8f, 0.95f, charge);
        float fade = Mathf.Lerp(start, end, onTarget ? 0.95f : 0.75f); // uca doğru solar

        AimStrip(-half, half, start, fade, end, tint, locked ? 0.5f : Mathf.Lerp(0.22f, 0.36f, charge));
        AimStrip(-half, -half + 0.22f, start, fade, end, tint, glow);
        AimStrip(half - 0.22f, half, start, fade, end, tint, glow);

        const float spacing = 2.8f;
        float wing = half * 0.5f;
        for (float z = start + 0.3f + Mathf.Repeat(Claymation.Now * 9f * Pace, spacing); z + 1.6f < end; z += spacing)
        {
            Color c = tint;
            c.a = glow * Mathf.Clamp01((end - z - 1.6f) / 1.5f);
            AimQuad(new Vector3(-wing, 0f, z), new Vector3(0f, 0f, z + 1f), new Vector3(0f, 0f, z + 1.6f), new Vector3(-wing, 0f, z + 0.6f), c, c);
            AimQuad(new Vector3(0f, 0f, z + 1f), new Vector3(wing, 0f, z), new Vector3(wing, 0f, z + 0.6f), new Vector3(0f, 0f, z + 1.6f), c, c);
        }

        aimMesh.Clear();
        aimMesh.SetVertices(aimVertices);
        aimMesh.SetColors(aimColors);
        aimMesh.SetTriangles(aimTriangles, 0);
    }

    // z boyunca düz şerit; fade'den sonra ucu saydamlaşır
    void AimStrip(float x0, float x1, float z0, float fade, float z1, Color color, float alpha)
    {
        color.a = alpha;
        Color clear = color;
        clear.a = 0f;
        AimQuad(new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z0), new Vector3(x1, 0f, fade), new Vector3(x0, 0f, fade), color, color);
        AimQuad(new Vector3(x0, 0f, fade), new Vector3(x1, 0f, fade), new Vector3(x1, 0f, z1), new Vector3(x0, 0f, z1), color, clear);
    }

    // a, b: ilk kenar (near rengi), c, d: karşı kenar (far rengi)
    void AimQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color near, Color far)
    {
        int i = aimVertices.Count;
        aimVertices.Add(a); aimVertices.Add(b); aimVertices.Add(c); aimVertices.Add(d);
        aimColors.Add(near); aimColors.Add(near); aimColors.Add(far); aimColors.Add(far);
        aimTriangles.Add(i); aimTriangles.Add(i + 2); aimTriangles.Add(i + 1);
        aimTriangles.Add(i); aimTriangles.Add(i + 3); aimTriangles.Add(i + 2);
    }

    // ---- Faz 2: sıçrama ----

    IEnumerator ToJumpPhase()
    {
        phase = 2;
        hits = 0;
        mood = Mood.Idle;
        aimStrip.gameObject.SetActive(false);
        blastMark.gameObject.SetActive(false);
        if (building != null) building.Demolish();
        building = null;
        ClearBalls();
        Hud.Banner("PHASE 2 · DODGE THE SHADOW, DROP IT ON A TREE!", 4f);
        Sfx.Play(Sfx.Id.Charge);

        position = Arena.Instance.Clamp(position, jumpSize * 0.5f);
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            SetSize(Mathf.Lerp(bossSize, jumpSize, t));
            Place();
            SnowFX.Burst(position + Vector3.up + Random.insideUnitSphere * diameter * 0.6f, 4);
            yield return null;
        }
        SetSize(jumpSize);

        for (int i = 0; i < treeCount; i++) SpawnTree();
        damage.Restore();
        yield return new WaitForSeconds(1.2f);
        if (phase == 2) StartCrouch();
    }

    void SpawnTree()
    {
        var taken = new List<Vector3> { Flat(position) };
        foreach (Breakable tree in trees) taken.Add(Flat(tree.transform.position));
        if (!FindSpot(1.5f, 5f, taken, 7f, out Vector3 spot)) return;

        Breakable added = SpawnTarget(treePrefab, spot, null);
        var capsule = added.GetComponent<CapsuleCollider>();
        if (capsule != null) capsule.radius *= treeColliderScale;
        trees.Add(added);
    }

    // Arenada oyuncudan ve diğer noktalardan yeterince uzak rastgele bir yer
    bool FindSpot(float radius, float fromPlayer, List<Vector3> taken, float gap, out Vector3 spot)
    {
        Arena arena = Arena.Instance;
        float range = arena.Half - radius - 1.5f;
        for (int attempt = 0; attempt < 80; attempt++)
        {
            spot = arena.Center + new Vector3(Random.Range(-range, range), 0f, Random.Range(-range, range));
            if (Flat(spot - playerBody.position).magnitude < fromPlayer) continue;

            bool free = true;
            foreach (Vector3 other in taken)
                if (Flat(spot - other).magnitude < gap) { free = false; break; }
            if (free) return true;
        }
        spot = default;
        return false;
    }

    void StartCrouch()
    {
        mood = Mood.Crouch;
        span = timer = CrouchTime / Pace;
        roll = Quaternion.identity; // basılırken küre yamuk görünmesin
    }

    void StartJump()
    {
        mood = Mood.Jump;
        span = timer = JumpTime / Pace;
        squash = 0f;
        SetSize(diameter);
        shell.enabled = false;
        CastShadow(false);
        SnowFX.Burst(position + Vector3.up * 0.5f, 30);
        Sfx.Play(Sfx.Id.Charge);
        Sfx.Fall((JumpTime + shadowTime) / Pace, Pace); // her canda daha hızlı ve tiz
    }

    void StartShadow()
    {
        mood = Mood.Shadow;
        span = timer = shadowTime / Pace;
        ShowBoss(false);
        if (shadow == null) CreateShadow();
        shadow.gameObject.SetActive(true);
        shadow.localScale = Vector3.zero;
    }

    // Gölge oyuncuyu izleyerek büyür; sonunda yerine kilitlenir ve boss tepesine iner
    void TrackShadow(float radius, float dt)
    {
        float hold = Mathf.Max(0.45f, lockTime / Pace); // kaçacak kadar süre hep kalsın
        float fall = FallTime / Pace;
        if (timer > hold)
        {
            Vector3 goal = new Vector3(playerBody.position.x, position.y, playerBody.position.z);
            float speed = Mathf.Max(HerdDirector.Instance.PlayerSpeed * 1.1f, Flat(goal - position).magnitude * 2f);
            position = Arena.Instance.Clamp(Vector3.MoveTowards(position, goal, speed * dt), radius);
        }

        float grow = Mathf.Clamp01((span - timer) / span);
        float size = (diameter + HitMargin * 2f) * Mathf.Lerp(0.25f, 1f, grow);
        shadow.position = new Vector3(position.x, Arena.Instance.GroundY + 0.06f, position.z);
        shadow.localScale = new Vector3(size, 1f, size);
        if (shadowInstance != null)
            shadowInstance.color = timer <= hold ? new Color(0.55f, 0.08f, 0.1f, 0.65f) : shadowMaterial.color; // kızarınca kaç

        if (timer <= fall)
        {
            height = FlightHeight * Mathf.Clamp01(timer / fall);
            ShowBoss(true);
        }
        if (timer <= 0f) Land(radius);
    }

    void Land(float radius)
    {
        height = 0f;
        ShowBoss(true);
        CastShadow(true);
        shadow.gameObject.SetActive(false);
        Impact();
        Sfx.Landed();

        // Altında kalan: çok yavaşlar; gövdenin dışına alınır
        Vector3 off = Flat(playerBody.position - position);
        if (off.magnitude < radius + HitMargin)
        {
            damage.Crush(position, crushSlow);
            Vector3 outward = off.sqrMagnitude > 0.01f ? off.normalized : Vector3.back;
            Vector3 safe = Arena.Instance.Clamp(position + outward * (radius + 0.8f), 0.6f);
            safe.y = playerBody.position.y;
            playerBody.position = safe;
        }
        shell.enabled = true;

        Breakable tree = null;
        foreach (Breakable t in trees)
        {
            var capsule = t.GetComponent<CapsuleCollider>();
            float reach = radius + (capsule != null ? capsule.radius : 1.5f); // gövdesi ağaca değdiyse sayılır
            if (Flat(t.transform.position - position).magnitude < reach) { tree = t; break; }
        }

        if (tree == null)
        {
            StartStun(1.1f / Pace);
            return;
        }

        trees.Remove(tree);
        tree.Demolish();
        hits++;
        Sfx.BossHits++;
        if (hits >= treeHits)
        {
            StartCoroutine(ToHuntPhase());
            return;
        }
        Hud.Banner("STUCK ON A TREE!  " + (treeHits - hits) + " LEFT", 1.8f);
        SpawnTree();
        StartStun(2f / Pace);
    }

    void CreateShadow()
    {
        var renderer = CreateFlatRing("BossShadow", 0f, 0.5f, shadowMaterial); // çap 1
        shadow = renderer.transform;
        Stepped.Add(shadow);
        if (shadowMaterial != null) shadowInstance = renderer.material;
    }

    // Zeminde düz halka (iç yarıçap 0 ise disk)
    static MeshRenderer CreateFlatRing(string name, float inner, float outer, Material material)
    {
        const int segments = 40;
        var vertices = new Vector3[segments * 2];
        var colors = new Color[segments * 2];
        var triangles = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float a = Mathf.PI * 2f * i / segments;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            int v = i * 2, next = (i + 1) % segments * 2, t = i * 6;
            vertices[v] = dir * inner;
            vertices[v + 1] = dir * outer;
            colors[v] = colors[v + 1] = Color.white;
            triangles[t] = v + 1;
            triangles[t + 1] = v;
            triangles[t + 2] = next + 1;
            triangles[t + 3] = v;
            triangles[t + 4] = next;
            triangles[t + 5] = next + 1;
        }

        var mesh = new Mesh { vertices = vertices, colors = colors, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.sharedMaterial = material;
        return renderer;
    }

    // ---- Faz 3: kaçış ----

    IEnumerator ToHuntPhase()
    {
        phase = 3;
        hits = 0;
        preyStart = -1f;
        mood = Mood.Idle;
        aimStrip.gameObject.SetActive(false);
        if (shadow != null) shadow.gameObject.SetActive(false);
        height = 0f;
        squash = 0f;
        ShowBoss(true);
        CastShadow(true);
        shell.enabled = true;
        spawner.Paused = true; // bu fazda kovalayan yok: avcı sensin
        ClearBalls();
        Hud.Banner("PHASE 3 · YOUR TURN: CATCH AND POP THEM!", 4f);
        Sfx.Play(Sfx.Id.Rumble);

        for (float t = 0f; t < 1.1f; t += Time.deltaTime)
        {
            SetSize(jumpSize * (1f + 0.14f * Mathf.Sin(t * 40f) * t));
            Place();
            cam.Shake(0.2f, 0.1f);
            yield return null;
        }

        foreach (Breakable tree in trees) tree.Demolish();
        trees.Clear();
        SetSize(jumpSize);
        Impact();
        Sfx.Play(Sfx.Id.Smash);
        Vector3 from = position;
        Destroy(boss.gameObject);
        boss = null;

        // Üç kaçak: yelpaze halinde oyuncudan uzağa saçılır (hiçbiri kucağına doğmasın)
        Vector3 away = Flat(from - playerBody.position);
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        for (int i = 0; i < preyCount; i++)
        {
            float spread = preyCount > 1 ? Mathf.Lerp(-80f, 80f, i / (preyCount - 1f)) : 0f;
            Vector3 dir = Quaternion.Euler(0f, spread, 0f) * away;
            BossPrey prey = CreatePrey(Arena.Instance.Clamp(from + dir * 3f, preySize * 0.5f));
            prey.velocity = dir * 8f;
        }
        SpawnObstacles();
        damage.Restore();
        damage.bumpSlow = bumpSlow;

        yield return new WaitForSeconds(0.5f);
        foreach (BossPrey prey in preys) prey.fleeing = true;
        yield return new WaitForSeconds(0.3f);
        preyStart = Time.time; // bundan sonra patlatılabilirler
    }

    BossPrey CreatePrey(Vector3 ground)
    {
        var go = new GameObject("BossPrey");
        go.transform.localScale = Vector3.one * preySize;
        go.transform.position = ground + Vector3.up * (preySize * 0.5f);
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Kırmızı halka: beyaz kar ve kayaların yanında kaçaklar kaybolmasın
        Transform ring = CreateFlatRing("Ring", 0.62f, 0.82f, aimMaterial).transform;
        ring.SetParent(go.transform, false);
        ring.localPosition = Vector3.up * (-0.5f + 0.05f / preySize);
        Stepped.Add(ring);

        var prey = go.AddComponent<BossPrey>();
        prey.radius = preySize * 0.5f;
        prey.acceleration = fleeAcceleration;
        prey.Setup(playerBody, preys, CreateSnow(go.transform), CreateFace(go.transform, false), ground);
        preys.Add(prey);
        return prey;
    }

    // Toplar ve oyuncu aralarından geçebilsin diye seyrek dizilir
    void SpawnObstacles()
    {
        placed.Clear();
        foreach (BossPrey prey in preys) placed.Add(Flat(prey.transform.position));
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0) return;

        int made = 0;
        for (int i = 0; i < obstacleCount * 2 && made < obstacleCount; i++)
        {
            if (!FindSpot(1f, 5f, placed, 6f, out Vector3 spot)) continue;
            placed.Add(Flat(spot));
            SpawnTarget(obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)], spot, null);
            made++;
        }
    }

    void Hunt()
    {
        if (preyStart < 0f) return;

        // Uzun sürerse yorulurlar: oyun tıkanmasın
        float tired = Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(25f, 50f, Time.time - preyStart));
        // Her patlayan top kalanları hızlandırır; yine de oyuncudan yavaştırlar
        int popped = preyCount - preys.Count;
        float speed = HerdDirector.Instance.PlayerSpeed * Mathf.Min(0.93f, fleeSpeed * (1f + speedUpPerHit * 0.2f * popped)) * tired;

        for (int i = preys.Count - 1; i >= 0; i--)
        {
            preys[i].maxSpeed = speed;
            preys[i].acceleration = fleeAcceleration * (1f + speedUpPerHit * popped);
            if (Flat(playerBody.position - preys[i].transform.position).magnitude < preys[i].radius + 0.65f) Pop(preys[i]);
        }
    }

    void Pop(BossPrey prey)
    {
        preys.Remove(prey);
        Sfx.BossHits++;
        preyStart = Time.time; // yorgunluk baştan: kalanlar yeni hızında koşsun
        Vector3 at = prey.transform.position;
        for (int i = 0; i < 6; i++) SnowFX.Burst(at + Random.insideUnitSphere * prey.radius, 14);
        Sfx.Play(Sfx.Id.Smash);
        cam.Shake(0.5f, 0.35f);
        Destroy(prey.gameObject);

        if (preys.Count == 0) StartCoroutine(Win(at));
        else Hud.Banner("POPPED!  " + preys.Count + " LEFT", 1.5f);
    }

    IEnumerator Win(Vector3 at)
    {
        GameProgress.Instance.SetPhase(GameProgress.Phase.Won);
        damage.bumpSlow = 0f;
        playerBody.linearVelocity = Vector3.zero;
        ClearBalls();

        Hud.Letterbox(true);
        cam.Frame(Flat(at) + Vector3.up * Arena.Instance.GroundY, 22f);
        for (float t = 0f; t < 1.4f; t += Time.deltaTime)
        {
            SnowFX.Burst(at + Random.insideUnitSphere * 2f, 6);
            yield return null;
        }
        Sfx.Play(Sfx.Id.Win);

        float time = GameProgress.Instance.RunTime;
        // En iyi süre zorluk başına ayrı tutulur (Kolay eski anahtarı kullanır)
        string key = GameProgress.Difficulty == 0 ? "eniyi" : "eniyi" + GameProgress.Difficulty;
        float best = PlayerPrefs.GetFloat(key, float.MaxValue);
        if (time < best)
        {
            best = time;
            PlayerPrefs.SetFloat(key, best);
            PlayerPrefs.Save();
        }
        yield return new WaitForSeconds(1.2f);
        GameMenu.Instance.ShowWin(GameProgress.DifficultyName + "   ·   Time " + Clock(time) + "   ·   Best " + Clock(best));
    }

    static string Clock(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

#if UNITY_EDITOR
    // Test kısayolu (yalnız editörde): F8 kovalamacada finale atlar, finalde sıradaki faza geçer
    void DebugSkip()
    {
        GameProgress progress = GameProgress.Instance;
        if (progress.State == GameProgress.Phase.Chase)
        {
            progress.DebugFinal();
            HerdDirector.Instance.SkipAhead(progress.Last.herdSpeed);
        }
        else if (progress.State == GameProgress.Phase.Boss)
        {
            if (phase == 1 && mood != Mood.Idle) StartCoroutine(ToJumpPhase());
            else if (phase == 2 && mood != Mood.Idle) StartCoroutine(ToHuntPhase());
            else if (phase == 3 && preys.Count > 0 && preyStart >= 0f) Pop(preys[0]);
        }
    }
#endif

    // Üç fazın canı yan yana: binalar, ağaçlar, kaçaklar
    void OnGUI()
    {
        if (phase == 0 || GameMenu.IsOpen || GameProgress.Instance.State != GameProgress.Phase.Boss) return;

        float unit = Screen.height / 1080f;
        float width = 34f * unit, gap = 6f * unit, groupGap = 30f * unit;
        int[] size = { dashHits, treeHits, preyCount };
        int[] left =
        {
            phase == 1 ? dashHits - hits : 0,
            phase < 2 ? treeHits : phase == 2 ? treeHits - hits : 0,
            phase == 3 && boss == null ? preys.Count : preyCount
        };

        float total = 2f * groupGap;
        for (int g = 0; g < 3; g++) total += size[g] * width + (size[g] - 1) * gap;
        float x = (Screen.width - total) * 0.5f, y = 56f * unit;

        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = Hud.TextFont, fontSize = Mathf.RoundToInt(32f * unit), wordWrap = false };
        Hud.Outlined(new Rect(0f, y - 46f * unit, Screen.width, 44f * unit), "GIANT AVALANCHE BALL  ·  PHASE " + phase + " / 3", style);

        for (int g = 0; g < 3; g++)
        {
            for (int i = 0; i < size[g]; i++)
            {
                // kalan can kızgın kartopu, giden can boş yuva
                var center = new Vector2(x + width * 0.5f, y + width * 0.4f);
                Hud.Icon(Hud.BallIcon, center, width + 4f * unit, 0f, i < left[g] ? new Color(1f, 0.45f, 0.36f) : Hud.EmptyBall);
                x += width + gap;
            }
            x += groupGap - gap;
        }
    }
}
