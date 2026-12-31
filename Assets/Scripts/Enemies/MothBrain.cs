using UnityEngine;

//Drawn to the player's light and drains the battery while it flutters around it. Doesn't bite.
//Turning the light off makes it lose interest.
public class MothBrain : EnemyBrain
{
    [Header("Draining")]
    public float drainPerSecond = 4f;
    public float drainDistance = 1.5f;

    protected override bool NoticesPlayer()
    {
        return playerEnergy.LightIsOn && base.NoticesPlayer();
    }

    protected override void Hunt()
    {
        if (!playerEnergy.LightIsOn)
        {
            Wander();
            return;
        }
        if (!SeesPlayer || PlayerDistance > drainDistance)
        {
            ChaseOrSearch();
            return;
        }

        playerEnergy.Drain(drainPerSecond * Time.fixedDeltaTime);
        //Circles around the light, and a bit in and out so it looks nervous.
        Vector2 toPlayer = PlayerPosition - Position;
        Vector2 sideways = new Vector2(-toPlayer.y, toPlayer.x).normalized;
        float inwards = PlayerDistance - 1.1f + Mathf.Sin(Time.time * 7) * 0.4f;
        Move(sideways + toPlayer.normalized * inwards, huntSpeed);
    }
}