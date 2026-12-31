using UnityEngine;

//Upgrades for moving around: Greased Treads, Capacitor Dash, Dynamo and Soft Treads.
//Arrays with a value per level start with level 0, which is not having the upgrade.
[RequireComponent(typeof(PlayerEnergy))]
public class MoveUpgrades : MonoBehaviour
{
    [Header("Greased Treads")]
    public float[] speed = { 1, 1.15f, 1.15f, 1.15f };
    [Tooltip("How fast the player still is in a web from level 2 on.")]
    public float speedInWebs = 0.8f;
    [Tooltip("At level 3 sprinting gets faster and faster, up to this.")]
    public float longSprintSpeed = 1.35f;
    public float longSprintTime = 3f;

    [Header("Capacitor Dash")]
    public float[] dashCost = { 1, 0.5f, 0.5f, 0.5f };
    [Tooltip("At level 3 a dash is free if something this close is attacking.")]
    public float dodgeDistance = 3f;

    [Header("Dynamo")]
    public float[] walkRecharge = { 0, 0.7f, 0.7f, 0.7f };
    public float[] sprintRecharge = { 0, 0.7f, 1.4f, 1.4f };

    [Header("Soft Treads")]
    public float[] noise = { 1, 0.6f, 0.35f, 0.35f };
    [Tooltip("How far away enemies notice the player, compared to normal.")]
    public float[] sight = { 1, 0.85f, 0.7f, 0.7f };
    [Tooltip("At level 3, while the light is off.")]
    public float sightInDark = 0.4f;

    private PlayerEnergy energy;
    private Vector2 lastPosition;
    private float sprintTime;
    private float boost = 1;
    private float boostEnd;

    private void Awake()
    {
        energy = GetComponent<PlayerEnergy>();
        lastPosition = transform.position;
    }

    private void FixedUpdate()
    {
        float currentSpeed = Vector2.Distance(transform.position, lastPosition) / Time.fixedDeltaTime;
        lastPosition = transform.position;
        if (currentSpeed > 0.5f)
        {
            int level = UpgradeProgress.Level(UpgradeId.Dynamo);
            energy.Recharge((currentSpeed > 3.3f ? sprintRecharge : walkRecharge)[level] * Time.fixedDeltaTime);
        }
    }

    //--- Speed ---

    //Called every physics step while moving. Not used for dashes.
    public float SpeedMultiplier(bool isSprinting)
    {
        int level = UpgradeProgress.Level(UpgradeId.GreasedTreads);
        sprintTime = isSprinting ? sprintTime + Time.fixedDeltaTime : 0;
        float longSprint = level >= 3 ? Mathf.Lerp(1, longSprintSpeed, sprintTime / longSprintTime) : 1;
        return speed[level] * longSprint * (Time.time < boostEnd ? boost : 1);
    }

    public float SpeedInWeb(float normalSpeed)
    {
        return UpgradeProgress.Level(UpgradeId.GreasedTreads) >= 2 ? Mathf.Max(normalSpeed, speedInWebs) : normalSpeed;
    }

    public void BoostSpeed(float multiplier, float seconds)
    {
        boost = multiplier;
        boostEnd = Time.time + seconds;
    }

    //--- Dashing ---

    public int MaxDashes => UpgradeProgress.Level(UpgradeId.CapacitorDash) >= 2 ? 2 : 1;

    public float DashCost(float normalCost)
    {
        return IsDodging() ? 0 : normalCost * dashCost[UpgradeProgress.Level(UpgradeId.CapacitorDash)];
    }

    //Is the player about to be hit, with the upgrade that makes dodging free?
    public bool IsDodging()
    {
        if (UpgradeProgress.Level(UpgradeId.CapacitorDash) < 3)
        {
            return false;
        }
        foreach (EnemyBrain enemy in EnemyBrain.All)
        {
            if (enemy.IsAttacking && Vector2.Distance(enemy.transform.position, transform.position) < dodgeDistance)
            {
                return true;
            }
        }
        foreach (VenomSpit venom in FindObjectsByType<VenomSpit>())
        {
            if (Vector2.Distance(venom.transform.position, transform.position) < dodgeDistance)
            {
                return true;
            }
        }
        return false;
    }

    //--- Not being noticed ---

    private bool IsSneaking => UpgradeProgress.Level(UpgradeId.SoftTreads) >= 3 && !energy.LightIsOn;

    public float NoiseMultiplier => IsSneaking ? 0 : noise[UpgradeProgress.Level(UpgradeId.SoftTreads)];
    public float SightMultiplier => IsSneaking ? sightInDark : sight[UpgradeProgress.Level(UpgradeId.SoftTreads)];
}
