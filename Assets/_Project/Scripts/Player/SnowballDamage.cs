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
    public float[] speedLoss = { 0.08f, 0.12f, 0.17f, 0.24f, 0.32f, 0.42f, 0.55f };
    [Tooltip("Son vuruştan sonra yavaşlık bu kadar saniye aynen kalır.")]
    public float slowDuration = 2f;
    [Tooltip("Süre bitince çarpan saniyede bu kadar azalır; hız yavaşça eski haline döner.")]
    public float recoveryPerSecond = 0.1f;

    [Header("Geri itme ve havaya fırlatma (knock-up)")]
    public float knockbackSpeed = 11f;        // yatay, seviye 1
    public float knockbackPerLevel = 2f;      // her seviye için ek
    public float knockUpSpeed = 8f;           // yukarı, seviye 1
    public float knockUpPerLevel = 0.5f;      // her seviye için ek (4. seviyeden sonra artmaz: duvarı aşmasın)
    public float knockbackDuration = 0.45f;   // bu süre boyunca kontrol yok

    [Header("Vuruş sonrası")]
    public float invulnerability = 1f;        // bu süre içinde tekrar yavaşlamaz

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

    // Seviye, topun büyüklüğünden: 1 top = 1, 2 top = 2, 4 top = 3, 8 top = 4 ... en fazla 7
    static int LevelOf(Momentum ball)
    {
        return Mathf.Clamp(1 + Mathf.FloorToInt(Mathf.Log(ball.Size, 2f) + 0.01f), 1, 7);
    }

    void OnCollisionEnter(Collision col) { TryHit(col); }
    void OnCollisionStay(Collision col) { TryHit(col); } // dokunulmazlık biterken hâlâ temas varsa

    void TryHit(Collision col)
    {
        if (IsGameOver || Time.time < safeUntil || controls.IsDashing) return;

        Momentum ball = col.gameObject.GetComponent<Momentum>();
        if (ball == null || ball.IsStunned) return; // duran (sersemlemiş) top zarar vermez

        int level = LevelOf(ball);
        slow += speedLoss[Mathf.Min(level, speedLoss.Length) - 1];
        if (slow > 0.999f) slow = 1f;
        controls.SpeedMultiplier = 1f - slow;
        recoverAt = Time.time + slowDuration;
        safeUntil = Time.time + invulnerability;

        Vector3 away = transform.position - ball.transform.position;
        away.y = 0f;
        Vector3 launch = away.normalized * (knockbackSpeed + knockbackPerLevel * (level - 1));
        launch.y = knockUpSpeed + knockUpPerLevel * Mathf.Min(level - 1, 3);
        controls.Knockback(launch, knockbackDuration);
        SnowFX.Burst(transform.position, 16);
        hitTime = Time.time;
        ball.Despawn(); // çarpan top kaybolur (havuza döner)

        if (IsGameOver) EndGame();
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
            slow = Mathf.MoveTowards(slow, 0f, recoveryPerSecond * Time.deltaTime);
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
        if (GameMenu.IsOpen || Event.current.type != EventType.Repaint) return;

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

        if (barStyle == null) barStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        barStyle.fontSize = Mathf.RoundToInt(22f * unit);
        var text = new Rect(back.x + 16f * unit, back.y, back.width, back.height);
        string label = "HIZ  %" + Mathf.RoundToInt(barValue * 100f);
        barStyle.normal.textColor = new Color(0f, 0f, 0f, 0.55f);
        GUI.Label(new Rect(text.x + 2f * unit, text.y + 2f * unit, text.width, text.height), label, barStyle);
        barStyle.normal.textColor = Color.white;
        GUI.Label(text, label, barStyle);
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
