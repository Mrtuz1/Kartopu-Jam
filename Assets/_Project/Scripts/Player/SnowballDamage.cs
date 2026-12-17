using UnityEngine;

// "Can" yerine hız: kartopu çarpınca oyuncu geri itilir ve geçici olarak yavaşlar.
// Her vuruş yavaşlatma çarpanını artırır: max hız = normal × (1 - çarpan). Bir süre vurulmazsa
// çarpan yavaşça sıfıra iner. Toparlanamadan çarpan 1'e ulaşırsa (hız sıfır) oyun biter.
// Oyuncuya eklenir; hareketi Controls üzerinden etkiler (SpeedMultiplier, Knockback).
[RequireComponent(typeof(Controls))]
public class SnowballDamage : MonoBehaviour
{
    [Header("Yavaşlatma (geçici)")]
    [Tooltip("Seviye 1..7 çarpınca çarpana eklenen değer (0.08 = max hız %8 düşer). Vuruşlar toplanır.")]
    public float[] speedLoss = { 0.06f, 0.09f, 0.13f, 0.18f, 0.24f, 0.32f, 0.42f };
    [Tooltip("Son vuruştan sonra yavaşlık bu kadar saniye aynen kalır.")]
    public float slowDuration = 1.5f;
    [Tooltip("Süre bitince çarpan saniyede bu kadar azalır; hız yavaşça eski haline döner.")]
    public float recoveryPerSecond = 0.14f;

    [Header("Geri itme ve havaya fırlatma (knock-up)")]
    public float knockbackSpeed = 11f;        // yatay, seviye 1
    public float knockbackPerLevel = 2f;      // her seviye için ek
    public float knockUpSpeed = 8f;           // yukarı, seviye 1
    public float knockUpPerLevel = 0.5f;      // her seviye için ek (4. seviyeden sonra artmaz: duvarı aşmasın)
    public float knockbackDuration = 0.45f;   // bu süre boyunca kontrol yok

    [Header("Vuruş sonrası")]
    public float invulnerability = 1.3f;      // bu süre içinde tekrar yavaşlamaz

    private float slow;           // yavaşlatma çarpanı: 0 = tam hız, 1 = donduk (oyun biter)
    private float recoverAt;      // toparlanmanın başlayacağı an
    private bool IsGameOver => slow >= 1f;

    private Controls controls;
    private float safeUntil;

    // Hız çubuğu: gösterilen değer yumuşakça akar, kaybedilen kısım beyaz iz olarak geriden gelir
    private float barValue = 1f;
    private float barVelocity;
    private float barGhost = 1f;
    private float hitTime = -10f;
    private GUIStyle barStyle;

    void Awake()
    {
        controls = GetComponent<Controls>();
    }

    [HideInInspector] public float bumpSlow; // >0 iken engele çarpmak da yavaşlatır (final 3. fazı)
    private float nextBump;
    private const float MaxBumpSlow = 0.45f;

    void OnCollisionEnter(Collision col) { TryHit(col); TryBump(col); }
    void OnCollisionStay(Collision col) { TryHit(col); } // dokunulmazlık biterken hâlâ temas varsa

    void TryHit(Collision col)
    {
        if (IsGameOver || controls.IsDashing) return;

        Momentum ball = col.gameObject.GetComponent<Momentum>();
        if (ball == null || ball.IsStunned) return; // duran (sersemlemiş) top zarar vermez

        int level = ball.Tier;
        if (!Hit(level, ball.transform.position)) return;

        // Küçük top dağılır. Büyük top (T3+) ilerleme demek: silinmez, sersemleyip kalır.
        if (level < 3) ball.Despawn();
        else ball.Stun(1.4f);
    }

    // Seviye 1..7 vuruş: yavaşlatır, geri iter, havaya atar. Dokunulmazsa false döner.
    public bool Hit(int level, Vector3 from)
    {
        if (IsGameOver || Time.time < safeUntil || controls.IsDashing || GameProgress.Frozen) return false;

        AddSlow(speedLoss[Mathf.Clamp(level, 1, speedLoss.Length) - 1]);
        safeUntil = Time.time + invulnerability;

        Vector3 away = transform.position - from;
        away.y = 0f;
        Vector3 launch = away.normalized * (knockbackSpeed + knockbackPerLevel * (level - 1));
        launch.y = knockUpSpeed + knockUpPerLevel * Mathf.Min(level - 1, 3);
        controls.Knockback(launch, knockbackDuration);
        SnowFX.Burst(transform.position, 16);
        Sfx.Play(Sfx.Id.Hit);

        if (IsGameOver) EndGame();
        return true;
    }

    // Çığ kenarda yakaladı: içeri savurur ve yavaşlatır ama öldürmez
    public void CaughtByAvalanche(Vector3 inward)
    {
        if (IsGameOver) return;
        AddSlow(Mathf.Min(0.2f, Mathf.Max(0f, 0.9f - slow)));
        safeUntil = Time.time + invulnerability;
        controls.Knockback(inward * 14f + Vector3.up * 7f, knockbackDuration);
        SnowFX.Burst(transform.position, 24);
        Sfx.Play(Sfx.Id.Hit);
    }

    // Boss üstüne indi: dokunulmazlığa bakmaz, çok yavaşlatır (dash ile kaçılır)
    public void Crush(Vector3 from, float amount)
    {
        if (IsGameOver || controls.IsDashing || GameProgress.Frozen) return;
        AddSlow(amount);
        safeUntil = Time.time + invulnerability;

        Vector3 away = transform.position - from;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Vector3.back;
        controls.Knockback(away.normalized * 14f + Vector3.up * 8f, knockbackDuration);
        SnowFX.Burst(transform.position, 24);
        Sfx.Play(Sfx.Id.Hit);
        if (IsGameOver) EndGame();
    }

