using UnityEngine;

public class Momentum : MonoBehaviour
{
    public float mass = 1f;
    public Transform target; // hedefe doğru uygulanan kuvvet büyüklüğü
    public Vector3 momentum;

    public Rigidbody rb;
    // asıl durum değişkeni

    public Vector3 Velocity => momentum / mass;
    public float Speed => Velocity.magnitude;

    public float thrust = 2f;

    private float fixedY; // plane üzerindeki yükseklik, Y ekseninde sabit kalır

    void Awake()
    {
        rb = gameObject.GetComponent<Rigidbody>();
        if (rb != null) rb.useGravity = false; // düşmesin
    }

    void Start()
    {
        // Start, Spawner yeri plane'e oturttuktan sonra çalışır
        fixedY = transform.position.y;
    }
    
    void Update()
    {
        float dt = Time.deltaTime;
        
        // Sadece plane üzerinde (XZ) hareket et
        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        Vector3 direction = toTarget.normalized;
        
        momentum = direction*thrust*mass;
        
        
        Vector3 pos = transform.position + Velocity * dt;
        pos.y = fixedY; // Y'de sabit
        transform.position = pos;
    }

    // Tamamen inelastik çarpışma: yapışıp birleşirler
    public void Absorb(Momentum other)
    {
        momentum += other.momentum;   // momentum korunur
        mass += other.mass;           // kütleler toplanır
        Destroy(other.gameObject);
        
        gameObject.transform.localScale += other.transform.localScale;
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