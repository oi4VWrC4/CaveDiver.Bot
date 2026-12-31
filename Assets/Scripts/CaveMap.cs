using System.Collections.Generic;
using UnityEngine;

//All chunks of the cave that exist right now. Everything outside them counts as wall.
//Never changes: loading, removing and digging all make a new map. That's cheap, because the chunks are shared.
//
//Like CaveChunkBuilder it works with "spots" of 2x2 tiles, because the robot nearly fills one tile.
public class CaveMap
{
    static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    public IReadOnlyList<CaveChunk> Chunks => chunks;

    readonly List<CaveChunk> chunks;
    //The same chunks by position, to look them up quickly. Has gaps where no chunk is loaded.
    readonly CaveChunk[,] grid;
    readonly Vector2Int gridCorner;
    //So everything that's only about buildings can be skipped.
    public readonly bool hasBuildings;

    public CaveMap(IEnumerable<CaveChunk> loadedChunks)
    {
        chunks = new List<CaveChunk>(loadedChunks);
        if (chunks.Count == 0)
        {
            grid = new CaveChunk[0, 0];
            return;
        }
        Vector2Int min = chunks[0].position;
        Vector2Int max = min;
        foreach (CaveChunk chunk in chunks)
        {
            min = Vector2Int.Min(min, chunk.position);
            max = Vector2Int.Max(max, chunk.position);
        }
        gridCorner = min;
        grid = new CaveChunk[max.x - min.x + 1, max.y - min.y + 1];
        foreach (CaveChunk chunk in chunks)
        {
            grid[chunk.position.x - min.x, chunk.position.y - min.y] = chunk;
            hasBuildings |= chunk.hasBuildings;
        }
    }

    public CaveMap With(CaveChunk chunk)
    {
        List<CaveChunk> changed = chunks.FindAll(other => other.position != chunk.position);
        changed.Add(chunk);
        return new CaveMap(changed);
    }

    public CaveMap Without(Vector2Int chunk)
    {
        return new CaveMap(chunks.FindAll(other => other.position != chunk));
    }

    //Null if it isn't loaded.
    public CaveChunk GetChunk(Vector2Int position)
    {
        int x = position.x - gridCorner.x;
        int y = position.y - gridCorner.y;
        return x >= 0 && y >= 0 && x < grid.GetLength(0) && y < grid.GetLength(1) ? grid[x, y] : null;
    }

    public CaveChunk ChunkAt(int x, int y)
    {
        return GetChunk(CaveChunk.At(x, y));
    }

    public bool IsLoaded(Vector2 position)
    {
        return GetChunk(CaveChunk.At(position)) != null;
    }

    public bool IsWall(int x, int y)
    {
        CaveChunk chunk = ChunkAt(x, y);
        return chunk == null || chunk.IsWall(x, y);
    }

    //Is this a place where somebody built something? The walls there have straight edges.
    public bool IsBuilt(int x, int y)
    {
        CaveChunk chunk = ChunkAt(x, y);
        return chunk != null && chunk.IsBuilt(x, y);
    }

    public bool IsOpenSpot(int x, int y)
    {
        return !IsWall(x, y) && !IsWall(x + 1, y) && !IsWall(x, y + 1) && !IsWall(x + 1, y + 1);
    }

    public List<Vector2Int> GetOpenSpots()
    {
        List<Vector2Int> spots = new List<Vector2Int>();
        foreach (CaveChunk chunk in chunks)
        {
            Vector2Int corner = chunk.Corner;
            for (int x = corner.x; x < corner.x + CaveChunk.Size; x++)
            {
                for (int y = corner.y; y < corner.y + CaveChunk.Size; y++)
                {
                    if (!chunk.IsWall(x, y) && IsOpenSpot(x, y))
                    {
                        spots.Add(new Vector2Int(x, y));
                    }
                }
            }
        }
        return spots;
    }

    //Groups the open spots into caves. Spots are in the same cave if the player can walk between them.
    public List<List<Vector2Int>> FindCaves()
    {
        List<List<Vector2Int>> caves = new List<List<Vector2Int>>();
        bool[,] visited = new bool[grid.GetLength(0) * CaveChunk.Size, grid.GetLength(1) * CaveChunk.Size];
        Vector2Int corner = gridCorner * CaveChunk.Size;
        foreach (Vector2Int first in GetOpenSpots())
        {
            if (visited[first.x - corner.x, first.y - corner.y])
            {
                continue;
            }
            List<Vector2Int> cave = new List<Vector2Int> { first };
            visited[first.x - corner.x, first.y - corner.y] = true;
            //The list grows while we go through it, until there are no new neighbors left to add.
            for (int i = 0; i < cave.Count; i++)
            {
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = cave[i] + direction;
                    if (IsOpenSpot(next.x, next.y) && !visited[next.x - corner.x, next.y - corner.y])
                    {
                        visited[next.x - corner.x, next.y - corner.y] = true;
                        cave.Add(next);
                    }
                }
            }
            caves.Add(cave);
        }
        return caves;
    }

    //Only rock in loaded chunks can be dug.
    public bool CanDig(Vector2Int spot)
    {
        return IsDiggable(spot.x, spot.y) && IsDiggable(spot.x + 1, spot.y)
            && IsDiggable(spot.x, spot.y + 1) && IsDiggable(spot.x + 1, spot.y + 1);
    }

    bool IsDiggable(int x, int y)
    {
        CaveChunk chunk = ChunkAt(x, y);
        return chunk != null && !chunk.isSolid;
    }

    //A copy with some tiles dug out and others filled in. Doesn't check if everything stays connected.
    public CaveMap WithTiles(List<Vector2Int> tilesToDig, List<Vector2Int> tilesToFill)
    {
        List<CaveChunk> changed = new List<CaveChunk>(chunks);
        for (int i = 0; i < changed.Count; i++)
        {
            Vector2Int position = changed[i].position;
            List<Vector2Int> dig = tilesToDig.FindAll(tile => CaveChunk.At(tile.x, tile.y) == position);
            List<Vector2Int> fill = tilesToFill.FindAll(tile => CaveChunk.At(tile.x, tile.y) == position);
            if (dig.Count > 0 || fill.Count > 0)
            {
                changed[i] = changed[i].WithTiles(dig, fill);
            }
        }
        return new CaveMap(changed);
    }

    //--- Randomness that only depends on the position and the seed ---

    //Random values from 0 to 1 that change gradually from place to place.
    public static float SmoothNoise(float x, float y, int seed)
    {
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float tx = x - x0;
        float ty = y - y0;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        float bottom = RandomAt(x0, y0, seed) * (1 - tx) + RandomAt(x0 + 1, y0, seed) * tx;
        float top = RandomAt(x0, y0 + 1, seed) * (1 - tx) + RandomAt(x0 + 1, y0 + 1, seed) * tx;
        return bottom * (1 - ty) + top * ty;
    }

    public static float RandomAt(int x, int y, int seed)
    {
        unchecked
        {
            uint hash = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            hash = (hash ^ (hash >> 13)) * 1274126177;
            hash ^= hash >> 16;
            return (hash & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }
}
