using System.Collections;
using UnityEngine;

//Chases the player and lunges, like the salamander, but with its own pictures for walking and attacking.
//The Neighbor and the Broodmother use it as it is, others add something to it.
public class HunterBrain : AnimatedBrain
{
    [Header("Attack")]
    public float biteDistance = 1.9f;
    [Tooltip("The lunge hits when it gets this close.")]
    public float biteReach = 1f;
    public float biteDamage = 15f;
    public float windUpTime = 0.5f;
    public float lungeSpeed = 7f;
    public float lungeTime = 0.3f;
    public float restTime = 0.9f;

    [Header("Frames")]
    public int walkFrame = 0;
    public int walkCount = 4;
    public float walkRate = 6f;
    [Tooltip("-1 if it has no pictures for attacking.")]
    public int attackFrame = -1;
    public int attackCount = 4;

    protected override void Start()
    {
        base.Start();
        PlayWalk();
    }

    protected void PlayWalk()
    {
        Play(walkFrame, walkCount, walkRate);
    }

    protected override void Hunt()
    {
        if (SeesPlayer && PlayerDistance < biteDistance && Paths.CanSee(Position, PlayerPosition) && TryAttack(Strike()))
        {
            return;
        }
        PlayWalk();
        ChaseOrSearch();
    }

    protected override void Wander()
    {
        PlayWalk();
        base.Wander();
    }

    protected virtual IEnumerator Strike()
    {
        if (attackFrame >= 0)
        {
            PlayWithoutStopping(attackFrame, attackCount, attackCount / (windUpTime + lungeTime));
        }
        yield return Lunge(windUpTime, lungeSpeed, lungeTime, biteDamage, restTime, biteReach);
    }
}
