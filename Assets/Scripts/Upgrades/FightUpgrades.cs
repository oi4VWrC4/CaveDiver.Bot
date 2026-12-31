using UnityEngine;

//Upgrades about hurting, killing and getting hurt: Deep Pockets, Overcharge, Ricochet, Bloodrush, Vulture, Ambush,
//Shock Shell, Second Wind and Symbiote.
//Arrays with a value per level start with level 0, which is not having the upgrade.
[RequireComponent(typeof(Inventory), typeof(PlayerEnergy), typeof(MoveUpgrades))]
public class FightUpgrades : MonoBehaviour
{
    //Null in scenes without the player.
    public static FightUpgrades Instance { get; private set; }

    [Header("Deep Pockets")]
    public int[] extraSpares = { 0, 2, 4, 4 };
    [Tooltip("Extra damage for each spare battery at level 3. 0.08 is 8%.")]
    public float damagePerSpare = 0.08f;

    [Header("Overcharge")]
    public float[] extraEnergy = { 0, 30, 60, 60 };
    public float overchargedDamage = 1.5f;

    [Header("Dynamo")]
    [Tooltip("At level 3, for a shot with a full bar.")]
    public float fullBarDamage = 2f;

    [Header("Ricochet")]
    public int[] bounces = { 0, 1, 2, 2 };
    public float damagePerBounce = 1.5f;

    [Header("Bloodrush")]
    public float killEnergy = 5f;
    public float streakEnergy = 10f;
    [Tooltip("Kills within this many seconds of each other are a streak.")]
    public float streakTime = 5f;
    public int freeShotStreak = 5;
    public float freeShotTime = 5f;

    [Header("Vulture")]
    public float[] stunnedDamage = { 1, 1.5f, 1.5f, 1.5f };
    public float stunnedKillEnergy = 10f;

    [Header("Ambush")]
    public float[] unawareDamage = { 1, 1.5f, 2.5f, 2.5f };

    [Header("Shock Shell")]
    public float shellReach = 1.8f;
    public float[] shellDamage = { 0, 1, 2, 2 };
    public float[] shellStun = { 0, 0.5f, 1.5f, 1.5f };
    [Tooltip("At level 3 it hits everything this close.")]
    public float shellBlastRadius = 3f;

    [Header("Second Wind")]
    public float extraImmunity = 1f;
    public float hurtSpeed = 1.5f;
    public float hurtSpeedTime = 2.5f;
    public float savedHealth = 30f;
    public float savedImmunity = 3f;

    [Header("Symbiote")]
    public float[] healPerKill = { 0, 2, 3, 3 };
    [Tooltip("In biomes that heal the player, from level 2 on.")]
    public float healWhereResting = 2f;
    public float healthOverMaximum = 30f;

    //Shots are free for a moment after a long enough streak.
    public bool HasFreeShots => Time.time < freeShotsEnd;

    private static readonly Color Spark = new Color(0.55f, 0.85f, 1f);

    private Inventory inventory;
    private PlayerEnergy energy;
    private MoveUpgrades movement;
    private int streak;
    private float lastKill = float.NegativeInfinity;
    private float freeShotsEnd;

    private void Awake()
    {
        Instance = this;
        inventory = GetComponent<Inventory>();
        energy = GetComponent<PlayerEnergy>();
        movement = GetComponent<MoveUpgrades>();
        UpgradeProgress.Changed += UpdateCapacity;
    }

    private void Start()
    {
        UpdateCapacity();
    }

    private void OnDestroy()
    {
        UpgradeProgress.Changed -= UpdateCapacity;
    }

    private void UpdateCapacity()
    {
        energy.ExtraSpares = extraSpares[UpgradeProgress.Level(UpgradeId.DeepPockets)];
        energy.ExtraEnergy = extraEnergy[UpgradeProgress.Level(UpgradeId.Overcharge)];
    }

    //--- Shooting ---

    //At level 3 of Ambush nobody hears shots as long as nobody is after the player.
    public bool ShotsAreSilent => UpgradeProgress.Level(UpgradeId.Ambush) >= 3 && !EnemyBrain.All.Exists(enemy => enemy.IsHunting);

    //energyBefore is how much there was before paying for the shot.
    public void PrepareShot(Projectile shot, float energyBefore)
    {
        if (UpgradeProgress.Level(UpgradeId.DeepPockets) >= 3)
        {
            shot.damage *= 1 + energy.Spares * damagePerSpare;
        }
        if (UpgradeProgress.Level(UpgradeId.Overcharge) >= 3 && energyBefore > energy.maxEnergy)
        {
            shot.damage *= overchargedDamage;
        }
        //Not exactly full, because the light always uses a little.
        if (UpgradeProgress.Level(UpgradeId.Dynamo) >= 3 && energyBefore >= energy.maxEnergy * 0.98f)
        {
            shot.damage *= fullBarDamage;
            Effects.Flash(transform.position, 2.5f, Spark, 0.2f);
        }
        int ricochet = UpgradeProgress.Level(UpgradeId.Ricochet);
        shot.SetBounces(bounces[ricochet], ricochet >= 3 ? damagePerBounce : 1);
    }

