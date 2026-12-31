using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//What all smart enemies have in common: noticing the player, finding the way, and wandering around otherwise.
//Each kind of enemy has its own script that decides what it does while hunting.
[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBrain : MonoBehaviour
{
    //So the player never has to dodge a whole group at the same moment.
    const int MaxAttackers = 2;
    //Further away than this they do nothing. That's well outside the screen, and saves a lot of work.
    const float SleepDistance = 22f;
    //Seconds between two monsters that make a sound when they notice the player.
    const float NoticeSoundDelay = 4f;
    const float NoticeSoundDistance = 14f;
    //How long after its start the bite is heard in the attack sounds. The part before it is the warning.
    const float StrikeTime = 0.4f;

    public float wanderSpeed = 0.8f;
    public float huntSpeed = 2.2f;
    [Tooltip("How far it can see the player while their light is on.")]
    public float sightInLight = 10f;
    [Tooltip("How far it can see the player while their light is off.")]
    public float sightInDark = 3f;
    [Tooltip("How long it keeps looking around where it last saw the player.")]
    public float searchTime = 5f;
    public bool ignoresWebs = false;
    [Tooltip("Walks or flies straight over lava.")]
    public bool ignoresLava = false;
    [Tooltip("Turn towards where it's going. For sprites drawn from above, facing up.")]
    public bool turnsToMove = true;
    [Tooltip("Comes when the player touches one of the threads in the spider's nest.")]
    public bool isSpider = false;
    [Tooltip("About how much gold it drops on the last floor. CaveFloors makes it less on the ones before.")]
    public float gold = 5f;
    [Tooltip("Its sounds in the SoundList: this, then _notice, _attack, _hurt and _death. Every kind has its own. Can be empty.")]
    public string voice = "";

    //A copy, because hitting an enemy can remove it from the real list.
    public static List<EnemyBrain> All => new List<EnemyBrain>(allBrains);

    public bool IsHunting => player != null && !player.IsGhost && (SeesPlayer || Time.time < lastSeenTime + searchTime);
    //Came along with another one, like the rest of a swarm. These aren't counted when there is a limit.
    public virtual bool IsExtra => false;
    public bool IsDead => GetComponent<Destructible>().health <= 0;
    public bool IsStunned => Time.time < stunnedUntil;
    public bool IsAttacking { get; private set; }
    public bool SeesPlayer { get; private set; }
    //Set this while an enemy is doing something that isn't an attack and shouldn't be interrupted.
    protected bool isBusy;

    protected Vector2 Position => body.position;
    protected Vector2 PlayerPosition => player.transform.position;
    protected float PlayerDistance => Vector2.Distance(Position, PlayerPosition);
    protected CavePaths Paths => CavePaths.Instance;
    //Where it's going or looking, also for enemies whose picture doesn't turn.
    protected Vector2 LookDirection { get; private set; }

    protected Inventory player;
    protected Vector2 lastSeenPosition;

    private static readonly List<EnemyBrain> allBrains = new List<EnemyBrain>();
    private static float nextNoticeSound;
    private bool wasHunting;

    protected PlayerEnergy playerEnergy;
    private MoveUpgrades playerMovement;
    private FlashlightBeam flashlight;
    private Rigidbody2D body;
    private GlowingEyes eyes;
    private SpriteRenderer sprite;
    private Color shownColor;
    private float lastSeenTime = float.NegativeInfinity;
    private float nextLook;
    private float hurtUntil;
    private float stunnedUntil;
    private float confusedUntil;
    private float nextConfusedBite;
    private float pushedUntil;
    private Vector2 pushVelocity;
    private float slamStun;
    private Vector2 lastPushPosition;
    private float slowness = 1;
    private float slowedUntil;

    private Vector2 pathTarget;
    private Vector2 waypoint;
    private float nextSteer;
    private Vector2 wanderTarget;
    private float nextWander;

    protected virtual void OnEnable()
    {
        allBrains.Add(this);
    }

    protected virtual void OnDisable()
    {
        allBrains.Remove(this);
    }

    protected virtual void Start()
    {
        body = GetComponent<Rigidbody2D>();
        //Physics only runs 50 times per second. Without this everything would jitter on faster screens.
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        eyes = GetComponent<GlowingEyes>();
        sprite = GetComponent<SpriteRenderer>();
        player = FindAnyObjectByType<Inventory>();
        if (player == null || Paths == null)
        {
            Debug.LogWarning("Smart enemies need a player and a CaveGenerator with CavePaths.", this);
            enabled = false;
            return;
        }
        playerEnergy = player.GetComponent<PlayerEnergy>();
        playerMovement = player.GetComponent<MoveUpgrades>();
        flashlight = player.GetComponentInChildren<FlashlightBeam>();
        wanderTarget = Position;
    }

    protected virtual void Update()
    {
        //Flash red for a moment after a hit.
        Color normal = IsStunned ? new Color(0.6f, 0.75f, 1f) : Color.white;
        Color color = Time.time < hurtUntil ? new Color(1f, 0.3f, 0.3f) : normal;
        if (color != shownColor)
        {
            shownColor = color;
            sprite.color = color;
        }
    }

    private void FixedUpdate()
    {
        if (PlayerDistance > SleepDistance && !IsAttacking && !isBusy)
        {
            StandStill();
            return;
        }
        //Looking a few times per second is enough, and not all enemies at once.
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + Random.Range(0.1f, 0.2f);
            bool isHidden = PlayerUpgrades.Instance != null && PlayerUpgrades.Instance.IsHidden;
            SeesPlayer = !player.IsGhost && !isHidden && !IsStunned && NoticesPlayer();
            if (SeesPlayer)
            {
                RememberPlayer();
            }
            bool isHunting = IsHunting;
            if (isHunting && !wasHunting && PlayerDistance < NoticeSoundDistance && Time.unscaledTime >= nextNoticeSound)
            {
                nextNoticeSound = Time.unscaledTime + NoticeSoundDelay;
                Say("notice");
            }
            wasHunting = isHunting;
        }

        if (Time.time < pushedUntil)
        {
            SlideAway();
            return;
        }
        if (IsStunned)
        {
            StandStill();
            return;
        }
        if (IsAttacking || isBusy)
        {
            return;
        }
        if (Time.time < confusedUntil && AttackOthers())
        {
            return;
        }
        Lure lure = Lure.FindFor(this);
        //A player right in front of it is still more interesting.
        if (lure != null && !(SeesPlayer && PlayerDistance < 1.5f))
        {
            FollowLure(lure.transform.position);
            return;
        }
        if (IsHunting)
        {
            Hunt();
        }
        else
        {
            Wander();
        }
    }

    //--- Sounds ---

    //notice, attack, hurt or death.
    public virtual void Say(string what)
    {
        if (voice != "")
        {
            SoundPlayer.PlayAt(voice + "_" + what, transform.position);
        }
    }

    //For those that already make another sound when they show themselves.
    protected static void SkipNoticeSound()
    {
        nextNoticeSound = Time.unscaledTime + NoticeSoundDelay;
    }

    //--- For special enemies ---

    //Called after all upgrades. 0 means it wasn't hurt at all.
    public virtual float ChangeDamage(float amount)
    {
        return amount;
    }

    //Called when it has no health left. Return true if something else happens than dying.
    public virtual bool RefusesToDie()
    {
        return false;
    }

    //Tells it where the player is. It keeps looking there for this much longer than normal.
    public void Alert(float extraTime = 0)
    {
        if (player == null)
        {
            player = FindAnyObjectByType<Inventory>();
        }
        if (player != null)
        {
            RememberPlayer();
            lastSeenTime += extraTime;
        }
    }

    //--- What upgrades can do to it ---

    public void Hit(float damage, bool alwaysDropsLoot = false)
    {
        GetComponent<Destructible>().DealDamage(damage, alwaysDropsLoot);
    }

    public void Stun(float seconds)
    {
        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
        SeesPlayer = false;
    }

    //1 is full speed. Doesn't slow down its attacks.
    public void Slow(float speedMultiplier, float seconds)
    {
        slowness = Time.time < slowedUntil ? Mathf.Min(slowness, speedMultiplier) : speedMultiplier;
        slowedUntil = Time.time + seconds;
    }

    //Attacks other enemies instead of the player.
    public void Confuse(float seconds)
    {
        confusedUntil = Time.time + seconds;
    }

    //stunOnWall is how long it's stunned if it hits a wall on the way.
    public virtual void Push(Vector2 velocity, float seconds, float stunOnWall)
    {
        lastPushPosition = Position - velocity;
        pushVelocity = velocity;
        pushedUntil = Time.time + seconds;
        slamStun = stunOnWall;
    }

    private void SlideAway()
    {
        body.linearVelocity = pushVelocity;
        //Slanted walls aren't straight ahead, but they do stop it.
        bool isStopped = Vector2.Distance(Position, lastPushPosition) < pushVelocity.magnitude * Time.fixedDeltaTime * 0.6f
            && !Paths.CanWalk(Position, Position + pushVelocity.normalized * 0.2f);
        lastPushPosition = Position;
        if (slamStun > 0 && (isStopped || Paths.DistanceToWall(Position, pushVelocity, 0.7f) < 0.7f))
        {
            pushedUntil = 0;
            Stun(slamStun);
        }
    }

    //Returns false if there is nobody close enough.
    private bool AttackOthers()
    {
        EnemyBrain target = null;
        float nearest = 7;
        foreach (EnemyBrain other in allBrains)
        {
            float distance = Vector2.Distance(Position, other.transform.position);
            if (other != this && distance < nearest && Paths.CanSee(Position, other.transform.position))
            {
                target = other;
                nearest = distance;
            }
        }
        if (target == null)
        {
            return false;
        }
        if (nearest > 1)
        {
            MoveTo(target.transform.position, huntSpeed);
        }
        else
        {
            StandStill();
            if (Time.time >= nextConfusedBite)
            {
                nextConfusedBite = Time.time + 1;
                target.Hit(1);
            }
        }
        return true;
    }

    //Lure already checks the distance.
    public virtual bool Notices(Lure lure)
    {
        return lure.isSound || Paths.CanSee(Position, lure.transform.position);
    }

    protected virtual void FollowLure(Vector2 target)
    {
        if (Vector2.Distance(Position, target) > 0.8f)
        {
            MoveTo(target, huntSpeed);
        }
        else
        {
            StandStill();
            Face(target - Position);
        }
    }

    //Called every physics step while it knows about the player, or is still searching.
    protected abstract void Hunt();

    protected virtual bool NoticesPlayer()
    {
        float sight = playerEnergy == null || playerEnergy.LightIsOn ? sightInLight : sightInDark;
        if (playerMovement != null)
        {
            sight *= playerMovement.SightMultiplier;
        }
        return PlayerDistance < sight && Paths.CanSee(Position, PlayerPosition);
    }

    protected Vector2 BeamDirection => flashlight != null ? flashlight.transform.up : Vector2.up;

    //Is the player's flashlight shining on it?
    protected bool IsInBeam()
    {
        if (LightUpgrades.Instance != null && LightUpgrades.Instance.IsInReflection(Position))
        {
            return true;
        }
        return flashlight != null && flashlight.Illuminates(Position) && Paths.CanSee(Position, PlayerPosition);
    }

    protected void RememberPlayer()
    {
        lastSeenPosition = PlayerPosition;
        lastSeenTime = Time.time;
    }

    //Getting shot gives away where the player is.
    public void WasHit()
    {
        hurtUntil = Time.time + 0.12f;
        if (!IsDead)
        {
            Say("hurt");
        }
        if (player != null)
        {
            RememberPlayer();
        }
    }

    //Go to where the player was last seen, then look around there.
    protected void ChaseOrSearch()
    {
        if (SeesPlayer || Vector2.Distance(Position, lastSeenPosition) > 1)
        {
            MoveTo(lastSeenPosition, huntSpeed);
        }
        else
        {
            //Moves the point to search a bit, so it checks different places.
            lastSeenPosition = Paths.RandomPosition(Position, 4);
        }
    }

    protected virtual void Wander()
    {
        if (Time.time >= nextWander)
        {
            wanderTarget = Paths.RandomPosition(Position, 6);
            nextWander = Time.time + Random.Range(4f, 9f);
        }
        if (Vector2.Distance(Position, wanderTarget) > 0.3f)
        {
            MoveTo(wanderTarget, wanderSpeed);
        }
        else
        {
            StandStill();
        }
    }

    protected void StandStill()
    {
        body.linearVelocity = Vector2.zero;
    }

    //Moves along a path around the walls.
    protected void MoveTo(Vector2 target, float speed)
    {
        if (Time.time >= nextSteer || Vector2.Distance(target, pathTarget) > 1)
        {
            nextSteer = Time.time + Random.Range(0.2f, 0.3f);
            pathTarget = target;
            waypoint = PickWaypoint(target);
        }
        Vector2 offset = waypoint - Position;
        if (offset.magnitude > 0.05f)
        {
            Move(offset, Mathf.Min(speed, offset.magnitude / Time.fixedDeltaTime));
        }
        else
        {
            StandStill();
            nextSteer = 0;
        }
    }

    //The furthest point of the path it can go to in a straight line, which looks smoother than following every tile.
    private Vector2 PickWaypoint(Vector2 target)
    {
        if (Vector2.Distance(Position, target) < 8 && Paths.CanWalk(Position, target, !ignoresLava))
        {
            return target;
        }
        List<Vector2> path = Paths.FindPath(Position, target, !ignoresLava);
        if (path.Count == 0)
        {
            return Position;
        }
        for (int i = Mathf.Min(path.Count - 1, 6); i > 0; i--)
        {
            if (Paths.CanWalk(Position, path[i], !ignoresLava))
            {
                return path[i];
            }
        }
        //Squeezed against a wall: first get back to the middle of the tunnel.
        return Vector2.Distance(Position, path[0]) > 0.1f || path.Count == 1 ? path[0] : path[1];
    }

    protected void Move(Vector2 direction, float speed)
    {
        if (!ignoresWebs)
        {
            speed *= Web.SpeedAt(Position);
        }
        if (Time.time < slowedUntil && !IsAttacking)
        {
            speed *= slowness;
        }
        body.linearVelocity = direction.normalized * speed;
        Face(direction);
    }

    protected void Face(Vector2 direction)
    {
        LookDirection = direction;
        if (turnsToMove && direction != Vector2.zero)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90;
            body.SetRotation(Mathf.MoveTowardsAngle(body.rotation, angle, 540 * Time.fixedDeltaTime));
        }
    }

    //Starts an attack, unless enough others are attacking already.
    protected bool TryAttack(IEnumerator attack)
    {
        int attackers = 0;
        foreach (EnemyBrain brain in allBrains)
        {
            if (brain.IsAttacking)
            {
                attackers++;
            }
        }
        if (IsAttacking || attackers >= MaxAttackers)
        {
            return false;
        }
        StartCoroutine(Attack(attack));
        return true;
    }

    private IEnumerator Attack(IEnumerator attack)
    {
        IsAttacking = true;
        yield return attack;
        IsAttacking = false;
    }

    //Also stops everything else it was in the middle of.
    protected void CancelAttack()
    {
        StopAllCoroutines();
        IsAttacking = false;
        isBusy = false;
        SetFlare(0);
    }

    //Straight away from the player if possible, otherwise more and more to the side. In a dead end it's cornered.
    protected void BackOff(float speed)
    {
        Vector2 away = (Position - PlayerPosition).normalized;
        foreach (float angle in new[] { 0f, 40f, -40f, 80f, -80f })
        {
            Vector2 direction = Quaternion.Euler(0, 0, angle) * away;
            if (Paths.CanWalk(Position, Position + direction))
            {
                Move(direction, speed);
                return;
            }
        }
        StandStill();
    }

    //The warning before an attack: it stops, faces the player, and its eyes flare up.
    protected IEnumerator WindUp(float time)
    {
        bool hasWarned = false;
        for (float passed = 0; passed < time; passed += Time.fixedDeltaTime)
        {
            StandStill();
            if (IsStunned)
            {
                break;
            }
            if (!hasWarned && time - passed <= StrikeTime)
            {
                hasWarned = true;
                Say("attack");
            }
            Face(PlayerPosition - Position);
            SetFlare(passed / time);
            yield return new WaitForFixedUpdate();
        }
        SetFlare(0);
    }

    //Jumps at the player and bites if it reaches them. The direction is fixed at the start, so it can be dodged.
    //reach is how close it has to get to hit.
    protected IEnumerator Lunge(float windUpTime, float speed, float time, float damage, float restTime, float reach = 1f)
    {
        yield return WindUp(windUpTime);
        Vector2 direction = PlayerPosition - Position;
        for (float passed = 0; passed < time && !IsStunned; passed += Time.fixedDeltaTime)
        {
            Move(direction, speed);
            if (PlayerDistance < reach)
            {
                player.Damage(damage);
                break;
            }
            yield return new WaitForFixedUpdate();
        }
        for (float passed = 0; passed < restTime; passed += Time.fixedDeltaTime)
        {
            StandStill();
            yield return new WaitForFixedUpdate();
        }
    }

    private void SetFlare(float amount)
    {
        if (eyes != null)
        {
            eyes.Flare = amount;
        }
    }
}