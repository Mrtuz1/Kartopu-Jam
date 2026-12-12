using System.Collections.Generic;
using UnityEngine;

// Haritanın rastgele yerlerinde power-up ve anti'leri çıkarır.
// Her türden birkaç tane baştan yaratılır; alınan ya da süresi dolan tekrar kullanılır.
public class PickupSpawner : MonoBehaviour
{
    [SerializeField] private Collider floor;          // zemin: doğma alanı ve yüksekliği
    [SerializeField] private Pickup[] prefabs;
    [SerializeField] private int copiesPerKind = 3;   // her türden aynı anda en fazla
    [SerializeField] private float interval = 2f;     // iki çıkış arası (sn)
    [SerializeField] private float lifetime = 25f;    // alınmazsa kaybolur
    [SerializeField] private float minPlayerDistance = 8f;

    [Header("Oyun sonu: sana top fırlatan ek çamurlar")]
    [SerializeField] private int lateStep = 4;            // ek çamurlar bu arena aşamasında başlar
    [SerializeField] private float lateInterval = 5f;     // başlangıçta iki ek çamur arası
    [SerializeField] private float lateMinInterval = 2.5f; // son aşamada (arena küçük: seyrek tut)
    [SerializeField] private float lateLifetime = 10f;    // kısa: hep sürünün şimdiki yönünde kalsınlar
    [SerializeField] private int lateCopies = 15;         // aynı anda en fazla ek çamur

    private const float Radius = 0.8f;
    private readonly List<Pickup> pool = new List<Pickup>();
    private readonly List<Pickup> free = new List<Pickup>();
    private readonly List<Pickup> lateMud = new List<Pickup>();
    private Camera cam;
    private float timer;
    private float lateTimer;
    private string message;
    private float messageUntil;

    void Start()
    {
        cam = Camera.main;
        foreach (Pickup prefab in prefabs)
        {
            for (int i = 0; i < copiesPerKind; i++) pool.Add(Create(prefab));

            if (prefab.kind == PickupKind.Mud)
                for (int i = 0; i < lateCopies; i++) lateMud.Add(Create(prefab));
        }
    }

    Pickup Create(Pickup prefab)
    {
        Pickup pickup = Instantiate(prefab, transform);
        pickup.spawner = this;
        pickup.gameObject.SetActive(false);
        return pickup;
    }

    void Update()
    {
        Transform player = HerdDirector.Instance.Target;
        if (player == null || GameProgress.Instance.State != GameProgress.Phase.Chase) return;

        SpawnAnywhere(player.position);
        SpawnLateMud(player.position);
    }

    // Her türden kutu, haritanın rastgele bir yerine
    void SpawnAnywhere(Vector3 player)
    {
        timer += Time.deltaTime;
        if (timer < interval) return;
        timer = 0f;

        free.Clear();
        foreach (Pickup p in pool)
            if (!p.gameObject.activeSelf) free.Add(p);
        if (free.Count == 0) return;

        Arena arena = Arena.Instance;
        if (TryFindPoint(arena.Center, arena.Half - 3f, arena.Half - 3f, player, minPlayerDistance, out Vector3 point))
            free[Random.Range(0, free.Count)].Show(point, lifetime);
    }

    // Çığın altında kalan kutular kaybolur
    public void ClearOutside()
    {
        foreach (var list in new[] { pool, lateMud })
            foreach (Pickup p in list)
                if (p.gameObject.activeSelf && !Arena.Instance.Contains(p.transform.position, 1f)) p.gameObject.SetActive(false);
    }

    public void ClearAll()
    {
        foreach (var list in new[] { pool, lateMud })
            foreach (Pickup p in list) p.gameObject.SetActive(false);
    }

