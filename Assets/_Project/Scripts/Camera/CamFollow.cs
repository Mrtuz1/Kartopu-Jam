using UnityEngine;
using UnityEngine.InputSystem;

// Eğik açılı takip kamerası.
//  - Oyuncuyu biraz arkadan izler; dash atınca daha çok geride kalır ve görüş açısı açılır.
//  - Toplar uzaklaştıkça yumuşakça geri çekilir, yakındayken detaylar görünsün diye yaklaşır.
//  - Ekran dışında kalan birleşmiş toplar kenarda işaretlenir.
// C (gamepad: Y/Üçgen) ile yakınlık seviyeleri arasında geçer.
[RequireComponent(typeof(Camera))]
public class CamFollow : MonoBehaviour
{
    [SerializeField] private InputActionAsset actions; // PlayerControls.inputactions

    [Header("Görünüm")]
    [Tooltip("90 = tam tepeden. Küçüldükçe daha yandan bakar.")]
    [Range(35f, 90f)] [SerializeField] private float pitch = 52f;
    [Tooltip("Oyuncuya uzaklık seviyeleri. C tuşu sıradakine geçer.")]
    [SerializeField] private float[] distances = { 24f, 31f, 19f };
    [Tooltip("Oyuncu ekranın ortasının biraz üstünde dursun: alttan gelenler de görünsün.")]
    [SerializeField] private float screenOffset = 1.5f;

    [Header("Takip")]
    [SerializeField] private float followTime = 0.22f;  // ne kadar büyükse o kadar geriden gelir
    [SerializeField] private float dashFollowTime = 0.42f;
    [SerializeField] private float maxLag = 6f;         // oyuncu ekrandan kaçmasın
    [SerializeField] private float dashFovKick = 7f;

    [Header("Otomatik geri çekilme")]
    [SerializeField] private float maxExtraDistance = 9f;
    [Tooltip("En yakın topların ortalama uzaklığı bu aralıkta büyürken kamera geri çekilir.")]
    [SerializeField] private Vector2 spreadRange = new Vector2(9f, 22f);
    [SerializeField] private int spreadBalls = 12;

    // Seçili uzaklık seviyesi (ayarlar menüsü de kullanır)
    public int ZoomIndex
    {
        get { return index; }
        set
        {
            index = distances.Length > 0 ? value % distances.Length : 0;
            snapped = false; // oyun durmuşken de hemen görünsün
        }
    }
    public float Distance => distances.Length > 0 ? distances[index] : 0f;

    private static readonly int PlayerViewId = Shader.PropertyToID("_KartopuPlayer");

    private Camera cam;
    private Transform player; // Spawner SetPlayer ile verir
    private Controls controls;
    private InputAction cycleCamera;
    private int index;
    private bool snapped;
    private float groundHeight;
    private float baseFov;
    private float fovKick;
    private float lagTime;
    private float extra;
    private float extraVelocity;
    private Vector3 focus;
    private Vector3 focusVelocity;
    private float[] nearest = new float[0];
    private Texture2D marker;

    void Awake()
    {
        cam = GetComponent<Camera>();
        baseFov = cam.fieldOfView;
        lagTime = followTime;
        if (actions != null) cycleCamera = actions.FindAction("Player/CycleCamera", true);
    }

    void OnEnable() { cycleCamera?.Enable(); }

    void OnDisable()
    {
        cycleCamera?.Disable();
        Shader.SetGlobalVector(PlayerViewId, Vector4.zero);
    }

    private float shakeAmount;
    private float shakeUntil;
    private bool framed;      // sinematikte sabit bir noktaya bakar
    private Vector3 framePoint;
    private float frameDistance;

    // Çığ, bina yıkılması gibi anlar
    public void Shake(float amount, float seconds)
    {
        if (Time.time < shakeUntil && shakeAmount > amount) return;
        shakeAmount = amount;
        shakeUntil = Time.time + seconds;
    }

    public void Frame(Vector3 point, float distance)
    {
        framed = true;
        framePoint = point;
        frameDistance = distance;
    }

    public void Release() { framed = false; }

    // Spawner oyuncuyu doğurunca kameraya hedefi buradan verir
    public void SetPlayer(GameObject newPlayer)
    {
        if (player != newPlayer.transform) groundHeight = newPlayer.transform.position.y; // ışınlanma havada olabilir
        player = newPlayer.transform;
        controls = newPlayer.GetComponent<Controls>();
        snapped = false;
    }

    void Update()
    {
        if (cycleCamera != null && cycleCamera.WasPressedThisFrame() && !GameMenu.BlocksInput && distances.Length > 0)
            index = (index + 1) % distances.Length;
    }

