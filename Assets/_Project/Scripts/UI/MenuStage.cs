using UnityEngine;
using UnityEngine.UI;

// Menü açıkken küçük sahneyi kurup kamerasının görüntüsünü bu RawImage'a verir.
// Menü arka planının altında durduğu için arka planla birlikte açılıp kapanır.
[RequireComponent(typeof(RawImage))]
public class MenuStage : MonoBehaviour
{
    [SerializeField] private MenuDiorama diorama; // Prefabs/UI/MenuDiorama
    [SerializeField] private Vector3 place = new Vector3(600f, 0f, 0f); // ana kameranın görmediği yer
    [SerializeField] private int resolution = 1024;

    private MenuDiorama instance;
    private RenderTexture picture;

    void OnEnable()
    {
        if (instance == null)
        {
            instance = Instantiate(diorama, place, Quaternion.identity);
            picture = new RenderTexture(resolution, resolution, 24) { antiAliasing = 4, name = "MenuSahnesi" };
            instance.Stage.targetTexture = picture;
            var image = GetComponent<RawImage>();
            image.texture = picture;
            image.color = Color.white; // prefab'da görünmez durur (boş RawImage beyaz kare çizer)
        }
        instance.gameObject.SetActive(true);
        instance.Animate(Claymation.UnscaledNow);
    }

    void OnDisable()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (Claymation.UnscaledTick) instance.Animate(Claymation.UnscaledNow);
    }

    void OnDestroy()
    {
        if (picture != null) picture.Release();
    }
}
