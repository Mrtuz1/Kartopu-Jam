using System.Collections;
using UnityEngine;

// Dağlarla çevrili kare arena.
//  - Sınır: görünmeyen dört duvar ("Block": çarpan top durur, birleşme kenarda da çalışır).
//  - Görünüm: kodla üretilen kil dağ halkası; kameraya yakın (güney) kenar alçak.
//  - Yeni aşamada çığ iner: uyarı, sonra dağ içeri yürür ve arena daralır.
[DefaultExecutionOrder(-90)]
public class Arena : MonoBehaviour
{
    public static Arena Instance { get; private set; }

    [SerializeField] private Collider floor;
    [SerializeField] private Material snowMaterial;
    [SerializeField] private Material farSnowMaterial;
    [SerializeField] private Material rockMaterial;
    [SerializeField] private Material treeMaterial;
    [SerializeField] private Material mountainSnowMaterial; // dağ ve çığ karı (yoğrulma izi dağ boyunda)

    [Header("Dağ yüksekliği")]
    [SerializeField] private float northHeight = 8f;
    [SerializeField] private float sideHeight = 5f;
    [SerializeField] private float southHeight = 1.8f; // kamera tarafı alçak kalsın, oyuncuyu kapatmasın

    [Header("Çığ")]
    [SerializeField] private float warningTime = 2.5f;
    [SerializeField] private float slideTime = 3f;

    public float Half { get; private set; }
    public Vector3 Center { get; private set; }
    public float GroundY { get; private set; }

    private readonly BoxCollider[] walls = new BoxCollider[4];
    private Transform[] sides;
    private Transform[] waves;
    private float target;
    private Coroutine slide;
    private bool playerCaught;

    void Awake()
    {
        Instance = this;
        Bounds b = floor.bounds;
        Center = new Vector3(b.center.x, b.max.y, b.center.z);
        GroundY = b.max.y;
        Half = target = GameProgress.Instance.Current.arenaSize * 0.5f;

        var look = new MountainRange.Look
        {
            snow = mountainSnowMaterial != null ? mountainSnowMaterial : snowMaterial, farSnow = farSnowMaterial, rock = rockMaterial, tree = treeMaterial,
            north = northHeight, side = sideHeight, south = southHeight
        };
        sides = MountainRange.Build(transform, look, Half, out waves);
        foreach (Transform side in sides) Stepped.Add(side);        // çığ kayarken dağlar da adım adım
        foreach (Transform wave in waves) Stepped.Add(wave, true);
        CreateBackdrop();
        for (int i = 0; i < walls.Length; i++)
        {
            var wall = new GameObject("BorderWall") { tag = "Block" };
            wall.transform.SetParent(transform);
            walls[i] = wall.AddComponent<BoxCollider>();
        }
        Apply(0f);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start() { GameProgress.Instance.StepChanged += OnStep; }

    public bool Contains(Vector3 p, float margin)
    {
        return Mathf.Abs(p.x - Center.x) <= Half - margin && Mathf.Abs(p.z - Center.z) <= Half - margin;
    }

    public Vector3 Clamp(Vector3 p, float margin)
    {
        float limit = Mathf.Max(0f, Half - margin);
        p.x = Mathf.Clamp(p.x, Center.x - limit, Center.x + limit);
        p.z = Mathf.Clamp(p.z, Center.z - limit, Center.z + limit);
        return p;
    }

    void OnStep(int step)
    {
        ShrinkTo(GameProgress.Instance.Current.arenaSize * 0.5f, true);
    }

    // Arenayı yeni boyuta indirir; warn: önce uyarı ver
    public void ShrinkTo(float half, bool warn)
    {
        target = Mathf.Min(half, Half);
        if (slide != null) StopCoroutine(slide);
        slide = StartCoroutine(Slide(warn));
    }

    IEnumerator Slide(bool warn)
    {
        CamFollow cam = FindFirstObjectByType<CamFollow>();
        if (warn)
        {
            Hud.Banner("AVALANCHE INCOMING!", warningTime + slideTime * 0.6f);
            Sfx.AvalancheWarning();
            for (float t = 0f; t < warningTime; t += Time.deltaTime)
            {
                if (cam != null) cam.Shake(0.12f, 0.1f);
                Puff(1, 2);
                yield return null;
            }
        }

        float from = Half;
        playerCaught = false;
        for (float t = 0f; t < slideTime; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / slideTime);
            Half = Mathf.Lerp(from, target, u);
            Apply(Mathf.Sin(u * Mathf.PI));
            Sweep();
            Puff(3, 4);
            if (cam != null) cam.Shake(0.3f, 0.1f);
            yield return null;
        }

        Half = target;
        Apply(0f);
        Sweep();
        FindFirstObjectByType<ObstacleSpawner>().SetTarget(GameProgress.Instance.Current.obstacles);
        slide = null;
    }

