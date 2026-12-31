using System.Collections.Generic;
using UnityEngine;

//The upgrades that work by themselves. The ones with a key are in PlayerAbilities.
[RequireComponent(typeof(Inventory), typeof(PlayerEnergy), typeof(PlayerMove))]
public class PlayerUpgrades : MonoBehaviour
{
    //Null in scenes without the player.
    public static PlayerUpgrades Instance { get; private set; }

    [Header("Plating")]
    public float[] extraHealth = { 0, 25, 50, 50 };

    [Header("Magnet")]
    public float[] magnetRange = { 0, 3, 5, 5 };
    public float magnetSpeed = 6f;

    [Header("Heavy Cells")]
    public float[] shotDamage = { 1, 1.5f, 2, 2 };
    public int shotsPerMassive = 5;
    public float massiveDamage = 3f;
    public float shotPush = 6f;

    [Header("Chain Arc")]
    public int[] arcTargets = { 0, 1, 3, 3 };
    public float arcRange = 3f;
    [Tooltip("Compared to the damage of the shot.")]
    public float arcDamage = 0.5f;

    [Header("Ram Plate")]
    public float ramDamage = 1f;
    public float ramReach = 1f;
    public float ramPush = 9f;
    public float slamStun = 1.5f;

    [Header("Cold Core")]
    public float[] darkRecharge = { 0, 1, 2, 2 };
    [Tooltip("At level 3 the player disappears after this many seconds without light.")]
    public float hideDelay = 3f;

    //Enemies can't notice the player.
    public bool IsHidden => UpgradeProgress.Level(UpgradeId.ColdCore) >= 3 && darkTime >= hideDelay;

    private Inventory inventory;
    private PlayerEnergy energy;
    private PlayerMove movement;
    private float normalHealth;
    private float darkTime;
    private int shotCount;
    private readonly List<EnemyBrain> rammed = new List<EnemyBrain>();
    private readonly List<Collider2D> nearby = new List<Collider2D>();

    private void Awake()
    {
        Instance = this;
        inventory = GetComponent<Inventory>();
        energy = GetComponent<PlayerEnergy>();
        movement = GetComponent<PlayerMove>();
        normalHealth = inventory.maxHealth;
        //On the lower floors the run just goes on.
        if (!RunProgress.IsUnderway)
        {
            UpgradeProgress.StartRun();
        }
        UpgradeProgress.Changed += UpdateHealth;
        UpdateHealth();
    }

    private void OnDestroy()
    {
        UpgradeProgress.Changed -= UpdateHealth;
    }

    private void UpdateHealth()
    {
        float newMaximum = normalHealth + extraHealth[UpgradeProgress.Level(UpgradeId.Plating)];
        if (newMaximum == inventory.maxHealth)
        {
            return;
        }
        //The new part comes filled.
        inventory.health += Mathf.Max(newMaximum - inventory.maxHealth, 0);
        inventory.maxHealth = newMaximum;
        inventory.health = Mathf.Min(inventory.health, newMaximum);
    }

    public static float PoisonStrength => UpgradeProgress.Level(UpgradeId.Plating) >= 2 ? 0.5f : 1;
    public static float LavaStrength => UpgradeProgress.Level(UpgradeId.Plating) >= 3 ? 0.25f : 1;

    private void Update()
    {
        if (energy.LightIsOn || energy.IsSwapping)
        {
            darkTime = 0;
            return;
        }
        darkTime += Time.deltaTime;
        energy.Recharge(darkRecharge[UpgradeProgress.Level(UpgradeId.ColdCore)] * Time.deltaTime);
    }

    //Shooting, using an ability or getting hurt gives away where the player is.
    public void Reveal()
    {
        darkTime = 0;
    }

    private void FixedUpdate()
    {
        PullBatteries();
        Ram();
    }

    //--- Magnet ---

    private void PullBatteries()
    {
        int level = UpgradeProgress.Level(UpgradeId.Magnet);
        if (level == 0 || !energy.HasRoomForBattery)
        {
            return;
        }
        Physics2D.OverlapCircle(transform.position, magnetRange[level], ContactFilter2D.noFilter, nearby);
        foreach (Collider2D other in nearby)
        {
            if (!other.TryGetComponent(out CollectibleTreasure battery)
                || (level < 3 && !CavePaths.Instance.CanSee(transform.position, battery.transform.position)))
            {
                continue;
            }
            battery.transform.position = Vector3.MoveTowards(battery.transform.position, transform.position, magnetSpeed * Time.fixedDeltaTime);
            if (Vector2.Distance(battery.transform.position, transform.position) < 0.3f && energy.PickUpBattery())
            {
                Destroy(battery.gameObject);
                return;
            }
        }
    }

    //--- Shots ---

    //Called for every new shot, before it flies.
    public void PrepareShot(Projectile shot, float energyBefore)
    {
        Reveal();
        int level = UpgradeProgress.Level(UpgradeId.HeavyCells);
        shot.damage = shotDamage[level];
        shot.push = level >= 2 ? shotPush : 0;
        shotCount++;
        if (level >= 3 && shotCount % shotsPerMassive == 0)
        {
            shot.damage *= massiveDamage;
            shot.push *= 2;
            shot.transform.localScale *= 1.8f;
        }
        FightUpgrades.Instance.PrepareShot(shot, energyBefore);
    }

    public void ShotHit(EnemyBrain target, float damage)
    {
        int level = UpgradeProgress.Level(UpgradeId.ChainArc);
        List<EnemyBrain> hit = new List<EnemyBrain> { target };
        Vector2 from = target.transform.position;
        bool fromStunned = target.IsStunned;
        for (int i = 0; i < arcTargets[level]; i++)
        {
            //Stunned enemies conduct better.
            float range = level >= 3 && fromStunned ? arcRange * 2 : arcRange;
            EnemyBrain next = null;
            foreach (EnemyBrain enemy in EnemyBrain.All)
            {
                float distance = Vector2.Distance(from, enemy.transform.position);
                if (distance < range && !hit.Contains(enemy) && CavePaths.Instance.CanSee(from, enemy.transform.position))
                {
                    next = enemy;
                    range = distance;
                }
            }
            if (next == null)
            {
                return;
            }
            Effects.Line(from, next.transform.position, new Color(0.6f, 0.85f, 1f), 0.09f, 0.18f);
            hit.Add(next);
            from = next.transform.position;
            fromStunned = next.IsStunned;
            next.Hit(damage * arcDamage);
        }
    }

    //--- Dashing ---

    public void DashStarted()
    {
        Reveal();
        rammed.Clear();
        if (UpgradeProgress.Level(UpgradeId.RamPlate) > 0)
        {
            //Otherwise touching the enemy would hurt the player just as much.
            inventory.GiveImmunity(0.35f);
        }
    }

    private void Ram()
    {
        int level = UpgradeProgress.Level(UpgradeId.RamPlate);
        if (level == 0 || !movement.IsDashing)
        {
            return;
        }
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            Vector2 offset = enemy.transform.position - transform.position;
            if (offset.magnitude > ramReach || rammed.Contains(enemy))
            {
                continue;
            }
            rammed.Add(enemy);
            Effects.Ring(enemy.transform.position, 0.7f, new Color(1f, 0.85f, 0.5f), 0.2f);
            if (level >= 2)
            {
                enemy.Push(movement.DashDirection * ramPush, 0.25f, level >= 3 ? slamStun : 0);
            }
            enemy.Hit(ramDamage);
        }
    }
}
