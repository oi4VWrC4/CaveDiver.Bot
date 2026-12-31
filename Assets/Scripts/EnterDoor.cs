using UnityEngine;

public class EnterDoor : MonoBehaviour
{
    int numOfKeysNeed = 1;
    private void OnTriggerStay2D(Collider2D collision)
    {
        if (Input.GetKey(KeyCode.E))
        {
            Inventory playerInventory = collision.GetComponent<Inventory>();
            if (playerInventory != null)
            {
                if (playerInventory.keyCount >= numOfKeysNeed)
                {
                    playerInventory.keyCount -= numOfKeysNeed;
                    Destroy(gameObject);
                }
            }
        }
    }
}
