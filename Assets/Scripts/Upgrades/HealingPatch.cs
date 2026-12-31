using UnityEngine;

//A bit of glowing moss that heals the player while they stand on it, and fades away after a while.
public class HealingPatch : MonoBehaviour
{
    public float radius = 1.1f;
    public float healPerSecond = 3f;
    public float lifetime = 12f;

    private Inventory player;
    private SpriteRenderer sprite;

    private void Start()
    {
        player = FindAnyObjectByType<Inventory>();
        sprite = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        lifetime -= Time.deltaTime;
        Color color = sprite.color;
        color.a = Mathf.Clamp01(lifetime / 2);
        sprite.color = color;
        if (lifetime <= 0)
        {
            Destroy(gameObject);
        }
        else if (player != null && Vector2.Distance(player.transform.position, transform.position) < radius)
        {
            player.Heal(healPerSecond * Time.deltaTime);
        }
    }
}
