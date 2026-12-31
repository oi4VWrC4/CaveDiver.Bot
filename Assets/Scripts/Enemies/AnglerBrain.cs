using System.Collections;
using UnityEngine;

//Buried in the ground with only its lure showing, which looks like a lamp from far away. Bites whoever comes to look.
//Frames: 4 lurking, 4 walking, 4 biting.
public class AnglerBrain : HunterBrain
{
    [Header("Lure")]
    public float ambushDistance = 2.1f;

    public bool IsLurking { get; private set; } = true;

    protected override bool NoticesPlayer()
    {
        return IsLurking ? PlayerDistance < ambushDistance && Paths.CanSee(Position, PlayerPosition) : base.NoticesPlayer();
    }

    public override bool Notices(Lure lure)
    {
        return !IsLurking && base.Notices(lure);
    }

    protected override void Hunt()
    {
        if (IsLurking)
        {
            IsLurking = false;
            if (TryAttack(Strike()))
            {
                return;
            }
        }
        base.Hunt();
    }

    protected override void Wander()
    {
        IsLurking = true;
        StandStill();
        Play(0, 4, 3);
    }
}
