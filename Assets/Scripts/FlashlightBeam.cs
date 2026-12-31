using UnityEngine;
using UnityEngine.Rendering.Universal;

//Makes the flashlight match the player's energy: off when it's off, and short and flickering when energy is low.
//The Light2D's own settings are used as the full strength beam.
[RequireComponent(typeof(Light2D))]
public class FlashlightBeam : MonoBehaviour
{
    [Range(0f, 1f), Tooltip("How long the beam still is when energy is almost gone. 1 is full length.")]
    public float shortestLength = 0.5f;
    [Range(0f, 1f), Tooltip("How strong the flicker gets when energy is almost gone.")]
    public float flickerAmount = 0.6f;
    public float flickerSpeed = 9f;

    //Set by LightUpgrades.
    public float LengthMultiplier { get; set; } = 1;
    //Set by BiomeEffects.
    public float BiomeLength { get; set; } = 1;

    private PlayerEnergy energy;
    private Light2D beam;
    private float fullInnerRadius;
    private float fullOuterRadius;
    private float fullIntensity;
    private float nextFlicker;

    private void Start()
    {
        energy = GetComponentInParent<PlayerEnergy>();
        beam = GetComponent<Light2D>();
        fullInnerRadius = beam.pointLightInnerRadius;
        fullOuterRadius = beam.pointLightOuterRadius;
        fullIntensity = beam.intensity;
    }

    //Is this position inside the beam? Doesn't check for walls.
    public bool Illuminates(Vector2 position)
    {
        Vector2 offset = position - (Vector2)transform.position;
        return beam != null && beam.enabled
            && offset.magnitude < beam.pointLightOuterRadius * 0.85f
            && Vector2.Angle(transform.up, offset) < beam.pointLightOuterAngle / 2;
    }

    private void LateUpdate()
    {
        beam.enabled = energy.LightIsOn;

        //1 when there is plenty of energy, going down to 0 when it's empty.
        float strength = Mathf.Clamp01(energy.Energy / energy.lowEnergy);
        float length = Mathf.Lerp(shortestLength, 1, strength) * LengthMultiplier * BiomeLength;
        beam.pointLightInnerRadius = fullInnerRadius * length;
        beam.pointLightOuterRadius = fullOuterRadius * length;

        float flicker = Mathf.PerlinNoise(Time.time * flickerSpeed, 0) * flickerAmount * (1 - strength);
        beam.intensity = fullIntensity * (1 - flicker);
        if (energy.LightIsOn && strength < 1 && Time.time >= nextFlicker)
        {
            nextFlicker = Time.time + Random.Range(4f, 9f);
            SoundPlayer.Play("flicker");
        }
    }
}
