using System.Collections.Generic;
using UnityEngine;

//The upgrades that are used with a key. What they cost is in the UpgradeList asset.
//Arrays with a value per level start with level 1.
[RequireComponent(typeof(PlayerEnergy), typeof(Inventory))]
public class PlayerAbilities : MonoBehaviour
{
    [Tooltip("One key for each ability slot.")]
    public KeyCode[] keys = { KeyCode.Q, KeyCode.Mouse1 };

    [Header("Afterimage")]
    public Lure decoyPrefab;
    public float[] decoyTime = { 4, 7, 7 };

    [Header("Volatile Cell")]
    public ThrownDevice bombPrefab;
    public float[] bombRadius = { 2.2f, 3.2f, 3.2f };
    public float bombDamage = 3f;

    [Header("Railshot")]
    public float railLength = 14f;
    public float railDamage = 4f;
    [Tooltip("How far enemies can be from the middle of the beam.")]
    public float[] railWidth = { 0.6f, 1.1f, 1.1f };
    [Tooltip("Level 3 breaks through walls up to this many tiles thick.")]
    public float railWallThickness = 4f;

    [Header("Drill")]
    [Tooltip("Seconds it takes to dig one step.")]
    public float[] drillStepTime = { 0.45f, 0.25f, 0.25f };
    public float drillNoise = 10f;
    [Tooltip("How far a dash goes through rock at level 3.")]
    public float drillDashDistance = 3f;

    [Header("Tripwire")]
    public Tripwire trapPrefab;
    public int[] maxTraps = { 2, 4, 4 };

    [Header("Noisemaker")]
    public ThrownDevice noisemakerPrefab;
    public float[] noisemakerTime = { 4, 7, 7 };
    public float noisemakerBlastRadius = 2.5f;
    public float noisemakerDamage = 2f;

    [Header("Flashbang")]
    public float[] flashRadius = { 4, 6, 6 };
    public float[] flashStun = { 2, 3, 3 };
    [Tooltip("At level 3 enemies attack each other for this long after they wake up.")]
    public float confusionTime = 4f;

    [Header("Repair")]
    public float[] repairHealth = { 25, 40, 40 };
    public float repairImmunity = 2.5f;

    public float throwDistance = 7f;

    private PlayerEnergy energy;
    private Inventory inventory;
    private PlayerNoise noise;
    private PlayerUpgrades upgrades;
    private Rigidbody2D body;
    private Lure decoy;
    private readonly List<Tripwire> traps = new List<Tripwire>();
    private float drillTime;

    private Vector2 Position => transform.position;

    private void Start()
    {
        energy = GetComponent<PlayerEnergy>();
        inventory = GetComponent<Inventory>();
        noise = GetComponent<PlayerNoise>();
        upgrades = GetComponent<PlayerUpgrades>();
        body = GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        Vector2 aim = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        List<Upgrade> abilities = UpgradeProgress.GetAbilities();
        for (int i = 0; i < abilities.Count; i++)
        {
            if (abilities[i].id == UpgradeId.Drill)
            {
                if (Input.GetKey(keys[i]))
                {
                    HoldDrill(aim, Time.deltaTime);
                }
                else
                {
                    drillTime = 0;
                }
            }
            else if (Input.GetKeyDown(keys[i]))
            {
                Use(abilities[i].id, aim);
            }
        }
    }

    public static float CostOf(UpgradeId id)
    {
        Upgrade upgrade = UpgradeList.Get(id);
        int level = Mathf.Clamp(UpgradeProgress.Level(id), 1, upgrade.energyCosts.Length);
        return upgrade.energyCosts[level - 1];
    }

    //Is there enough of what it costs?
    public bool CanAfford(UpgradeId id)
    {
        return id == UpgradeId.VolatileCell ? energy.Spares > 0 : energy.IsUnlimited || energy.Energy >= CostOf(id);
    }

    //Returns false if nothing happened. The Drill isn't in here, because it has to be held.
    public bool Use(UpgradeId id, Vector2 aim)
    {
        int index = UpgradeProgress.Level(id) - 1;
        if (index < 0 || energy.IsSwapping)
        {
            return false;
        }
        //Going to an afterimage that's already there is free.
        if (id == UpgradeId.Afterimage && index >= 2 && decoy != null)
        {
            SwapWithDecoy();
            return true;
        }
        if (id == UpgradeId.Repair && inventory.health >= inventory.maxHealth)
        {
            return false;
        }
        if (id == UpgradeId.VolatileCell ? !energy.TryUseSpare() : !energy.TryUse(CostOf(id)))
        {
            return false;
        }

        upgrades.Reveal();
        switch (id)
        {
            case UpgradeId.Afterimage:
                if (decoy != null)
                {
                    Destroy(decoy.gameObject);
                }
                decoy = Instantiate(decoyPrefab, transform.position, Quaternion.identity);
                decoy.timeLeft = decoyTime[index];
                decoy.GetComponent<SpriteRenderer>().sprite = GetComponent<SpriteRenderer>().sprite;
                break;
            case UpgradeId.VolatileCell:
                ThrownDevice bomb = Throw(bombPrefab, aim);
                bomb.blastRadius = bombRadius[index];
                bomb.blastDamage = bombDamage;
                bomb.alwaysDropsLoot = index >= 2;
                break;
            case UpgradeId.Railshot:
                FireRailshot(aim, index);
                break;
            case UpgradeId.Tripwire:
                traps.RemoveAll(trap => trap == null);
                if (traps.Count >= maxTraps[index])
                {
                    Destroy(traps[0].gameObject);
                    traps.RemoveAt(0);
                }
                traps.Add(Instantiate(trapPrefab, transform.position, Quaternion.identity));
                break;
            case UpgradeId.Noisemaker:
                ThrownDevice noisemaker = Throw(noisemakerPrefab, aim);
                noisemaker.fuseTime = noisemakerTime[index];
                noisemaker.blastRadius = index >= 2 ? noisemakerBlastRadius : 0;
                noisemaker.blastDamage = noisemakerDamage;
                break;
            case UpgradeId.Flashbang:
                Flash(index);
                break;
            case UpgradeId.Repair:
                inventory.Heal(repairHealth[index]);
                if (index >= 2)
                {
                    inventory.GiveImmunity(repairImmunity);
                }
                Effects.Ring(Position, 1.2f, new Color(0.4f, 1f, 0.5f), 0.5f);
                break;
        }
        return true;
    }

