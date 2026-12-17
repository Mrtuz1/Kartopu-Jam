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

    private static Font textFont;
    // Bütün göstergelerin yazı tipi (menününki prefab'da)
    public static Font TextFont => textFont != null ? textFont : textFont = Resources.Load<Font>("Fonts/KartopuHand-Regular");

    // Kar temalı simgeler (docs/arayuz_cizimleri.py üretir)
    private static Texture2D ball, cap, flake;
    public static Texture2D BallIcon => ball != null ? ball : ball = Resources.Load<Texture2D>("UI/ui_ball");
    public static Texture2D SnowCap => cap != null ? cap : cap = Resources.Load<Texture2D>("UI/ui_cap");
    public static Texture2D FlakeIcon => flake != null ? flake : flake = Resources.Load<Texture2D>("UI/ui_flake");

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
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = TextFont, wordWrap = false };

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
            style.fontSize = Mathf.RoundToInt(70f * unit);
            float y = bars > 0.5f ? Screen.height * 0.16f : Screen.height * 0.2f;
            var rect = new Rect(0f, y, Screen.width, 90f * unit);
            // Punto sabit, yazı ölçeklenir: her karede yeni punto üretmek harf dokusunu anlık bozuyordu
            Matrix4x4 normal = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), rect.center);
            Outlined(rect, banner, style);
            float half = style.CalcSize(new GUIContent(banner)).x * 0.5f + 46f * unit;
            float turn = Claymation.Now * 90f;
            var ice = new Color(0.22f, 0.5f, 0.92f); // beyaz tane karda kaybolur
            Icon(FlakeIcon, new Vector2(rect.center.x - half, rect.center.y), 56f * unit, -turn, ice);
            Icon(FlakeIcon, new Vector2(rect.center.x + half, rect.center.y), 56f * unit, turn, ice);
            GUI.matrix = normal;
        }

        if (progress.State == GameProgress.Phase.Chase && progress.RunTime < hintSeconds)
        {
            style.fontSize = Mathf.RoundToInt(36f * unit);
            float y = Screen.height - 190f * unit;
            Outlined(new Rect(0f, y, Screen.width, 48f * unit), "Dodge the snowballs and crash them into obstacles: a fast ball hitting a stopped one merges with it.", style);
            Outlined(new Rect(0f, y + 48f * unit, Screen.width, 48f * unit), "Build a level " + progress.LevelCount + " ball to reach the finale. Each new level brings an avalanche that shrinks the arena!", style);
            style.fontSize = Mathf.RoundToInt(32f * unit);
            Outlined(new Rect(0f, y + 100f * unit, Screen.width, 44f * unit), "Move: WASD / left stick      Dash: Space / A      Camera: C / Y", style);
        }
    }

    // Üst ortada: ulaşılan seviyeler ve sıradaki seviyeye en büyük topun ilerlemesi
    void DrawTier(GameProgress progress, float unit, GUIStyle style)
    {
        int count = progress.LevelCount;
        float size = 34f * unit, gap = 8f * unit;
        float total = count * size + (count - 1) * gap;
        float x = (Screen.width - total) * 0.5f, y = 22f * unit;
        var dark = new Color(0.08f, 0.13f, 0.27f, 0.85f);

        for (int i = 0; i < count; i++)
        {
            float grow = i * 1.6f * unit; // büyük seviye büyük daire
            var r = new Rect(x + i * (size + gap) - grow * 0.5f, y - grow * 0.5f, size + grow, size + grow);
            Icon(BallIcon, r.center, r.width, 0f, i < progress.Tier ? Color.white : EmptyBall);
        }

        int biggest = 1;
        foreach (Momentum ball in Momentum.Active) biggest = Mathf.Max(biggest, ball.Size);
        int next = progress.SizeOfLevel(progress.Tier + 1);

        var bar = new Rect(x, y + size + 14f * unit, total, 14f * unit);
        Rounded(bar, dark);
        int current = progress.SizeOfLevel(progress.Tier);
        float ratio = Mathf.Clamp01((biggest - current) / (float)(next - current)); // yeni seviyede çubuk boştan başlar
        Rounded(new Rect(bar.x + 3f * unit, bar.y + 3f * unit, (bar.width - 6f * unit) * ratio, bar.height - 6f * unit), new Color(0.2f, 0.82f, 1f));
        // çubuğun ucunda yuvarlanan kartopu
        Icon(BallIcon, new Vector2(bar.x + 3f * unit + (bar.width - 6f * unit) * ratio, bar.center.y), 30f * unit, ratio * 900f, Color.white);

        style.fontSize = Mathf.RoundToInt(26f * unit);
        Outlined(new Rect(x - 100f * unit, bar.yMax + 2f * unit, total + 200f * unit, 34f * unit),
                 "LEVEL " + progress.Tier + " / " + count + "   ·   biggest ball " + Mathf.Min(biggest, next) + " / " + next, style);
    }

    public static readonly Color EmptyBall = new Color(0.2f, 0.3f, 0.52f, 0.85f); // boş yuva

    public static void Icon(Texture2D texture, Vector2 center, float size, float angle, Color tint)
    {
        Matrix4x4 normal = GUI.matrix;
        Color previous = GUI.color;
        if (angle != 0f) GUIUtility.RotateAroundPivot(angle, center);
        GUI.color = tint;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), texture);
        GUI.color = previous;
        GUI.matrix = normal;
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
