using UnityEngine;

//What a husk throws. If it misses, the player can sometimes still pick it up.
[RequireComponent(typeof(Rigidbody2D))]
public class ThrownBattery : MonoBehaviour
{
    public float speed = 6f;
    public float lifetime = 2.5f;
    public float damage = 12f;
    public GameObject batteryPrefab;
    [Range(0f, 1f)]
    public float batteryChance = 0.3f;

    private bool isUsed;

    public void Launch(Vector2 direction)
    {
        Rigidbody2D body = GetComponent<Rigidbody2D>();
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.linearVelocity = direction.normalized * speed;
        body.angularVelocity = 500;
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isUsed)
        {
            return;
        }
        if (collision.TryGetComponent(out Inventory player))
        {
            if (!player.IsGhost)
            {
                isUsed = true;
                player.Damage(damage);
                Destroy(gameObject);
            }
        }
        //Flies over items and other enemies, so only walls are left.
        else if (!collision.isTrigger && collision.GetComponent<EnemyBrain>() == null)
        {
            isUsed = true;
            if (Random.value < batteryChance)
            {
                Vector2 back = GetComponent<Rigidbody2D>().linearVelocity.normalized * 0.5f;
                Instantiate(batteryPrefab, (Vector2)transform.position - back, Quaternion.identity);
            }
            Destroy(gameObject);
        }
    }
}
