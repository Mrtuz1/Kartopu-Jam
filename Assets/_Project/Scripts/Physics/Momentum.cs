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

    void Awake()
    {
        rb = gameObject.GetComponent<Rigidbody>();
    }
    
    void Update()
    {
        float dt = Time.deltaTime;
        
        Vector3 direction = (target.position - gameObject.transform.position).normalized;
        
        momentum = direction*thrust*mass;
        
        
        transform.position += Velocity * dt;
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
        if (col.gameObject.CompareTag("Snow"))
        {
            var other = col.gameObject.GetComponent<Momentum>();
            // İki taraf da çağırmasın diye sadece birinde çalıştır
            if (other != null && GetEntityId() < other.GetEntityId())
                Absorb(other);
        }


    }
}