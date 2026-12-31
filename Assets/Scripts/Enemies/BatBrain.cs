using System.Collections;
using UnityEngine;

//The spitter: stays at a distance, spits venom, and backs off when the player comes close.
public class BatBrain : EnemyBrain
{
    [Header("Venom")]
    public VenomSpit venomPrefab;
    public float closestDistance = 4f;
    public float furthestDistance = 6f;
    public float windUpTime = 0.6f;
    public float minSpitDelay = 2.5f;
    public float maxSpitDelay = 4f;

    private float nextSpit;

    protected override void Hunt()
    {
        if (!SeesPlayer)
        {
            ChaseOrSearch();
            return;
        }
        if (Time.time >= nextSpit && PlayerDistance < furthestDistance + 1 && TryAttack(Spit()))
        {
            return;
        }

        if (PlayerDistance < closestDistance)
        {
            BackOff(huntSpeed);
        }
        else if (PlayerDistance > furthestDistance)
        {
            MoveTo(PlayerPosition, huntSpeed);
        }
        else
        {
            StandStill();
        }
    }

    private IEnumerator Spit()
    {
        yield return WindUp(windUpTime);
        if (IsStunned)
        {
            yield break;
        }
        Vector2 direction = PlayerPosition - Position;
        VenomSpit venom = Instantiate(venomPrefab, Position + direction.normalized * 0.4f, Quaternion.identity);
        venom.Launch(direction);
        SoundPlayer.PlayAt("spit", Position);
        nextSpit = Time.time + Random.Range(minSpitDelay, maxSpitDelay);
    }

}