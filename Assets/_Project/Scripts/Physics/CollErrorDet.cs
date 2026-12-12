using UnityEngine;
using System.Collections;
public class CollErrorDet : MonoBehaviour
{
    private bool detection = false;

    public GameObject blocker;
    private GameObject me;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        me = gameObject;
    }

    // Update is called once per frame
    void Update()
    {

        if (detection)
        {
            me.transform.position += new Vector3(blocker.transform.position.x, 0.0f , blocker.transform.position.z);
        }
        
    }

    void OnCollision(Collision col)
    {
        if (col.gameObject.CompareTag("Block"))
        {
            if (Vector3.Dot(blocker.transform.position, me.transform.position) == 0.0f)
            {
                detection = true;
            }
            else
            {
                detection = false;
            }
        }
    }
    
    
}
