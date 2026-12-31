using System.Collections;
using UnityEngine;

//Doesn't hurt anyone itself. It sprays the player with a scent that all mites and drones can follow.
//Frames: 4 flying, 4 spraying.
public class DroneBrain : AnimatedBrain
{
    [Header("Spray")]
    public float sprayDistance = 2.4f;
    public float sprayReach = 3f;
    public float scentTime = 14f;
    public float sprayDelay = 7f;

    private float nextSpray;

    protected override void Start()
    {
        base.Start();
        Play(0, 4, 14);
    }

    protected override bool NoticesPlayer()
    {
        return BiomeEffects.CanSmellPlayer(Position) || base.NoticesPlayer();
    }

    protected override void Hunt()
    {
        Play(0, 4, 14);
        if (Time.time < nextSpray)
        {
            BackOff(huntSpeed * 0.7f);
            return;
        }
        if (SeesPlayer && PlayerDistance < sprayDistance && Paths.CanSee(Position, PlayerPosition) && TryAttack(Spray()))
        {
            return;
        }
        ChaseOrSearch();
    }

    private IEnumerator Spray()
    {
        yield return WindUp(0.45f);
        if (IsStunned)
        {
            yield break;
        }
        PlayWithoutStopping(4, 4, 7);
        nextSpray = Time.time + sprayDelay;
        if (PlayerDistance < sprayReach && !player.IsGhost && Paths.CanSee(Position, PlayerPosition))
        {
            BiomeEffects.Mark(scentTime);
        }
        while (!AnimationIsDone)
        {
            StandStill();
            yield return new WaitForFixedUpdate();
        }
    }
}
