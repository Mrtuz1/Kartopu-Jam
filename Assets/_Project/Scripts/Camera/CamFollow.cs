using UnityEngine;
using UnityEngine.InputSystem;

// Tepeden bakan takip kamerası.
// C (gamepad: Y/Üçgen) ile yakınlık seviyeleri arasında geçer.
public class CamFollow : MonoBehaviour
{
    [SerializeField] private InputActionAsset actions; // PlayerControls.inputactions

    [Header("Görünüm")]
    [Tooltip("90 = tam tepeden. 60-75 arası hafif eğik, engellerin yüksekliği daha iyi görünür.")]
    [Range(45f, 90f)] [SerializeField] private float pitch = 90f;
    [Tooltip("Oyuncuya uzaklık seviyeleri. C tuşu sıradakine geçer.")]
    [SerializeField] private float[] distances = { 25f, 35f, 18f };
    [Tooltip("Takip yumuşaklığı (saniye). 0 = anında.")]
    [SerializeField] private float smoothTime = 0.08f;

    private GameObject player; // Spawner SetPlayer ile verir
    private InputAction cycleCamera;
    private int index;
    private Vector3 velocity;
    private bool snapped;

    void Awake()
    {
        if (actions != null) cycleCamera = actions.FindAction("Player/CycleCamera", true);
    }

    void OnEnable() { cycleCamera?.Enable(); }
    void OnDisable() { cycleCamera?.Disable(); }

    // Spawner oyuncuyu doğurunca kameraya hedefi buradan verir
    public void SetPlayer(GameObject newPlayer)
    {
        player = newPlayer;
        snapped = false;
    }

    void Update()
    {
        if (cycleCamera != null && cycleCamera.WasPressedThisFrame() && distances.Length > 0)
            index = (index + 1) % distances.Length;
    }

    // Oyuncu hareket ettikten sonra takip et, titreme olmasın
    void LateUpdate()
    {
        if (player == null || distances.Length == 0) return;

        Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
        Vector3 goal = player.transform.position - rot * Vector3.forward * distances[index % distances.Length];

        if (!snapped || smoothTime <= 0f)
        {
            transform.position = goal; // ilk karede direkt oyuncunun üstüne git
            snapped = true;
        }
        else
        {
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime);
        }

        transform.rotation = rot;
    }
}
