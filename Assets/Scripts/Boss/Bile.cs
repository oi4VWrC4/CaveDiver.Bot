using UnityEngine;

//One drop of what the heart spits. Flies straight until it hits a wall or the player.
public class Bile : MonoBehaviour
{
    public float damage = 12f;
    public float reach = 0.55f;

    private Vector2 velocity;
    private Inventory player;

    public void Launch(Vector2 newVelocity, Inventory target)
    {
        velocity = newVelocity;
        player = target;
        transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(newVelocity.y, newVelocity.x) * Mathf.Rad2Deg);
    }

    private void Update()
    {
        Vector2 position = (Vector2)transform.position + velocity * Time.deltaTime;
        transform.position = position;
        if (CavePaths.Instance.Map.IsWall(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y)))
        {
            Destroy(gameObject);
        }
        else if (player != null && !player.IsGhost && Vector2.Distance(position, player.transform.position) < reach)
        {
            player.Damage(damage);
            Destroy(gameObject);
        }
    }
}