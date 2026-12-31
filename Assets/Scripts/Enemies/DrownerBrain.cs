using System.Collections;
using UnityEngine;

//Lives in the water and never leaves it. Only ripples show where it is, until the player comes close enough to grab.
//It follows the player from pool to pool.
//Frames: 4 of only ripples, 4 surfacing, 4 grabbing.
public class DrownerBrain : AnimatedBrain
{
    [Header("Water")]
    public float swimSpeed = 1.6f;
    [Tooltip("Can move to other pools up to this far from the player.")]
    public float followDistance = 9f;
    public float followDelay = 3f;

    [Header("Grab")]
    public float grabDistance = 1.9f;
    public float grabReach = 1.7f;
    public float grabDamage = 18f;
    [Tooltip("The player is this slow for a moment after it had them.")]
    public float grabSlow = 0.4f;
    public float grabSlowTime = 1.2f;
    public float restTime = 2.5f;

    private WaterPool pool;
    private Collider2D body;
    private float nextGrab;
    private float nextMove;

    //Under water nothing can hit it.
    public bool IsUnderWater => !body.enabled;

    protected override void Start()
    {
        body = GetComponent<Collider2D>();
        body.enabled = false;
        base.Start();
        Play(0, 4, 4);
        if (!Enter(WaterPool.FindNearest(transform.position, 2)))
        {
            Destroy(gameObject);
        }
    }

    protected override bool NoticesPlayer()
    {
        return PlayerDistance < followDistance;
    }

    public override bool Notices(Lure lure)
    {
        return false;
    }

    protected override void Hunt()
    {
        if (SeesPlayer && PlayerDistance < grabDistance && Time.time >= nextGrab && Paths.CanSee(Position, PlayerPosition) && TryAttack(Grab()))
        {
            return;
        }
        if (Time.time >= nextMove)
        {
            nextMove = Time.time + followDelay;
            Enter(WaterPool.FindNearest(PlayerPosition, followDistance));
        }
        Swim(PlayerPosition);
    }

    protected override void Wander()
    {
        Swim(Position);
    }

    //Returns false if there is something in that water already.
    private bool Enter(WaterPool target)
    {
        if (target == null || (target.Occupant != null && target.Occupant != this))
        {
            return false;
        }
        if (target != pool)
        {
            if (pool != null)
            {
                pool.Occupant = null;
            }
            pool = target;
            pool.Occupant = this;
            GetComponent<Rigidbody2D>().position = pool.transform.position;
            transform.position = pool.transform.position;
        }
        return true;
    }

    //As close to the target as the water allows.
    private void Swim(Vector2 target)
    {
        if (pool == null)
        {
            StandStill();
            return;
        }
        Vector2 center = pool.transform.position;
        Vector2 offset = center + Vector2.ClampMagnitude(target - center, pool.radius - 0.6f) - Position;
        if (offset.magnitude > 0.1f)
        {
            Move(offset, swimSpeed);
        }
        else
        {
            StandStill();
        }
    }

    private IEnumerator Grab()
    {
        body.enabled = true;
        Say("attack");
        yield return PlayAndWait(4, 4, 8);
        PlayWithoutStopping(8, 4, 7);
        bool hasHit = false;
        while (!AnimationIsDone)
        {
            StandStill();
            if (!hasHit && !IsStunned && PlayerDistance < grabReach && !player.IsImmune && !player.IsGhost)
            {
                hasHit = true;
                player.Damage(grabDamage);
                player.GetComponent<PlayerMove>().SlowDown(grabSlow, grabSlowTime);
            }
            yield return new WaitForFixedUpdate();
        }
        //Stays up for a moment, which is the chance to hit it.
        for (float passed = 0; passed < 0.8f || IsStunned; passed += Time.fixedDeltaTime)
        {
            StandStill();
            yield return new WaitForFixedUpdate();
        }
        body.enabled = false;
        Play(0, 4, 4);
        nextGrab = Time.time + restTime;
    }
}
