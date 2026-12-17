using UnityEngine;

// Menünün sağındaki küçük sahne: dans eden kedi, çevresinde yuvarlanan kartopları, yağan kar.
// Görünüm Prefabs/UI/MenuDiorama'dan düzenlenir. Oyundan uzakta durur, kendi kamerası vardır.
// Menüde oyun durduğu için MenuStage bunu durmayan stepped saatle oynatır.
public class MenuDiorama : MonoBehaviour
{
    [SerializeField] private Camera stage;

    [Header("Kedi (can-can: Art/Models/Optimized/kedi_dans.fbx)")]
    [SerializeField] private Transform cat;       // dönüş buradan
    [SerializeField] private GameObject catModel; // animasyon bunun üstünde oynar
    [SerializeField] private AnimationClip dance;
    [SerializeField] private float danceSpeed = 1f;
    [Tooltip("Kaç dans turunda bir kendi etrafında döner.")]
    [SerializeField] private int spinEvery = 3;

    [Header("Çevredekiler")]
    [SerializeField] private Transform[] rollers; // yuvarlanan kartopları
    [SerializeField] private float rollRadius = 3.4f;
    [SerializeField] private float rollSpeed = 40f; // derece/sn
    [SerializeField] private Transform[] flakes;
    [SerializeField] private float fallSpeed = 1.1f;
    [SerializeField] private float skyHeight = 6.5f;

    public Camera Stage => stage;

    private static readonly int BoilOnId = Shader.PropertyToID("_Boil");
    private static readonly int BoilId = Shader.PropertyToID("_ClayBoil");
    private static readonly int SeeThroughId = Shader.PropertyToID("_SeeThrough");

    private Renderer[] moving;
    private MaterialPropertyBlock block;
    private Quaternion catRest;
    private Vector3[] flakeStarts;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        catRest = cat.localRotation;
        flakeStarts = new Vector3[flakes.Length];
        for (int i = 0; i < flakes.Length; i++) flakeStarts[i] = flakes[i].localPosition;

        // Duranlar: titreme yok, oyuncunun önü açılsın diye seyrelme de yok
        block.SetFloat(SeeThroughId, 0f);
        block.SetFloat(BoilOnId, 0f);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(block);

        var list = new System.Collections.Generic.List<Renderer>(cat.GetComponentsInChildren<Renderer>(true));
        foreach (Transform t in rollers) list.AddRange(t.GetComponentsInChildren<Renderer>(true));
        foreach (Transform t in flakes) list.AddRange(t.GetComponentsInChildren<Renderer>(true));
        moving = list.ToArray();
    }

    public void Animate(float time)
    {
        float t = time * danceSpeed;
        ClipPose.Sample(catModel, dance, Mathf.Repeat(t, dance.length));

        // Sağa sola salınır, birkaç turda bir de tam dönüş atar
        float round = dance.length * Mathf.Max(1, spinEvery);
        float left = round - Mathf.Repeat(t, round);
        float spin = left < 0.8f ? (1f - left / 0.8f) * 360f : 0f;
        cat.localRotation = catRest * Quaternion.Euler(0f, spin + Mathf.Sin(t * 2.4f) * 16f, 0f);

        for (int i = 0; i < rollers.Length; i++)
        {
            float angle = time * rollSpeed + i * 360f / rollers.Length;
            Quaternion around = Quaternion.Euler(0f, angle, 0f);
            Vector3 position = around * new Vector3(0f, 0f, rollRadius);
            position.y = rollers[i].localPosition.y;
            float size = Mathf.Max(0.1f, rollers[i].localScale.x);
            float turned = time * rollSpeed * rollRadius / (size * 0.5f); // kaymadan yuvarlanma
            rollers[i].localPosition = position;
            rollers[i].localRotation = Quaternion.AngleAxis(turned, around * Vector3.forward * -1f);
        }

        for (int i = 0; i < flakes.Length; i++)
        {
            Vector3 p = flakeStarts[i];
            p.y = Mathf.Repeat(flakeStarts[i].y - time * fallSpeed * (0.7f + (i % 4) * 0.2f), skyHeight);
            p.x += Mathf.Sin(time * 1.3f + i) * 0.25f;
            flakes[i].localPosition = p;
        }

        // Hareket edenlerin kil dokusu her pozda kayar (oyundaki saat menüde durduğu için kendi kaymamız)
        block.SetFloat(BoilOnId, 1f);
        block.SetVector(BoilId, Random.insideUnitSphere * Claymation.Settings.boil);
        foreach (Renderer r in moving) r.SetPropertyBlock(block);
    }
}
