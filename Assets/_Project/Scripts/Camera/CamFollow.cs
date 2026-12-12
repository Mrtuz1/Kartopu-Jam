using UnityEngine;
using System.Collections.Generic;

public class CamFollow : MonoBehaviour
{
    [SerializeField] private GameObject player;
    [SerializeField] private List<Vector3> offset = new List<Vector3>();
    private int indice = 0;

    // Spawner oyuncuyu doğurunca kameraya hedefi buradan verir
    public void SetPlayer(GameObject newPlayer)
    {
        player = newPlayer;
    }

    // Update is called once per frame
    void Update()
    {
        if (player == null || offset.Count == 0) return;

        if (Input.GetKeyDown(KeyCode.C))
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
