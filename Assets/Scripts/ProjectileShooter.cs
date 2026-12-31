using UnityEngine;

public class ProjectileShooter : MonoBehaviour
{
    public GameObject player;
    public GameObject projectilePrefab;
    private PlayerEnergy energy;
    private PlayerNoise noise;

    void Start()
    {
        //The LightRobot prefab leaves player empty, so default to the object this script is on.
        if (player == null)
        {
            player = gameObject;
        }
        energy = player.GetComponent<PlayerEnergy>();
        noise = player.GetComponent<PlayerNoise>();
    }

    // Update is called once per frame
    void Update()
    {
        if (Time.timeScale == 0)
        {
            return;
        }
        if (Input.GetButtonDown("Fire1"))
        {
            Shoot(Camera.main.ScreenToWorldPoint(Input.mousePosition));
        }
    }

    //Returns null if the player can't shoot right now.
    public Projectile Shoot(Vector2 target)
    {
        float energyBefore = energy.Energy;
        if (!energy.TryShoot())
        {
            SoundPlayer.Play("throw_empty");
            return null;
        }
        SoundPlayer.Play("throw");
        bool isSilent = FightUpgrades.Instance != null && FightUpgrades.Instance.ShotsAreSilent;
        if (noise != null && !isSilent)
        {
            noise.MakeNoise(noise.shotNoise);
        }
        if (BiomeEffects.Instance != null)
        {
            BiomeEffects.Instance.ClearAir();
        }
        Vector2 throwDirection = target - (Vector2)transform.position;
        //With the mouse exactly on the robot there is no direction, and the battery would hang in the air forever.
        if (throwDirection.sqrMagnitude < 0.0001f)
        {
            throwDirection = Vector2.up;
        }
        float angle = Mathf.Atan2(throwDirection.y, throwDirection.x) * Mathf.Rad2Deg;
        //Has to be made in the right place. If it's moved there afterwards, its body can still be in the old place for a moment.
        GameObject projectileInstance = Instantiate(projectilePrefab, transform.position, Quaternion.Euler(0, 0, angle));
        Projectile projectileScript = projectileInstance.GetComponent<Projectile>();
        projectileScript.direction = throwDirection.normalized;
        if (player.TryGetComponent(out PlayerUpgrades upgrades))
        {
            upgrades.PrepareShot(projectileScript, energyBefore);
        }
        projectileScript.Shooter = energy;
        projectileScript.Paid = energyBefore - energy.Energy;
        return projectileScript;
    }
}
