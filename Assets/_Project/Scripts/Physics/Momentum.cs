using UnityEngine;

// Kartopu hareketi: Rigidbody + kuvvet (AddForce) tabanlı.
// Hedefe doğru sürekli itiş kuvveti uygular; hız, kütle ve çarpışma Unity fiziğinden gelir.
[RequireComponent(typeof(Rigidbody))]
public class Momentum : MonoBehaviour
{
    public Transform target;          // kovalanan hedef (Spawner atar)

    [Header("Kuvvet")]
    public float thrust = 20f;        // hedefe doğru uygulanan itiş kuvveti (N). İvme = thrust / kütle
    public float maxSpeed = 8f;       // hız sınırı (sürü hızı)

    [HideInInspector] public Rigidbody rb;

    private float fixedY;             // plane üzerindeki yükseklik, Y ekseninde sabit kalır

    public float Mass => rb.mass;
    public Vector3 Velocity => rb.linearVelocity;
    public Vector3 MomentumVector => rb.mass * rb.linearVelocity; // p = m·v
    public float Speed => rb.linearVelocity.magnitude;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;                                    // düşmesin
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void Start()
    {
        // Start, Spawner yeri plane'e oturttuktan sonra çalışır
        fixedY = transform.position.y;
    }

    void FixedUpdate()
    {
        if (target != null)
        {
            // Sadece plane üzerinde (XZ) hedefe doğru it
            Vector3 toTarget = target.position - rb.position;
            toTarget.y = 0f;
            rb.AddForce(toTarget.normalized * thrust, ForceMode.Force);
        }

        // Hız sınırı
        Vector3 v = rb.linearVelocity;
        v.y = 0f;
        if (v.sqrMagnitude > maxSpeed * maxSpeed) v = v.normalized * maxSpeed;
        rb.linearVelocity = v;

        // Y'de sabit (Inspector'dan Freeze Position işaretlemek editörü çökertiyor, kodla yapıyoruz)
        Vector3 p = rb.position;
        p.y = fixedY;
        rb.position = p;
    }

    // Tamamen inelastik çarpışma: yapışıp birleşirler, momentum korunur
    public void Absorb(Momentum other)
    {
        float totalMass = rb.mass + other.rb.mass;
        rb.linearVelocity = (MomentumVector + other.MomentumVector) / totalMass; // p korunur
        rb.mass = totalMass;

        // Hacim korunur: r³ toplanır
        float s = Mathf.Pow(Mathf.Pow(transform.localScale.x, 3f) + Mathf.Pow(other.transform.localScale.x, 3f), 1f / 3f);
        transform.localScale = Vector3.one * s;

        Destroy(other.gameObject);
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
