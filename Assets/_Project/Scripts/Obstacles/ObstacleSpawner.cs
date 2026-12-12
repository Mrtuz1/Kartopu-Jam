using System.Collections.Generic;
using UnityEngine;

// Arenaya rastgele engeller dizer ve sayılarını aşamaya göre tutar:
//  - kırılanın yerine bir süre sonra ekran dışında yenisi kardan yükselir,
//  - çığın altında kalanlar silinir.
// Yeni engel türü için listeye prefab ekle (kökünde collider + Breakable, ilk çocuğu görsel).
public class ObstacleSpawner : MonoBehaviour
{
    [SerializeField] private GameObject[] obstaclePrefabs;
    [Tooltip("İki engel arasında en az bu kadar boşluk kalır; kartopları sıkışmasın.")]
    [SerializeField] private float minGap = 3f;
    [Tooltip("Bu noktanın (boşsa arena merkezi) çevresi başta boş bırakılır: oyuncu ve toplar burada doğar.")]
    [SerializeField] private Transform clearCenter;
    [SerializeField] private float clearRadius = 12f;
    [Tooltip("0 = her oyunda farklı harita. Başka bir sayı = hep aynı harita.")]
    [SerializeField] private int seed = 0;
    [Tooltip("Kırılan engelin yerine yenisi bu kadar saniye sonra çıkar.")]
    [SerializeField] private float respawnDelay = 4f;

    private readonly List<Breakable> alive = new List<Breakable>();
    private readonly Queue<float> due = new Queue<float>(); // yenisinin çıkacağı anlar
    private int target;
    private Camera cam;

    // Spawner.Start'tan önce hazır olsun diye Awake
    void Awake()
    {
        if (seed != 0) Random.InitState(seed);
        cam = Camera.main;
        target = GameProgress.Instance.Current.obstacles;

        Vector3 center = clearCenter != null ? clearCenter.position : Arena.Instance.Center;
        for (int i = 0; i < target; i++) TryPlace(center, clearRadius, false);
    }

    void Update()
    {
        if (due.Count == 0 || Time.time < due.Peek()) return;
        if (alive.Count >= target || GameProgress.Instance.State != GameProgress.Phase.Chase)
        {
            due.Dequeue();
            return;
        }

        Transform player = HerdDirector.Instance.Target;
        if (player != null && TryPlace(player.position, 9f, true)) due.Dequeue();
    }

    bool TryPlace(Vector3 avoid, float avoidRadius, bool atRuntime)
    {
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0) return false;

        Arena arena = Arena.Instance;
        GameObject prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
        Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject obstacle = Instantiate(prefab, arena.Center, rot, transform);

        for (int attempt = 0; attempt < (atRuntime ? 6 : 30); attempt++)
        {
            float range = arena.Half - minGap - 1f;
            obstacle.transform.position = arena.Center + new Vector3(Random.Range(-range, range), 0f, Random.Range(-range, range));
            Physics.SyncTransforms(); // collider sınırları yeni konuma güncellensin

            Bounds b = FootprintOf(obstacle);
            // Önce ekran dışı bir yer aranır; küçük arenada bulunamazsa görünür yerde de yükselebilir
            if (!IsFree(b, obstacle, avoid, avoidRadius, atRuntime, atRuntime && attempt < 3)) continue;

            var breakable = obstacle.GetComponent<Breakable>();
            breakable.broken = OnBroken;
            alive.Add(breakable);
            if (atRuntime) breakable.Rise();
            return true;
        }

        obstacle.SetActive(false); // Destroy gecikir; collider'ı sonraki denemeyi engellemesin
        Destroy(obstacle);
        return false;
    }

    // Objedeki tüm collider'ları kapsayan kutu
    static Bounds FootprintOf(GameObject obj)
    {
        var colliders = obj.GetComponentsInChildren<Collider>();
        if (colliders.Length == 0) return new Bounds(obj.transform.position, Vector3.one);

        Bounds b = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++) b.Encapsulate(colliders[i].bounds);
        return b;
    }

    bool IsFree(Bounds b, GameObject self, Vector3 avoid, float avoidRadius, bool atRuntime, bool offScreenOnly)
    {
        Vector3 nearest = b.ClosestPoint(new Vector3(avoid.x, b.center.y, avoid.z));
        if (new Vector2(nearest.x - avoid.x, nearest.z - avoid.z).magnitude < avoidRadius) return false;

        Arena arena = Arena.Instance;
        Vector3 c = arena.Center;
        float edge = arena.Half - 1.5f; // dağ ile engel arasında top sıkışmasın
        if (b.min.x < c.x - edge || b.max.x > c.x + edge || b.min.z < c.z - edge || b.max.z > c.z + edge) return false;

        foreach (Breakable other in alive)
        {
            Bounds o = FootprintOf(other.gameObject);
            bool overlapX = b.min.x - minGap < o.max.x && b.max.x + minGap > o.min.x;
            bool overlapZ = b.min.z - minGap < o.max.z && b.max.z + minGap > o.min.z;
            if (overlapX && overlapZ) return false;
        }

        if (!atRuntime) return true;

        // Oyun sırasında: üstünde top olmayan yer (istenirse yalnız ekran dışı)
        Vector3 v = cam.WorldToViewportPoint(b.center);
        if (offScreenOnly && v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f) return false;
        float reach = new Vector2(b.extents.x, b.extents.z).magnitude + 1f;
        foreach (Momentum ball in Momentum.Active)
        {
            Vector3 d = ball.transform.position - b.center;
            if (new Vector2(d.x, d.z).magnitude < reach) return false;
        }
        return true;
    }

    void OnBroken(Breakable breakable)
    {
        if (!alive.Remove(breakable)) return;
        due.Enqueue(Time.time + respawnDelay);
    }

    // Daralan arenanın dışında kalanlar çığın altında kalır (yerine yenisi çıkmaz)
    public void RemoveOutside()
    {
        Arena arena = Arena.Instance;
        for (int i = alive.Count - 1; i >= 0; i--)
        {
            Bounds b = FootprintOf(alive[i].gameObject);
            if (arena.Contains(b.min, 0.5f) && arena.Contains(b.max, 0.5f)) continue;
            Remove(i);
        }
    }

    // Aşamanın engel sayısına in ya da çık
    public void SetTarget(int count)
    {
        target = count;
        Transform player = HerdDirector.Instance.Target;
        while (alive.Count > target)
        {
            // Oyuncudan en uzaktaki gider
            int far = 0;
            for (int i = 1; i < alive.Count; i++)
                if (player != null && (alive[i].transform.position - player.position).sqrMagnitude >
                    (alive[far].transform.position - player.position).sqrMagnitude) far = i;
            Remove(far);
        }
        for (int i = alive.Count + due.Count; i < target; i++) due.Enqueue(Time.time);
    }

    public void ClearAll()
    {
        target = 0;
        due.Clear();
        for (int i = alive.Count - 1; i >= 0; i--) Remove(i);
    }

    void Remove(int index)
    {
        Breakable b = alive[index];
        alive.RemoveAt(index);
        b.broken = null;
        b.Demolish();
    }
}