    // Oyuncu hareket ettikten sonra takip et, titreme olmasın
    void LateUpdate()
    {
        if (player == null || distances.Length == 0) return;

        Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
        Vector3 goal = framed ? framePoint : player.position + Vector3.back * screenOffset;
        goal.y = groundHeight; // oyuncu havaya fırlayınca kamera yükselmesin, sıçrama belli olsun
        bool dashing = !framed && controls != null && controls.IsDashing;
        float dt = Time.deltaTime;

        if (!snapped)
        {
            focus = goal; // ilk karede direkt oyuncuya git
            focusVelocity = Vector3.zero;
            snapped = true;
        }
        else if (dt > 0f)
        {
            // Dash'te kamera hemen yetişmez; sonra yavaşça normale döner
            lagTime = dashing ? dashFollowTime : Mathf.MoveTowards(lagTime, followTime, dt * 0.4f);
            focus = Vector3.SmoothDamp(focus, goal, ref focusVelocity, framed ? 0.5f : lagTime);
            if (!framed) focus = goal + Vector3.ClampMagnitude(focus - goal, Mathf.Max(maxLag, (focus - goal).magnitude - 30f * dt));

            fovKick = Mathf.MoveTowards(fovKick, dashing ? dashFovKick : 0f, dt * (dashing ? 60f : 18f));
            // Sinematikte verilen uzaklığa süzül, oyunda sürünün yayılmasına göre geri çekil
            float wanted = framed ? frameDistance - Distance : ExtraDistance();
            extra = Mathf.SmoothDamp(extra, wanted, ref extraVelocity, framed ? 0.5f : 0.9f);
        }

        // Oyun hızlandıkça görüş açısı genişler: hız hissi
        HerdDirector herd = HerdDirector.Instance;
        float speedFov = herd != null ? Mathf.Clamp((herd.HerdSpeed - herd.startSpeed) * 1.5f, 0f, 10f) : 0f;
        cam.fieldOfView = baseFov + fovKick + speedFov;
        transform.rotation = rot;
        transform.position = focus - rot * Vector3.forward * (Distance + extra);
        if (Time.time < shakeUntil)
            transform.position += (transform.right * (Mathf.PerlinNoise(Time.time * 25f, 0f) - 0.5f)
                                 + transform.up * (Mathf.PerlinNoise(0f, Time.time * 25f) - 0.5f)) * (shakeAmount * 2f);

        // Oyuncuyu kapatan engeller seyrelsin (bkz. Clay.shader)
        Vector3 chest = player.position + Vector3.up * 0.5f;
        Vector3 view = cam.WorldToViewportPoint(chest);
        Shader.SetGlobalVector(PlayerViewId, new Vector4(view.x, view.y, view.z, 0.12f));
    }

    // En yakın birkaç top ne kadar yayılmışsa kamera o kadar geri çekilir
    float ExtraDistance()
    {
        int count = Momentum.Active.Count;
        if (count == 0) return 0f;

        if (nearest.Length < count) nearest = new float[Mathf.Max(count, 160)];
        for (int i = 0; i < count; i++)
            nearest[i] = Vector3.Distance(Momentum.Active[i].transform.position, player.position);
        System.Array.Sort(nearest, 0, count);

        int used = Mathf.Min(spreadBalls, count);
        float sum = 0f;
        for (int i = 0; i < used; i++) sum += nearest[i];
        return Mathf.InverseLerp(spreadRange.x, spreadRange.y, sum / used) * maxExtraDistance;
    }

    // Uzakta birleşen toplar gözden kaçmasın: ekran dışındakiler kenarda nokta olarak görünür
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || player == null || GameMenu.IsOpen || GameProgress.Frozen) return;
        if (marker == null) marker = CreateDot(64);

        float unit = Screen.height / 1080f;
        float margin = 28f * unit;
        foreach (Momentum ball in Momentum.Active)
        {
            int size = ball.Size;
            if (size < 2) continue;

            Vector3 v = cam.WorldToViewportPoint(ball.transform.position);
            if (v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f) continue;

            var dir = new Vector2(v.x - 0.5f, v.y - 0.5f);
            if (v.z < 0f) dir = -dir; // kameranın arkasındaysa yön ters döner
            float scale = 0.5f / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y), 0.0001f);
            dir *= scale;

            float x = Mathf.Clamp((0.5f + dir.x) * Screen.width, margin, Screen.width - margin);
            float y = Mathf.Clamp((0.5f - dir.y) * Screen.height, margin, Screen.height - margin);
            if (y < 110f * unit && (x < 420f * unit || Mathf.Abs(x - Screen.width * 0.5f) < 200f * unit))
                y = 110f * unit; // hız çubuğunun ve tier göstergesinin üstüne binmesin
            float r = (7f + 2f * Mathf.Min(size, 12)) * unit;

            GUI.color = new Color(0.1f, 0.2f, 0.4f, 0.85f);
            GUI.DrawTexture(new Rect(x - r - 3f * unit, y - r - 3f * unit, (r + 3f * unit) * 2f, (r + 3f * unit) * 2f), marker);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x - r, y - r, r * 2f, r * 2f), marker);
        }
        GUI.color = Color.white;
    }

    static Texture2D CreateDot(int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(half - d)));
            }
        texture.Apply();
        return texture;
    }
}
