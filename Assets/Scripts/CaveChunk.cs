using System.Collections.Generic;
using UnityEngine;

//A house in the buried town.
public class CaveHouse
{
    //The left one of the two wall tiles that each door fills. Doors are only in the horizontal walls.
    public List<Vector2Int> doors = new List<Vector2Int>();
    //Wall tiles facing down that have a room behind them.
    public List<Vector2Int> windows = new List<Vector2Int>();
    //The open spots inside.
    public List<Vector2Int> spots = new List<Vector2Int>();
    //Was this place different when the player was here before?
    public bool isRebuilt;
}

//One square part of the endless cave. Never changes after it was made: digging makes a changed copy (see CaveMap),
//so the background work can safely read it.
public class CaveChunk
{
    //In tiles.
    public const int Size = 36;
    //The biomes are also known this far outside the chunk.
    const int RegionMargin = 4;
    //Spots with this many or fewer open spots in the 7x7 around them count as a tunnel.
    const int TunnelOpenness = 16;

    //In chunks, not tiles.
    public readonly Vector2Int position;
    //Goes up every time the chunk is replaced by a new one.
    public readonly int version;
    //Good places for rewards and for traps. These and all other positions are tiles in the whole cave.
    public readonly List<Vector2Int> deadEnds;
    public readonly List<Vector2Int> tunnels;
    public readonly List<CaveHouse> houses;
    public readonly bool hasBuildings;
    //Nobody can dig in here.
    public readonly bool isSolid;

    readonly bool[,] isBuilt;
    readonly bool[,] isWall;
    readonly int[,] regions;

    //Makes a chunk in small steps, for browsers. Calls done with it at the end.
    public static IEnumerable<object> MakeInSteps(CaveLayout layout, Vector2Int position, int version, System.Action<CaveChunk> done)
    {
        CaveChunkBuilder builder = new CaveChunkBuilder(layout, position, version);
        foreach (object step in builder.Build())
        {
            yield return step;
        }
        yield return null;
        int[,] regions = new int[Size + RegionMargin * 2, Size + RegionMargin * 2];
        for (int x = 0; x < regions.GetLength(0); x++)
        {
            FindRegions(layout, position, regions, x);
            if (x % 8 == 7)
            {
                yield return null;
            }
        }
        done(new CaveChunk(layout, position, version, builder, regions));
    }

    static void FindRegions(CaveLayout layout, Vector2Int position, int[,] regions, int x)
    {
        for (int y = 0; y < regions.GetLength(1); y++)
        {
            regions[x, y] = layout.RegionAt(position.x * Size + x - RegionMargin, position.y * Size + y - RegionMargin);
        }
    }

    public Vector2Int Corner => position * Size;
    public Vector2 Middle => Corner + Vector2.one * (Size / 2f);

    //All at once.
    public static CaveChunk Make(CaveLayout layout, Vector2Int position, int version)
    {
        CaveChunk result = null;
        foreach (object step in MakeInSteps(layout, position, version, chunk => result = chunk))
        {
        }
        return result;
    }

    CaveChunk(CaveLayout layout, Vector2Int position, int version, CaveChunkBuilder builder, int[,] regions)
    {
        this.position = position;
        this.version = version;
        isSolid = layout.tutorial != null || (layout.arena != null && layout.arena.chunk == position);
        this.regions = regions;
        isWall = builder.isWall;
        deadEnds = ToWorld(builder.FindDeadEnds());
        tunnels = ToWorld(builder.FindTunnels(TunnelOpenness));
        isBuilt = builder.isBuilt;
        hasBuildings = builder.hasBuildings;
        houses = builder.houses.ConvertAll(house => new CaveHouse
        {
            doors = ToWorld(house.doors), windows = ToWorld(house.windows), spots = ToWorld(house.spots), isRebuilt = version > 0
        });
    }

    //A copy with other walls.
    CaveChunk(CaveChunk old, bool[,] isWall)
    {
        position = old.position;
        version = old.version;
        isSolid = old.isSolid;
        deadEnds = old.deadEnds;
        tunnels = old.tunnels;
        houses = old.houses;
        isBuilt = old.isBuilt;
        hasBuildings = old.hasBuildings;
        regions = old.regions;
        this.isWall = isWall;
    }

    List<Vector2Int> ToWorld(List<Vector2Int> spots)
    {
        return spots.ConvertAll(spot => spot + Corner);
    }

    //The chunk a tile is in.
    public static Vector2Int At(int x, int y)
    {
        return new Vector2Int(DivideDown(x), DivideDown(y));
    }

    public static Vector2Int At(Vector2 position)
    {
        return At(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
    }

    //Normal division rounds towards 0, which would be wrong for negative numbers.
    static int DivideDown(int number)
    {
        return number >= 0 ? number / Size : (number + 1) / Size - 1;
    }

    //Only for tiles in this chunk.
    public bool IsWall(int x, int y)
    {
        return isWall[x - position.x * Size, y - position.y * Size];
    }

    //Only for tiles in this chunk.
    public bool IsBuilt(int x, int y)
    {
        return isBuilt[x - position.x * Size, y - position.y * Size];
    }

    //Also works for tiles just outside the chunk.
    public int RegionAt(int x, int y)
    {
        return regions[x - position.x * Size + RegionMargin, y - position.y * Size + RegionMargin];
    }

    //The spots that are completely inside this chunk.
    public List<Vector2Int> GetOpenSpots()
    {
        List<Vector2Int> spots = new List<Vector2Int>();
        for (int x = 0; x < Size - 1; x++)
        {
            for (int y = 0; y < Size - 1; y++)
            {
                if (!isWall[x, y] && !isWall[x + 1, y] && !isWall[x, y + 1] && !isWall[x + 1, y + 1])
                {
                    spots.Add(Corner + new Vector2Int(x, y));
                }
            }
        }
        return spots;
    }

    //All given tiles have to be in this chunk.
    public CaveChunk WithTiles(List<Vector2Int> tilesToDig, List<Vector2Int> tilesToFill)
    {
        bool[,] changed = (bool[,])isWall.Clone();
        foreach (Vector2Int tile in tilesToDig)
        {
            changed[tile.x - Corner.x, tile.y - Corner.y] = false;
        }
        foreach (Vector2Int tile in tilesToFill)
        {
            changed[tile.x - Corner.x, tile.y - Corner.y] = true;
        }
        return new CaveChunk(this, changed);
    }

    //How far a position is from the closest edge of a chunk. 0 inside it.
    public static float DistanceTo(Vector2Int chunk, Vector2 position)
    {
        Vector2 corner = chunk * Size;
        float x = Mathf.Max(corner.x - position.x, 0, position.x - corner.x - Size);
        float y = Mathf.Max(corner.y - position.y, 0, position.y - corner.y - Size);
        return Mathf.Sqrt(x * x + y * y);
    }
}
