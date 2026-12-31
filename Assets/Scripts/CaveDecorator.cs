using System.Collections.Generic;
using UnityEngine;

//Puts the decorations and hazards of each biome on the floor.
[RequireComponent(typeof(CaveGenerator))]
public class CaveDecorator : MonoBehaviour
{
    [Tooltip("Material that reacts to light, like Sprite-Lit-Default.")]
    public Material litMaterial;
    [Tooltip("Material that ignores lights, like Sprite-Unlit-Default.")]
    public Material glowMaterial;
    [Tooltip("Hazards are at least this far from each other.")]
    public float hazardSpacing = 5f;
    [Tooltip("And this far from where the player starts.")]
    public float hazardStartDistance = 8f;

    [Tooltip("Special things are at least this far from each other.")]
    public float thingSpacing = 3.5f;

    const int DecorationsPerFrame = 8;

    //Everything in a chunk has the same parent, so it can be removed at once.
    private readonly Dictionary<Vector2Int, GameObject> parents = new Dictionary<Vector2Int, GameObject>();
    private CaveGenerator generator;
    private HouseFurniture furniture;
    //Where the hazards and special things of the current chunk are.
    private readonly List<Vector2> used = new List<Vector2>();

    private void Awake()
    {
        generator = GetComponent<CaveGenerator>();
        furniture = GetComponent<HouseFurniture>();
    }

    public void RemoveChunk(Vector2Int position)
    {
        if (parents.TryGetValue(position, out GameObject parent))
        {
            Destroy(parent);
            parents.Remove(position);
        }
    }

    //Every step is meant to be done in a different frame, to keep it smooth.
    public IEnumerable<object> Decorate(CaveChunk chunk)
    {
        if (generator == null)
        {
            //CaveGenerator wakes up first.
            Awake();
        }
        RemoveChunk(chunk.position);
        GameObject parent = new GameObject("Decorations");
        parent.transform.SetParent(transform, false);
        parents[chunk.position] = parent;

        List<Vector2Int>[] tilesPerRegion = new List<Vector2Int>[generator.Biomes.Count];
        for (int i = 0; i < tilesPerRegion.Length; i++)
        {
            tilesPerRegion[i] = new List<Vector2Int>();
        }
        Vector2Int corner = chunk.Corner;
        for (int x = corner.x; x < corner.x + CaveChunk.Size; x++)
        {
            for (int y = corner.y; y < corner.y + CaveChunk.Size; y++)
            {
                if (!chunk.IsWall(x, y))
                {
                    tilesPerRegion[chunk.RegionAt(x, y)].Add(new Vector2Int(x, y));
                }
            }
        }

        //Hazards first, because they need the most room.
        used.Clear();
        for (int i = 0; i < tilesPerRegion.Length; i++)
        {
            PlaceHazards(chunk, generator.Biomes[i], tilesPerRegion[i], parent.transform);
        }
        yield return null;
        for (int i = 0; i < tilesPerRegion.Length; i++)
        {
            foreach (BiomeThing thing in generator.Biomes[i].things)
            {
                if (tilesPerRegion[i].Count > 0)
                {
                    PlaceThings(chunk, thing, i, tilesPerRegion[i], parent.transform);
                    yield return null;
                }
            }
        }
        if (furniture != null)
        {
            foreach (object step in furniture.Furnish(chunk, parent.transform, this))
            {
                yield return step;
            }
        }

        int placed = 0;
        for (int i = 0; i < tilesPerRegion.Length; i++)
        {
            CaveBiome biome = generator.Biomes[i];
            List<Vector2Int> tiles = tilesPerRegion[i];
            if (tiles.Count == 0 || biome.decorations == null || biome.decorations.Length == 0)
            {
                continue;
            }
            int count = CaveGenerator.RandomRound(tiles.Count / biome.tilesPerDecoration);
            for (int j = 0; j < count; j++)
            {
                Vector2Int tile = tiles[Random.Range(0, tiles.Count)];
                //In the middle of a spot, so it also fits in tunnels.
                Vector2 position = CaveGenerator.SpotCenter(tile) + Random.insideUnitCircle * 0.3f;
                if (!generator.Map.IsOpenSpot(tile.x, tile.y) || LavaPool.IsNear(position, 0.6f))
                {
                    continue;
                }
                CreateDecoration(biome, Random.Range(0, biome.decorations.Length), position, parent.transform);
                placed++;
                if (placed % DecorationsPerFrame == 0)
                {
                    yield return null;
                }
            }
        }
    }

