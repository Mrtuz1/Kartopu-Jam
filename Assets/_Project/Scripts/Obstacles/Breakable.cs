using System;
using System.Collections;
using UnityEngine;

// Kırılabilen engel: toplar vurdukça ezilip sallanır, dayanıklılığı bitince çöker.
// Yerine yenisini ObstacleSpawner başka bir yerde kardan yükseltir.
// Hareketler oyun hamuru gibi kare kare, ortak saatin (Claymation) pozlarında ilerler.
public class Breakable : MonoBehaviour
{
    [Tooltip("Küçük topların kaç vuruşta yıkacağı. T4 ve üstü tek vuruşta yıkar.")]
    public int health = 3;

    [HideInInspector] public bool isBuilding; // final binası: toplar yıkamaz, yalnız boss
    public Action<Breakable> broken;

    private const float HitInterval = 0.6f; // aynı anda çarpan küme tek vuruş sayılır

    private Transform visual;
    private Vector3 visualScale;
    private float nextHit;
    private bool dead;
    private Coroutine animation_;

    void Awake()
    {
        visual = transform.childCount > 0 ? transform.GetChild(0) : transform;
        visualScale = visual.localScale;
    }

    public void Hit(bool heavy, Vector3 point)
    {
        if (dead || isBuilding) return;
        if (!heavy && Time.time < nextHit) return;
        nextHit = Time.time + HitInterval;

        health = heavy ? 0 : health - 1;
        SnowFX.Burst(point + Vector3.up, 6);
        if (health <= 0) Demolish();
        else Play(Wobble());
    }

    // Çöküp yok olur
    public void Demolish()
    {
        if (dead) return;
        dead = true;

        var colliders = GetComponents<Collider>();
        if (colliders.Length > 0)
        {
            Bounds b = colliders[0].bounds;
            foreach (var c in colliders) b.Encapsulate(c.bounds);
            for (int i = 0; i < 6; i++)
                SnowFX.Burst(b.center + Vector3.Scale(UnityEngine.Random.insideUnitSphere, b.extents), 6);
        }
        foreach (var c in colliders) c.enabled = false;

        Sfx.Play(isBuilding ? Sfx.Id.Smash : Sfx.Id.Crunch);
        if (broken != null) broken(this);
        Play(Collapse());
    }

    // Kardan yükselir; yükselene kadar çarpışmaz
    public void Rise()
    {
        foreach (var c in GetComponents<Collider>()) c.enabled = false;
        visual.localScale = Vector3.zero;
        Play(Grow());
    }

    void Play(IEnumerator routine)
    {
        if (animation_ != null) StopCoroutine(animation_);
        animation_ = StartCoroutine(routine);
    }

    void Scale(float wide, float tall)
    {
        visual.localScale = Vector3.Scale(visualScale, new Vector3(wide, tall, wide));
    }

    IEnumerator Wobble()
    {
        float start = Claymation.Now;
        for (float t = 0f; t < 0.4f; t = Claymation.Now - start)
        {
            float s = Mathf.Sin(t * 28f) * (1f - t / 0.4f) * 0.14f;
            Scale(1f + s, 1f - s);
            yield return null;
        }
        Scale(1f, 1f);
    }

    IEnumerator Collapse()
    {
        float start = Claymation.Now;
        for (float t = 0f; t < 0.45f; t = Claymation.Now - start)
        {
            float u = t / 0.45f;
            Scale(1f + 0.5f * u - u * u * u, Mathf.Max(0.02f, 1f - u * 1.1f));
            yield return null;
        }
        Destroy(gameObject);
    }

    IEnumerator Grow()
    {
        float start = Claymation.Now;
        for (float t = 0f; t < 0.6f; t = Claymation.Now - start)
        {
            float u = t / 0.6f;
            float overshoot = Mathf.Sin(u * Mathf.PI) * 0.25f;
            Scale(u - overshoot * 0.4f, u + overshoot);
            yield return null;
        }
        Scale(1f, 1f);
        foreach (var c in GetComponents<Collider>()) c.enabled = true;
    }
}
