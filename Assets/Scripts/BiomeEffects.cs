using UnityEngine;
using UnityEngine.Rendering.Universal;

//What the biome the player is in does to them: healing, cold, slippery ice, fog and so on. The values are in CaveBiome.
//Also remembers whether a drone marked the player with its scent.
public class BiomeEffects : MonoBehaviour
{
    //Null in scenes without the player.
    public static BiomeEffects Instance { get; private set; }

    //How far mites and drones can smell a marked player.
    const float ScentDistance = 18f;
    const float FogTileSize = 4f;

    [Tooltip("Healing starts this many seconds after the player was last hurt.")]
    public float healDelay = 3f;
    [Tooltip("The cold leaves the player this much energy.")]
    public float coldLeaves = 12f;

    [Header("Fog")]
    public Sprite fogSprite;
    [Tooltip("Has to react to light, or the fog would show in the dark.")]
    public Material fogMaterial;
    public Color fogColor = new Color(0.75f, 0.72f, 0.7f, 0.8f);
    [Tooltip("How long a shot blows the fog away.")]
    public float clearTime = 2.5f;

    [Header("Scent")]
    public Color scentColor = new Color(0.65f, 0.95f, 0.25f);

    public CaveBiome Biome { get; private set; }
    public float Slipperiness => Biome != null && !inventory.IsGhost ? Biome.slipperiness : 0;
    public bool BouncesLight => Biome != null && Biome.bouncesLight;
    public bool IsMarked => Time.time < markedUntil;

    private Inventory inventory;
    private PlayerEnergy energy;
    private FlashlightBeam flashlight;
    private CaveGenerator generator;
    private readonly SpriteRenderer[] fogLayers = new SpriteRenderer[2];
    private float fogAmount;
    private float clearUntil;
    private float markedUntil;
    private Light2D scentLight;

    private void Awake()
    {
        Instance = this;
        inventory = GetComponent<Inventory>();
        energy = GetComponent<PlayerEnergy>();
        flashlight = GetComponentInChildren<FlashlightBeam>();
    }

    private void Start()
    {
        generator = FindAnyObjectByType<CaveGenerator>();
    }

    private void Update()
    {
        if (generator == null)
        {
            return;
        }
        Biome = generator.BiomeAt(transform.position);
        if (Time.time >= inventory.LastHurtTime + healDelay)
        {
            inventory.Heal(Biome.healPerSecond * Time.deltaTime);
        }
        if (Biome.energyDrain > 0 && energy.Energy > coldLeaves && !inventory.IsGhost)
        {
            energy.Drain(Biome.energyDrain * Time.deltaTime);
        }

        bool isCleared = Time.time < clearUntil;
        float length = isCleared ? 1 : Biome.beamLength;
        flashlight.BiomeLength = Mathf.MoveTowards(flashlight.BiomeLength, length, Time.deltaTime * (isCleared ? 3 : 0.6f));
        fogAmount = Mathf.MoveTowards(fogAmount, isCleared ? Biome.fog * 0.15f : Biome.fog, Time.deltaTime * (isCleared ? 2.5f : 0.5f));
        UpdateScent();
    }

    private void LateUpdate()
    {
        if (fogSprite != null && (fogAmount > 0 || fogLayers[0] != null))
        {
            UpdateFog();
        }
    }

    //--- Fog ---

    //Shots blow the fog away for a moment.
    public void ClearAir()
    {
        clearUntil = Time.time + clearTime;
    }

    //Two layers that drift in different directions. They follow the player in steps of whole tiles, so it isn't visible.
    private void UpdateFog()
    {
        for (int i = 0; i < fogLayers.Length; i++)
        {
            float size = FogTileSize * (i == 0 ? 1.6f : 2.3f);
            if (fogLayers[i] == null)
            {
                fogLayers[i] = new GameObject("Fog").AddComponent<SpriteRenderer>();
                fogLayers[i].sprite = fogSprite;
                fogLayers[i].sharedMaterial = fogMaterial;
                fogLayers[i].drawMode = SpriteDrawMode.Tiled;
                fogLayers[i].size = Vector2.one * FogTileSize * 8;
                fogLayers[i].transform.localScale = Vector3.one * size / FogTileSize;
                //In front of characters and walls, behind the darkness.
                fogLayers[i].sortingOrder = 60 + i;
            }
            Vector2 drift = new Vector2(i == 0 ? 0.35f : -0.22f, i == 0 ? 0.12f : 0.2f) * Time.time;
            Vector2 offset = (Vector2)transform.position - drift;
            Vector2 steps = new Vector2(Mathf.Round(offset.x / size), Mathf.Round(offset.y / size));
            fogLayers[i].transform.position = steps * size + drift;
            Color color = fogColor;
            color.a *= fogAmount;
            fogLayers[i].color = color;
            fogLayers[i].enabled = fogAmount > 0;
        }
    }

    //--- Scent ---

    public static void Mark(float seconds)
    {
        if (Instance != null)
        {
            Instance.markedUntil = Time.time + seconds;
            UpgradeHud.ShowMessage("You reek. They can smell you", 2.5f, Instance.scentColor);
        }
    }

    public static bool CanSmellPlayer(Vector2 position)
    {
        return Instance != null && Instance.IsMarked && Vector2.Distance(position, Instance.transform.position) < ScentDistance;
    }

    private void UpdateScent()
    {
        if (IsMarked && scentLight == null)
        {
            scentLight = Effects.CreateLight("Scent", transform.position, 2f, scentColor, 0);
            scentLight.transform.SetParent(transform, true);
        }
        if (scentLight != null)
        {
            float timeLeft = markedUntil - Time.time;
            scentLight.enabled = timeLeft > 0;
            scentLight.intensity = Mathf.Clamp01(timeLeft / 3) * (0.7f + 0.25f * Mathf.Sin(Time.time * 5));
        }
    }
}
