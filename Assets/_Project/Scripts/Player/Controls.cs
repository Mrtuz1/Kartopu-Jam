using UnityEngine;
public class Controls : MonoBehaviour
{
    private Vector3 facing;
    private float fixedY; // plane üzerindeki yükseklik, Y ekseninde sabit kalır

    void Awake()
    {
        var rb = GetComponent<Rigidbody>();
        if (rb != null) rb.useGravity = false; // düşmesin
    }

    void Start()
    {
        // Start, Spawner yeri plane'e oturttuktan sonra çalışır
        fixedY = transform.position.y;
    }
    
    // Update is called once per frame
    void Update()
    { 
        float dt = Time.deltaTime;   
        
        float horizontal = Input.GetAxis("Horizontal"); // A/D veya Sol/Sağ ok
        float vertical = Input.GetAxis("Vertical");     // W/S veya Yukarı/Aşağı ok

        Vector3 move = new Vector3(horizontal, 0f, vertical);
        transform.Translate(move * 5f * Time.deltaTime);

        Vector3 pos = transform.position;
        pos.y = fixedY; // Y'de sabit
        transform.position = pos;
    }

    // Rotation constraint'i Inspector'dan işaretlemek editörü çökertiyor;
    // X/Z dönüşünü kodla kilitliyoruz (sadece Y etrafında dönebilir).
    void LateUpdate()
    {
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        var rb = GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic) rb.angularVelocity = Vector3.zero;
    }
}
