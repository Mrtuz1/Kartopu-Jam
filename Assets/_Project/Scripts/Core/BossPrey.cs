using System.Collections.Generic;
using UnityEngine;

// Finalin 3. fazında kaçan küçük top: oyuncudan uzaklaşır; engelleri ve dağı önceden görüp yanından dolaşır.
// Her adımda 24 yönü puanlar (önü ne kadar açık + oyuncudan ne kadar uzaklaştırıyor + gidişine ne kadar yakın)
// ve en iyisine yüksek ivmeyle döner: oyuncudan yavaş ama çok daha çevik.
[RequireComponent(typeof(Rigidbody))]
public class BossPrey : MonoBehaviour
{
    public float radius = 1f;
    public float maxSpeed = 9f;
    public float acceleration = 60f;
    public bool fleeing;
    public Vector3 velocity;

    private const int Directions = 24;
    private const float Look = 9f; // bu kadar ileriye bakar

    private readonly RaycastHit[] casts = new RaycastHit[16];
    private readonly Collider[] overlaps = new Collider[16];
    private Rigidbody player;
    private Rigidbody body;
    private List<BossPrey> others;
    private Transform visual;
    private Transform face;
    private Vector3 position; // zemindeki yeri
    private Vector3 heading = Vector3.forward;

    public void Setup(Rigidbody target, List<BossPrey> pack, Transform snow, Transform eyes, Vector3 ground)
    {
        player = target;
        others = pack;
        visual = snow;
        face = eyes;
        position = ground;
        body = GetComponent<Rigidbody>();
    }

    Vector3 Center => position + Vector3.up * radius;

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void FixedUpdate()
    {
        if (player == null) return;
        float dt = Time.fixedDeltaTime;

        if (fleeing)
        {
            // Oyuncu uzaktayken ağırdan alır, yaklaşınca tam gaz
            float near = Mathf.InverseLerp(16f, 9f, Flat(player.position - position).magnitude);
            velocity = Vector3.MoveTowards(velocity, BestDirection() * (maxSpeed * Mathf.Lerp(0.55f, 1f, near)), acceleration * dt);
        }

        Move(velocity * dt);
        body.MovePosition(Center);

        float speed = velocity.magnitude;
        if (speed > 0.5f) heading = velocity / speed;
        visual.rotation = Quaternion.AngleAxis(speed * dt / radius * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, heading)) * visual.rotation;
        face.rotation = Quaternion.LookRotation(heading);
    }

    Vector3 BestDirection()
    {
        Vector3 threat = player.position + player.linearVelocity * 0.25f; // oyuncunun gideceği yer
        Vector3 away = Flat(position - threat).normalized;
        Vector3 toPlayer = Flat(player.position - position);
        float fear = Mathf.InverseLerp(18f, 6f, toPlayer.magnitude);

        Vector3 best = away;
        float bestScore = float.MinValue;
        for (int i = 0; i < Directions; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 360f / Directions * i, 0f) * Vector3.forward;
            float free = Clearance(dir);

            float score = 1.7f * free / Look
                          + (0.4f + 1.4f * fear) * Vector3.Dot(dir, away)
                          + 0.35f * Vector3.Dot(dir, heading);
            if (free < radius) score -= 3f; // burnunun dibi kapalı
            if (toPlayer.magnitude < 7f && Vector3.Dot(dir, toPlayer.normalized) > 0.7f) score -= 2f; // kucağına koşma

            foreach (BossPrey other in others) // kaçaklar birbirinden ayrılsın, hepsi birden yakalanmasın
            {
                if (other == this) continue;
                Vector3 to = other.position - position;
                if (to.sqrMagnitude < 36f) score -= 0.6f * Mathf.Max(0f, Vector3.Dot(dir, to.normalized));
            }

            if (score > bestScore)
            {
                bestScore = score;
                best = dir;
            }
        }
        return best;
    }

    // Bu yönde kaç birim boş: dağ kenarı ya da engel
    float Clearance(Vector3 dir)
    {
        Arena arena = Arena.Instance;
        float half = arena.Half - radius;
        Vector3 rel = position - arena.Center;
        float free = Look;
        if (Mathf.Abs(dir.x) > 0.001f) free = Mathf.Min(free, ((dir.x > 0f ? half : -half) - rel.x) / dir.x);
        if (Mathf.Abs(dir.z) > 0.001f) free = Mathf.Min(free, ((dir.z > 0f ? half : -half) - rel.z) / dir.z);
        free = Mathf.Max(0f, free);

        int count = Physics.SphereCastNonAlloc(Center, radius * 0.95f, dir, casts, free, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (casts[i].collider.GetComponent<Breakable>() != null) free = Mathf.Min(free, casts[i].distance);
        return free;
    }

    // Kinematik hareket: engellerin ve dağın içine girmez, yüzeyleri boyunca kayar
    void Move(Vector3 step)
    {
        position += step;

        int count = Physics.OverlapSphereNonAlloc(Center, radius, overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = overlaps[i];
            if (col.GetComponent<Breakable>() == null) continue;

            Vector3 push = Flat(Center - col.ClosestPoint(Center));
            float depth = radius - push.magnitude;
            if (push.sqrMagnitude < 0.0001f)
            {
                push = Flat(Center - col.bounds.center);
                depth = radius;
            }
            if (depth <= 0f) continue;

            Vector3 normal = push.normalized;
            position += normal * depth;
            velocity -= normal * Mathf.Min(0f, Vector3.Dot(velocity, normal));
        }

        position = Arena.Instance.Clamp(position, radius);
    }
}
