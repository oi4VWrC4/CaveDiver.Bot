using System.Collections;
using UnityEngine;

//For enemies whose pictures depend on what they are doing. The frames in SimpleSpriteAnimation are only used as a list,
//so RandomLook keeps working. Their order matters, see each enemy.
public abstract class AnimatedBrain : EnemyBrain
{
    [Tooltip("For every frame where the left eye (x, y) and the right eye (z, w) are, from the center of the picture. All 0 hides them.")]
    public Vector4[] eyePositions;

    private Sprite[] frames;
    private SpriteRenderer picture;
    private GlowingEyes glowingEyes;
    private int firstFrame = -1;
    private int frameCount = 1;
    private float frameRate = 1;
    private bool loops;
    private float startTime;
    private float holdUntil;

    protected bool AnimationIsDone => !loops && Time.time >= startTime + frameCount / frameRate;

    protected override void Start()
    {
        SimpleSpriteAnimation normalAnimation = GetComponent<SimpleSpriteAnimation>();
        frames = normalAnimation.frames;
        normalAnimation.enabled = false;
        picture = GetComponent<SpriteRenderer>();
        glowingEyes = GetComponent<GlowingEyes>();
        base.Start();
    }

    //Does nothing if it's playing already, so it can be called all the time.
    protected void Play(int first, int count, float rate, bool loop = true)
    {
        if (Time.time < holdUntil || (first == firstFrame && count == frameCount && loop == loops))
        {
            return;
        }
        firstFrame = first;
        frameCount = count;
        frameRate = rate;
        loops = loop;
        startTime = Time.time;
        ShowFrame();
    }

    //Plays it completely, no matter what else is started in the meantime.
    protected void PlayWithoutStopping(int first, int count, float rate)
    {
        holdUntil = 0;
        firstFrame = -1;
        Play(first, count, rate, false);
        holdUntil = Time.time + count / rate;
    }

    //For coroutines: stands still until the animation is over.
    protected IEnumerator PlayAndWait(int first, int count, float rate)
    {
        PlayWithoutStopping(first, count, rate);
        while (!AnimationIsDone)
        {
            StandStill();
            yield return new WaitForFixedUpdate();
        }
    }

    protected override void Update()
    {
        base.Update();
        ShowFrame();
    }

    private void ShowFrame()
    {
        if (firstFrame < 0)
        {
            return;
        }
        int step = (int)((Time.time - startTime) * frameRate);
        int frame = firstFrame + (loops ? step % frameCount : Mathf.Min(step, frameCount - 1));
        picture.sprite = frames[frame];
        if (glowingEyes != null && frame < eyePositions.Length)
        {
            Vector4 eyes = eyePositions[frame];
            glowingEyes.enabled = eyes != Vector4.zero;
            glowingEyes.position = new Vector2(eyes.x + eyes.z, eyes.y + eyes.w) / 2;
            glowingEyes.spacing = eyes.z - eyes.x;
        }
    }
}