    //--- Hurting enemies ---

    //Everything that hurts an enemy goes through here, not only shots.
    public float ChangeDamage(EnemyBrain enemy, float damage)
    {
        if (enemy.IsStunned)
        {
            damage *= stunnedDamage[UpgradeProgress.Level(UpgradeId.Vulture)];
        }
        if (!enemy.IsHunting)
        {
            damage *= unawareDamage[UpgradeProgress.Level(UpgradeId.Ambush)];
        }
        return damage;
    }

    public bool DropsMore(EnemyBrain enemy)
    {
        return enemy.IsStunned && UpgradeProgress.Level(UpgradeId.Vulture) >= 2;
    }

    public void EnemyKilled(EnemyBrain enemy)
    {
        streak = Time.time < lastKill + streakTime ? streak + 1 : 1;
        lastKill = Time.time;

        int bloodrush = UpgradeProgress.Level(UpgradeId.Bloodrush);
        if (bloodrush > 0)
        {
            energy.Recharge(bloodrush >= 2 && streak > 1 ? streakEnergy : killEnergy);
        }
        if (bloodrush >= 3 && streak >= freeShotStreak)
        {
            streak = 0;
            freeShotsEnd = Time.time + freeShotTime;
            UpgradeHud.ShowMessage("Free shots!", 1.5f);
            Effects.Ring(transform.position, 1.5f, new Color(1f, 0.35f, 0.3f), 0.4f);
        }

        if (enemy.IsStunned && UpgradeProgress.Level(UpgradeId.Vulture) >= 3)
        {
            energy.Recharge(stunnedKillEnergy);
        }

        int symbiote = UpgradeProgress.Level(UpgradeId.Symbiote);
        if (symbiote > 0)
        {
            CaveGenerator generator = CavePaths.Instance != null ? CavePaths.Instance.GetComponent<CaveGenerator>() : null;
            bool isResting = symbiote >= 2 && generator != null && generator.BiomeAt(transform.position).healPerSecond > 0;
            inventory.Heal(healPerKill[symbiote] * (isResting ? healWhereResting : 1), symbiote >= 3 ? healthOverMaximum : 0);
        }
    }

    //--- Getting hurt ---

    public float ImmunityTime(float normalTime)
    {
        return UpgradeProgress.Level(UpgradeId.SecondWind) > 0 ? normalTime + extraImmunity : normalTime;
    }

    //After a single hit, not for things like venom.
    public void PlayerWasHit()
    {
        if (UpgradeProgress.Level(UpgradeId.SecondWind) >= 2)
        {
            movement.BoostSpeed(hurtSpeed, hurtSpeedTime);
        }

        int shell = UpgradeProgress.Level(UpgradeId.ShockShell);
        if (shell == 0)
        {
            return;
        }
        EnemyBrain attacker = null;
        float nearest = shellReach;
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            float distance = Vector2.Distance(enemy.transform.position, transform.position);
            if (shell >= 3 && distance < shellBlastRadius)
            {
                Zap(enemy, shell);
            }
            else if (distance < nearest)
            {
                attacker = enemy;
                nearest = distance;
            }
        }
        if (shell >= 3)
        {
            Effects.Ring(transform.position, shellBlastRadius, Spark, 0.35f);
        }
        else if (attacker != null)
        {
            Zap(attacker, shell);
        }
    }

    private void Zap(EnemyBrain enemy, int level)
    {
        Effects.Line(transform.position, enemy.transform.position, Spark, 0.12f, 0.25f);
        enemy.Stun(shellStun[level]);
        enemy.Hit(shellDamage[level]);
    }

    //Returns true if the player gets another chance. Only once per run.
    public bool SurviveDeath()
    {
        if (SaveGame.Data.usedSecondWind || UpgradeProgress.Level(UpgradeId.SecondWind) < 3)
        {
            return false;
        }
        SaveGame.Data.usedSecondWind = true;
        inventory.health = Mathf.Min(savedHealth, inventory.maxHealth);
        inventory.GiveImmunity(savedImmunity);
        Effects.Flash(transform.position, 6, Color.white, 0.6f);
        UpgradeHud.ShowMessage("Second Wind!\nThat won't work again this run", 3);
        return true;
    }
}
