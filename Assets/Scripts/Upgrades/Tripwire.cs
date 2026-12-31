using System.Collections.Generic;
using UnityEngine;

//A trap that shocks the first enemy that steps on it.
//At level 3, traps close to each other are linked by a fence that shocks everything crossing it, again and again.
public class Tripwire : MonoBehaviour
{
    public float triggerDistance = 0.9f;
    public float damage = 2f;
    public float stunTime = 2.5f;

    [Header("Fence")]
    public float fenceLength = 6f;
    public float fenceDamage = 0.5f;
    public float fenceStun = 0.6f;
    public float fenceDelay = 1.2f;

    private static readonly List<Tripwire> allTraps = new List<Tripwire>();
    private static readonly Color Spark = new Color(0.5f, 0.8f, 1f);

    private readonly Dictionary<EnemyBrain, float> nextShock = new Dictionary<EnemyBrain, float>();
    private float nextCheck;
    private int timesUsed;
    private float armedAt;
    private Lure bait;
    private SpriteRenderer sprite;
    private Color normalColor;

    private bool IsArmed => Time.time >= armedAt;

    private void Start()
    {
        sprite = GetComponent<SpriteRenderer>();
        normalColor = sprite.color;
        bait = gameObject.AddComponent<Lure>();
        UpdateBait();
    }

    private void UpdateBait()
    {
        bait.radius = TrapUpgrades.Instance.BaitDistance;
        bait.isSound = TrapUpgrades.Instance.BaitGoesThroughWalls;
        bait.enabled = bait.radius > 0 && IsArmed;
    }
    private float nextSpark;

    private void OnEnable()
    {
        allTraps.Add(this);
    }

    private void OnDisable()
    {
        allTraps.Remove(this);
    }

    private void FixedUpdate()
    {
        //The cave may have changed.
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.5f;
            UpdateBait();
            //Dark while it recharges.
            sprite.color = IsArmed ? normalColor : normalColor * new Color(0.4f, 0.4f, 0.4f, 1);
            if (CavePaths.Instance.IsBlocked(transform.position))
            {
                Destroy(gameObject);
                return;
            }
        }

        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (IsArmed && Vector2.Distance(transform.position, enemy.transform.position) < triggerDistance && !enemy.IsStunned)
            {
                Trigger(enemy);
                int uses = TrapUpgrades.Instance.TrapUses;
                if (uses > 0 && timesUsed >= uses)
                {
                    Destroy(gameObject);
                    return;
                }
            }
        }

        if (UpgradeProgress.Level(UpgradeId.Tripwire) >= 3)
        {
            UpdateFences();
        }
    }

    private void Trigger(EnemyBrain enemy)
    {
        timesUsed++;
        armedAt = Time.time + TrapUpgrades.Instance.rearmTime;
        nextCheck = 0;
        Effects.Line(transform.position, enemy.transform.position, Spark, 0.12f, 0.25f);
        Effects.Ring(transform.position, triggerDistance, Spark, 0.3f);
        enemy.Stun(stunTime);
        TrapUpgrades.Instance.TrapTriggered(transform.position);
        TrapUpgrades.Instance.HitWithTrap(enemy, damage);
    }

    private void UpdateFences()
    {
        bool showsSpark = Time.time >= nextSpark;
        if (showsSpark)
        {
            nextSpark = Time.time + 0.12f;
        }
        //Only to the traps after this one in the list, so every pair is done once.
        for (int i = allTraps.IndexOf(this) + 1; i < allTraps.Count; i++)
        {
            Vector2 from = transform.position;
            Vector2 to = allTraps[i].transform.position;
            if (Vector2.Distance(from, to) > fenceLength || !CavePaths.Instance.CanSee(from, to))
            {
                continue;
            }
            if (showsSpark)
            {
                Effects.Line(from, to, Spark, Random.Range(0.02f, 0.07f), 0.14f);
            }
            foreach (EnemyBrain enemy in EnemyBrain.All)
            {
                Shock(enemy, from, to);
            }
        }
    }

    private void Shock(EnemyBrain enemy, Vector2 from, Vector2 to)
    {
        Vector2 line = to - from;
        Vector2 position = enemy.transform.position;
        float along = Mathf.Clamp01(Vector2.Dot(position - from, line) / Mathf.Max(line.sqrMagnitude, 0.01f));
        nextShock.TryGetValue(enemy, out float readyTime);
        if (Vector2.Distance(from + line * along, position) < 0.5f && Time.time >= readyTime)
        {
            nextShock[enemy] = Time.time + fenceDelay;
            Effects.Ring(position, 0.6f, Spark, 0.2f);
            enemy.Stun(fenceStun);
            TrapUpgrades.Instance.HitWithTrap(enemy, fenceDamage);
        }
    }
}
