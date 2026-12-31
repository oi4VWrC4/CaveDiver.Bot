using UnityEngine;

public class Destructible : MonoBehaviour
{
    public float health = 5;
    public GameObject dropPrefab;
    public int lootPercent = 100;

    [Tooltip("Sometimes dropped by enemies that count for the win.")]
    public UpgradePickup upgradePrefab;
    [Range(0f, 1f)]
    public float upgradeChance = 0.04f;

    //For things that aren't enemies. Damaged is only called if it still has health left.
    public event System.Action Damaged;
    public event System.Action Destroyed;

    //Only set for enemies. Stays null for things like curtains.
    private Inventory playerInventory;

    private void Start()
    {
        //Anything destructible that also hurts the player (has an Obstacle) counts as an enemy.
        if (GetComponent<Obstacle>() != null)
        {
            playerInventory = FindAnyObjectByType<Inventory>();
            if (playerInventory != null)
            {
                playerInventory.EnemySpawned();
            }
        }
    }

    public void DealDamage(float amount, bool alwaysDropsLoot = false)
    {
        //Destroy only takes effect at the end of the frame, so make sure two hits at once don't count as two kills.
        if (health <= 0)
        {
            return;
        }

        bool isEnemy = TryGetComponent(out EnemyBrain brain);
        FightUpgrades upgrades = isEnemy ? FightUpgrades.Instance : null;
        if (upgrades != null)
        {
            //Before it notices the hit, because unaware enemies can take more.
            amount = upgrades.ChangeDamage(brain, amount);
        }
        if (isEnemy)
        {
            amount = brain.ChangeDamage(amount);
            if (amount <= 0)
            {
                return;
            }
        }
        health -= amount;
        if (isEnemy)
        {
            brain.WasHit();
            if (health <= 0 && brain.RefusesToDie())
            {
                return;
            }
        }
        if (health > 0)
        {
            Damaged?.Invoke();
        }
        if (health <= 0)
        {
            if (dropPrefab != null)
            {
                int randomNumber = Random.Range(1, 101);
                int chance = upgrades != null && upgrades.DropsMore(brain) ? lootPercent * 2 : lootPercent;
                if (randomNumber <= chance || alwaysDropsLoot)
                {
                    GameObject dropInstance = Instantiate(dropPrefab);
                    dropInstance.transform.position = transform.position;
                }
            }

            if (playerInventory != null)
            {
                playerInventory.EnemyKilled();

                if (Random.value < upgradeChance)
                {
                    UpgradePickup.Drop(upgradePrefab, transform.position);
                }
            }
            if (isEnemy)
            {
                CaveFloors.DropMonsterGold((Vector2)transform.position + Random.insideUnitCircle * 0.3f, brain.gold);
            }
            if (upgrades != null)
            {
                upgrades.EnemyKilled(brain);
            }

            Destroyed?.Invoke();
            if (isEnemy)
            {
                brain.Say("death");
            }
            Destroy(gameObject);
        }
    }
}
