using System;
using System.Collections.Generic;
using UnityEngine;

// Kartopu hareketi: Rigidbody + ivme tabanlı (bkz. Steering).
// Sürü hızı HerdDirector'dan gelir; geride kalan hızlanır, öndeki yavaşlar.
[RequireComponent(typeof(Rigidbody))]
public class Momentum : MonoBehaviour
{
    // Sahnedeki aktif toplar (Find çağrısı yerine)
    public static readonly List<Momentum> Active = new List<Momentum>();

    public Transform target;          // kovalanan hedef (Spawner atar)

    [Header("Hareket (ivme, m/s²)")]
    [Tooltip("Gittiği yönde hızlanma. Sürü hızlandıkça orantılı artar.")]
    public float acceleration = 8f;
    [Tooltip("Hedef geride kaldıysa fren = ivme × bu.")]
    public float brakeMultiplier = 1.5f;
    [Tooltip("Dönüş ivmesi. Dönüş hızı = bu / hız: hızlandıkça daha geniş döner.")]
    public float turnAcceleration = 12f;

    [Header("Sürü")]
    [Tooltip("Geride kalan top en fazla bu oranda hızlanır (0.35 = %35).")]
    public float catchUp = 0.35f;
    [Tooltip("Öndeki top en fazla bu oranda yavaşlar.")]
    public float slowAhead = 0.2f;
    [Tooltip("Yukarıdaki iki etkinin tam devreye girdiği uzaklık farkı.")]
    public float rubberRange = 8f;
    [Tooltip("Sürü merkezine yana doğru çekim (hedefe gidişi bozmaz).")]
    public float cohesion = 0.5f;

    [Header("Duvara / engele çarpma")]
    [Tooltip("Yüzeye dik en az bu hızla çarpan top durur (sıyırıp geçen durmaz).")]
    public float wallStopSpeed = 3f;
    [Tooltip("Çarpan top bu kadar saniye durur; arkadan gelen bu sırada çarparsa birleşirler.")]
    public float wallStopTime = 0.6f;

    [Header("Birleşme")]
    [Tooltip("Duran topa en az bu hız farkıyla çarpan top onunla birleşir.")]
    public float minMergeSpeed = 4f;
    [Tooltip("Birleşen top bu kadar saniye yeniden birleşemez (0 = kapalı).")]
    public float mergeCooldown = 1f;
    [Tooltip("Top büyüdükçe bekleme de uzar: her küçük top için bu kadar saniye eklenir.")]
    public float cooldownPerSize = 0.9f;
    public float massGrowth = 1.15f;  // birleşince kütle = büyük olanın kütlesi × bu (toplanmaz)
    public float maxMass = 3f;        // kütle üst sınırı, çok ağırlaşıp sıkışmasınlar

    [HideInInspector] public Rigidbody rb;
    public Action<Momentum> release;  // havuza geri verme (Spawner atar)

    public float Mass => rb.mass;
    public Vector3 MomentumVector => rb.mass * rb.linearVelocity; // p = m·v
    public bool IsStunned => stunTimer > 0f;
    public int Size { get; private set; } = 1;      // kaç küçük toptan oluştuğu
    public int Tier => GameProgress.TierOf(Size);   // 1..7 (bkz. GameProgress)

    private Collider col;
    private Vector3 startScale;
    private float startMass;
    private float stunTimer;
    private float boost = 1f;
    private float boostTimer;
    private float mergeTimer; // birleşme cooldown'ı

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
        startScale = transform.localScale;
        startMass = rb.mass;

