using System.Collections.Generic;
using UnityEngine;

//Burns the player when they walk into it. Enemies walk around it, unless they are made for the heat or can fly.
public class LavaPool : MonoBehaviour
{
    public float radius = 1.1f;
    public float damage = 8f;
    [Tooltip("Damage per second to enemies that aren't made for the heat. 0 for normal pools, because they walk around those.")]
    public float enemyDamage = 0f;
    [Tooltip("Seconds until it's gone. 0 is never.")]
    public float lifetime = 0f;

    private float nextBurn;
    private static readonly List<LavaPool> allPools = new List<LavaPool>();

    private Inventory player;

    private void OnEnable()
    {
        allPools.Add(this);
    }

    private void OnDisable()
    {
        allPools.Remove(this);
    }

    private void Start()
    {
        player = FindAnyObjectByType<Inventory>();
        //So the pools don't all bubble at the same moment.
        GetComponent<SimpleSpriteAnimation>().frameRate *= Random.Range(0.8f, 1.2f);
        if (lifetime > 0)
        {
            Destroy(gameObject, lifetime);
        }
    }

    private void BurnEnemies()
    {
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (!enemy.ignoresLava && Vector2.Distance(enemy.transform.position, transform.position) < radius)
            {
                //Only traps make pools like this.
                TrapUpgrades.Instance.HitWithTrap(enemy, enemyDamage * 0.5f);
            }
        }
    }

    private void FixedUpdate()
    {
        //A bit smaller than it looks, so only touching the edge is fine.
        if (player != null && Vector2.Distance(player.transform.position, transform.position) < radius - 0.1f)
        {
            player.Damage(damage * PlayerUpgrades.LavaStrength);
        }
        if (enemyDamage > 0 && Time.time >= nextBurn)
        {
            nextBurn = Time.time + 0.5f;
            BurnEnemies();
        }
    }

    public static bool IsNear(Vector2 position, float distance)
    {
        return Blocks(position, position, distance);
    }

    //Does something that goes straight from one position to another come this close to lava?
    public static bool Blocks(Vector2 from, Vector2 to, float distance)
    {
        Vector2 line = to - from;
        foreach (LavaPool pool in allPools)
        {
            Vector2 center = pool.transform.position;
            float along = line == Vector2.zero ? 0 : Mathf.Clamp01(Vector2.Dot(center - from, line) / line.sqrMagnitude);
            if (Vector2.Distance(from + line * along, center) < pool.radius + distance)
            {
                return true;
            }
        }
        return false;
    }
}
