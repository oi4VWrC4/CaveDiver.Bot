using UnityEngine;

//Blind, but hears the player through walls. Chases and bites like the salamander.
//Standing still is silent, walking is quiet, sprinting and shooting are loud.
public class ListenerBrain : SalamanderBrain
{
    [Tooltip("Notices the player without any sound when they are this close.")]
    public float touchDistance = 0.95f;

    private PlayerNoise noise;

    protected override void Start()
    {
        base.Start();
        if (player != null)
        {
            noise = player.GetComponent<PlayerNoise>();
        }
    }

    public override bool Notices(Lure lure)
    {
        return lure.isSound;
    }

    protected override bool NoticesPlayer()
    {
        return PlayerDistance < touchDistance || (noise != null && PlayerDistance < noise.Loudness);
    }
}