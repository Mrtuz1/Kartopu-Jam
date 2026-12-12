using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class CamFollow : MonoBehaviour
{
    [SerializeField] private GameObject player;
    [SerializeField] private List<Vector3> offset = new List<Vector3>();
    [SerializeField] private InputActionAsset actions; // PlayerControls.inputactions
    private InputAction cycleCamera;
    private int indice = 0;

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
    }

    // Update is called once per frame
    void Update()
    {
        if (player == null || offset.Count == 0) return;

        if (cycleCamera != null && cycleCamera.WasPressedThisFrame())
        {
            changeIndice();
        }
        
        gameObject.transform.position = player.transform.position + offset[indice];
        
            }

    void changeIndice()
    {
        indice++;
        indice %= offset.Count;
    }
    
}
