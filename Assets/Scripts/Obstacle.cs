using UnityEngine;

public class Obstacle : MonoBehaviour
{
    public int damagePerHit = 1;
    private void OnCollisionEnter2D(Collision2D collision)
    {
        Inventory inventoryPlayer = collision.gameObject.GetComponent<Inventory>();
        if (inventoryPlayer != null)
        {
            inventoryPlayer.Damage(damagePerHit);
        }
    }
}
