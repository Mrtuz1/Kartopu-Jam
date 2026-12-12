using UnityEngine;

// Claymation hissi: kartopunun görüntüsü her karede değil, 2-3 film karesinde bir yeni poza geçer.
// Fizik ve çarpışma akıcı kalır; yalnızca görsel çocuk adım adım ilerler.
[RequireComponent(typeof(Rigidbody))]
public class SteppedVisual : MonoBehaviour
{
    [SerializeField] private Transform visual;
    [Tooltip("Film kare hızı. Her poz bunun 2 ya da 3 karesi boyunca sabit kalır (büyütürsen akıcılaşır).")]
    [SerializeField] private float frameRate = 24f;
    [Tooltip("Bir pozdan diğerine en fazla bu kadar derece yuvarlanır; hızlı top titrek görünmesin.")]
    [SerializeField] private float maxTurnPerStep = 55f;

    private Rigidbody body;
    private Vector3 position;
    private Quaternion rotation;
    private float nextStep;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        rotation = Random.rotation; // her topun yumruları farklı yöne baksın
    }

    void OnEnable() { nextStep = 0f; } // havuzdan çıkınca hemen yeni yerinde görünsün

    void LateUpdate()
    {
        if (Time.time >= nextStep)
        {
            float hold = Random.Range(2, 4) / frameRate;
            nextStep = Time.time + hold;

            Vector3 velocity = body.linearVelocity;
            velocity.y = 0f;
            // Pozun sabit kalacağı sürenin ortasına yerleştir: görüntü çarpışmadan geri kalmasın
            position = transform.position + velocity * (hold * 0.5f);

            float radius = 0.5f * transform.localScale.x;
            float turn = Mathf.Min(velocity.magnitude * hold / radius * Mathf.Rad2Deg, maxTurnPerStep);
            if (turn > 0f) rotation = Quaternion.AngleAxis(turn, Vector3.Cross(Vector3.up, velocity)) * rotation;
        }

        visual.SetPositionAndRotation(position, rotation);
    }
}
