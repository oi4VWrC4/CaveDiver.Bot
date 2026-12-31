using System.Collections;
using UnityEngine;

//Looks like a battery until the player comes close. Pretends to be one again when it loses them.
//The frames of its animation are: closed, closed with a hint, two of it opening, and the rest running.
public class MimicBrain : SalamanderBrain
{
    [Header("Disguise")]
    public float wakeDistance = 1.5f;
    public float openTime = 0.35f;
    public float hintDelay = 5f;
    public float hintTime = 0.25f;

    //Does it look like a battery right now?
    public bool IsDisguised => !isOpen && !isBusy;

    private const int RunFrame = 4;

    private SimpleSpriteAnimation runAnimation;
    private SpriteRenderer spriteRenderer;
    private GlowingEyes glowingEyes;
    private Sprite[] allFrames;
    private bool isOpen;
    private float nextHint;

    protected override void Start()
    {
        base.Start();
        runAnimation = GetComponent<SimpleSpriteAnimation>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        glowingEyes = GetComponent<GlowingEyes>();
        allFrames = runAnimation.frames;
        runAnimation.frames = new Sprite[allFrames.Length - RunFrame];
        System.Array.Copy(allFrames, RunFrame, runAnimation.frames, 0, runAnimation.frames.Length);
        Close();
    }

    public override bool Notices(Lure lure)
    {
        return isOpen && base.Notices(lure);
    }

    protected override bool NoticesPlayer()
    {
        if (isOpen)
        {
            return base.NoticesPlayer();
        }
        return PlayerDistance < wakeDistance && Paths.CanSee(Position, PlayerPosition);
    }

    protected override void Hunt()
    {
        if (isOpen)
        {
            base.Hunt();
        }
        else
        {
            StartCoroutine(Open());
        }
    }

    protected override void Wander()
    {
        StandStill();
        if (isOpen)
        {
            Close();
        }
        if (Time.time >= nextHint + hintTime)
        {
            nextHint = Time.time + Random.Range(0.6f, 1.4f) * hintDelay;
        }
        spriteRenderer.sprite = allFrames[Time.time >= nextHint ? 1 : 0];
    }

    private IEnumerator Open()
    {
        SkipNoticeSound();
        Say("notice");
        isBusy = true;
        StandStill();
        for (int i = 1; i < RunFrame; i++)
        {
            spriteRenderer.sprite = allFrames[i];
            yield return new WaitForSeconds(openTime / (RunFrame - 1));
        }
        isOpen = true;
        runAnimation.enabled = true;
        glowingEyes.enabled = true;
        isBusy = false;
    }

    private void Close()
    {
        isOpen = false;
        runAnimation.enabled = false;
        glowingEyes.enabled = false;
        //Real batteries lie straight.
        GetComponent<Rigidbody2D>().SetRotation(0);
        spriteRenderer.sprite = allFrames[0];
        nextHint = Time.time + hintDelay;
    }
}