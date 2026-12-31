using UnityEngine;

//An eye in the wall. It shuts as soon as the flashlight shines on it, and can't be hurt then.
//So the player has to turn off the light, and shoot at the glow.
[RequireComponent(typeof(SpriteRenderer))]
public class BossEye : EnemyBrain
{
    public Sprite openSprite;
    public Sprite halfSprite;
    public Sprite shutSprite;
    [Tooltip("Follows the player. Only visible while the eye is open.")]
    public SpriteRenderer iris;
    [Tooltip("How far the iris moves.")]
    public float lookDistance = 0.13f;
    [Tooltip("How long it stays shut after the light is gone.")]
    public float shutTime = 1.1f;
    public Color glowColor = new Color(1f, 0.55f, 0.2f);
    public float growTime = 0.8f;

    //A stunned eye can't shut.
    public bool IsShut => Time.time < shutUntil && !IsStunned;
    public override bool IsExtra => true;
    //Called when light makes it shut.
    public event System.Action WasLit;
    public event System.Action WasHurt;

    //Where it is in the wall of the arena, in degrees. BossFight moves it.
    public float Angle { get; set; }
    //Light holds it in place, and so does a stun.
    public bool CanCrawl => !IsShut && !IsStunned && Time.time > bornTime + growTime;

    private SpriteRenderer picture;
    private UnityEngine.Rendering.Universal.Light2D glow;
    private Vector3 fullSize;
    private float bornTime;
    private float shutUntil;
    private float flareUntil;
    private float redUntil;
    private bool wasShut;
    private float openness;

    protected override void Start()
    {
        base.Start();
        //It's part of the wall, so nothing can push it. Only BossFight moves it.
        isBusy = true;
        //BossFight moves it every frame.
        GetComponent<Rigidbody2D>().interpolation = RigidbodyInterpolation2D.None;
        picture = GetComponent<SpriteRenderer>();
        fullSize = transform.localScale;
        bornTime = Time.time;
        SoundPlayer.PlayAt("eye_open", transform.position);
        glow = Effects.CreateLight("Eye Light", transform.position, 1.8f, glowColor, 0);
        glow.transform.SetParent(transform, true);
    }

    protected override void Update()
    {
        if (IsInBeam())
        {
            if (!IsShut)
            {
                WasLit?.Invoke();
            }
            shutUntil = Time.time + shutTime;
        }
        bool isShut = IsShut;
        if (isShut != wasShut)
        {
            SoundPlayer.PlayAt(isShut ? "eye_shut" : "eye_open", transform.position);
        }
        wasShut = isShut;
        float flare = Mathf.Clamp01((flareUntil - Time.time) / 0.6f);
        openness = Mathf.MoveTowards(openness, isShut ? 0 : 1, Time.deltaTime * 9);
        picture.sprite = openness > 0.75f ? openSprite : openness > 0.25f ? halfSprite : shutSprite;
        float brightness = isShut ? 0.45f : 0.85f + 0.15f * Mathf.Sin(Time.time * 3 + bornTime * 10);
        picture.color = Time.time < redUntil ? new Color(1f, 0.3f, 0.3f) : new Color(brightness, brightness, brightness);
        iris.enabled = openness > 0.75f;
        iris.color = picture.color;
        Vector2 look = player != null ? (Vector2)(player.transform.position - transform.position) : Vector2.zero;
        iris.transform.localPosition = Vector2.ClampMagnitude(look, 1) * new Vector2(lookDistance, lookDistance * 0.45f);
        transform.localScale = fullSize * (Mathf.Clamp01((Time.time - bornTime) / growTime) * (1 + flare * 0.4f));
        glow.intensity = isShut ? 0 : 0.5f + flare;
    }

    //Shows the player where it is.
    public void Flare()
    {
        flareUntil = Time.time + 0.6f;
    }

    public override float ChangeDamage(float amount)
    {
        if (IsShut)
        {
            SoundPlayer.PlayAt("heart_blocked", transform.position, 0.7f);
            return 0;
        }
        redUntil = Time.time + 0.12f;
        WasHurt?.Invoke();
        return amount;
    }

    public override void Say(string what)
    {
        if (what != "notice")
        {
            SoundPlayer.PlayAt("eye_" + what, transform.position);
        }
    }

    public override void Push(Vector2 velocity, float seconds, float stunOnWall)
    {
    }

    protected override void Hunt()
    {
    }
}