    // Kartopu gibi engele tosladın: sekersin ve yavaşlarsın
    void TryBump(Collision col)
    {
        if (bumpSlow <= 0f || IsGameOver || Time.time < nextBump) return;
        if (col.gameObject.GetComponent<Breakable>() == null) return;

        ContactPoint contact = col.GetContact(0);
        if (Mathf.Abs(Vector3.Dot(col.relativeVelocity, contact.normal)) < 3f) return; // sıyırmak sayılmaz

        nextBump = Time.time + 0.6f;
        if (slow < MaxBumpSlow) AddSlow(Mathf.Min(bumpSlow, MaxBumpSlow - slow)); // engeller tek başına dondurmasın
        Vector3 away = contact.normal;
        away.y = 0f;
        controls.Knockback(away.normalized * 7f + Vector3.up * 4f, 0.25f);
        SnowFX.Burst(contact.point, 12);
        Sfx.Play(Sfx.Id.Thud);
    }

    // Boss dövüşü ve her fazı tam hızla başlar
    public void Restore()
    {
        if (IsGameOver) return;
        slow = 0f;
        controls.SpeedMultiplier = 1f;
        safeUntil = Time.time + invulnerability;
    }

    void AddSlow(float amount)
    {
        slow += amount * GameProgress.Instance.DamageScale; // Kolay'da hafifler
        if (slow > 0.999f) slow = 1f;
        controls.SpeedMultiplier = 1f - slow;
        recoverAt = Time.time + slowDuration;
        hitTime = Time.time;
    }

    void EndGame()
    {
        controls.enabled = false;
        GameMenu.Instance.ShowGameOver(); // oyunu da durdurur
    }

    void Update()
    {
        if (!IsGameOver && slow > 0f && Time.time >= recoverAt)
        {
            slow = Mathf.MoveTowards(slow, 0f, recoveryPerSecond * GameProgress.Instance.RecoveryScale * Time.deltaTime);
            controls.SpeedMultiplier = 1f - slow;
        }
        AnimateBar(1f - slow, Time.deltaTime);
    }

    void AnimateBar(float target, float dt)
    {
        if (dt <= 0f) return;
        barValue = Mathf.SmoothDamp(barValue, target, ref barVelocity, 0.16f);
        if (barGhost < barValue) barGhost = barValue;
        else if (Time.time > hitTime + 0.35f) barGhost = Mathf.MoveTowards(barGhost, barValue, 0.6f * dt);
    }

    // Geçici arayüz (asıl HUD gelince silinebilir): hız çubuğu
    void OnGUI()
    {
        if (GameMenu.IsOpen || GameProgress.Frozen || Event.current.type != EventType.Repaint) return;

        float unit = Screen.height / 1080f;
        float shake = Mathf.Clamp01(1f - (Time.time - hitTime) / 0.3f);
        var back = new Rect(28f * unit + Mathf.Sin(Time.time * 70f) * 9f * unit * shake, 28f * unit, 360f * unit, 36f * unit);
        float border = 5f * unit;
        var inner = new Rect(back.x + border, back.y + border, back.width - border * 2f, back.height - border * 2f);

        Color low = new Color(1f, 0.28f, 0.22f), mid = new Color(1f, 0.72f, 0.16f), high = new Color(0.2f, 0.82f, 1f);
        Color fill = barValue > 0.5f ? Color.Lerp(mid, high, (barValue - 0.5f) * 2f) : Color.Lerp(low, mid, barValue * 2f);

        Rounded(back, new Color(0.08f, 0.13f, 0.27f, 0.85f));
        Rounded(Part(inner, barGhost), new Color(1f, 1f, 1f, 0.8f));
        Rounded(Part(inner, barValue), fill);
        Rounded(new Rect(inner.x + border, inner.y + border * 0.5f, Mathf.Max(0f, Part(inner, barValue).width - border * 2f), inner.height * 0.28f),
                new Color(1f, 1f, 1f, 0.35f)); // parlak şerit

        // üstte kar şapkası, dolgunun ucunda yuvarlanan kartopu
        GUI.DrawTexture(new Rect(back.x - 2f * unit, back.y - 12f * unit, back.width + 4f * unit, 27f * unit), Hud.SnowCap);
        Hud.Icon(Hud.BallIcon, new Vector2(Part(inner, barValue).xMax, inner.center.y), 46f * unit, Claymation.Now * 420f * barValue, Color.white);

        if (barStyle == null) barStyle = new GUIStyle(GUI.skin.label) { font = Hud.TextFont, alignment = TextAnchor.MiddleLeft };
        barStyle.fontSize = Mathf.RoundToInt(28f * unit);
        var text = new Rect(back.x + 16f * unit, back.y, back.width, back.height);
        string label = "SPEED  " + Mathf.RoundToInt(barValue * 100f) + "%";
        text.y += 2f * unit; // kar şapkasının altında kalsın
        Hud.Outlined(text, label, barStyle);
    }

    static Rect Part(Rect full, float ratio)
    {
        return new Rect(full.x, full.y, full.width * Mathf.Clamp01(ratio), full.height);
    }

    static void Rounded(Rect rect, Color color)
    {
        if (rect.width < 1f) return;
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, rect.height * 0.5f);
    }
}
