using UnityEngine;

//Explodes when it's shot: opens the rock around it, and hurts everyone close by.
[RequireComponent(typeof(Destructible))]
public class DynamiteCrate : MonoBehaviour
{
    public float digRadius = 3.2f;
    public float hurtRadius = 3f;
    public float enemyDamage = 4f;
    public float playerDamage = 25f;
    public Color color = new Color(1f, 0.65f, 0.25f);

    private void Start()
    {
        GetComponent<Destructible>().Destroyed += Explode;
    }

    private void Explode()
    {
        Vector2 center = transform.position;
        Effects.Flash(center, hurtRadius * 2.2f, color, 0.6f);
        Effects.Ring(center, hurtRadius, color, 0.45f);
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (Vector2.Distance(enemy.transform.position, center) < hurtRadius)
            {
                enemy.Hit(enemyDamage);
            }
        }
        Inventory player = FindAnyObjectByType<Inventory>();
        if (player != null)
        {
            player.GetComponent<PlayerNoise>().MakeNoise(20);
            if (Vector2.Distance(player.transform.position, center) < hurtRadius)
            {
                player.Damage(playerDamage);
            }
        }
        //Another crate close by goes off too.
        foreach (DynamiteCrate other in FindObjectsByType<DynamiteCrate>())
        {
            if (other != this && Vector2.Distance(other.transform.position, center) < hurtRadius)
            {
                other.GetComponent<Destructible>().DealDamage(99);
            }
        }
        if (CaveDigger.Instance != null)
        {
            CaveDigger.Instance.Blast(center, digRadius);
        }
    }
}
