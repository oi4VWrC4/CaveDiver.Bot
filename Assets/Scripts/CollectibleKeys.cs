using UnityEngine;

public class CollectibleKeys : MonoBehaviour
{

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (Input.GetKey(KeyCode.C))
        {
            Inventory playerInventory = collision.GetComponent<Inventory>();
            if (playerInventory != null)
            {
                playerInventory.keyCount++;
                Destroy(gameObject);
            }
        }
        
        
    }

   
}
