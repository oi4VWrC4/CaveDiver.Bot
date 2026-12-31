using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//One of these is real, the others are reflections that break when they are hit. Only the real one flickers now and then,
//and when it gets hurt it trades places with a reflection.
//Frames: 4 walking, 4 flickering, 4 shattering.
public class TwinBrain : HunterBrain
{
    const int FlickerFrame = 4;
    const int ShatterFrame = 8;

    [Header("Reflections")]
    public int reflectionCount = 3;
    public float circleDistance = 3f;
    public float circleSpeed = 35f;
    public float minFlickerDelay = 2.5f;
    public float maxFlickerDelay = 4.5f;

    public bool IsReflection { get; private set; }
    public override bool IsExtra => IsReflection;

    private TwinBrain original;
    private readonly List<TwinBrain> reflections = new List<TwinBrain>();
    private float angle;
    private float nextStrike;
    private float nextFlicker;
    private bool isShattering;

    protected override void Start()
    {
        base.Start();
        angle = Random.Range(0f, 360f);
        nextStrike = Time.time + Random.Range(1f, 4f);
        nextFlicker = Time.time + Random.Range(minFlickerDelay, maxFlickerDelay);
        for (int i = 0; enabled && !IsReflection && i < reflectionCount; i++)
        {
            TwinBrain copy = Instantiate(this, Paths.RandomPosition(transform.position, 3), Quaternion.identity);
            copy.IsReflection = true;
            copy.original = this;
            copy.biteDamage = 0;
            //All in the same color, or it would be easy to tell which one is real.
            copy.GetComponent<SimpleSpriteAnimation>().frames = GetComponent<SimpleSpriteAnimation>().frames;
            Destructible body = copy.GetComponent<Destructible>();
            body.lootPercent = 0;
            body.upgradeChance = 0;
            foreach (Transform eye in copy.transform)
            {
                Destroy(eye.gameObject);
            }
            reflections.Add(copy);
        }
    }

    protected override void Update()
    {
        base.Update();
        if (IsReflection)
        {
            if (original == null && !isShattering)
            {
                RefusesToDie();
            }
        }
        else if (Time.time >= nextFlicker && !IsAttacking && !IsStunned)
        {
            nextFlicker = Time.time + Random.Range(minFlickerDelay, maxFlickerDelay);
            PlayWithoutStopping(FlickerFrame, 4, 10);
        }
    }

    public override float ChangeDamage(float amount)
    {
        if (isShattering)
        {
            return 0;
        }
        if (!IsReflection && amount > 0)
        {
            TradePlaces();
        }
        //One hit is always enough for a reflection.
        return IsReflection && amount > 0 ? 99 : amount;
    }

    public override bool RefusesToDie()
    {
        if (!IsReflection)
        {
            return false;
        }
        if (!isShattering)
        {
            isShattering = true;
            CancelAttack();
            StartCoroutine(Shatter());
        }
        return true;
    }

    private IEnumerator Shatter()
    {
        isBusy = true;
        GetComponent<Collider2D>().enabled = false;
        yield return PlayAndWait(ShatterFrame, 4, 12);
        Destroy(gameObject);
    }

    private void TradePlaces()
    {
        reflections.RemoveAll(reflection => reflection == null || reflection.isShattering);
        if (reflections.Count == 0 || IsAttacking)
        {
            return;
        }
        TwinBrain other = reflections[Random.Range(0, reflections.Count)];
        Vector2 here = Position;
        Jump(other.transform.position);
        other.Jump(here);
        PlayWithoutStopping(FlickerFrame, 4, 14);
        other.PlayWithoutStopping(FlickerFrame, 4, 14);
    }

    private void Jump(Vector2 position)
    {
        GetComponent<Rigidbody2D>().position = position;
        transform.position = position;
    }

    //They circle around the player, and one after the other comes closer.
    protected override void Hunt()
    {
        if (!SeesPlayer || Time.time >= nextStrike)
        {
            base.Hunt();
            return;
        }
        PlayWalk();
        angle += circleSpeed * Time.fixedDeltaTime;
        Vector2 target = PlayerPosition + (Vector2)(Quaternion.Euler(0, 0, angle) * Vector2.right) * circleDistance;
        MoveTo(Paths.StopBeforeWall(PlayerPosition, target), huntSpeed);
    }

    protected override IEnumerator Strike()
    {
        yield return base.Strike();
        nextStrike = Time.time + Random.Range(2f, 4f);
    }
}
