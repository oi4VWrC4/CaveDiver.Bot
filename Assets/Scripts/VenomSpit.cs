using UnityEngine;

//A slow glob of venom that poisons the player. It can be dodged, or shot out of the air because it has a Destructible.
public class VenomSpit : MonoBehaviour
{
    public Rigidbody2D rbody;
    public float speed = 4f;
    public float lifetime = 4f;

    public void Launch(Vector2 direction)
    {
        rbody.linearVelocity = direction.normalized * speed;
        transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.TryGetComponent(out Inventory inventory) && inventory.IsGhost)
        {
            return;
        }
        if (collision.TryGetComponent(out Poison poison))
        {
            poison.StartPoison();
            Destroy(gameObject);
        }
        //Flies over items, webs and other enemies, so only walls are left.
        else if (!collision.isTrigger && collision.GetComponent<EnemyBrain>() == null)
        {
            Destroy(gameObject);
        }
    }
}