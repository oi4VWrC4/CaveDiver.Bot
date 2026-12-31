using UnityEngine;

//The heart of the cave. It can only be hurt while it's open, and only so much every time it opens.
//BossFight decides what it does.
[RequireComponent(typeof(SpriteRenderer))]
public class BossHeart : EnemyBrain
{
    public Sprite closedSprite;
    public Sprite halfSprite;
    public Sprite openSprite;
    public Color glowColor = new Color(1f, 0.25f, 0.3f);

    public bool IsOpen { get; private set; }
    //At the end it can't close anymore. Then it can always be hurt, but only half as much.
    public bool IsHalfOpen { get; set; }
    public float Health => destructible.health;
    public override bool IsExtra => true;
    //Called when something hits it while it's closed.
    public event System.Action WasBlocked;

    private Destructible destructible;
    private SpriteRenderer picture;
    private UnityEngine.Rendering.Universal.Light2D glow;
    private Vector3 fullSize;
    private float damageLeft;
    private float swellStart = float.NegativeInfinity;
    private float swellTime = 1;
    private float redUntil;

    private void Awake()
    {
        destructible = GetComponent<Destructible>();
        picture = GetComponent<SpriteRenderer>();
        fullSize = transform.localScale;
    }

    protected override void Start()
    {
        base.Start();
        isBusy = true;
        glow = Effects.CreateLight("Heart Light", transform.position, 5, glowColor, 0);
        glow.transform.SetParent(transform, true);
    }

    protected override void Update()
    {
        //Two quick beats and a pause, like a real one.
        float beat = BossFight.Beat(Time.time, IsOpen ? 0.7f : 1.3f);
        float swell = Time.time - swellStart < swellTime ? (Time.time - swellStart) / swellTime : 0;
        picture.sprite = IsOpen ? openSprite : IsHalfOpen ? halfSprite : closedSprite;
        float brightness = Mathf.Min((IsOpen ? 0.9f : IsHalfOpen ? 0.7f : 0.5f) + beat * 0.15f + swell * 0.4f, 1);
        picture.color = Time.time < redUntil ? new Color(1f, 0.45f, 0.45f) : new Color(brightness, brightness, brightness);
        transform.localScale = fullSize * (1 + beat * 0.05f + swell * 0.18f);
        glow.intensity = (IsOpen ? 0.9f : IsHalfOpen ? 0.55f : 0.25f) + beat * 0.25f + swell * 0.8f;
    }

    //The warning before it spits.
    public void Swell(float seconds)
    {
        swellStart = Time.time;
        swellTime = seconds;
    }

    public void Open(float mostDamage)
    {
        IsOpen = true;
        SoundPlayer.PlayAt("heart_opens", transform.position);
        damageLeft = mostDamage;
    }

    public void Close()
    {
        if (IsOpen)
        {
            SoundPlayer.PlayAt("heart_closes", transform.position);
        }
        IsOpen = false;
    }

    public override float ChangeDamage(float amount)
    {
        if (!IsOpen && !IsHalfOpen)
        {
            SoundPlayer.PlayAt("heart_blocked", transform.position);
            WasBlocked?.Invoke();
            return 0;
        }
        amount = IsOpen ? Mathf.Min(amount, damageLeft) : amount * 0.5f;
        //Tiny rests would mean one more round.
        amount = Health - amount < 0.01f ? Health : amount;
        damageLeft -= amount;
        redUntil = Time.time + 0.1f;
        SoundPlayer.PlayAt("heart_hit", transform.position);
        if (IsOpen && damageLeft <= 0)
        {
            Close();
        }
        return amount;
    }

    //BossFight takes it away after its last moments.
    public override bool RefusesToDie()
    {
        IsOpen = false;
        IsHalfOpen = false;
        return true;
    }

    public override void Push(Vector2 velocity, float seconds, float stunOnWall)
    {
    }

    protected override void Hunt()
    {
    }
}