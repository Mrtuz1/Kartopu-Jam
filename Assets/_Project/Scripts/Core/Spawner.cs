using UnityEngine;

// Oyuncuyu spawn'lar, sonra oyuncunun arkasında kartopları spawn'lar
// ve hedef olarak oyuncuyu atar.
// Kullanım: boş bir GameObject'e ekle, iki prefab alanını doldur.
// Bu objenin konumu = oyuncunun doğacağı yer.
public class Spawner : MonoBehaviour
{
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private Momentum snowballPrefab; // Momentum scripti olan kartopu prefabı
    [SerializeField] private int count = 3;
    [SerializeField] private float distanceBehind = 8f; // oyuncunun kaç birim arkası
    [SerializeField] private float spread = 2f;         // toplar arası yanal boşluk

    [SerializeField] private float groundSearchHeight = 50f; // zemini ararken ne kadar yukarıdan ışın atılsın

    public Transform Player { get; private set; }

    void Start()
    {
        if (playerPrefab == null || snowballPrefab == null)
        {
            Debug.LogError("Spawner: playerPrefab ve snowballPrefab alanlarını Inspector'dan doldur.", this);
            return;
        }

        SpawnPlayer();
        SpawnSnowballs();
    }

    public void SpawnPlayer()
    {
        GameObject p = Instantiate(playerPrefab, transform.position, transform.rotation);
        SnapToGround(p);
        Player = p.transform;

        // Kamera oyuncuyu takip etsin
        CamFollow cam = FindFirstObjectByType<CamFollow>();
        if (cam != null) cam.SetPlayer(p);
    }

    // İstersen başka yerden de çağırabilirsin (ör. dalga başlarken)
    public void SpawnSnowballs()
    {
        // Yatay düzlemde arka ve yan yönler (eğik olsa bile Y'ye kaymasın)
        Vector3 forward = Vector3.ProjectOnPlane(Player.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(Player.right, Vector3.up).normalized;
        Vector3 back = Player.position - forward * distanceBehind;

        for (int i = 0; i < count; i++)
        {
            // Toplar oyuncunun sağ-soluna dizilsin: ... -1, 0, +1 ...
            float offset = (i - (count - 1) / 2f) * spread;
            Vector3 pos = back + right * offset;

            Momentum ball = Instantiate(snowballPrefab, pos, Quaternion.identity);
            SnapToGround(ball.gameObject);
            ball.target = Player;
        }
    }

    // Objeyi altındaki zeminin (Floor/plane) üstüne, collider'ının alt kenarı zemine değecek şekilde oturtur
    void SnapToGround(GameObject obj)
    {
        Collider col = obj.GetComponentInChildren<Collider>();
        Vector3 origin = obj.transform.position + Vector3.up * groundSearchHeight;

        // Objenin kendi collider'ına çarpmamak için hepsini alıp en yakın "başkasını" seç
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, groundSearchHeight * 2f);
        float bestDist = float.MaxValue;
        float groundY = 0f;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(obj.transform)) continue;
            if (h.distance < bestDist) { bestDist = h.distance; groundY = h.point.y; found = true; }
        }
        if (!found) return;

        float halfHeight = col != null ? col.bounds.extents.y : 0f;
        Vector3 p = obj.transform.position;
        p.y = groundY + halfHeight + (col != null ? p.y - col.bounds.center.y : 0f) ;
        obj.transform.position = p;
    }
}
