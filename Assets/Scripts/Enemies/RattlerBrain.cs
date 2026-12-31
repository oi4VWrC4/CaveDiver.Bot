using System.Collections;
using UnityEngine;

//Falls apart instead of dying. Its skull hops away and builds itself a new body, unless the player shoots it first.
//Frames: 4 walking, 3 falling apart, 3 rebuilding, 2 of only the skull.
public class RattlerBrain : HunterBrain
{
    const int CollapseFrame = 4;
    const int RebuildFrame = 7;
    const int SkullFrame = 10;

    [Header("Skull")]
    [Tooltip("How long the player has to shoot the skull.")]
    public float skullTime = 3f;
    public float skullSpeed = 1.6f;

    public bool IsSkull { get; private set; }

    private Destructible body;
    private float fullHealth;

    protected override void Start()
    {
        body = GetComponent<Destructible>();
        fullHealth = body.health;
        base.Start();
    }

    public override bool RefusesToDie()
    {
        if (IsSkull)
        {
            return false;
        }
        IsSkull = true;
        body.health = 1;
        CancelAttack();
        StartCoroutine(FallApart());
        return true;
    }

    private IEnumerator FallApart()
    {
        isBusy = true;
        yield return PlayAndWait(CollapseFrame, 3, 8);
        for (float passed = 0; passed < skullTime; passed += Time.fixedDeltaTime)
        {
            Play(SkullFrame, 2, 5);
            HopAway();
            yield return new WaitForFixedUpdate();
        }
        yield return PlayAndWait(RebuildFrame, 3, 5);
        body.health = fullHealth;
        IsSkull = false;
        isBusy = false;
    }

    private void HopAway()
    {
        if (IsStunned)
        {
            StandStill();
            return;
        }
        BackOff(skullSpeed);
    }
}
