using UnityEngine;

// Oyuncu kedi: fizik akıcı kalır, görüntü kartopları (SteppedVisual) gibi adım adım ilerler.
// Konum, yön ve poz birlikte ortak saatin (Claymation) her pozunda yenilenir; arada kedi yerinde durur.
public class CatVisual : MonoBehaviour
{
    [SerializeField] private Transform pivot;   // yönü buradan döner
    [SerializeField] private Transform model;   // kedi.fbx örneği: animasyon bunun üstünde oynar
    [SerializeField] private AnimationClip idle;
    [SerializeField] private AnimationClip walk;

    [Header("Kil animasyonu")]
    [SerializeField] private float maxTurnPerStep = 60f;   // her pozda en fazla bu kadar döner

    [Header("Yürüyüş")]
    [SerializeField] private float walkFrom = 0.8f;        // bu hızın altında idle
    [SerializeField] private float stride = 3f;            // bir walk döngüsünde gidilen yol (m)
    [SerializeField] private float maxCyclesPerSecond = 2.5f;

    private Rigidbody body;
    private Vector3 offset;   // pivotun gövdeye göre yeri
    private Vector3 position; // görüntünün durduğu yer
    private Quaternion facing;
    private bool walking;
    private float cycle;    // süren animasyonun kaçıncı turunda
    private bool fresh = true;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        offset = pivot.position - transform.position;
        facing = Quaternion.LookRotation(Vector3.back); // oyun başında yüzü kameraya dönük
        Claymation.Boil(model.GetComponentsInChildren<Renderer>(), true); // kedi hep canlı (bekleme animasyonu)
    }

    void LateUpdate()
    {
        Vector3 velocity = body.linearVelocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;

        bool moving = speed > walkFrom;
        if (moving != walking)
        {
            walking = moving;
            cycle = 0f;
        }
        cycle += walking
            ? Mathf.Min(speed / stride, maxCyclesPerSecond) * Time.deltaTime
            : Time.deltaTime / idle.length;

        if (fresh || Claymation.Tick)
        {
            fresh = false;
            float hold = Claymation.StepLength;
            // Pozun sabit kalacağı sürenin ortasına yerleştir: görüntü gövdeden geri kalmasın
            position = transform.position + offset + velocity * (hold * 0.5f);
            if (walking) facing = Quaternion.RotateTowards(facing, Quaternion.LookRotation(velocity), maxTurnPerStep);
            AnimationClip clip = walking ? walk : idle;
            ClipPose.Sample(model.gameObject, clip, Mathf.Repeat(cycle, 1f) * clip.length);
        }

        pivot.SetPositionAndRotation(position, facing); // gövde kaysa da poz arasında görüntü sabit kalsın
    }
}