    // Kenar boyunca rastgele yerlerden kar savrulur
    void Puff(int places, int count)
    {
        for (int i = 0; i < places; i++)
        {
            float along = Random.Range(-Half, Half);
            int side = Random.Range(0, 4);
            Vector3 p = side < 2 ? new Vector3(along, 0f, side == 0 ? Half : -Half) : new Vector3(side == 2 ? Half : -Half, 0f, along);
            SnowFX.Burst(Center + p + Vector3.up * 0.6f, count);
        }
    }

    // Daralan arenanın dışında kalanlar
    void Sweep()
    {
        var obstacles = FindFirstObjectByType<ObstacleSpawner>();
        if (obstacles != null) obstacles.RemoveOutside();
        var pickups = FindFirstObjectByType<PickupSpawner>();
        if (pickups != null) pickups.ClearOutside();

        for (int i = Momentum.Active.Count - 1; i >= 0; i--)
        {
            Momentum ball = Momentum.Active[i];
            float radius = 0.5f * ball.transform.localScale.x;
            if (Contains(ball.rb.position, radius)) continue;

            if (ball.Tier <= 2) // küçük top çığın altında kalır, büyük olan içeri itilir
            {
                SnowFX.Burst(ball.rb.position, 4);
                ball.Despawn();
            }
            else ball.rb.position = Clamp(ball.rb.position, radius + 0.1f);
        }

        Transform player = HerdDirector.Instance.Target;
        if (player == null) return;
        var body = player.GetComponent<Rigidbody>();
        if (Contains(body.position, 0.6f)) return;

        Vector3 inside = Clamp(body.position, 0.8f);
        Vector3 push = (inside - body.position).normalized;
        body.position = inside;
        player.position = inside;
        if (!playerCaught)
        {
            playerCaught = true; // çığ bir kez yavaşlatır, sonra yalnız iter
            var damage = player.GetComponent<SnowballDamage>();
            if (damage != null) damage.CaughtByAvalanche(push);
        }
    }

    // Dağın ardında boşluk görünmesin: zeminden biraz aşağıda geniş bir kar düzlüğü
    void CreateBackdrop()
    {
        const float r = 130f;
        var mesh = new Mesh { name = "Duzluk" };
        mesh.vertices = new[] { new Vector3(-r, 0f, -r), new Vector3(-r, 0f, r), new Vector3(r, 0f, r), new Vector3(r, 0f, -r) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();

        var go = new GameObject("Duzluk");
        go.transform.SetParent(transform, false);
        go.transform.position = Center + Vector3.down * 0.06f;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = snowMaterial;
    }

    // Dağları ve duvarları güncel boyuta göre yerleştirir; wave: çığın ön dalgasının yüksekliği (0..1)
    void Apply(float wave)
    {
        for (int i = 0; i < sides.Length; i++)
        {
            sides[i].position = Center + sides[i].rotation * new Vector3(0f, 0f, Half);
            waves[i].gameObject.SetActive(wave > 0.02f);
            waves[i].localScale = new Vector3(1f, wave, 1f);
        }

        float y = 5f, length = Half * 2f + 4f;
        Place(walls[0], new Vector3(0f, y, Half + 1f), new Vector3(length, 10f, 2f));
        Place(walls[1], new Vector3(0f, y, -Half - 1f), new Vector3(length, 10f, 2f));
        Place(walls[2], new Vector3(Half + 1f, y, 0f), new Vector3(2f, 10f, length));
        Place(walls[3], new Vector3(-Half - 1f, y, 0f), new Vector3(2f, 10f, length));
    }

    void Place(BoxCollider wall, Vector3 offset, Vector3 size)
    {
        wall.transform.position = Center + offset;
        wall.size = size;
    }
}
