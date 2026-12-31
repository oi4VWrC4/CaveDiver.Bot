using System.Collections;
using UnityEngine;

//Frozen in a block of ice where nothing can hurt it. The player's light thaws it, and without light it freezes again.
//Frames: 1 frozen, 3 thawing, 4 walking, 4 attacking.
public class IceboundBrain : HunterBrain
{
    [Header("Ice")]
    [Tooltip("Seconds of light until it breaks out.")]
    public float thawTime = 1.3f;
    [Tooltip("Seconds without light until it freezes again.")]
    public float freezeTime = 4f;
    [Tooltip("The small light around the player also works, this close.")]
    public float closeLight = 1.6f;

    public bool IsFrozen { get; private set; }

    private float warmth;
    private float lastLit;
    private float nextCheck;
    private bool isLit;

    protected override void Start()
    {
        base.Start();
        Freeze();
    }

    //Shots bounce off the ice.
    public override float ChangeDamage(float amount)
    {
        return IsFrozen ? 0 : amount;
    }

    protected override void Update()
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.1f;
            isLit = !player.IsGhost && playerEnergy.LightIsOn && (PlayerDistance < closeLight || IsInBeam());
        }
        if (isLit)
        {
            lastLit = Time.time;
        }
        if (IsFrozen && !isThawing)
        {
            warmth = Mathf.Clamp(warmth + (isLit ? Time.deltaTime : -Time.deltaTime / 2), 0, thawTime);
            //The first cracks are the warning.
            Play(warmth > thawTime * 0.4f ? 1 : 0, 1, 1);
            if (warmth >= thawTime)
            {
                StartCoroutine(Thaw());
            }
        }
        else if (!IsFrozen && !isBusy && !IsAttacking && Time.time > lastLit + freezeTime)
        {
            Freeze();
        }
        base.Update();
    }

    private bool isThawing;

    private void Freeze()
    {
        IsFrozen = true;
        //Nothing else happens while it's busy.
        isBusy = true;
        warmth = 0;
        StandStill();
    }

    private IEnumerator Thaw()
    {
        isThawing = true;
        yield return PlayAndWait(1, 3, 5);
        isThawing = false;
        IsFrozen = false;
        isBusy = false;
        Alert();
    }
}
