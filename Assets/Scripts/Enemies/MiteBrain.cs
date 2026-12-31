using UnityEngine;

//Comes in swarms, stays out of the flashlight, and nibbles from the dark side.
public class MiteBrain : EnemyBrain
{
    [Header("Swarm")]
    public int swarmSize = 6;
    public float biteDamage = 2f;
    public float biteDelay = 1.2f;
    public float fleeSpeed = 3.5f;

    public override bool IsExtra => isExtra;

    private bool isExtra;
    private float nextBite;

    protected override void Start()
    {
        base.Start();
        //Only one is placed in the cave. It brings the rest of the swarm.
        for (int i = 1; enabled && !isExtra && i < swarmSize; i++)
        {
            Vector2 position = Paths.RandomPosition(transform.position, 1.5f) + Random.insideUnitCircle * 0.3f;
            MiteBrain mite = Instantiate(this, position, Quaternion.identity);
            mite.isExtra = true;
            //The copy also got the eyes this one already made, but it makes its own.
            foreach (Transform eye in mite.transform)
            {
                Destroy(eye.gameObject);
            }
        }
    }

    protected override bool NoticesPlayer()
    {
        return BiomeEffects.CanSmellPlayer(Position) || base.NoticesPlayer();
    }

    protected override void Hunt()
    {
        if (IsInBeam())
        {
            Flee();
        }
        else if (SeesPlayer && PlayerDistance < 0.8f)
        {
            StandStill();
            if (Time.time >= nextBite)
            {
                nextBite = Time.time + biteDelay;
                player.Damage(biteDamage);
            }
        }
        else
        {
            ChaseOrSearch();
        }
    }

    protected override void Wander()
    {
        if (IsInBeam())
        {
            Flee();
        }
        else
        {
            base.Wander();
        }
    }

    //Out of the side of the beam it's closest to, and a bit backwards.
    private void Flee()
    {
        Vector2 away = (Position - PlayerPosition).normalized;
        Vector2 beam = BeamDirection;
        Vector2 side = away - beam * Vector2.Dot(away, beam);
        if (side.magnitude < 0.05f)
        {
            side = new Vector2(-beam.y, beam.x);
        }
        Vector2 direction = (side.normalized + away * 0.3f).normalized;
        Move(Paths.CanWalk(Position, Position + direction * 0.5f) ? direction : away, fleeSpeed);
    }
}