    private void PlaceHazards(CaveChunk chunk, CaveBiome biome, List<Vector2Int> tiles, Transform parent)
    {
        if (tiles.Count == 0 || biome.hazards == null || biome.hazards.Length == 0)
        {
            return;
        }
        int count = CaveGenerator.RandomRound(tiles.Count / biome.tilesPerHazard);
        for (int attempts = count * 40; attempts > 0 && count > 0; attempts--)
        {
            Vector2Int tile = tiles[Random.Range(0, tiles.Count)];
            if (IsGoodForHazard(chunk, tile))
            {
                GameObject prefab = biome.hazards[Random.Range(0, biome.hazards.Length)];
                Vector2 center = CaveGenerator.SpotCenter(tile);
                Instantiate(prefab, center, Quaternion.Euler(0, 0, Random.Range(0f, 360f)), parent);
                used.Add(center);
                count--;
            }
        }
    }

    private void PlaceThings(CaveChunk chunk, BiomeThing thing, int region, List<Vector2Int> tiles, Transform parent)
    {
        List<Vector2Int> options = thing.place == ThingPlace.Tunnel ? chunk.tunnels : thing.place == ThingPlace.DeadEnd ? chunk.deadEnds : tiles;
        int count = CaveGenerator.RandomRound(tiles.Count / thing.tilesPerThing);
        for (int attempts = count * 25; attempts > 0 && count > 0 && options.Count > 0; attempts--)
        {
            Vector2Int spot = options[Random.Range(0, options.Count)];
            Vector2 center = CaveGenerator.SpotCenter(spot);
            bool isGood = chunk.RegionAt(spot.x, spot.y) == region && generator.Map.IsOpenSpot(spot.x, spot.y)
                && Vector2.Distance(center, CaveGenerator.SpotCenter(CaveLayout.Start)) >= hazardStartDistance
                && !used.Exists(other => Vector2.Distance(other, center) < thingSpacing) && !LavaPool.IsNear(center, 0.6f);
            if (isGood)
            {
                //Prefabs can be further back, like the walls.
                Vector3 position = new Vector3(center.x, center.y, thing.prefab.transform.position.z);
                Instantiate(thing.prefab, position, Quaternion.identity, parent);
                used.Add(center);
                count--;
            }
        }
    }

    private bool IsGoodForHazard(CaveChunk chunk, Vector2Int tile)
    {
        //Leaves enough floor around it to walk past on every side.
        //Nothing dangerous may stick out into another biome, because that could be a place to rest.
        for (int x = tile.x - 2; x <= tile.x + 3; x++)
        {
            for (int y = tile.y - 2; y <= tile.y + 3; y++)
            {
                if (generator.Map.IsWall(x, y) || chunk.RegionAt(x, y) != chunk.RegionAt(tile.x, tile.y))
                {
                    return false;
                }
            }
        }
        Vector2 center = CaveGenerator.SpotCenter(tile);
        return !LavaPool.IsNear(center, hazardSpacing) && !used.Exists(other => Vector2.Distance(other, center) < hazardSpacing)
            && Vector2.Distance(center, CaveGenerator.SpotCenter(CaveLayout.Start)) >= hazardStartDistance;
    }

    private void CreateDecoration(CaveBiome biome, int index, Vector2 position, Transform parent)
    {
        //Behind the characters and webs, in front of the floor.
        float angle = Random.Range(-biome.decorationTilt, biome.decorationTilt);
        SpriteRenderer decoration = AddSprite(biome.decorations[index], position, angle, Random.Range(0.8f, 1.15f), -9, parent);
        decoration.flipX = Random.value < 0.5f;
        if (biome.decorationGlows != null && index < biome.decorationGlows.Length && biome.decorationGlows[index] != null)
        {
            AddGlow(biome.decorationGlows[index], decoration, -8);
        }
    }

    public SpriteRenderer AddSprite(Sprite sprite, Vector2 position, float angle, float size, int sortingOrder, Transform parent)
    {
        GameObject spriteObject = CreateSprite(sprite, litMaterial, sortingOrder);
        spriteObject.transform.SetParent(parent, false);
        spriteObject.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, angle));
        spriteObject.transform.localScale = Vector3.one * size;
        return spriteObject.GetComponent<SpriteRenderer>();
    }

    public void AddGlow(Sprite glow, SpriteRenderer target, int sortingOrder)
    {
        GameObject glowObject = CreateSprite(glow, glowMaterial, sortingOrder);
        glowObject.transform.SetParent(target.transform, false);
        glowObject.GetComponent<SpriteRenderer>().flipX = target.flipX;
    }

    private static GameObject CreateSprite(Sprite sprite, Material material, int sortingOrder)
    {
        GameObject spriteObject = new GameObject(sprite.name);
        SpriteRenderer spriteRenderer = spriteObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.sharedMaterial = material;
        spriteRenderer.sortingOrder = sortingOrder;
        return spriteObject;
    }
}
