using UnityEngine;

//Can't move while the flashlight shines on it. As soon as the light is somewhere else, it comes closer.
//The frames of its animation are: two standing, two reaching.
public class ShadeBrain : EnemyBrain
{
    [Header("Touch")]
    public float damage = 35f;
    public float restTime = 2f;
    public float reachDistance = 3f;

    private SpriteRenderer spriteRenderer;
    private Sprite[] frames;
    private float nextFrame;
    private int frame;
    private float restUntil;

    protected override void Start()
    {
        base.Start();
        spriteRenderer = GetComponent<SpriteRenderer>();
        frames = GetComponent<SimpleSpriteAnimation>().frames;
    }

    protected override void Hunt()
    {
        if (IsInBeam() || Time.time < restUntil)
        {
            StandStill();
            return;
        }
        Animate();
        if (SeesPlayer && PlayerDistance < 1f)
        {
            player.Damage(damage);
            restUntil = Time.time + restTime;
            return;
        }
        ChaseOrSearch();
    }

    protected override void FollowLure(Vector2 target)
    {
        if (IsInBeam())
        {
            StandStill();
            return;
        }
        Animate();
        base.FollowLure(target);
    }

    protected override void Wander()
    {
        if (IsInBeam())
        {
            StandStill();
            return;
        }
        Animate();
        base.Wander();
    }

    //Only called while it's in the dark, so in the light it stands completely still.
    private void Animate()
    {
        if (Time.time >= nextFrame)
        {
            nextFrame = Time.time + 0.4f;
            frame = 1 - frame;
            bool reaching = SeesPlayer && PlayerDistance < reachDistance;
            spriteRenderer.sprite = frames[reaching ? frame + 2 : frame];
        }
    }
}