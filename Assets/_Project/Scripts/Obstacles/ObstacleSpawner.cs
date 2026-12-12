using System.Collections.Generic;
using UnityEngine;

// Oyun başında haritaya rastgele engeller dizer ve kenarlara sınır duvarı örer.
// Modeller gelince: engel prefab'ındaki "Visual" çocuğunu modelle değiştirmek yeterli
// (prefab'ın pivotu zeminde, collider kökte). Yeni engel türü için listeye prefab ekle.
public class ObstacleSpawner : MonoBehaviour
{
    [Header("Harita")]
    [SerializeField] private Collider floor;              // zemin; boyutu ve yüksekliği buradan okunur

    [Header("Engeller")]
    [SerializeField] private GameObject[] obstaclePrefabs;
    [SerializeField] private int count = 90;
    [Tooltip("İki engel arasında en az bu kadar boşluk kalır; kartopları sıkışmasın.")]
    [SerializeField] private float minGap = 3f;
    [Tooltip("Bu noktanın (boşsa harita merkezi) çevresi boş bırakılır: oyuncu ve toplar burada doğar.")]
    [SerializeField] private Transform clearCenter;
    [SerializeField] private float clearRadius = 12f;
    [Tooltip("0 = her oyunda farklı harita. Başka bir sayı = hep aynı harita.")]
    [SerializeField] private int seed = 0;

    [Header("Sınır duvarı")]
    [SerializeField] private bool buildBorder = true;
    [SerializeField] private float borderHeight = 2f;
    [SerializeField] private Material borderMaterial;

    // Spawner.Start'tan önce hazır olsun diye Awake
    void Awake()
    {
        if (floor == null)
        {
            Debug.LogError("ObstacleSpawner: 'Floor' alanına zemin objesini ata.", this);
            return;
        }

        Bounds map = floor.bounds;
        if (buildBorder) BuildBorder(map);
        ScatterObstacles(map);
    }

    void ScatterObstacles(Bounds map)
    {
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0) return;

        if (seed != 0) Random.InitState(seed);

        Vector3 center = clearCenter != null ? clearCenter.position : map.center;
        float groundY = map.max.y;
        var placed = new List<Bounds>();

        for (int i = 0; i < count; i++)
        {
            GameObject prefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
            Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            GameObject obstacle = Instantiate(prefab, new Vector3(map.center.x, groundY, map.center.z), rot, transform);

            bool ok = false;
            for (int attempt = 0; attempt < 30 && !ok; attempt++)
            {
                obstacle.transform.position = new Vector3(
                    Random.Range(map.min.x + minGap, map.max.x - minGap),
                    groundY,
                    Random.Range(map.min.z + minGap, map.max.z - minGap));
                Physics.SyncTransforms(); // collider sınırları yeni konuma güncellensin

                Bounds b = FootprintOf(obstacle);
                ok = IsFree(b, placed, center);
                if (ok) placed.Add(b);
            }

            if (!ok) Destroy(obstacle); // yer bulunamadı
        }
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

    bool IsFree(Bounds b, List<Bounds> placed, Vector3 center)
    {
        // Doğma alanı boş kalsın (yatay uzaklık)
        Vector3 nearest = b.ClosestPoint(new Vector3(center.x, b.center.y, center.z));
        if (new Vector2(nearest.x - center.x, nearest.z - center.z).magnitude < clearRadius) return false;

        foreach (Bounds other in placed)
        {
            bool overlapX = b.min.x - minGap < other.max.x && b.max.x + minGap > other.min.x;
            bool overlapZ = b.min.z - minGap < other.max.z && b.max.z + minGap > other.min.z;
            if (overlapX && overlapZ) return false;
        }
        return true;
    }

    void BuildBorder(Bounds map)
    {
        float y = map.max.y + borderHeight * 0.5f;
        Vector3 c = map.center;

        Wall(new Vector3(c.x, y, map.max.z + 0.5f), new Vector3(map.size.x + 2f, borderHeight, 1f));
        Wall(new Vector3(c.x, y, map.min.z - 0.5f), new Vector3(map.size.x + 2f, borderHeight, 1f));
        Wall(new Vector3(map.max.x + 0.5f, y, c.z), new Vector3(1f, borderHeight, map.size.z));
        Wall(new Vector3(map.min.x - 0.5f, y, c.z), new Vector3(1f, borderHeight, map.size.z));
    }

    void Wall(Vector3 position, Vector3 size)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "BorderWall";
        wall.tag = "Block";
        wall.transform.SetParent(transform);
        wall.transform.position = position;
        wall.transform.localScale = size;

        // Görünmeyen kısım yukarı uzar: havaya fırlayan oyuncu haritadan çıkamasın
        var box = wall.GetComponent<BoxCollider>();
        box.size = new Vector3(1f, 3f, 1f);
        box.center = new Vector3(0f, 1f, 0f);

        if (borderMaterial != null) wall.GetComponent<Renderer>().sharedMaterial = borderMaterial;
    }
}
