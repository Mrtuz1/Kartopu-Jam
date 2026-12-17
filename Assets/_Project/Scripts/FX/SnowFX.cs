using UnityEngine;

// Kar parçacıkları: dash izi, duvara çarpma, birleşme ve boss'un çarpma patlaması.
// Sahnedeki tek ParticleSystem istenen yere elle parça saçar.
[RequireComponent(typeof(ParticleSystem))]
public class SnowFX : MonoBehaviour
{
    private static SnowFX instance;
    private ParticleSystem particles;

    void Awake()
    {
        instance = this;
        particles = GetComponent<ParticleSystem>();
        Claymation.Boil(GetComponentsInChildren<Renderer>(), true);
    }

    // Parçacıklar da ortak saatte ilerler
    void LateUpdate()
    {
        if (Claymation.Tick) particles.Simulate(Claymation.StepLength, true, false, false);
    }

    public static void Burst(Vector3 position, int count)
    {
        if (instance == null) return;
        var emit = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = true };
        instance.particles.Emit(emit, count);
        instance.particles.Pause(); // Emit sistemi yeniden oynatır: yalnız ortak saatte ilerlesin
    }

    // Büyük patlama: ortadan alanın kenarına savrulan iri kar topakları
    public static void Blast(Vector3 center, float radius)
    {
        if (instance == null) return;
        const int clumps = 120;
        for (int i = 0; i < clumps; i++)
        {
            float a = (i + Random.value) * Mathf.PI * 2f / clumps;
            Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            float life = Random.Range(0.45f, 0.7f);
            var emit = new ParticleSystem.EmitParams
            {
                position = center + outward * radius * Random.Range(0.45f, 0.65f) + Vector3.up * 0.6f, // dev topun dışından
                velocity = outward * (radius * Random.Range(0.25f, 0.55f) / life) + Vector3.up * Random.Range(4f, 11f),
                startSize = Random.Range(0.6f, 1.7f),
                startLifetime = life
            };
            instance.particles.Emit(emit, 1);
        }
        instance.particles.Pause();
    }
}
