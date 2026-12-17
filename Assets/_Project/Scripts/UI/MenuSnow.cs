using UnityEngine;
using UnityEngine.UI;

// Menü arka planında süzülen kar taneleri (kil animasyonuyla aynı adımlarla).
public class MenuSnow : MonoBehaviour
{
    [SerializeField] private Sprite flake;
    [SerializeField] private int count = 55;
    [SerializeField] private float fall = 70f; // arayüz birimi/sn

    private RectTransform[] flakes;
    private Vector4[] seeds; // x, y yeri (0..1), z boy, w faz

    void Awake()
    {
        flakes = new RectTransform[count];
        seeds = new Vector4[count];
        var random = new System.Random(5);
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Tane", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var image = go.GetComponent<Image>();
            image.sprite = flake;
            image.raycastTarget = false;
            float size = 10f + (float)random.NextDouble() * 30f;
            image.color = new Color(1f, 1f, 1f, 0.25f + size / 70f);
            flakes[i] = (RectTransform)go.transform;
            flakes[i].anchorMin = flakes[i].anchorMax = Vector2.zero;
            flakes[i].sizeDelta = new Vector2(size, size);
            seeds[i] = new Vector4((float)random.NextDouble(), (float)random.NextDouble(), size, (float)random.NextDouble() * 6.3f);
        }
        Place(0f);
    }

    void OnEnable() { Place(Claymation.UnscaledNow); }

    void LateUpdate()
    {
        if (Claymation.UnscaledTick) Place(Claymation.UnscaledNow);
    }

    void Place(float time)
    {
        Rect area = ((RectTransform)transform).rect;
        float height = area.height + 60f;
        for (int i = 0; i < flakes.Length; i++)
        {
            Vector4 s = seeds[i];
            float y = Mathf.Repeat(s.y * height - time * fall * (0.5f + s.z / 40f), height) - 30f;
            float x = s.x * area.width + Mathf.Sin(time * 0.9f + s.w) * 26f;
            flakes[i].anchoredPosition = new Vector2(x, y);
            flakes[i].localRotation = Quaternion.Euler(0f, 0f, time * (s.w - 3f) * 14f);
        }
    }
}
