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
    public float acceleration = 20f;  // gittiği yönde hızlanma (kartopu: 8). Oyunda Player prefab'ındaki değer geçerli!
    public float brakeAcceleration = 30f; // ters yöne basınca: önce fren, sonra geri hızlanma
    public float turnAcceleration = 30f;  // yana dönüş; hız arttıkça daha geniş döner
    public float idleBrake = 16f;         // tuş bırakılınca yavaşlama

    [Header("Dash")]
    public float dashDuration = 0.22f;
    public float dashSpeedMultiplier = 2.2f;
    public float dashCooldown = 1.2f;

    [Header("Havaya fırlama")]
    public float gravityScale = 2.5f; // yerçekimi çarpanı: sıçrama süzülmesin, hızlı ve tok olsun

    public bool IsDashing => dashTimer > 0f;

    // Kartopu çarpınca (SnowballDamage) hız bu oranla düşer: 1 = tam hız, 0 = duruyor
    public float SpeedMultiplier { get; set; } = 1f;

    // Power-up / anti: süreli max hız çarpanı (yeni etki eskisinin yerine geçer)
    public void ApplySpeedEffect(float multiplier, float duration)
    {
        effectMultiplier = multiplier;
        effectTimer = duration;
    }

    private float effectMultiplier = 1f;
    private float effectTimer;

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
    private float trailTimer;

    // Geri itme: kısa süre tuşlar ve hız sınırı devre dışı
    public void Knockback(Vector3 velocity, float duration)
    {
        if (rb.isKinematic) return; // sinematik: oyuncu sabit tutuluyor
        rb.linearVelocity = new Vector3(velocity.x, Mathf.Max(velocity.y, rb.linearVelocity.y), velocity.z);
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
        // Dash izi: ayakların arkasından kar saçılır
        trailTimer -= Time.deltaTime;
        if (IsDashing && trailTimer <= 0f)
        {
            trailTimer = 0.025f;
            SnowFX.Burst(transform.position + Vector3.down * 0.6f - dashDirection * 0.4f, 2);
        }

        if (GameMenu.BlocksInput || GameProgress.Frozen)
        {
            input = Vector3.zero;
            dashQueued = false;
            return;
        }

        Vector2 axis = move != null ? move.ReadValue<Vector2>() : Vector2.zero;

        Vector3 raw = new Vector3(axis.x, 0f, axis.y);
        if (raw.magnitude < deadzone) raw = Vector3.zero;

        input = Vector3.ClampMagnitude(raw, 1f); // çapraz giderken hızlanmasın, analog kısmi eğimi korunsun

        if (dash != null && dash.WasPressedThisFrame()) dashQueued = true; // FixedUpdate'te işlenir
    }

    void FixedUpdate()
    {
        if (rb.isKinematic) return; // sinematik: BossFight tutuyor

        // Rotation constraint'i Inspector'dan işaretlemek editörü çökertiyor;
        // X/Z dönüşünü kodla kilitliyoruz (sadece Y etrafında dönebilir).
        rb.angularVelocity = Vector3.zero;
        rb.rotation = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
        rb.AddForce(Physics.gravity * (gravityScale - 1f), ForceMode.Acceleration);

        float dt = Time.fixedDeltaTime;
        float speed = HerdDirector.Instance.PlayerSpeed * SpeedMultiplier; // hız sınırı HerdDirector'da ayarlanır
        effectTimer -= dt;
        if (effectTimer > 0f) speed *= effectMultiplier;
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
                SnowFX.Burst(transform.position + Vector3.down * 0.5f, 12);
                Sfx.Play(Sfx.Id.Dash, 0.7f);
            }
        }

        if (dashTimer > 0f)
        {
            dashTimer -= dt;
            float s = dashTimer > 0f ? speed * dashSpeedMultiplier : speed; // bitince normal hızla devam
            rb.linearVelocity = new Vector3(dashDirection.x * s, vel.y, dashDirection.z * s);
            return;
        }

        // Bu adımın sonunda ulaşılacak yatay hız: tuş varsa ivmelen (analog yarım eğilirse ivme de yarım),
        // yoksa dur. Sınır sonuca uygulanır ki yüksek ivmede hız sınırı aşılmasın.
        // Oyun hızlandıkça ivme ve dönüş de artar, kontrol ağırlaşmasın
        float quick = Mathf.Lerp(1f, HerdDirector.Instance.SpeedScale, 0.7f);
        Vector3 next = input.sqrMagnitude > 0f
            ? flat + Steering.Acceleration(flat, input.normalized, acceleration * quick, brakeAcceleration * quick, turnAcceleration * quick) * (input.magnitude * dt)
            : Vector3.MoveTowards(flat, Vector3.zero, idleBrake * quick * dt);

        // Y'ye karışmıyoruz, yerçekimi serbest
        rb.AddForce(Vector3.ClampMagnitude(next, speed) - flat, ForceMode.VelocityChange);
    }
}
