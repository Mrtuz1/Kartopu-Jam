using UnityEngine;

// Kar parçacıkları: dash izi, duvara çarpma ve birleşme.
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
    }

    public static void Burst(Vector3 position, int count)
    {
        if (instance == null) return;
        var emit = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = true };
        instance.particles.Emit(emit, count);
    }
}
