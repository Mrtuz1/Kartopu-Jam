using UnityEngine;

// Oyun içi göstergeler: tier ilerlemesi, duyurular, sinematik şeritleri ve "nasıl oynanır" ipucu.
public class Hud : MonoBehaviour
{
    [SerializeField] private float hintSeconds = 14f; // oyun başında ipucu bu kadar kalır

    private static Hud instance;
    private string banner;
    private float bannerStart;
    private float bannerEnd;
    private bool letterbox;
    private float bars; // 0 = yok, 1 = tam inmiş

    void Awake() { instance = this; }

    public static void Banner(string text, float seconds)
    {
        if (instance == null) return;
        instance.banner = text;
        instance.bannerStart = Time.time;
        instance.bannerEnd = Time.time + seconds;
    }

    public static void Letterbox(bool on)
    {
        if (instance != null) instance.letterbox = on;
    }

    void Update()
    {
        bars = Mathf.MoveTowards(bars, letterbox ? 1f : 0f, Time.deltaTime * 2.5f);
    }

    void OnGUI()
    {
        GameProgress progress = GameProgress.Instance;
        if (GameMenu.IsOpen || progress == null) return;
        GUI.depth = -10; // diğer göstergelerin üstünde

        float unit = Screen.height / 1080f;
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };

        if (bars > 0f)
        {
            float h = Screen.height * 0.12f * bars;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        if (progress.State == GameProgress.Phase.Chase) DrawTier(progress, unit, style);

        if (Time.time < bannerEnd)
        {
            float pop = 1f + Mathf.Max(0f, 0.25f - (Time.time - bannerStart)) * 1.6f; // belirirken zıplar
            style.fontSize = Mathf.RoundToInt(58f * unit * pop);
            float y = bars > 0.5f ? Screen.height * 0.16f : Screen.height * 0.2f;
            Outlined(new Rect(0f, y, Screen.width, 90f * unit), banner, style);
        }

        if (progress.State == GameProgress.Phase.Chase && progress.RunTime < hintSeconds)
        {
            style.fontSize = Mathf.RoundToInt(32f * unit);
            float y = Screen.height - 190f * unit;
            Outlined(new Rect(0f, y, Screen.width, 44f * unit), "Kartoplarından kaç, onları engele ve dağa çarptır: duran topa hızlı çarpan top birleşir.", style);
            Outlined(new Rect(0f, y + 48f * unit, Screen.width, 44f * unit), "7. seviye topu oluştur, finale ulaş. Her yeni seviyede çığ iner ve alan daralır!", style);
            style.fontSize = Mathf.RoundToInt(26f * unit);
            Outlined(new Rect(0f, y + 100f * unit, Screen.width, 40f * unit), "Hareket: WASD / sol analog      Dash: Space / A      Kamera: C / Y", style);
        }
    }

    // Üst ortada: ulaşılan seviyeler ve sıradaki seviyeye en büyük topun ilerlemesi
    void DrawTier(GameProgress progress, float unit, GUIStyle style)
    {
        const int count = GameProgress.MaxTier;
        float size = 26f * unit, gap = 10f * unit;
        float total = count * size + (count - 1) * gap;
        float x = (Screen.width - total) * 0.5f, y = 26f * unit;
        var dark = new Color(0.08f, 0.13f, 0.27f, 0.85f);

        for (int i = 0; i < count; i++)
        {
            float grow = i * 1.6f * unit; // büyük seviye büyük daire
            var r = new Rect(x + i * (size + gap) - grow * 0.5f, y - grow * 0.5f, size + grow, size + grow);
            Rounded(r, dark);
            if (i < progress.Tier)
                Rounded(new Rect(r.x + 4f * unit, r.y + 4f * unit, r.width - 8f * unit, r.height - 8f * unit), Color.white);
        }

        int biggest = 1;
        foreach (Momentum ball in Momentum.Active) biggest = Mathf.Max(biggest, ball.Size);
        int next = GameProgress.SizeOfTier(progress.Tier + 1);

        var bar = new Rect(x, y + size + 14f * unit, total, 14f * unit);
        Rounded(bar, dark);
        int current = GameProgress.SizeOfTier(progress.Tier);
        float ratio = Mathf.Clamp01((biggest - current) / (float)(next - current)); // yeni seviyede çubuk boştan başlar
        Rounded(new Rect(bar.x + 3f * unit, bar.y + 3f * unit, (bar.width - 6f * unit) * ratio, bar.height - 6f * unit), new Color(0.2f, 0.82f, 1f));

        style.fontSize = Mathf.RoundToInt(20f * unit);
        Outlined(new Rect(x - 100f * unit, bar.yMax + 2f * unit, total + 200f * unit, 28f * unit),
                 "SEVİYE " + progress.Tier + " / " + count + "   ·   en büyük top " + Mathf.Min(biggest, next) + " / " + next, style);
    }

    public static void Rounded(Rect rect, Color color)
    {
        if (rect.width < 1f) return;
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, rect.height * 0.5f);
    }

    // Karda da okunsun diye koyu kenarlı beyaz yazı
    public static void Outlined(Rect rect, string text, GUIStyle style)
    {
        float d = Mathf.Max(1.5f, style.fontSize * 0.07f);
        style.normal.textColor = new Color(0.08f, 0.13f, 0.27f, 0.95f);
        foreach (var offset in new[] { new Vector2(-d, 0f), new Vector2(d, 0f), new Vector2(0f, -d), new Vector2(0f, d), new Vector2(d, d) })
            GUI.Label(new Rect(rect.x + offset.x, rect.y + offset.y, rect.width, rect.height), text, style);
        style.normal.textColor = Color.white;
        GUI.Label(rect, text, style);
    }
}
