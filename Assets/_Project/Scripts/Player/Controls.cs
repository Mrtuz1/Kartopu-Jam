using UnityEngine;
using UnityEngine.InputSystem;

// Oyuncu hareketi (yeni Input System): Assets/_Project/Settings/PlayerControls.inputactions
// içindeki Player/Move aksiyonunu okur (WASD, oklar, gamepad sol analog / D-pad).
// Hareket Rigidbody + kuvvet ile yapılır. Kartopularından daha çabuk ivmelenir
// ama maksimum hızı daha düşüktür; kartopları bizi yakalayabilsin.
[RequireComponent(typeof(Rigidbody))]
public class Controls : MonoBehaviour
{
    [Header("Hareket")]
    public float acceleration = 50f;     // ivme (m/s²). Kartopu: thrust/kütle ≈ 20 → biz daha çabuk ivmeleniriz
    public float maxSpeed = 6f;          // kartopu maxSpeed (8) değerinden düşük olmalı
    public float brakeMultiplier = 1.5f; // ters yöne basınca fren daha güçlü, daha çevik dönüş
    public float idleBrake = 25f;        // tuş bırakılınca duruş yavaşlaması (m/s²)

    [Header("Girdi")]
    [Range(0f, 0.5f)] public float deadzone = 0.15f; // gamepad analog ölü bölge

    private Rigidbody rb;
    private Vector3 input; // XZ düzleminde, uzunluğu en fazla 1
    private InputAction move;

    [Header("Input")]
    [SerializeField] private InputActionAsset actions; // PlayerControls.inputactions

    void Awake()
    {
        if (actions == null)
            Debug.LogError("Controls: 'Actions' alanına PlayerControls.inputactions dosyasını ata.", this);
        else
            move = actions.FindAction("Player/Move", true);

        rb = GetComponent<Rigidbody>();
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void OnEnable() { move?.Enable(); }
    void OnDisable() { move?.Disable(); }

    void Update()
    {
        Vector2 axis = move != null ? move.ReadValue<Vector2>() : Vector2.zero;

        Vector3 raw = new Vector3(axis.x, 0f, axis.y);
        if (raw.magnitude < deadzone) raw = Vector3.zero;

        input = Vector3.ClampMagnitude(raw, 1f); // çapraz giderken hızlanmasın, analog kısmi eğimi korunsun
    }

    void FixedUpdate()
    {
        Vector3 vel = rb.linearVelocity;
        Vector3 flat = new Vector3(vel.x, 0f, vel.z);

        if (input.sqrMagnitude > 0f)
        {
            // Hareket ters yöne ise (hıza karşı basıyorsak) daha güçlü it: önce yavaşla, sonra geri hızlan
            float against = flat.sqrMagnitude > 0.01f ? Vector3.Dot(input.normalized, flat.normalized) : 1f;
            float mult = against < 0f ? brakeMultiplier : 1f;
            rb.AddForce(input * acceleration * mult, ForceMode.Acceleration);
        }
        else if (flat.sqrMagnitude > 0.0001f)
        {
            // Tuş yok: hıza ters kuvvetle dur (bir karede hızı aşıp ters yöne geçmesin)
            float dt = Time.fixedDeltaTime;
            float decel = Mathf.Min(idleBrake, flat.magnitude / dt);
            rb.AddForce(-flat.normalized * decel, ForceMode.Acceleration);
        }

        // Yatay hız sınırı (Y'ye karışmıyoruz, yerçekimi serbest)
        vel = rb.linearVelocity;
        flat = new Vector3(vel.x, 0f, vel.z);
        if (flat.sqrMagnitude > maxSpeed * maxSpeed)
        {
            flat = flat.normalized * maxSpeed;
            rb.linearVelocity = new Vector3(flat.x, vel.y, flat.z);
        }

        // Rotation constraint'i Inspector'dan işaretlemek editörü çökertiyor;
        // X/Z dönüşünü kodla kilitliyoruz (sadece Y etrafında dönebilir).
        rb.angularVelocity = Vector3.zero;
        rb.rotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
    }
}