        rb.useGravity = true;                                     // zemine otursun
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete; // bu hızlarda yeterli ve ucuz
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.maxAngularVelocity = 50f;                              // yuvarlanma görüntüsü kırpılmasın
        if (col != null) col.sharedMaterial = Steering.Frictionless;
    }

    void OnEnable() { Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    // Havuzdan tekrar çıkarken her şeyi başa al
    public void ResetState(Vector3 position, Transform newTarget)
    {
        Size = 1;
        transform.localScale = startScale;
        rb.mass = startMass;
        transform.position = position;
        rb.position = position;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        target = newTarget;
        stunTimer = 0f;
        boostTimer = 0f;
        mergeTimer = 0f;
    }

    // Anti etkiler: süreli hız ve ivme çarpanı
    public void Boost(float multiplier, float seconds)
    {
        boost = multiplier;
        boostTimer = seconds;
    }

    // Boost'la birlikte hedefe doğru anında fırlat
    public void Charge(float multiplier, float seconds)
    {
        Boost(multiplier, seconds);
        Vector3 toTarget = target.position - rb.position;
        toTarget.y = 0f;
        Vector3 velocity = toTarget.normalized * (HerdDirector.Instance.HerdSpeed * multiplier);
        rb.linearVelocity = new Vector3(velocity.x, rb.linearVelocity.y, velocity.z);
    }

    // Çarpma kuralı için: topu durdurur, süre bitince sıfırdan ivmelenir
    public void Stun(float seconds)
    {
        stunTimer = seconds;
        boostTimer = 0f;
        rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        rb.angularVelocity = Vector3.zero;
    }

    // Destroy yerine bunu çağır: top havuza döner
    public void Despawn()
    {
        if (!gameObject.activeSelf) return;
        if (release != null) release(this);
        else Destroy(gameObject);
    }

    void FixedUpdate()
    {
        if (GameProgress.Frozen) return; // sinematik: topları BossFight taşır
        mergeTimer -= Time.fixedDeltaTime;
        if (stunTimer > 0f)
        {
            stunTimer -= Time.fixedDeltaTime;
            return;
        }

        HerdDirector herd = HerdDirector.Instance;
        float herdSpeed = herd.HerdSpeed;
        boostTimer -= Time.fixedDeltaTime;
        float speedScale = boostTimer > 0f ? boost : 1f;
        float cap = herdSpeed * speedScale * GameProgress.Instance.BallSpeedScale; // Kolay'da toplar yavaş

        Vector3 v = rb.linearVelocity;
        Vector3 flat = new Vector3(v.x, 0f, v.z);

        if (target != null)
        {
            Vector3 toTarget = target.position - rb.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 want = toTarget.normalized;

            if (Active.Count > 1)
            {
                // Lastik bant: sürüden geride kalan hızlanır, öndeki yavaşlar
                float behind = distance - herd.AverageDistance;
                cap *= behind > 0f
                    ? 1f + catchUp * Mathf.Clamp01(behind / rubberRange)
                    : 1f - slowAhead * Mathf.Clamp01(-behind / rubberRange);

                // Hedefi bırakmadan yana doğru sürüye sokul
                Vector3 toCenter = herd.Centroid - rb.position;
                toCenter.y = 0f;
                Vector3 side = toCenter - Vector3.Dot(toCenter, want) * want;
                float pull = cohesion * Mathf.Clamp01((toCenter.magnitude - 1.5f) / 6f);
                want = (want + side.normalized * pull).normalized;
            }

            float agility = Mathf.Sqrt(startMass / Mathf.Max(0.1f, rb.mass)); // ağır top daha hantal
            float forward = acceleration * (herdSpeed / herd.startSpeed) * agility * speedScale;

            Vector3 a = Steering.Acceleration(flat, want, forward, forward * brakeMultiplier, turnAcceleration * agility);
            rb.AddForce(a, ForceMode.Acceleration);
        }

        // Yatay hız sınırı (Y'ye karışmıyoruz, yerçekimi serbest)
        if (flat.sqrMagnitude > cap * cap)
        {
            flat = flat.normalized * cap;
            rb.linearVelocity = new Vector3(flat.x, v.y, flat.z);
        }

        // Sürtünme yok; yuvarlanmayı görüntü için veriyoruz
        if (col != null) rb.angularVelocity = Vector3.Cross(Vector3.up, flat) / col.bounds.extents.y;
    }

    // Tamamen inelastik çarpışma: yapışıp birleşirler, momentum korunur
    public void Absorb(Momentum other)
    {
        // Havuza dönmüş bir top aynı adımda tekrar birleşmesin
        if (!gameObject.activeSelf || !other.gameObject.activeSelf) return;

        // Hız: momentum korunur (eski kütlelerle hesapla)
        Vector3 newVelocity = (MomentumVector + other.MomentumVector) / (rb.mass + other.rb.mass);

        // Kütle toplanmaz: büyük olanın kütlesi biraz artar, üst sınırı var
        rb.mass = Mathf.Min(Mathf.Max(rb.mass, other.rb.mass) * massGrowth, maxMass);
        rb.linearVelocity = newVelocity;

        // Boyut: hacim korunur (küçük top sayısı toplanır)
        float oldScale = transform.localScale.x;
        Size += other.Size;
        float newScale = startScale.x * Mathf.Pow(Size, 1f / 3f);
        float extentsBefore = col.bounds.extents.y; // büyümeden önceki yarıçap
        transform.localScale = Vector3.one * newScale;

        // Büyüyen top zemine gömülmesin: yarıçap farkı kadar yukarı kaldır
        rb.position += Vector3.up * (extentsBefore * (newScale / oldScale - 1f));

        stunTimer = Mathf.Max(stunTimer, other.stunTimer); // hangisi kalırsa kalsın, duruş süresi aynı
        mergeTimer = mergeCooldown + Size * cooldownPerSize; // büyük top daha uzun bekler, oyun çabuk bitmesin
        SnowFX.Burst(rb.position, 16);
        Sfx.Play(Sfx.Id.Merge, 1f, Mathf.Lerp(1.25f, 0.7f, (Tier - 1) / 6f)); // büyüdükçe pesleşir

        other.Despawn(); // Destroy yerine havuza
        if (GameProgress.Instance != null) GameProgress.Instance.ReportMerge(Size);
    }

    // Kural: duvar/engel topu durdurur, arkadan hızlı gelen duran topa çarpınca birleşirler.
    // Yolda giden iki topun çarpışması birleştirmez.
    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Block"))
        {
            // Yüzeye dik hız: sıyırıp geçen top durmaz
            float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal));
            if (impact >= wallStopSpeed)
            {
                Vector3 point = collision.GetContact(0).point;
                Stun(wallStopTime);
                SnowFX.Burst(point, 7); // duran top belli olsun
                Sfx.Play(Sfx.Id.SnowHit, Mathf.Clamp01(impact / 12f));

                // Engel yıpranır; büyük top (T4+) tek vuruşta yıkar. Top yine de durur.
                var breakable = collision.gameObject.GetComponent<Breakable>();
                if (breakable != null) breakable.Hit(Tier >= 4, point);
            }
            return;
        }

        if (!collision.gameObject.CompareTag("Snowball")) return;

        var other = collision.gameObject.GetComponent<Momentum>();
        // İki taraf da çağırmasın diye sadece birinde çalıştır
        if (other != null && GetEntityId() < other.GetEntityId()
            && (IsStunned || other.IsStunned)                        // biri duruyor (duvar ya da Freeze)
            && collision.relativeVelocity.magnitude >= minMergeSpeed // diğeri ona hızlı çarpıyor
            && mergeTimer <= 0f && other.mergeTimer <= 0f
            && Size + other.Size <= GameProgress.MaxBallSize)        // boyut sınırı (7. tier)
            Absorb(other);
    }
}