    // Oyun ilerledikçe sıklaşan ek çamurlar: sürü ile oyuncunun arasına, toplar koşarken üstünden geçsin
    void SpawnLateMud(Vector3 player)
    {
        int step = GameProgress.Instance.Step;
        if (step < lateStep) return;

        lateTimer += Time.deltaTime;
        float wait = Mathf.Lerp(lateInterval, lateMinInterval, Mathf.InverseLerp(lateStep, GameProgress.Instance.StageCount, step));
        if (lateTimer < wait) return;
        lateTimer = 0f;

        Pickup mud = lateMud.Find(p => !p.gameObject.activeSelf);
        if (mud == null) return;

        Vector3 toHerd = HerdDirector.Instance.Centroid - player;
        toHerd.y = 0f;
        Vector3 center = player + toHerd.normalized * Random.Range(minPlayerDistance + 2f, minPlayerDistance + 10f);

        const float half = 4f;
        center = Arena.Instance.Clamp(center, half + 1f);

        if (TryFindPoint(center, half, half, player, minPlayerDistance, out Vector3 point))
            mud.Show(point, lateLifetime);
    }

    // Merkezin çevresindeki kutuda, engelsiz ve "avoid" noktasından uzak bir yer
    bool TryFindPoint(Vector3 center, float halfX, float halfZ, Vector3 avoid, float minDistance, out Vector3 point)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            point = new Vector3(center.x + Random.Range(-halfX, halfX),
                                floor.bounds.max.y + Radius,
                                center.z + Random.Range(-halfZ, halfZ));
            if (Vector2.Distance(new Vector2(point.x, point.z), new Vector2(avoid.x, avoid.z)) < minDistance) continue;
            if (!Physics.CheckSphere(point + Vector3.up * 0.05f, Radius, ~0, QueryTriggerInteraction.Ignore)) return true;
        }

        point = default;
        return false;
    }

    // Oyuncuyu uzaktaki rastgele bir köşeye taşır
    public void TeleportToFarCorner(Controls player)
    {
        Arena arena = Arena.Instance;
        float inset = arena.Half * 0.3f; // köşe noktası dağdan bu kadar içeride
        Rigidbody rb = player.GetComponent<Rigidbody>();

        var corners = new List<Vector3>();
        foreach (float x in new[] { -1f, 1f })
        {
            foreach (float z in new[] { -1f, 1f })
            {
                Vector3 corner = arena.Center + new Vector3(x, 0f, z) * (arena.Half - inset);
                corner.y = rb.position.y;
                if (Vector3.Distance(corner, rb.position) > arena.Half * 0.8f) corners.Add(corner);
            }
        }
        if (corners.Count == 0) return;

        Vector3 target = corners[Random.Range(0, corners.Count)];
        if (!TryFindPoint(target, inset * 0.6f, inset * 0.6f, rb.position, 0f, out Vector3 point)) return;

        point.y = rb.position.y;
        rb.position = point;
        player.transform.position = point;
        rb.linearVelocity = Vector3.zero;
        FindFirstObjectByType<CamFollow>().SetPlayer(player.gameObject); // kamera süzülmeden anında geçsin
    }

    public void Announce(string text)
    {
        message = text;
        messageUntil = Time.time + 1.5f;
    }

    // Geçici arayüz (asıl UI gelince silinebilir): yerdeki kutuların adları ve alınan etkinin yazısı
    void OnGUI()
    {
        if (GameMenu.IsOpen) return; // yazılar menünün üstüne binmesin

        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

        DrawLabels(pool, style);
        DrawLabels(lateMud, style);

        if (Time.time < messageUntil)
        {
            style.fontSize = 28;
            GUI.Label(new Rect(0f, 60f, Screen.width, 40f), message, style);
        }
    }

    void DrawLabels(List<Pickup> pickups, GUIStyle style)
    {
        foreach (Pickup p in pickups)
        {
            if (!p.gameObject.activeSelf) continue;
            Vector3 screen = cam.WorldToScreenPoint(p.transform.position);
            if (screen.z > 0f)
                GUI.Label(new Rect(screen.x - 50f, Screen.height - screen.y + 12f, 100f, 20f), p.Label, style);
        }
    }
}
