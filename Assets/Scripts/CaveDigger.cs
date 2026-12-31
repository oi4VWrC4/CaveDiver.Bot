using System;
using System.Collections.Generic;
using UnityEngine;

//Digs tunnels through the walls while playing.
//Like CaveMap it works with "spots" of 2x2 tiles, so every tunnel is wide enough for the player and the enemies.
[RequireComponent(typeof(CaveGenerator), typeof(CaveWalls))]
public class CaveDigger : MonoBehaviour
{
    public static CaveDigger Instance { get; private set; }

    //The player can only be closed in by a collapse in a place with fewer spots than this.
    const int LargestPocket = 80;

    //Called after digging, with the tiles that were rock before.
    public event Action<List<Vector2Int>> Dug;

    private CaveGenerator generator;
    private CaveWalls walls;

    private void Awake()
    {
        Instance = this;
        generator = GetComponent<CaveGenerator>();
        walls = GetComponent<CaveWalls>();
    }

    private static Vector2Int SpotAt(Vector2 position)
    {
        return Vector2Int.RoundToInt(position - Vector2.one);
    }

    //Is there rock at this position that can be dug?
    public bool CanDigAt(Vector2 position)
    {
        Vector2Int spot = SpotAt(position);
        return generator.Map.CanDig(spot) && !generator.Map.IsOpenSpot(spot.x, spot.y);
    }

    //Digs in a straight line. The line has to start on open ground. Returns false if there was nothing to dig.
    public bool Dig(Vector2 from, Vector2 to)
    {
        CaveMap map = generator.Map;
        Vector2Int spot = SpotAt(from);
        if (!FindOpenSpot(map, from, ref spot))
        {
            return false;
        }

        List<Vector2Int> spots = new List<Vector2Int>();
        int steps = Mathf.CeilToInt(Vector2.Distance(from, to) * 2);
        for (int i = 1; i <= steps; i++)
        {
            Vector2Int next = SpotAt(Vector2.Lerp(from, to, (float)i / steps));
            //One tile at a time and never diagonally, because the player wouldn't fit through a corner.
            while (spot != next)
            {
                Vector2Int step = spot.x != next.x
                    ? new Vector2Int(System.Math.Sign(next.x - spot.x), 0)
                    : new Vector2Int(0, System.Math.Sign(next.y - spot.y));
                if (!map.CanDig(spot + step))
                {
                    return DigSpots(map, spots);
                }
                spot += step;
                spots.Add(spot);
            }
        }
        return DigSpots(map, spots);
    }

    //Opens all rock around a place that is open itself.
    public bool Blast(Vector2 center, float radius)
    {
        SoundPlayer.PlayAt("explosion", center);
        CaveMap map = generator.Map;
        Vector2Int middle = SpotAt(center);
        int reach = Mathf.CeilToInt(radius);
        List<Vector2Int> spots = new List<Vector2Int>();
        for (int x = -reach; x <= reach; x++)
        {
            for (int y = -reach; y <= reach; y++)
            {
                Vector2Int spot = middle + new Vector2Int(x, y);
                if (new Vector2(x, y).magnitude <= radius && map.CanDig(spot))
                {
                    spots.Add(spot);
                }
            }
        }
        return DigSpots(map, spots);
    }

    private bool DigSpots(CaveMap map, List<Vector2Int> spots)
    {
        List<Vector2Int> newTiles = new List<Vector2Int>();
        foreach (Vector2Int spot in spots)
        {
            foreach (Vector2Int offset in new[] { Vector2Int.zero, Vector2Int.right, Vector2Int.up, Vector2Int.one })
            {
                Vector2Int tile = spot + offset;
                if (map.IsWall(tile.x, tile.y) && !newTiles.Contains(tile))
                {
                    newTiles.Add(tile);
                }
            }
        }
        if (newTiles.Count == 0)
        {
            return false;
        }
        CaveMap newMap = map.WithTiles(newTiles, new List<Vector2Int>());
        generator.Map = newMap;
        walls.ReplaceBlocks(newMap, generator.UsedSeed, CaveWalls.FindBlocks(newMap, newTiles));
        SoundPlayer.PlayAt("dig", newTiles[0] + Vector2.one * 0.5f);
        Dug?.Invoke(newTiles);
        return true;
    }

    //Turns tiles back into rock. Returns false, and changes nothing, if that would make a part of the cave unreachable.
    //With mayCloseIn the player can end up in a small closed place, which is fine if they are able to dig.
    public bool Refill(List<Vector2Int> tiles, Vector2 playerPosition, bool mayCloseIn)
    {
        CaveMap map = generator.Map;
        CaveMap newMap = map.WithTiles(new List<Vector2Int>(), tiles);
        Vector2Int playerSpot = SpotAt(playerPosition);
        if (!FindOpenSpot(newMap, playerPosition, ref playerSpot))
        {
            return false;
        }
        //There can already be more than one, for example when the player is closed in, or when chunks are missing in between.
        int cavesBefore = map.FindCaves().Count;
        List<List<Vector2Int>> caves = newMap.FindCaves();
        bool isClosedIn = caves.Count == cavesBefore + 1 && caves.Find(cave => cave.Contains(playerSpot)).Count <= LargestPocket;
        if (caves.Count > cavesBefore && !(mayCloseIn && isClosedIn))
        {
            return false;
        }
        generator.Map = newMap;
        walls.ReplaceBlocks(newMap, generator.UsedSeed, CaveWalls.FindBlocks(newMap, tiles));
        return true;
    }

    //For the gate of the boss. Doesn't check anything, so it can also close the player in.
    public void ChangeWalls(List<Vector2Int> tilesToDig, List<Vector2Int> tilesToFill)
    {
        List<Vector2Int> all = new List<Vector2Int>(tilesToDig);
        all.AddRange(tilesToFill);
        CaveMap newMap = generator.Map.WithTiles(tilesToDig, tilesToFill);
        generator.Map = newMap;
        walls.ReplaceBlocks(newMap, generator.UsedSeed, CaveWalls.FindBlocks(newMap, all));
    }

    private static bool FindOpenSpot(CaveMap map, Vector2 position, ref Vector2Int nearest)
    {
        float nearestDistance = float.MaxValue;
        Vector2Int middle = SpotAt(position);
        for (int x = middle.x - 1; x <= middle.x + 1; x++)
        {
            for (int y = middle.y - 1; y <= middle.y + 1; y++)
            {
                float distance = Vector2.Distance(position, CaveGenerator.SpotCenter(new Vector2Int(x, y)));
                if (distance < nearestDistance && map.IsOpenSpot(x, y))
                {
                    nearest = new Vector2Int(x, y);
                    nearestDistance = distance;
                }
            }
        }
        return nearestDistance < float.MaxValue;
    }
}
