using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Kalın, yuvarlak kontur: Unity'nin Outline'ı 4 yöne kopyalar ve kalınlaşınca köşeleri kopar.
// Burada yazı 12 yöne kopyalanır, istenirse alta bir de gölge düşer.
[AddComponentMenu("UI/Effects/Thick Outline")]
public class ThickOutline : BaseMeshEffect
{
    public Color color = new Color(0.067f, 0.125f, 0.26f, 1f);
    public float width = 4f;
    public float shadow = 4f; // konturun altına taşan gölge (0 = yok)

    private const int Directions = 12;
    private static readonly List<UIVertex> source = new List<UIVertex>();
    private static readonly List<UIVertex> result = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper helper)
    {
        if (!IsActive()) return;

        source.Clear();
        result.Clear();
        helper.GetUIVertexStream(source);

        if (shadow > 0f)
            for (int i = 0; i < Directions; i++) Copy(Offset(i) + new Vector3(0f, -shadow, 0f));
        for (int i = 0; i < Directions; i++) Copy(Offset(i));
        result.AddRange(source);

        helper.Clear();
        helper.AddUIVertexTriangleStream(result);
    }

    Vector3 Offset(int i)
    {
        float a = i * Mathf.PI * 2f / Directions;
        return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * width;
    }

    void Copy(Vector3 offset)
    {
        for (int i = 0; i < source.Count; i++)
        {
            UIVertex v = source[i];
            v.position += offset;
            byte alpha = (byte)(color.a * v.color.a);
            v.color = color;
            v.color.a = alpha;
            result.Add(v);
        }
    }
}
