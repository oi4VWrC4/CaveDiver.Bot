using System.Collections;
using UnityEngine;

//Bursts out of the floor where the player stands. The floor bulges first, so there is time to get away.
//It can be shot as soon as it's out, and goes back by itself after a while.
[RequireComponent(typeof(SpriteRenderer), typeof(Collider2D))]
public class BossTentacle : EnemyBrain
{
    public Sprite bulgeSprite;
    public Sprite[] riseFrames;
    public Sprite[] swayFrames;
    [Tooltip("How long the floor bulges before it comes out.")]
    public float warningTime = 1f;
    public float stayTime = 2.5f;
    public float damage = 12f;
    [Tooltip("How close to the hole it hurts.")]
    public float reach = 1f;
    [Tooltip("The bulge is wider than the hole, because the player is standing on it.")]
    public float bulgeSize = 1.9f;
    public Color glowColor = new Color(1f, 0.35f, 0.2f);
    [Tooltip("The bulge lies on the floor, but the tentacle is in front of the player.")]
    public int bulgeOrder = -1;
    public int outOrder = 12;

    const float FrameTime = 0.05f;
    const float SwayTime = 0.13f;

    public bool IsOut { get; private set; }
    public override bool IsExtra => true;

    private SpriteRenderer picture;
    private Collider2D shape;
    private UnityEngine.Rendering.Universal.Light2D glow;
    private bool isLeaving;
    private bool hasHit;
    private float redUntil;

    protected override void Start()
    {
        base.Start();
        //It never walks anywhere.
        isBusy = true;
        picture = GetComponent<SpriteRenderer>();
        shape = GetComponent<Collider2D>();
        shape.enabled = false;
        glow = Effects.CreateLight("Tentacle Light", transform.position, 2.2f, glowColor, 0);
        glow.transform.SetParent(transform, true);
        StartCoroutine(Live());
    }

    protected override void Update()
    {
        float brightness = IsOut ? 0.8f : 0.7f;
        picture.color = Time.time < redUntil ? new Color(1f, 0.35f, 0.35f) : IsStunned ? new Color(0.5f, 0.65f, 0.9f) : new Color(brightness, brightness, brightness);
    }

    private IEnumerator Live()
    {
        Vector3 fullSize = transform.localScale;
        picture.sprite = bulgeSprite;
        picture.sortingOrder = bulgeOrder;
        SoundPlayer.PlayAt("tentacle_bulge", transform.position);
        for (float passed = 0; passed < warningTime; passed += Time.deltaTime)
        {
            if (isLeaving)
            {
                Destroy(gameObject);
                yield break;
            }
            float progress = passed / warningTime;
            //Shakes more and more.
            transform.localScale = fullSize * (Mathf.Lerp(0.6f, bulgeSize, Mathf.Sqrt(progress)) * (1 + 0.05f * progress * Mathf.Sin(passed * 45)));
            //Flickers faster the closer it is.
            glow.intensity = 0.4f + progress * (1.2f + 0.5f * Mathf.Sin(progress * progress * 40));
            yield return null;
        }

        transform.localScale = fullSize;
        picture.sortingOrder = outOrder;
        if (player != null)
        {
            Vector2 direction = player.transform.position - transform.position;
            float angle = direction.magnitude < 0.2f ? Random.Range(0f, 360f) : Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90;
            transform.rotation = Quaternion.Euler(0, 0, angle);
        }
        IsOut = true;
        shape.enabled = true;
        SoundPlayer.PlayAt("tentacle_strike", transform.position);
        Effects.Ring(transform.position, reach + 0.3f, glowColor, 0.3f);
        foreach (Sprite frame in riseFrames)
        {
            picture.sprite = frame;
            yield return Reach(FrameTime);
        }
        for (float passed = 0; passed < stayTime && !isLeaving && !IsStunned; passed += SwayTime)
        {
            picture.sprite = swayFrames[Mathf.FloorToInt(passed / SwayTime) % swayFrames.Length];
            glow.intensity = 0.5f;
            yield return Reach(SwayTime);
        }

        IsOut = false;
        shape.enabled = false;
        for (int i = riseFrames.Length - 1; i >= 0; i--)
        {
            picture.sprite = riseFrames[i];
            glow.intensity *= 0.6f;
            yield return new WaitForSeconds(FrameTime * 1.5f);
        }
        Destroy(gameObject);
    }

    //Hurts whoever is still at the hole, but only once.
    private IEnumerator Reach(float seconds)
    {
        for (float passed = 0; passed < seconds; passed += Time.deltaTime)
        {
            if (!hasHit && player != null && !player.IsGhost && !IsStunned && Vector2.Distance(transform.position, player.transform.position) < reach)
            {
                hasHit = true;
                player.Damage(damage);
            }
            yield return null;
        }
    }

    //When the heart opens, it's the player's turn.
    public void Leave()
    {
        isLeaving = true;
    }

    public override float ChangeDamage(float amount)
    {
        redUntil = Time.time + 0.12f;
        return IsOut ? amount : 0;
    }

    public override void Say(string what)
    {
        if (what == "death")
        {
            SoundPlayer.PlayAt("tentacle_death", transform.position);
        }
    }

    public override void Push(Vector2 velocity, float seconds, float stunOnWall)
    {
    }

    protected override void Hunt()
    {
    }
}