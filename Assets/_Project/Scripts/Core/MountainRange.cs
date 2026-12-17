using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Arenayı çevreleyen kil dağ: kar topakları, kayalar ve çamlar; hepsi kodla üretilir.
// Her kenar ayrı bir grup. Grubun yerel z = 0 çizgisi arena kenarıdır, +z dışarı bakar;
// arena daralırken Arena bu dört grubu içeri kaydırır.
public static class MountainRange
{
    public class Look
    {
        public Material snow, farSnow, rock, tree;
        public float north, side, south; // o kenardaki en yüksek tepe
    }

    private const int Snow = 0, FarSnow = 1, Rock = 2, Tree = 3;

    private static Mesh[] lumps, mounds, peaks, rocks, pebbles;
    private static Mesh pine, cap, farPeak;

    // half: başlangıçtaki yarım kenar. Dönen dizi: kuzey, doğu, güney, batı
    public static Transform[] Build(Transform parent, Look look, float half, out Transform[] waves)
    {
        CreateShapes();
        var sides = new Transform[4];
        waves = new Transform[4];
        var random = new System.Random(12);
        System.Func<float, float, float> range = (a, b) => a + (float)random.NextDouble() * (b - a);

        for (int s = 0; s < 4; s++)
        {
            var side = new GameObject("Dag" + s).transform;
            side.SetParent(parent, false);
            side.localRotation = Quaternion.Euler(0f, 90f * s, 0f);
            sides[s] = side;

            var parts = new List<CombineInstance>[4];
            for (int i = 0; i < parts.Length; i++) parts[i] = new List<CombineInstance>();

            System.Action<int, Mesh, Vector3, Vector3> add = (material, mesh, position, scale) =>
                parts[material].Add(new CombineInstance
                {
                    mesh = mesh,
                    transform = Matrix4x4.TRS(position, Quaternion.Euler(0f, range(0f, 360f), 0f), scale)
                });

            // Kenar boyunca yükseklik: kuzey yüksek, güney (kamera tarafı) alçak
            Quaternion turn = side.localRotation;
            System.Func<float, float, float> peakAt = (x, z) =>
            {
                float n = (turn * new Vector3(x, 0f, half + z)).z / half;
                return n < 0f
                    ? Mathf.Lerp(look.south, look.side, Mathf.SmoothStep(0f, 1f, (n + 1f) / 0.9f))
                    : Mathf.Lerp(look.side, look.north, Mathf.SmoothStep(0f, 1f, (n - 0.3f) / 0.7f));
            };

            float reach = half + 16f;

            // 0: kenardaki küçük kaya ve kar topakları (sınır net görünsün), boyları düzensiz
            for (float x = -half - 2f; x <= half + 2f; x += range(1.1f, 2.2f))
            {
                float r = range(0.6f, 1.5f);
                float h = Mathf.Min(r * range(0.6f, 1.15f), peakAt(x, 1f) * 0.55f);
                bool stone = range(0f, 1f) < 0.22f;
                add(stone ? Rock : Snow, stone ? rocks[random.Next(rocks.Length)] : lumps[random.Next(lumps.Length)],
                    new Vector3(x, h * range(0f, 0.3f), r * 0.6f + range(0f, 1f)), new Vector3(r, h, r));

                if (range(0f, 1f) < 0.3f) // öne yuvarlanmış çakıl
                {
                    float p = range(0.25f, 0.55f);
                    add(range(0f, 1f) < 0.4f ? Rock : Snow, pebbles[random.Next(pebbles.Length)],
                        new Vector3(x + range(-0.8f, 0.8f), p * 0.2f, range(0.1f, 0.4f)), Vector3.one * p);
                }
            }

            // 1: çamlar kayaların ardında, etek tepeleri onların arkasında
            for (float x = -reach; x <= reach; x += range(2.6f, 3.6f))
            {
                float z = range(5.4f, 6.6f);
                float r = range(1.9f, 2.9f);
                float h = peakAt(x, z) * range(0.25f, 0.5f);
                bool stone = range(0f, 1f) < 0.15f;
                add(stone ? Rock : Snow, stone ? rocks[random.Next(rocks.Length)] : mounds[random.Next(mounds.Length)],
                    new Vector3(x, 0f, z), new Vector3(r, h, r));

                int trees = random.Next(0, 3);
                for (int i = 0; i < trees; i++)
                {
                    float tx = x + range(-1.6f, 1.6f);
                    float tz = range(2.8f, 3.8f);
                    float tall = Mathf.Clamp(peakAt(tx, tz) * range(0.55f, 0.75f), 1.4f, 3.8f);
                    add(Tree, pine, new Vector3(tx, 0f, tz), new Vector3(tall * 0.42f, tall, tall * 0.42f));
                    add(Snow, cap, new Vector3(tx, tall * 0.73f, tz), new Vector3(tall * 0.235f, tall * 0.32f, tall * 0.235f)); // karlı uç
                }
            }

            // 2: asıl tepeler (sivri), bazıları kayalık
            for (float x = -reach; x <= reach; x += range(3.8f, 5.4f))
            {
                float z = range(8.5f, 10.5f);
                float r = range(3.4f, 4.8f);
                float h = peakAt(x, z) * range(0.6f, 0.95f);
                bool stone = range(0f, 1f) < 0.3f;
                add(stone ? Rock : Snow, peaks[random.Next(peaks.Length)], new Vector3(x, 0f, z), new Vector3(r, h, r));
                if (stone) // kayanın karlı tepesi
                    add(Snow, peaks[random.Next(peaks.Length)], new Vector3(x, h * 0.55f, z), new Vector3(r * 0.46f, h * 0.52f, r * 0.46f));
            }

            // 3: uzaktaki sıradağ, hafif mavi
            for (float x = -reach - 6f; x <= reach + 6f; x += range(6f, 8f))
            {
                float z = range(14f, 18f);
                float r = range(5f, 7f);
                add(FarSnow, farPeak, new Vector3(x, 0f, z), new Vector3(r, peakAt(x, z) * range(0.9f, 1.4f), r));
            }

            Material[] materials = { look.snow, look.farSnow, look.rock, look.tree };
            for (int i = 0; i < parts.Length; i++) Bake(side, parts[i], materials[i]);

            // Çığın ön dalgası: yalnız daralırken görünür
            var wave = new GameObject("Dalga").transform;
            wave.SetParent(side, false);
            var front = new List<CombineInstance>();
            for (float x = -half; x <= half; x += range(1.2f, 2f))
            {
                float r = range(0.9f, 1.8f);
                add(Snow, mounds[random.Next(mounds.Length)], new Vector3(x, 0f, range(-0.2f, 0.8f)), new Vector3(r, r * range(0.9f, 1.5f), r));
                front.Add(parts[Snow][parts[Snow].Count - 1]);
            }
            Bake(wave, front, look.snow);
            wave.gameObject.SetActive(false);
            waves[s] = wave;
        }
        return sides;
    }

