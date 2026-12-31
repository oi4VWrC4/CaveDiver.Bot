using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

//Searches the mine with its own headlamp. Whoever stands in that light gets noticed, even with their own light off.
//Then it calls everything nearby before it comes itself.
//Frames: 4 walking, 4 calling.
public class ForemanBrain : HunterBrain
{
    const int CallFrame = 4;

    [Header("Headlamp")]
    public Light2D lamp;
    public float lampTurnSpeed = 160f;

    [Header("Call")]
    public float callDistance = 13f;
    public float callDelay = 14f;
    public float callRate = 5f;
    public Color callColor = new Color(1f, 0.75f, 0.35f);

    private float nextCall;

    protected override bool NoticesPlayer()
    {
        Vector2 offset = PlayerPosition - Position;
        bool isInLamp = offset.magnitude < lamp.pointLightOuterRadius * 0.85f
            && Vector2.Angle(lamp.transform.up, offset) < lamp.pointLightOuterAngle / 2
            && Paths.CanSee(Position, PlayerPosition);
        return isInLamp || base.NoticesPlayer();
    }

    protected override void Hunt()
    {
        if (SeesPlayer && Time.time >= nextCall)
        {
            nextCall = Time.time + callDelay;
            StartCoroutine(Call());
            return;
        }
        base.Hunt();
    }

    private IEnumerator Call()
    {
        isBusy = true;
        Effects.Ring(Position, 3.5f, callColor, 0.8f);
        foreach (EnemyBrain other in All)
        {
            if (Vector2.Distance(other.transform.position, Position) < callDistance)
            {
                other.Alert();
            }
        }
        yield return PlayAndWait(CallFrame, 4, callRate);
        isBusy = false;
    }

    protected override void Update()
    {
        base.Update();
        if (LookDirection != Vector2.zero)
        {
            Quaternion target = Quaternion.LookRotation(Vector3.forward, LookDirection);
            lamp.transform.rotation = Quaternion.RotateTowards(lamp.transform.rotation, target, lampTurnSpeed * Time.deltaTime);
        }
    }
}
