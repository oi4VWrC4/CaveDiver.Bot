using UnityEngine;

public enum ThingPlace
{
    Open,   //with free floor around it
    Tunnel, //in narrow places
    DeadEnd
}

[System.Serializable]
public class BiomeThing
{
    public GameObject prefab;
    [Tooltip("One for every this many floor tiles, if there are enough good places.")]
    public float tilesPerThing = 200f;
    public ThingPlace place;
}

//Everything that makes one kind of cave different from another. To make a new one: Create > Cave Biome,
//then add it to the CaveGenerator.
[CreateAssetMenu(menuName = "Cave Biome")]
public class CaveBiome : ScriptableObject
{
    [Header("Map")]
    [Tooltip("Every area of this biome gets one of these. Add one more than once to make it more common.")]
    public CaveType[] caveTypes = { CaveType.Open, CaveType.Rubble, CaveType.Tight };
    [Tooltip("How common it is compared to the other biomes. More means more patches, not bigger ones.")]
    public float size = 1f;
    [Tooltip("Never closer to the start than this many patches. A patch is about 30 tiles wide.")]
    public float minDistance = 0f;

    [Header("Rock")]
    public Texture2D floorTexture;
    public Texture2D wallTexture;
    [Tooltip("Parts that glow in the dark. Can be empty.")]
    public Texture2D floorGlow;
    public Texture2D wallGlow;
    public Color floorColor = new Color(0.36f, 0.33f, 0.37f);
    public Color wallEdgeColor = new Color(0.62f, 0.52f, 0.45f);
    public Color wallInsideColor = new Color(0.13f, 0.11f, 0.15f);

    [Header("Decorations")]
    public Sprite[] decorations;
    [Tooltip("The glowing parts, in the same order as the decorations. Can be empty.")]
    public Sprite[] decorationGlows;
    [Tooltip("One decoration for every this many floor tiles.")]
    public float tilesPerDecoration = 22f;
    [Range(0f, 180f), Tooltip("How far decorations can be turned to each side. Low for things that have to stand upright.")]
    public float decorationTilt = 180f;
    [Tooltip("Things that do something, like generators or egg sacs.")]
    public BiomeThing[] things = { };

    [Header("Dangers")]
    [Tooltip("Add one more than once to make it more common.")]
    public GameObject[] monsters;
    [Tooltip("One monster for every this many floor tiles.")]
    public float tilesPerMonster = 120f;
    [Tooltip("Lava pools and the like. They need a lot of open floor.")]
    public GameObject[] hazards;
    public float tilesPerHazard = 90f;
    [Tooltip("Burrowers can come out of the ground when the player enters a new part of the cave here.")]
    public bool hasBurrowers;

    [Header("Rules")]
    [Tooltip("Energy the cold takes per second.")]
    public float energyDrain = 0f;
    [Range(0f, 1f), Tooltip("How far the flashlight reaches here. Shooting blows the fog away for a moment.")]
    public float beamLength = 1f;
    [Range(0f, 1f)]
    public float fog = 0f;
    [Range(0f, 1f)]
    public float slipperiness = 0f;
    [Tooltip("The flashlight is reflected by the walls.")]
    public bool bouncesLight = false;
    [Tooltip("How many batteries and chests there are, compared to normal.")]
    public float loot = 1f;

    [Header("Sound")]
    [Tooltip("Added to the background: ice, mine, wet or fire. Can be empty.")]
    public string tint = "";

    [Header("Rest")]
    [Tooltip("Health the player gets back per second while nothing is hurting them.")]
    public float healPerSecond = 0f;
}
