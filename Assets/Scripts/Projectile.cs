using UnityEngine;

public class Projectile : MonoBehaviour
{
    public Rigidbody2D rbody;
    public float speed = 10f;
    public Vector2 direction = Vector2.right;
    //Set by PlayerUpgrades.
    [HideInInspector] public float damage = 1;
    [HideInInspector] public float push;
    //Set by ProjectileShooter, so the player gets a part of the energy back if it misses.
    public PlayerEnergy Shooter { get; set; }
    public float Paid { get; set; }
    private bool hasHit;
    private bool canBounce;
    private int bouncesLeft;
    private float damagePerBounce;

    //Shots that can bounce look for walls themselves, instead of waiting until they touch one.
    public void SetBounces(int count, float damageMultiplier)
    {
        canBounce = count > 0;
        bouncesLeft = count;
        damagePerBounce = damageMultiplier;
    }

    private void Awake()
    {
        rbody.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void Turn(Vector2 newDirection)
    {
        direction = newDirection.normalized;
        rbody.SetRotation(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    private void Miss()
    {
        hasHit = true;
        if (Shooter != null)
        {
            Shooter.RefundMiss(Paid);
        }
        Destroy(gameObject);
    }

    private static bool IsWall(Collider2D other)
    {
        //CaveWalls puts them at z = 1.
        //Wax is there too, but it breaks.
        return other.transform.position.z > 0.5f && !other.TryGetComponent(out Destructible _);
    }

    private void FixedUpdate()
    {
        //There are no walls where the cave isn't loaded, so the shot would never end.
        if (!hasHit && CavePaths.Instance != null && !CavePaths.Instance.Map.IsLoaded(rbody.position))
        {
            Miss();
            return;
        }
        if (LightUpgrades.Instance != null)
        {
            EnemyBrain target = LightUpgrades.Instance.FindTarget(rbody.position, direction);
            if (target != null)
            {
                Vector2 toTarget = (Vector2)target.transform.position - rbody.position;
                Turn(Vector3.RotateTowards(direction, toTarget.normalized, 5 * Time.fixedDeltaTime, 0));
            }
        }

        const float size = 0.2f;
        if (canBounce && !hasHit && CavePaths.Instance != null
            && CavePaths.Instance.FindWall(rbody.position, direction, speed * Time.fixedDeltaTime + size, out Vector2 point, out Vector2 normal)
            && IsWall(CavePaths.Instance.LastWall))
        {
            SoundPlayer.PlayAt("hit_rock", point, bouncesLeft <= 0 ? 1 : 0.6f);
            if (bouncesLeft <= 0)
            {
                Miss();
                return;
            }
            bouncesLeft--;
            damage *= damagePerBounce;
            Turn(Vector2.Reflect(direction, normal));
            rbody.position = point + normal * size;
            return;
        }

        Vector2 motion = direction * speed * Time.fixedDeltaTime;
        Vector2 newPosition = rbody.position + motion;
        rbody.MovePosition(newPosition);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        //Destroy waits until the end of the frame, so it could still touch something else.
        if (hasHit)
        {
            return;
        }
        if (collision.gameObject.tag == "Player")
        {
            return;
        }
        if (collision.gameObject.tag == "Collectible")
        {
            return;
        }
        if (canBounce && IsWall(collision))
        {
            return;
        }
        //Things that can break count as a hit too.
        if (!collision.TryGetComponent(out Destructible _))
        {
            SoundPlayer.PlayAt("hit_rock", transform.position);
            Miss();
            return;
        }

        hasHit = true;
        if (LightUpgrades.Instance != null)
        {
            damage *= LightUpgrades.Instance.ShotDamageAt(transform.position);
        }
        if (collision.TryGetComponent(out EnemyBrain enemy))
        {
            //The boss has its own sounds for this.
            if (!(enemy is BossEye) && !(enemy is BossHeart))
            {
                SoundPlayer.PlayAt("hit_enemy", transform.position);
            }
            if (push > 0)
            {
                enemy.Push(direction * push, 0.2f, 0);
            }
            //Before the damage, because that can destroy the enemy.
            if (PlayerUpgrades.Instance != null)
            {
                PlayerUpgrades.Instance.ShotHit(enemy, damage);
            }
        }
        Destructible destructibleObject = collision.gameObject.GetComponent<Destructible>();
        if (destructibleObject != null)
        {
            destructibleObject.DealDamage(damage);
        } 
        Destroy(gameObject);
    }
}
