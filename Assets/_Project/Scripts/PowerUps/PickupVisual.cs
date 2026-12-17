using UnityEngine;

// Güç kutusunun görüntüsü: power.blend modeli ortak saatte döner ve kendi animasyonunu oynatır.
// Boy, yatırma, dönüş ve hız ayarları Resources/Claymation dosyasında.
[RequireComponent(typeof(Pickup))]
public class PickupVisual : MonoBehaviour
{
    [SerializeField] private Transform holder;    // boy, yatırma ve dönüş buradan
    [SerializeField] private GameObject model;    // fbx örneği: animasyon bunun üstünde oynar
    [SerializeField] private AnimationClip clip;  // boşsa model durağan

    private Pickup pickup;
    private bool fresh;
    private Renderer[] renderers;

    void Awake()
    {
        pickup = GetComponent<Pickup>();
        renderers = model.GetComponentsInChildren<Renderer>(true);
    }

    void OnEnable() { fresh = true; }

    void LateUpdate()
    {
        if (!fresh && !Claymation.Tick) return;
        fresh = false;

        ClaymationSettings.Icon icon = Claymation.Settings.For(pickup.kind);
        float time = Claymation.Now;
        Claymation.Boil(renderers, clip != null || icon.spin != 0f || icon.roll != 0f); // duranın (çamur) dokusu sabit
        holder.localPosition = Vector3.up * icon.height;
        holder.localRotation = Quaternion.Euler(icon.tilt, 0f, 0f)
                             * Quaternion.AngleAxis(Mathf.Repeat(time * icon.spin, 360f), Vector3.up)
                             * Quaternion.AngleAxis(Mathf.Repeat(time * icon.roll, 360f), Vector3.forward);
        holder.localScale = Vector3.one * icon.size;
        if (clip != null) ClipPose.Sample(model, clip, Mathf.Repeat(time * icon.animationSpeed, clip.length));
    }
}
