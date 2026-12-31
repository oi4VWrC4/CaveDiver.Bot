using UnityEngine;
using UnityEngine.Rendering.Universal;

//An old machine that runs on a spare battery. For a while it lights up the place and charges the player.
[RequireComponent(typeof(SpriteRenderer))]
public class Generator : MonoBehaviour
{
    public Sprite offSprite;
    public Sprite onSprite;
    public SpriteRenderer glow;
    public Light2D lamp;
    public float useDistance = 1.6f;
    public float runTime = 40f;
    [Tooltip("Energy per second for a player close to it.")]
    public float recharge = 3f;
    public float rechargeDistance = 3.5f;
    public Color textColor = new Color(1f, 0.8f, 0.45f);

    public bool IsRunning => Time.time < endTime;

    private PlayerEnergy player;
    private float endTime = float.NegativeInfinity;
    private float brightness;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerEnergy>();
        brightness = lamp.intensity;
        Show(IsRunning);
    }

    //Never stops, and needs no battery.
    public void KeepRunning()
    {
        endTime = float.PositiveInfinity;
    }

    private void Update()
    {
        if (player == null || Time.timeScale == 0)
        {
            return;
        }
        float distance = Vector2.Distance(player.transform.position, transform.position);
        if (IsRunning)
        {
            //Flickers when it's nearly over.
            float timeLeft = endTime - Time.time;
            lamp.intensity = brightness * (timeLeft < 5 ? Mathf.PerlinNoise(Time.time * 9, 0) + 0.2f : 1);
            if (distance < rechargeDistance)
            {
                player.Recharge(recharge * Time.deltaTime);
            }
        }
        else if (lamp.enabled)
        {
            Show(false);
        }
        else if (distance < useDistance)
        {
            bool canStart = player.Spares > 0 || player.IsUnlimited;
            UpgradeHud.ShowMessage(canStart ? "Press E to put in a spare battery" : "It needs a spare battery", 0.2f, textColor);
            if (Input.GetKeyDown(KeyCode.E))
            {
                TryStart();
            }
        }
    }

    public bool TryStart()
    {
        if (IsRunning || !player.TryUseSpare())
        {
            return false;
        }
        endTime = Time.time + runTime;
        SoundPlayer.PlayAt("generator_start", transform.position);
        Show(true);
        return true;
    }

    private void Show(bool isOn)
    {
        GetComponent<SpriteRenderer>().sprite = isOn ? onSprite : offSprite;
        glow.enabled = isOn;
        lamp.enabled = isOn;
    }
}