    //When the boss closes its gate. Otherwise the player could swap out of the fight and never get back in.
    public void RemoveDecoyOutside(Vector2 center, float radius)
    {
        if (decoy != null && Vector2.Distance(decoy.transform.position, center) > radius)
        {
            Destroy(decoy.gameObject);
            decoy = null;
        }
    }

    private void SwapWithDecoy()
    {
        Vector3 target = decoy.transform.position;
        decoy.transform.position = transform.position;
        Effects.Line(Position, target, new Color(0.5f, 0.8f, 1f), 0.2f, 0.25f);
        transform.position = target;
        body.position = target;
        //Only once per decoy.
        decoy.timeLeft = Mathf.Min(decoy.timeLeft, 2);
        decoy = null;
        upgrades.Reveal();
    }

    private ThrownDevice Throw(ThrownDevice prefab, Vector2 aim)
    {
        Vector2 target = Position + Vector2.ClampMagnitude(aim - Position, throwDistance);
        ThrownDevice device = Instantiate(prefab, transform.position, Quaternion.identity);
        device.target = CavePaths.Instance.StopBeforeWall(Position, target);
        return device;
    }

    private void Flash(int index)
    {
        MakeNoise(10);
        Effects.Flash(Position, flashRadius[index] * 1.5f, new Color(1f, 0.97f, 0.85f), 0.6f);
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (Vector2.Distance(Position, enemy.transform.position) < flashRadius[index] && CavePaths.Instance.CanSee(Position, enemy.transform.position))
            {
                enemy.Stun(flashStun[index]);
                if (index >= 2)
                {
                    enemy.Confuse(flashStun[index] + confusionTime);
                }
            }
        }
    }

    private void FireRailshot(Vector2 aim, int index)
    {
        MakeNoise(14);
        Vector2 direction = (aim - Position).normalized;
        CavePaths paths = CavePaths.Instance;
        Vector2 end = Position + direction * paths.DistanceToWall(Position, direction, railLength);
        while (index >= 2 && Vector2.Distance(Position, end) < railLength && BreakWall(ref end, direction))
        {
            end = Position + direction * paths.DistanceToWall(Position, direction, railLength);
        }

        Effects.Line(Position, end, new Color(1f, 0.95f, 0.6f), railWidth[index] * 0.6f, 0.35f);
        Effects.Flash(Position, 3, new Color(1f, 0.9f, 0.6f), 0.3f);
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            float along = Mathf.Clamp(Vector2.Dot((Vector2)enemy.transform.position - Position, direction), 0, Vector2.Distance(Position, end));
            if (Vector2.Distance(Position + direction * along, enemy.transform.position) < railWidth[index])
            {
                enemy.Hit(railDamage);
            }
        }
    }

    //Makes a hole if the other side of the wall is close enough.
    private bool BreakWall(ref Vector2 wallStart, Vector2 direction)
    {
        CaveMap map = CavePaths.Instance.Map;
        for (float depth = 0.5f; depth <= railWallThickness; depth += 0.25f)
        {
            Vector2 position = wallStart + direction * depth;
            if (!CavePaths.Instance.IsBlocked(position) && map.IsLoaded(position))
            {
                return CaveDigger.Instance.Dig(wallStart - direction * 0.7f, position);
            }
        }
        return false;
    }

    //--- Drill ---

    //Returns true while it's drilling.
    public bool HoldDrill(Vector2 aim, float time)
    {
        int index = UpgradeProgress.Level(UpgradeId.Drill) - 1;
        Vector2 target = Position + (aim - Position).normalized * 1.1f;
        if (index < 0 || energy.IsSwapping || !CaveDigger.Instance.CanDigAt(target))
        {
            drillTime = 0;
            return false;
        }
        //Keeps its progress without energy, so the little that slowly comes back is enough to dig out of anywhere.
        if (!energy.TryUse(CostOf(UpgradeId.Drill) * time))
        {
            return false;
        }
        upgrades.Reveal();
        MakeNoise(drillNoise);
        if (Random.value < time * 25)
        {
            Vector2 tip = Position + (target - Position) * 0.6f;
            Effects.Line(tip, tip + Random.insideUnitCircle * 0.5f, new Color(1f, 0.7f, 0.3f), 0.05f, 0.15f);
        }
        drillTime += time;
        if (drillTime >= drillStepTime[index])
        {
            drillTime = 0;
            CaveDigger.Instance.Dig(Position, target);
        }
        return true;
    }

    //At level 3 a dash makes its own way.
    public void DashStarted(Vector2 direction)
    {
        bool isEquipped = UpgradeProgress.GetAbilities().Exists(ability => ability.id == UpgradeId.Drill);
        if (isEquipped && UpgradeProgress.Level(UpgradeId.Drill) >= 3)
        {
            CaveDigger.Instance.Dig(Position, Position + direction.normalized * drillDashDistance);
        }
    }

    private void MakeNoise(float loudness)
    {
        if (noise != null)
        {
            noise.MakeNoise(loudness);
        }
    }
}
