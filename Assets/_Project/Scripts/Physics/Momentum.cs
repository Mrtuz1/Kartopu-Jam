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
    [Tooltip("Sürü hızına göre bu topun çarpanı.")]
    public float speedMultiplier = 1f;

    [Header("Sürü")]
    [Tooltip("Geride kalan top en fazla bu oranda hızlanır (0.35 = %35).")]
    public float catchUp = 0.35f;
    [Tooltip("Öndeki top en fazla bu oranda yavaşlar.")]
    public float slowAhead = 0.2f;
    [Tooltip("Yukarıdaki iki etkinin tam devreye girdiği uzaklık farkı.")]
    public float rubberRange = 8f;
    [Tooltip("Sürü merkezine yana doğru çekim (hedefe gidişi bozmaz).")]
    public float cohesion = 0.5f;

    [Header("Birleşme")]
    public float massGrowth = 1.15f;  // birleşince kütle = büyük olanın kütlesi × bu (toplanmaz)
    public float maxMass = 3f;        // kütle üst sınırı, çok ağırlaşıp sıkışmasınlar

    [HideInInspector] public Rigidbody rb;
    public Action<Momentum> release;  // havuza geri verme (Spawner atar)

    public float Mass => rb.mass;
    public Vector3 Velocity => rb.linearVelocity;
    public Vector3 MomentumVector => rb.mass * rb.linearVelocity; // p = m·v
    public float Speed => rb.linearVelocity.magnitude;
    public bool IsStunned => stunTimer > 0f;

    private Collider col;
    private Vector3 startScale;
    private float startMass;
    private float stunTimer;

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
        transform.localScale = startScale;
        rb.mass = startMass;
        transform.position = position;
        rb.position = position;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        target = newTarget;
        stunTimer = 0f;
    }

    // Çarpma kuralı için: topu durdurur, süre bitince sıfırdan ivmelenir
    public void Stun(float seconds)
    {
        stunTimer = seconds;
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
        if (stunTimer > 0f)
        {
            stunTimer -= Time.fixedDeltaTime;
            return;
        }

        HerdDirector herd = HerdDirector.Instance;
        float herdSpeed = herd != null ? herd.HerdSpeed : 8f;
        float cap = herdSpeed * speedMultiplier;

        Vector3 v = rb.linearVelocity;
        Vector3 flat = new Vector3(v.x, 0f, v.z);

        if (target != null)
        {
            Vector3 toTarget = target.position - rb.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            Vector3 want = toTarget.normalized;

            if (herd != null && Active.Count > 1)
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
            float startSpeed = herd != null ? herd.startSpeed : 8f;
            float forward = acceleration * (herdSpeed / startSpeed) * agility;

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

        // Boyut: hacim korunur (r³ toplanır)
        float oldScale = transform.localScale.x;
        float newScale = Mathf.Pow(Mathf.Pow(oldScale, 3f) + Mathf.Pow(other.transform.localScale.x, 3f), 1f / 3f);
        float extentsBefore = GetComponent<Collider>().bounds.extents.y; // büyümeden önceki yarıçap
        transform.localScale = Vector3.one * newScale;

        // Büyüyen top zemine gömülmesin: yarıçap farkı kadar yukarı kaldır
        rb.position += Vector3.up * (extentsBefore * (newScale / oldScale - 1f));

        other.Despawn(); // Destroy yerine havuza
    }

    void OnCollisionEnter(Collision col)
    {
        if (col.gameObject.CompareTag("Snowball"))
        {
            var other = col.gameObject.GetComponent<Momentum>();
            // İki taraf da çağırmasın diye sadece birinde çalıştır
            if (other != null && GetEntityId() < other.GetEntityId())
                Absorb(other);
        }
    }
}
