using UnityEngine;
using UnityEngine.SceneManagement;

public class Inventory : MonoBehaviour
{
    public int keyCount = 0;
    public float maxHealth = 100;
    public float health = 100;
    [Tooltip("Seconds after a hit in which nothing can hurt the player.")]
    public float immunityTime = 1.5f;
    private float immuneUntil;

    public bool IsImmune => Time.time < immuneUntil;
    //Set by CreativeMode. Nothing can hurt or notice the player.
    public bool IsGhost { get; set; }

    //Enemies add themselves to this count when they spawn (see Destructible), so it never has to be set by hand.
    public int EnemiesAlive { get; private set; }
    private bool anyEnemySpawned = false;
    private WalkerGenerator mapGenerator;
    private bool hasGoal;
    private bool isOver;

    private void Start()
    {
        mapGenerator = FindAnyObjectByType<WalkerGenerator>();
        hasGoal = FindAnyObjectByType<RunGoal>() != null;
    }

    private void Update()
    {
        //While the map is still being built more enemies are on the way, so the player can't have won yet.
        bool mapIsGenerating = mapGenerator != null && mapGenerator.enabled && !mapGenerator.complete;
        //In the endless cave there are always more enemies. There the player wins with RunGoal.
        if (!hasGoal && anyEnemySpawned && EnemiesAlive <= 0 && !mapIsGenerating)
        {
            Escape();
        }
    }

    //Wins the run.
    public void Escape()
    {
        EndRun(RunEnd.Won);
    }

    //Leaves with all the gold.
    public void GiveUp()
    {
        EndRun(RunEnd.GaveUp);
    }

    //After winning there is an extra screen. Otherwise the shop opens right here, and the next run starts after it.
    private void EndRun(RunEnd end)
    {
        //Several things can kill the player in the same frame.
        if (isOver)
        {
            return;
        }
        isOver = true;
        if (end == RunEnd.Died)
        {
            SoundPlayer.Play("death");
        }
        RunProgress.End(end);
        UpgradeProgress.OpenShop();
        RunGoal goal = FindAnyObjectByType<RunGoal>();
        if (end == RunEnd.Won || goal == null)
        {
            SceneManager.LoadScene(end == RunEnd.Won ? "Win" : "Game Over");
            return;
        }
        goal.OpenShop(end == RunEnd.Died);
    }

    public void EnemySpawned()
    {
        anyEnemySpawned = true;
        EnemiesAlive++;
    }

    public void EnemyKilled()
    {
        EnemiesAlive--;
    }

    public void GiveImmunity(float seconds)
    {
        immuneUntil = Mathf.Max(immuneUntil, Time.time + seconds);
    }

    public float LastHurtTime { get; private set; } = float.NegativeInfinity;

    //overMaximum is how far above the maximum this can go.
    public void Heal(float amount, float overMaximum = 0)
    {
        //Health that's already higher than this allows stays.
        health = Mathf.Max(health, Mathf.Min(health + amount, maxHealth + overMaximum));
    }

    //For bites and other single hits. Gives the player a moment of immunity.
    public void Damage(float damage)
    {
        if (damage <= 0 || IsImmune || IsGhost)
        {
            return;
        }
        if (LightUpgrades.Instance != null && LightUpgrades.Instance.BlockHit())
        {
            return;
        }
        LoseHealth(damage);
        if (health > 0)
        {
            SoundPlayer.Play("hurt");
        }
        FightUpgrades upgrades = FightUpgrades.Instance;
        GiveImmunity(upgrades != null ? upgrades.ImmunityTime(immunityTime) : immunityTime);
        if (upgrades != null && health > 0)
        {
            upgrades.PlayerWasHit();
        }
    }

    //For things that hurt a little every frame, like venom. Doesn't give immunity, but immunity does stop it.
    public void LoseHealth(float amount)
    {
        if (IsImmune || IsGhost)
        {
            return;
        }
        if (PlayerUpgrades.Instance != null)
        {
            PlayerUpgrades.Instance.Reveal();
        }
        LastHurtTime = Time.time;
        health = Mathf.Max(health - amount * CaveFloors.Damage, 0);
        if (health <= 0 && !(FightUpgrades.Instance != null && FightUpgrades.Instance.SurviveDeath()))
        {
            if (Tutorial.Instance != null)
            {
                Tutorial.Instance.Revive();
                return;
            }
            EndRun(RunEnd.Died);
        }
    }
}
