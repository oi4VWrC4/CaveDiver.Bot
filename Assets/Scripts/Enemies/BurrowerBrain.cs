using System.Collections;
using UnityEngine;

//Breaks out of the ground when the player enters a new part of the cave (see CaveChunks), then hunts like the salamander.
//The frames of its animation are: four crawling, and the rest breaking out.
public class BurrowerBrain : SalamanderBrain
{
    [Header("Breaking out")]
    public float breakOutTime = 1.2f;

    private const int BreakOutFrame = 4;

    protected override void Start()
    {
        base.Start();
        StartCoroutine(BreakOut());
    }

    private IEnumerator BreakOut()
    {
        SkipNoticeSound();
        SoundPlayer.PlayAt("burst", transform.position);
        isBusy = true;
        SimpleSpriteAnimation crawl = GetComponent<SimpleSpriteAnimation>();
        SpriteRenderer spriteRenderer = GetComponent<SpriteRenderer>();
        GlowingEyes glowingEyes = GetComponent<GlowingEyes>();
        Collider2D body = GetComponent<Collider2D>();
        Sprite[] allFrames = crawl.frames;
        body.enabled = false;
        glowingEyes.enabled = false;

        int count = allFrames.Length - BreakOutFrame;
        for (int i = 0; i < count; i++)
        {
            spriteRenderer.sprite = allFrames[BreakOutFrame + i];
            yield return new WaitForSeconds(breakOutTime / count);
        }

        crawl.frames = new Sprite[BreakOutFrame];
        System.Array.Copy(allFrames, crawl.frames, BreakOutFrame);
        crawl.enabled = true;
        body.enabled = true;
        glowingEyes.enabled = true;
        isBusy = false;
    }
}