using UnityEngine;

// Kartopu hareketi: Rigidbody + kuvvet (AddForce) tabanlı.
// Hedefe doğru sürekli itiş kuvveti uygular; hız, kütle ve çarpışma Unity fiziğinden gelir.
[RequireComponent(typeof(Rigidbody))]
public class Momentum : MonoBehaviour
{
    public Transform target;          // kovalanan hedef (Spawner atar)

    [Header("Kuvvet (ivme = kuvvet / kütle)")]
    [Tooltip("Gittiği yönde hedefe doğru uygulanan itiş kuvveti (N). Hızlanma hızını belirler.")]
    public float thrust = 20f;
    [Tooltip("Hedef hareket yönünün tersindeyse (geçip gittiyse) uygulanan fren kuvveti = thrust × bu çarpan.")]
    public float brakeMultiplier = 1.5f;
    [Tooltip("Hıza dik (yan) yönde uygulanan kuvvet (N). Dönüş çevikliğini belirler; büyüdükçe daha keskin döner.")]
    public float turnForce = 40f;
    [Tooltip("Yatay hız sınırı (sürü hızı).")]
    public float maxSpeed = 8f;

    [Header("Birleşme")]
    public float massGrowth = 1.15f;  // birleşince kütle = büyük olanın kütlesi × bu (toplanmaz)
    public float maxMass = 3f;        // kütle üst sınırı, çok ağırlaşıp sıkışmasınlar

    [HideInInspector] public Rigidbody rb;

    public float Mass => rb.mass;
    public Vector3 Velocity => rb.linearVelocity;
    public Vector3 MomentumVector => rb.mass * rb.linearVelocity; // p = m·v
    public float Speed => rb.linearVelocity.magnitude;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = true;                                     // zemine otursun
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void FixedUpdate()
    {
        if (target != null)
        {
            // Sadece plane üzerinde (XZ) hedefe doğru it
            Vector3 toTarget = target.position - rb.position;
            toTarget.y = 0f;
            Vector3 want = toTarget.normalized;

            Vector3 v0 = rb.linearVelocity;
            Vector3 heading = new Vector3(v0.x, 0f, v0.z);

            if (heading.sqrMagnitude < 0.09f)
            {
                // Neredeyse duruyor: doğrudan hedefe it
                rb.AddForce(want * thrust, ForceMode.Force);
            }
            else
            {
                heading.Normalize();
                // İstenen yönü, gittiği yön boyunca ve ona dik (yan) bileşenlere ayır
                float along = Vector3.Dot(want, heading);
                Vector3 lateral = want - along * heading;

                float alongForce = along >= 0f ? thrust * along : thrust * brakeMultiplier * along;
                Vector3 force = heading * alongForce + lateral * turnForce;
                rb.AddForce(force, ForceMode.Force);
            }
        }

        // Yatay hız sınırı (Y'ye karışmıyoruz, yerçekimi serbest)
        Vector3 v = rb.linearVelocity;
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        if (flat.sqrMagnitude > maxSpeed * maxSpeed)
        {
            flat = flat.normalized * maxSpeed;
            rb.linearVelocity = new Vector3(flat.x, v.y, flat.z);
        }
    }

    // Tamamen inelastik çarpışma: yapışıp birleşirler, momentum korunur
    public void Absorb(Momentum other)
    {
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
