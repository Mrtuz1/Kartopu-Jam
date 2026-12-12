using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// "Can" yerine hız: kartopu çarpınca oyuncu seviyesine göre yavaşlar ve geri itilir.
// Hız sıfırlanırsa oyun biter.
// Oyuncuya eklenir; hareketi Controls üzerinden etkiler (SpeedMultiplier, Knockback).
[RequireComponent(typeof(Controls))]
public class SnowballDamage : MonoBehaviour
{
    [Header("Yavaşlatma")]
    [Tooltip("Seviye 1..7 çarpınca kaybedilen hız (1 = tüm hız). Büyük top daha çok yavaşlatır.")]
    public float[] speedLoss = { 0.08f, 0.12f, 0.17f, 0.24f, 0.32f, 0.42f, 0.55f };
    [Tooltip("Saniyede geri kazanılan hız. 0 = kaybedilen hız geri gelmez.")]
    public float recoveryPerSecond = 0f;

    [Header("Geri itme")]
    public float knockbackSpeed = 7f;         // seviye 1
    public float knockbackPerLevel = 1.5f;    // her seviye için ek
    public float knockbackDuration = 0.25f;   // bu süre boyunca kontrol yok

    [Header("Vuruş sonrası")]
    public float invulnerability = 1f;        // bu süre içinde tekrar yavaşlamaz
    public float ballStun = 0.6f;             // çarpan top durur, hemen tekrar vurmasın

    public float SpeedLeft { get; private set; } = 1f; // 1 = tam hız, 0 = oyun bitti
    public bool IsGameOver => SpeedLeft <= 0f;

    public event Action<int> Hit;      // parametre: vuran topun seviyesi (ses/efekt için)
    public event Action GameOver;

    private Controls controls;
    private float safeUntil;

    void Awake()
    {
        controls = GetComponent<Controls>();
        Time.timeScale = 1f; // yeniden başlatınca donuk kalmasın
    }

    // Seviye, topun hacminden: 1 top = 1, 2 top = 2, 4 top = 3, 8 top = 4 ... en fazla 7
    public static int LevelOf(Momentum ball)
    {
        float scale = ball.transform.localScale.x;
        float merged = scale * scale * scale;
        return Mathf.Clamp(1 + Mathf.FloorToInt(Mathf.Log(merged, 2f) + 0.01f), 1, 7);
    }

    void OnCollisionEnter(Collision col) { TryHit(col); }
    void OnCollisionStay(Collision col) { TryHit(col); } // dokunulmazlık biterken hâlâ temas varsa

    void TryHit(Collision col)
    {
        if (IsGameOver || Time.time < safeUntil || controls.IsDashing) return;

        Momentum ball = col.gameObject.GetComponent<Momentum>();
        if (ball == null || ball.IsStunned) return; // duran (sersemlemiş) top zarar vermez

        int level = LevelOf(ball);
        SpeedLeft = Mathf.Max(0f, SpeedLeft - speedLoss[Mathf.Min(level, speedLoss.Length) - 1]);
        if (SpeedLeft < 0.001f) SpeedLeft = 0f;
        controls.SpeedMultiplier = SpeedLeft;
        safeUntil = Time.time + invulnerability;

        Vector3 away = transform.position - ball.transform.position;
        away.y = 0f;
        controls.Knockback(away.normalized * (knockbackSpeed + knockbackPerLevel * (level - 1)), knockbackDuration);
        ball.Stun(ballStun);

        Hit?.Invoke(level);
        if (IsGameOver) EndGame();
    }

    void EndGame()
    {
        Time.timeScale = 0f;
        controls.enabled = false;
        GameOver?.Invoke();
    }

    void Update()
    {
        if (!IsGameOver)
        {
            if (recoveryPerSecond > 0f && SpeedLeft < 1f)
            {
                SpeedLeft = Mathf.Min(1f, SpeedLeft + recoveryPerSecond * Time.deltaTime);
                controls.SpeedMultiplier = SpeedLeft;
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
        GUI.Box(new Rect(16, 16, 204, 26), GUIContent.none);
        GUI.color = Color.Lerp(Color.red, Color.cyan, SpeedLeft);
        GUI.DrawTexture(new Rect(18, 18, 200 * SpeedLeft, 22), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(24, 19, 200, 22), "Hız %" + Mathf.CeilToInt(SpeedLeft * 100));

        if (IsGameOver)
        {
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 36 };
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height),
                      "DONDUN!\nYeniden başlamak için R (gamepad: Start)", style);
        }
    }
}
