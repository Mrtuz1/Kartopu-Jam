using UnityEngine;

// Bir görüntü nesnesini ortak saate (Claymation) bağlar: gerçek pozu oyun kodu akıcı yönetmeye devam eder,
// ekranda yalnız yeni poz anında değişir. Her karenin başında gerçek poz geri konur.
// Yalnız görüntü nesnelerine eklenir (çarpışana ya da Rigidbody'liye değil).
[DefaultExecutionOrder(-900)]
public class Stepped : MonoBehaviour
{
    private bool local; // ebeveyni de adım adım ilerliyorsa ona göre tutulur

    private Vector3 truePosition, trueScale, heldPosition, heldScale;
    private Quaternion trueRotation, heldRotation;
    private bool held, shown;
    private Renderer[] renderers; // yalnız doku titremesi istenenlerde

    public static void Add(Transform target, bool local = false, bool boils = false)
    {
        var stepped = target.gameObject.AddComponent<Stepped>();
        stepped.local = local;
        if (boils) stepped.renderers = target.GetComponentsInChildren<Renderer>();
    }

    void OnEnable() { held = false; }
    void OnDisable() { Restore(); }
    void FixedUpdate() { Restore(); }
    void Update() { Restore(); }

    void Restore()
    {
        if (!shown) return;
        shown = false;
        transform.localPosition = truePosition;
        transform.localRotation = trueRotation;
        transform.localScale = trueScale;
    }

    // Bütün Update ve coroutine'lerden sonra: ekranda duracak poz
    void LateUpdate()
    {
        Restore();
        Transform t = transform;
        truePosition = t.localPosition;
        trueRotation = t.localRotation;
        trueScale = t.localScale;
        Vector3 parentScale = !local && t.parent != null ? t.parent.lossyScale : Vector3.one;

        if (!held || Claymation.Tick)
        {
            bool first = !held;
            Vector3 lastPosition = heldPosition;
            Quaternion lastRotation = heldRotation;
            held = true;
            heldPosition = local ? t.localPosition : t.position;
            heldRotation = local ? t.localRotation : t.rotation;
            heldScale = Vector3.Scale(trueScale, parentScale);
            if (renderers != null)
                Claymation.Boil(renderers, !first && ((heldPosition - lastPosition).sqrMagnitude > 0.0004f
                                                      || Quaternion.Angle(lastRotation, heldRotation) > 1f));
        }

        if (local)
        {
            t.localPosition = heldPosition;
            t.localRotation = heldRotation;
        }
        else t.SetPositionAndRotation(heldPosition, heldRotation);
        t.localScale = new Vector3(Divide(heldScale.x, parentScale.x), Divide(heldScale.y, parentScale.y), Divide(heldScale.z, parentScale.z));
        shown = true;
    }

    static float Divide(float a, float b) { return Mathf.Abs(b) < 0.0001f ? 0f : a / b; }
}
