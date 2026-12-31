using UnityEngine;

//How far away the player can be heard. Standing still is silent, sprinting and shooting are loud.
public class PlayerNoise : MonoBehaviour
{
    [Tooltip("How many tiles away steps can be heard, for every tile per second of speed.")]
    public float noisePerSpeed = 3f;
    public float loudestSteps = 12f;
    public float shotNoise = 14f;

    //In tiles.
    public float Loudness => Mathf.Max(stepNoise, Time.time < burstEndTime ? burstNoise : 0);

    private float stepNoise;
    private float burstNoise;
    private float burstEndTime;
    private Vector2 lastPosition;
    private MoveUpgrades moveUpgrades;

    private void Start()
    {
        moveUpgrades = GetComponent<MoveUpgrades>();
        lastPosition = transform.position;
    }

    private void FixedUpdate()
    {
        float speed = Vector2.Distance(transform.position, lastPosition) / Time.fixedDeltaTime;
        lastPosition = transform.position;
        stepNoise = speed > 0.2f ? Mathf.Min(speed * noisePerSpeed, loudestSteps) : 0;
        if (stepNoise > 0 && WaterPool.At(transform.position) is WaterPool pool)
        {
            stepNoise = Mathf.Max(stepNoise, pool.noise);
        }
        if (moveUpgrades != null)
        {
            stepNoise *= moveUpgrades.NoiseMultiplier;
        }
    }

    public void MakeNoise(float loudness)
    {
        burstNoise = loudness;
        burstEndTime = Time.time + 0.4f;
    }
}