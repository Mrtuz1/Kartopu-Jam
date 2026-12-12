using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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

    [Header("Geri itme")]
    public float knockbackSpeed = 7f;         // seviye 1
    public float knockbackPerLevel = 1.5f;    // her seviye için ek
    public float knockbackDuration = 0.25f;   // bu süre boyunca kontrol yok

    [Header("Vuruş sonrası")]
    public float invulnerability = 1f;        // bu süre içinde tekrar yavaşlamaz

    private float slow;           // yavaşlatma çarpanı: 0 = tam hız, 1 = donduk (oyun biter)
    private float recoverAt;      // toparlanmanın başlayacağı an
    private bool IsGameOver => slow >= 1f;

    private Controls controls;
    private float safeUntil;

    void Awake()
    {
        controls = GetComponent<Controls>();
        Time.timeScale = 1f; // yeniden başlatınca donuk kalmasın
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
        controls.Knockback(away.normalized * (knockbackSpeed + knockbackPerLevel * (level - 1)), knockbackDuration);
        ball.Despawn(); // çarpan top kaybolur (havuza döner)

        if (IsGameOver) EndGame();
    }

    void EndGame()
    {
        Time.timeScale = 0f;
        controls.enabled = false;
    }

    void Update()
    {
        if (!IsGameOver)
        {
            if (slow > 0f && Time.time >= recoverAt)
            {
                slow = Mathf.MoveTowards(slow, 0f, recoveryPerSecond * Time.deltaTime);
                controls.SpeedMultiplier = 1f - slow;
            }
            return;
        }

        bool restart = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                       || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        if (restart)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    // Geçici arayüz (asıl UI gelince silinebilir): hız çubuğu ve oyun sonu yazısı
    void OnGUI()
    {
        float speedLeft = 1f - slow;
        GUI.Box(new Rect(16, 16, 204, 26), GUIContent.none);
        GUI.color = Color.Lerp(Color.red, Color.cyan, speedLeft);
        GUI.DrawTexture(new Rect(18, 18, 200 * speedLeft, 22), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(24, 19, 200, 22), "Hız %" + Mathf.CeilToInt(speedLeft * 100));

        if (IsGameOver)
        {
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 36 };
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height),
                      "DONDUN!\nYeniden başlamak için R (gamepad: Start)", style);
        }
    }
}