    // Aynı malzemeli parçalar tek mesh olur (az çizim çağrısı)
    static void Bake(Transform parent, List<CombineInstance> parts, Material material)
    {
        if (parts.Count == 0) return;
        var mesh = new Mesh { name = material.name, indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(parts.ToArray(), true, true);
        var go = new GameObject(material.name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    // ---- Şekiller (birim boyda; yerleştirirken ölçeklenir) ----

    static void CreateShapes()
    {
        if (pine != null) return;
        // Elle yoğrulmuş hamur: köşeli yüz yok, yumuşak topaklar ve üstlerinde ufak bastırma izleri
        lumps = new[] { Blob(3, 0.22f, 0f, 1f), Blob(3, 0.3f, 0f, 2f), Blob(3, 0.26f, 0f, 3f) };
        // Yalnız en öndeki sıra ince ağlı; arkadakiler ve çığ dalgası seyrek (performans)
        mounds = new[] { Blob(2, 0.22f, 0f, 1f), Blob(2, 0.3f, 0f, 2f), Blob(2, 0.26f, 0f, 3f) };
        peaks = new[] { Blob(2, 0.3f, 0.52f, 4f), Blob(2, 0.36f, 0.42f, 5f), Blob(2, 0.28f, 0.6f, 6f) };
        rocks = new[] { Blob(3, 0.38f, 0.25f, 7f), Blob(3, 0.42f, 0.1f, 8f) };
        pebbles = new[] { Blob(2, 0.38f, 0.2f, 7f), Blob(2, 0.42f, 0.1f, 8f) };
        farPeak = Blob(2, 0.3f, 0.65f, 9f);
        // Çam: üst üste bastırılmış, kenarı yuvarlak üç hamur katı (yarıçap, yükseklik)
        pine = Lathe(new[]
        {
            new Vector2(0.02f, 0.1f), new Vector2(0.75f, 0.05f), new Vector2(0.99f, 0.11f), new Vector2(0.97f, 0.2f),
            new Vector2(0.72f, 0.28f), new Vector2(0.46f, 0.37f), new Vector2(0.73f, 0.35f), new Vector2(0.78f, 0.43f),
            new Vector2(0.68f, 0.5f), new Vector2(0.45f, 0.57f), new Vector2(0.3f, 0.64f), new Vector2(0.52f, 0.62f),
            new Vector2(0.55f, 0.69f), new Vector2(0.44f, 0.75f), new Vector2(0.24f, 0.87f), new Vector2(0.12f, 0.96f),
            new Vector2(0.02f, 0.99f)
        }, 0.16f, 11f);
        cap = Lathe(new[]
        {
            new Vector2(0.02f, 0.2f), new Vector2(0.8f, 0f), new Vector2(1.02f, 0.07f), new Vector2(0.92f, 0.2f),
            new Vector2(0.6f, 0.48f), new Vector2(0.36f, 0.76f), new Vector2(0.2f, 0.94f), new Vector2(0.02f, 1f)
        }, 0.12f, 12f);
    }

    // Gürültüyle yamultulmuş küre; taper > 0 tepeye doğru sivriltir
    static Mesh Blob(int subdivisions, float noise, float taper, float seed)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        var tris = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        for (int s = 0; s < subdivisions; s++)
        {
            var cache = new Dictionary<long, int>();
            System.Func<int, int, int> middle = (a, b) =>
            {
                long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
                int index;
                if (cache.TryGetValue(key, out index)) return index;
                v.Add(((v[a] + v[b]) * 0.5f).normalized);
                cache[key] = v.Count - 1;
                return v.Count - 1;
            };

            var next = new List<int>(tris.Count * 4);
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ab = middle(a, b), bc = middle(b, c), ca = middle(c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            tris = next;
        }

        for (int i = 0; i < v.Count; i++)
        {
            Vector3 p = v[i];
            float k = 1.9f;
            float n = (Mathf.PerlinNoise(p.x * k + seed * 3.1f, p.y * k + seed) +
                       Mathf.PerlinNoise(p.y * k + seed * 1.7f, p.z * k + seed * 5.3f) +
                       Mathf.PerlinNoise(p.z * k + seed * 2.3f, p.x * k + seed * 7.1f)) / 3f - 0.5f;
            const float d = 4.6f; // ufak bastırma izleri
            float dent = (Mathf.PerlinNoise(p.x * d + seed, p.z * d + p.y * 2f) +
                          Mathf.PerlinNoise(p.y * d + seed * 4f, p.x * d - p.z * 2f)) / 2f - 0.5f;
            p *= 1f + n * noise * 3f + dent * 0.08f;
            if (p.y > 0f)
            {
                float narrow = 1f - taper * Mathf.Clamp01(p.y);
                p.x *= narrow;
                p.z *= narrow;
            }
            v[i] = p;
        }

        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    // Profili eksen etrafında döndürür; yarıçap ve yükseklik biraz dalgalı, elle yapılmış gibi
    static Mesh Lathe(Vector2[] profile, float wobble, float seed)
    {
        const int sides = 18;
        var v = new List<Vector3>();
        var tris = new List<int>();
        for (int j = 0; j < profile.Length; j++)
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float x = Mathf.Cos(a), z = Mathf.Sin(a);
                float n = Mathf.PerlinNoise(x * 1.8f + seed + profile[j].y * 2.5f, z * 1.8f + seed * 2f) - 0.5f;
                float r = profile[j].x * (1f + n * wobble * 2f);
                v.Add(new Vector3(x * r, profile[j].y + n * wobble * 0.18f * profile[j].x, z * r));
            }

        for (int j = 0; j < profile.Length - 1; j++)
            for (int i = 0; i < sides; i++)
            {
                int p0 = j * sides + i, p1 = j * sides + (i + 1) % sides;
                tris.Add(p0); tris.Add(p0 + sides); tris.Add(p1);
                tris.Add(p1); tris.Add(p0 + sides); tris.Add(p1 + sides);
            }

        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
