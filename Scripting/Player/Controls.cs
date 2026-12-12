using UnityEngine;
public class Controls : MonoBehaviour
{
    private Vector3 facing;
    
    // Update is called once per frame
    void Update()
    { 
        float dt = Time.deltaTime;   
        
        float horizontal = Input.GetAxis("Horizontal"); // A/D veya Sol/Sağ ok
        float vertical = Input.GetAxis("Vertical");     // W/S veya Yukarı/Aşağı ok

        Vector3 move = new Vector3(horizontal, 0f, vertical);
        transform.Translate(move * 5f * Time.deltaTime);
        
    }
}
