using UnityEngine;

//Upgrades for the traps from the Tripwire ability: Terraformer, Bait and Rewire.
//Arrays with a value per level start with level 0, which is not having the upgrade.
public class TrapUpgrades : MonoBehaviour
{
    //Null in scenes without the player.
    public static TrapUpgrades Instance { get; private set; }

    [Header("Terraformer")]
    public Web webPrefab;
    public LavaPool lavaPrefab;
    public HealingPatch healingPrefab;

    [Header("Bait")]
    public float[] baitDistance = { 0, 5, 9, 9 };

    [Header("Rewire")]
    [Tooltip("How often a trap works before it's used up. 0 is forever.")]
    public int[] trapUses = { 1, 2, 3, 0 };
    public float rearmTime = 3f;

    private void Awake()
    {
        Instance = this;
    }

    public int TrapUses => trapUses[UpgradeProgress.Level(UpgradeId.Rewire)];
    public float BaitDistance => baitDistance[UpgradeProgress.Level(UpgradeId.Bait)];
    //Level 3 attracts enemies that can't see it.
    public bool BaitGoesThroughWalls => UpgradeProgress.Level(UpgradeId.Bait) >= 3;

    public void TrapTriggered(Vector2 position)
    {
        int level = UpgradeProgress.Level(UpgradeId.Terraformer);
        if (level == 1)
        {
            Instantiate(webPrefab, position, Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
        }
        else if (level >= 2 && !LavaPool.IsNear(position, 0))
        {
            Instantiate(lavaPrefab, position, Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
        }
    }

    //For everything a trap does to an enemy, because kills can leave something behind.
    public void HitWithTrap(EnemyBrain enemy, float damage)
    {
        Vector2 position = enemy.transform.position;
        enemy.Hit(damage);
        if (enemy.IsDead && UpgradeProgress.Level(UpgradeId.Terraformer) >= 3)
        {
            Instantiate(healingPrefab, position, Quaternion.Euler(0, 0, Random.Range(0f, 360f)));
        }
    }
}
