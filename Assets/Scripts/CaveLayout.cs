using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

public enum CaveType
{
    Open,   //big chambers
    Rubble, //big chambers with boulders in the way
    Tight,  //narrow winding tunnels
    Mine,   //straight tunnels and square rooms
    Town    //houses with streets between them
}

[System.Serializable]
public class CaveSettings
{
    [Tooltip("About how many tiles wide one patch of a biome is.")]
    public float patchSize = 30f;
    [Tooltip("About how many tiles wide a part with one cave type is.")]
    public float areaSize = 20f;
    [Range(0.3f, 0.5f), Tooltip("Higher means more walls and smaller chambers.")]
    public float openWallAmount = 0.4f;
    [Range(0.3f, 0.5f), Tooltip("Higher means more walls and smaller chambers.")]
    public float rubbleWallAmount = 0.38f;
    [Range(0f, 1f), Tooltip("How many of the spots with room for a boulder get one.")]
    public float rubbleAmount = 0.6f;
    [Range(0f, 1f), Tooltip("Chance for tight tunnels to loop back into each other instead of ending in a dead end.")]
    public float tunnelLoops = 0.15f;
    public int smoothingSteps = 5;
}

//How a biome wants its part of the cave to be.
public class CaveRegion
{
    public CaveType[] types;
    //How common it is compared to the other regions.
    public float size = 1;
    //Never closer to the start than this many patches.
    public float minDistance = 0;
}

//Which biome and cave type is where in the endless cave. This never changes during a run, only the walls do.
//Everything is worked out from the seed and the position, so it can be asked about any place, also from the background.
public class CaveLayout
{
    //The bottom left tile of the open spot the player starts on. It's in the middle of chunk 0, 0.
    public static readonly Vector2Int Start = Vector2Int.one * (CaveChunk.Size / 2 - 1);

    public readonly CaveSettings settings;
    public readonly int seed;
    //Where the boss lives. Null on floors without one. Only set before the first chunks are made.
    public CaveArena arena;
    //Null outside the tutorial. Otherwise the whole cave has this shape.
    public TutorialCave tutorial;
    readonly IList<CaveRegion> regions;
    readonly ConcurrentDictionary<Vector2Int, int> patchRegions = new ConcurrentDictionary<Vector2Int, int>();

    //The player starts in the first region.
    public CaveLayout(CaveSettings settings, int seed, IList<CaveRegion> regions)
    {
        this.settings = settings;
        this.seed = seed;
        this.regions = regions;
    }

    public int RegionAt(int x, int y)
    {
        return RegionOfPatch(NearestCell(Wobble(x, y), settings.patchSize, seed + 10));
    }

    //Both at once, because they share most of the work.
    public CaveType TypeAt(int x, int y, out int region)
    {
        Vector2 position = Wobble(x, y);
        region = RegionOfPatch(NearestCell(position, settings.patchSize, seed + 10));
        CaveType[] types = regions[region].types;
        if (types.Length == 1)
        {
            return types[0];
        }
        Vector2Int area = NearestCell(position, settings.areaSize, seed + 20);
        return types[Mathf.Min((int)(CaveMap.RandomAt(area.x, area.y, seed + 30) * types.Length), types.Length - 1)];
    }

    public CaveType TypeAt(int x, int y)
    {
        return TypeAt(x, y, out _);
    }

    //Shifting the position with noise makes borders wobbly instead of straight. It's relative to the start.
    Vector2 Wobble(int x, int y)
    {
        return new Vector2(
            x - Start.x + (CaveMap.SmoothNoise(x / 6f, y / 6f, seed) - 0.5f) * 10f,
            y - Start.y + (CaveMap.SmoothNoise(x / 6f, y / 6f, seed + 1) - 0.5f) * 10f);
    }

    //Every cell of a big grid has a center at a random place in it. This returns the cell with the closest center.
    static Vector2Int NearestCell(Vector2 position, float cellSize, int seed)
    {
        position /= cellSize;
        Vector2Int middle = Vector2Int.RoundToInt(position);
        Vector2Int nearest = middle;
        float nearestDistance = float.MaxValue;
        for (int x = middle.x - 1; x <= middle.x + 1; x++)
        {
            for (int y = middle.y - 1; y <= middle.y + 1; y++)
            {
                Vector2 center = new Vector2(x, y);
                //The one in the middle stays exactly around the start.
                if (x != 0 || y != 0)
                {
                    center += new Vector2(CaveMap.RandomAt(x, y, seed) - 0.5f, CaveMap.RandomAt(x, y, seed + 1) - 0.5f) * 0.6f;
                }
                float distance = (center - position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = new Vector2Int(x, y);
                }
            }
        }
        return nearest;
    }

    //Patches choose in 4 turns, so that two neighbors never choose in the same turn.
    //In its turn a patch looks at the neighbors that chose before it and avoids being equal to them.
    static int TurnOf(Vector2Int patch)
    {
        return (patch.x & 1) + (patch.y & 1) * 2;
    }

    int RegionOfPatch(Vector2Int patch)
    {
        if (patch == Vector2Int.zero)
        {
            return 0;
        }
        if (patchRegions.TryGetValue(patch, out int known))
        {
            return known;
        }

        float[] weights = new float[regions.Count];
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] = patch.magnitude >= regions[i].minDistance ? regions[i].size : 0;
        }
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                Vector2Int neighbor = patch + new Vector2Int(x, y);
                if (TurnOf(neighbor) < TurnOf(patch))
                {
                    //Diagonal neighbors touch less, so being equal to those is not as bad.
                    //Not lower than this, or rare biomes would be everywhere just because they are different.
                    weights[RegionOfPatch(neighbor)] *= x == 0 || y == 0 ? 0.06f : 0.4f;
                }
            }
        }

        float total = 0;
        foreach (float weight in weights)
        {
            total += weight;
        }
        float pick = CaveMap.RandomAt(patch.x, patch.y, seed + 40) * total;
        int region = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            if (weights[i] > 0)
            {
                region = i;
                pick -= weights[i];
                if (pick <= 0)
                {
                    break;
                }
            }
        }
        patchRegions[patch] = region;
        return region;
    }
}
