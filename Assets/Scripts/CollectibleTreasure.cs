using UnityEngine;

public class CollectibleTreasure : MonoBehaviour
{

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (Input.GetKey(KeyCode.C))
        {
            PlayerEnergy playerEnergy = collision.GetComponent<PlayerEnergy>();
            //Stays on the ground if the player has no room for it.
            if (playerEnergy != null && playerEnergy.PickUpBattery())
            {
                Destroy(gameObject);
            }
        } 
    }

    
}
