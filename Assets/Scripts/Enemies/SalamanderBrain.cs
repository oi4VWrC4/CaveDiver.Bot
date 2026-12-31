using UnityEngine;

//The hunter: chases the player through the tunnels, then stops for a moment and lunges.
//After a lunge it needs a moment to recover, which is the chance to hit it.
public class SalamanderBrain : EnemyBrain
{
    [Header("Bite")]
    public float biteDistance = 1.9f;
    public float biteDamage = 25f;
    public float windUpTime = 0.5f;
    public float lungeSpeed = 7f;
    public float lungeTime = 0.3f;
    public float restTime = 0.9f;

    protected override void Hunt()
    {
        if (SeesPlayer && PlayerDistance < biteDistance && Paths.CanSee(Position, PlayerPosition)
            && TryAttack(Lunge(windUpTime, lungeSpeed, lungeTime, biteDamage, restTime)))
        {
            return;
        }
        ChaseOrSearch();
    }
}