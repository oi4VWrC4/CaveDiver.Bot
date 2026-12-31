using UnityEngine;

//Two small eyes that glow in the dark when the player is close.
//They disappear in the light of the flashlight, where you can see the monster itself, and LineOfSight hides them behind walls.
public class GlowingEyes : MonoBehaviour
{
    [Tooltip("Material that ignores lights, like Sprite-Unlit-Default.")]
    public Material material;
    public Color color = new Color(1f, 0.35f, 0.2f);
    [Tooltip("The eyes start to show at this distance from the player, and are brightest a few tiles closer.")]
    public float visibleDistance = 7f;
    public Vector2 position = new Vector2(0, 0.1f);
    public float spacing = 0.2f;
    public float size = 0.16f;

    //0 normally, up to 1 as a warning right before an attack. The eyes get bigger and also show in the light.
    public float Flare { get; set; }

    private static Sprite eyeSprite;

    private readonly SpriteRenderer[] eyes = new SpriteRenderer[2];
    private SpriteRenderer body;
    private Transform player;
    private FlashlightBeam flashlight;
    private float brightness;
    private float nextBlink;
    private bool areShown = true;

    private void Start()
    {
        Inventory inventory = FindAnyObjectByType<Inventory>();
        if (inventory == null)
        {
            enabled = false;
            return;
        }
        player = inventory.transform;
        body = GetComponent<SpriteRenderer>();
        flashlight = inventory.GetComponentInChildren<FlashlightBeam>();

        for (int i = 0; i < eyes.Length; i++)
        {
            GameObject eye = new GameObject("Eye");
            eye.transform.SetParent(transform, false);
            eyes[i] = eye.AddComponent<SpriteRenderer>();
            eyes[i].sprite = GetEyeSprite();
            eyes[i].sharedMaterial = material;
            eyes[i].sortingOrder = 10;
        }
        nextBlink = Time.time + Random.Range(1f, 5f);
    }

    private void OnDisable()
    {
        foreach (SpriteRenderer eye in eyes)
        {
            if (eye != null)
            {
                eye.enabled = false;
                areShown = false;
            }
        }
    }

    private void Update()
    {
        float distance = Vector2.Distance(player.position, transform.position);
        if (distance >= visibleDistance && brightness <= 0 && Flare <= 0)
        {
            //Most of them are far away, so this saves a lot of work.
            ShowEyes(false);
            return;
        }
        ShowEyes(true);
        float target = Mathf.Clamp01((visibleDistance - distance) / 2);
        if (flashlight != null && flashlight.Illuminates(transform.position))
        {
            target = 0;
        }
        brightness = Mathf.Max(Mathf.MoveTowards(brightness, target, Time.deltaTime * 4), Flare);

        //Blink by squashing the eyes for a moment.
        float height = 1;
        if (Time.time >= nextBlink && Flare <= 0)
        {
            height = 0.1f;
            if (Time.time >= nextBlink + 0.12f)
            {
                nextBlink = Time.time + Random.Range(2f, 6f);
            }
        }

        for (int i = 0; i < eyes.Length; i++)
        {
            SpriteRenderer eye = eyes[i];
            //Stay on the face when the sprite is flipped.
            Vector2 offset = position + new Vector2((i - 0.5f) * spacing, 0);
            eye.transform.localPosition = new Vector2(body.flipX ? -offset.x : offset.x, body.flipY ? -offset.y : offset.y);
            eye.enabled = areShown = brightness > 0;
            eye.color = new Color(color.r, color.g, color.b, brightness);
            eye.transform.localScale = new Vector3(size, size * height, 1) * (1 + Flare);
        }
    }

    private void ShowEyes(bool isVisible)
    {
        if (isVisible != areShown)
        {
            areShown = isVisible;
            foreach (SpriteRenderer eye in eyes)
            {
                eye.enabled = isVisible;
            }
        }
    }

    //A soft white dot, made once and shared by all eyes.
    private static Sprite GetEyeSprite()
    {
        if (eyeSprite == null)
        {
            const int pixels = 32;
            Texture2D texture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false);
            for (int x = 0; x < pixels; x++)
            {
                for (int y = 0; y < pixels; y++)
                {
                    float fromCenter = new Vector2(x + 0.5f - pixels / 2f, y + 0.5f - pixels / 2f).magnitude / (pixels / 2f);
                    float alpha = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(0.35f, 1, fromCenter));
                    texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
                }
            }
            texture.Apply();
            eyeSprite = Sprite.Create(texture, new Rect(0, 0, pixels, pixels), new Vector2(0.5f, 0.5f), pixels);
        }
        return eyeSprite;
    }
}
