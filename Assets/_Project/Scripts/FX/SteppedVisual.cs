using UnityEngine;

// Claymation hissi: kartopunun görüntüsü her karede değil, ortak saatin (Claymation) her pozunda ilerler.
// Fizik ve çarpışma akıcı kalır; yalnızca görsel çocuk adım adım ilerler.
[RequireComponent(typeof(Rigidbody))]
public class SteppedVisual : MonoBehaviour
{
    [SerializeField] private Transform visual;
    [Tooltip("Bir pozdan diğerine en fazla bu kadar derece yuvarlanır; hızlı top titrek görünmesin.")]
    [SerializeField] private float maxTurnPerStep = 55f;

    private Rigidbody body;
    private Vector3 position;
    private Quaternion rotation;
    private bool fresh;
    private Renderer[] renderers;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        rotation = Random.rotation; // her topun yumruları farklı yöne baksın
        renderers = visual.GetComponentsInChildren<Renderer>(true);
    }

    void OnEnable() { fresh = true; } // havuzdan çıkınca hemen yeni yerinde görünsün

    void LateUpdate()
    {
        if (fresh || Claymation.Tick)
        {
            bool first = fresh;
            Vector3 last = position;
            fresh = false;
            float hold = Claymation.StepLength;

            Vector3 velocity = body.linearVelocity;
            velocity.y = 0f;
            // Pozun sabit kalacağı sürenin ortasına yerleştir: görüntü çarpışmadan geri kalmasın
            position = transform.position + velocity * (hold * 0.5f);
            Claymation.Boil(renderers, !first && (position - last).sqrMagnitude > 0.0004f); // duran topun dokusu sabit

            float radius = 0.5f * transform.localScale.x;
            float turn = Mathf.Min(velocity.magnitude * hold / radius * Mathf.Rad2Deg, maxTurnPerStep);
            if (turn > 0f) rotation = Quaternion.AngleAxis(turn, Vector3.Cross(Vector3.up, velocity)) * rotation;
        }

        visual.SetPositionAndRotation(position, rotation);
    }
}
