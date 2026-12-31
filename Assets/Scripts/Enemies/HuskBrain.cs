using System.Collections;
using UnityEngine;

//Looks like one more broken robot until the player walks past it. Keeps its distance and throws batteries.
//Frames: 1 lying, 3 getting up, 4 walking, 4 throwing.
public class HuskBrain : AnimatedBrain
{
    [Header("Waking up")]
    public float wakeDistance = 2.8f;

    [Header("Throwing")]
    public ThrownBattery batteryPrefab;
    public float closestDistance = 3f;
    public float furthestDistance = 6f;
    public float minThrowDelay = 2.2f;
    public float maxThrowDelay = 3.5f;

    public bool IsAwake { get; private set; }

    private float nextThrow;

    protected override void Start()
    {
        base.Start();
        Play(0, 1, 1);
    }

    protected override bool NoticesPlayer()
    {
        return IsAwake ? base.NoticesPlayer() : PlayerDistance < wakeDistance && Paths.CanSee(Position, PlayerPosition);
    }

    public override bool Notices(Lure lure)
    {
        return IsAwake && base.Notices(lure);
    }

    protected override void Hunt()
    {
        if (!IsAwake)
        {
            StartCoroutine(GetUp());
            return;
        }
        if (SeesPlayer && Time.time >= nextThrow && PlayerDistance < furthestDistance + 1.5f && TryAttack(Throw()))
        {
            return;
        }
        Play(4, 4, 6);
        if (!SeesPlayer || PlayerDistance > furthestDistance)
        {
            ChaseOrSearch();
        }
        else if (PlayerDistance < closestDistance)
        {
            BackOff(huntSpeed);
        }
        else
        {
            StandStill();
        }
    }

    protected override void Wander()
    {
        IsAwake = false;
        StandStill();
        Play(0, 1, 1);
    }

    private IEnumerator GetUp()
    {
        isBusy = true;
        yield return PlayAndWait(1, 3, 5);
        IsAwake = true;
        isBusy = false;
        nextThrow = Time.time + 0.5f;
    }

    private IEnumerator Throw()
    {
        PlayWithoutStopping(8, 4, 5);
        yield return WindUp(0.4f);
        if (!IsStunned)
        {
            Vector2 direction = (PlayerPosition - Position).normalized;
            Instantiate(batteryPrefab, Position + direction * 0.4f, Quaternion.identity).Launch(direction);
        }
        while (!AnimationIsDone)
        {
            StandStill();
            yield return new WaitForFixedUpdate();
        }
        nextThrow = Time.time + Random.Range(minThrowDelay, maxThrowDelay);
    }
}
