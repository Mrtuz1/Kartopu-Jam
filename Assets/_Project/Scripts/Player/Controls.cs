using UnityEngine;
using UnityEngine.InputSystem;

// Oyuncu hareketi (yeni Input System): Assets/_Project/Settings/PlayerControls.inputactions
// içindeki Player/Move aksiyonunu okur (WASD, oklar, gamepad sol analog / D-pad).
// Hareket Rigidbody + kuvvet ile yapılır. Kartopularından daha çabuk ivmelenir
// ama maksimum hızı daha düşüktür; kartopları bizi yakalayabilsin.
[RequireComponent(typeof(Rigidbody))]
public class Controls : MonoBehaviour
{
    [Header("Hareket (ivme, m/s²)")]
    public float acceleration = 2.75f;  // gittiği yönde hızlanma (kartopu: 8)
    public float brakeAcceleration = 30f; // ters yöne basınca: önce fren, sonra geri hızlanma
    public float turnAcceleration = 30f;  // yana dönüş; hız arttıkça daha geniş döner
    public float idleBrake = 16f;         // tuş bırakılınca yavaşlama
    public float maxSpeed = 6f;           // sadece sahnede HerdDirector yoksa kullanılır

    [Header("Dash")]
    public float dashDuration = 0.22f;
    public float dashSpeedMultiplier = 2.2f;
    public float dashCooldown = 1.2f;

    public bool IsDashing => dashTimer > 0f;
    public float DashReady => 1f - Mathf.Clamp01(cooldownTimer / dashCooldown); // 1 = hazır (UI için)

    // Kartopu çarpınca (SnowballDamage) hız bu oranla düşer: 1 = tam hız, 0 = duruyor
    public float SpeedMultiplier { get; set; } = 1f;

    [Header("Girdi")]
    [Range(0f, 0.5f)] public float deadzone = 0.15f; // gamepad analog ölü bölge

    private Rigidbody rb;
    private Vector3 input; // XZ düzleminde, uzunluğu en fazla 1
    private InputAction move;

    [Header("Input")]
    [SerializeField] private InputActionAsset actions; // PlayerControls.inputactions

    private InputAction dash;
    private bool dashQueued;
    private float dashTimer;
    private float cooldownTimer;
    private Vector3 dashDirection;
    private float knockbackTimer;

    // Geri itme: kısa süre tuşlar ve hız sınırı devre dışı
    public void Knockback(Vector3 velocity, float duration)
    {
        rb.linearVelocity = new Vector3(velocity.x, rb.linearVelocity.y, velocity.z);
        knockbackTimer = duration;
        dashTimer = 0f;
    }

    void Awake()
    {
        if (actions == null)
            Debug.LogError("Controls: 'Actions' alanına PlayerControls.inputactions dosyasını ata.", this);
        else
        {
            move = actions.FindAction("Player/Move", true);
            dash = actions.FindAction("Player/Dash", true);
        }

        rb = GetComponent<Rigidbody>();
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        var col = GetComponent<Collider>();
        if (col != null) col.sharedMaterial = Steering.Frictionless;
    }

    void OnEnable() { move?.Enable(); dash?.Enable(); }
    void OnDisable() { move?.Disable(); dash?.Disable(); }

    void Update()
    {
        Vector2 axis = move != null ? move.ReadValue<Vector2>() : Vector2.zero;

        Vector3 raw = new Vector3(axis.x, 0f, axis.y);
        if (raw.magnitude < deadzone) raw = Vector3.zero;

        input = Vector3.ClampMagnitude(raw, 1f); // çapraz giderken hızlanmasın, analog kısmi eğimi korunsun

        if (dash != null && dash.WasPressedThisFrame()) dashQueued = true; // FixedUpdate'te işlenir
    }

    void FixedUpdate()
    {
        // Rotation constraint'i Inspector'dan işaretlemek editörü çökertiyor;
        // X/Z dönüşünü kodla kilitliyoruz (sadece Y etrafında dönebilir).
        rb.angularVelocity = Vector3.zero;
        rb.rotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);

        float dt = Time.fixedDeltaTime;
        float speed = HerdDirector.Instance != null ? HerdDirector.Instance.PlayerSpeed : maxSpeed;
        speed *= SpeedMultiplier;
        Vector3 vel = rb.linearVelocity;
        Vector3 flat = new Vector3(vel.x, 0f, vel.z);

        cooldownTimer -= dt;
        if (knockbackTimer > 0f)
        {
            knockbackTimer -= dt;
            dashQueued = false;
            return;
        }
        if (dashQueued)
        {
            dashQueued = false;
            Vector3 dir = input.sqrMagnitude > 0f ? input.normalized : flat.normalized;
            if (cooldownTimer <= 0f && dir != Vector3.zero)
            {
                dashDirection = dir; // yön anında değişir, atalet yok
                dashTimer = dashDuration;
                cooldownTimer = dashCooldown;
            }
        }

        if (dashTimer > 0f)
        {
            dashTimer -= dt;
            float s = dashTimer > 0f ? speed * dashSpeedMultiplier : speed; // bitince normal hızla devam
            rb.linearVelocity = new Vector3(dashDirection.x * s, vel.y, dashDirection.z * s);
            return;
        }

        if (input.sqrMagnitude > 0f)
        {
            // Analog yarım eğilirse ivme de yarım
            Vector3 a = Steering.Acceleration(flat, input.normalized, acceleration, brakeAcceleration, turnAcceleration);
            rb.AddForce(a * input.magnitude, ForceMode.Acceleration);
        }
        else if (flat.sqrMagnitude > 0.0001f)
        {
            // Tuş yok: hıza ters kuvvetle dur (bir karede hızı aşıp ters yöne geçmesin)
            float decel = Mathf.Min(idleBrake, flat.magnitude / dt);
            rb.AddForce(-flat.normalized * decel, ForceMode.Acceleration);
        }

        // Yatay hız sınırı (Y'ye karışmıyoruz, yerçekimi serbest)
        if (flat.sqrMagnitude > speed * speed)
        {
            flat = flat.normalized * speed;
            rb.linearVelocity = new Vector3(flat.x, vel.y, flat.z);
        }
    }

    void OnCollisionEnter(Collision nicole)
    {
        if (nicole.gameObject.CompareTag("Snowball"))
        {
            rb.velocity -= rb.velocity.normalized * 0.3f * nicole.gameObject.GetComponent<Momentum>().Mass;
            Destroy(nicole.gameObject);
        }
    }
}
