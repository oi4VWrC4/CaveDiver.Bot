using System.Collections.Generic;
using UnityEngine;

//Helps enemies find their way through the cave. Always uses the current map, so it keeps working when the cave changes.
//Like CaveMap, it works with "spots" of 2x2 tiles, because enemies nearly fill one tile.
[RequireComponent(typeof(CaveGenerator))]
public class CavePaths : MonoBehaviour
{
    public static CavePaths Instance { get; private set; }

    //How far enemies that avoid lava stay away from it.
    const float LavaDistance = 0.4f;
    //Gives up on longer ways. This is enough for everything within about 25 tiles.
    const int MostSpots = 1500;

    private static readonly Vector2Int[] Steps =
    {
        Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
    };

    public CaveMap Map => generator.Map;

    private CaveGenerator generator;
    private ContactFilter2D wallFilter;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
    private readonly Collider2D[] overlaps = new Collider2D[1];
    //Used again for every path, because making new ones all the time leaves a lot of garbage behind.
    private readonly Dictionary<Vector2Int, Vector2Int> next = new Dictionary<Vector2Int, Vector2Int>();
    private readonly Queue<Vector2Int> open = new Queue<Vector2Int>();

    private void Awake()
    {
        Instance = this;
        generator = GetComponent<CaveGenerator>();
        //Only the walls are at z = 1.
        wallFilter = new ContactFilter2D { useTriggers = false };
        wallFilter.SetDepth(0.5f, 1.5f);
    }

    //Is there no wall between these positions?
    public bool CanSee(Vector2 from, Vector2 to)
    {
        return Physics2D.Raycast(from, to - from, wallFilter, hits, Vector2.Distance(from, to)) == 0;
    }

    //Can something as big as an enemy go there in a straight line?
    public bool CanWalk(Vector2 from, Vector2 to, bool avoidLava = false)
    {
        if (avoidLava && LavaPool.Blocks(from, to, LavaDistance))
        {
            return false;
        }
        return Physics2D.CircleCast(from, 0.42f, to - from, wallFilter, hits, Vector2.Distance(from, to)) == 0;
    }

    //How far something small can fly before it hits a wall.
    public float DistanceToWall(Vector2 from, Vector2 direction, float maxDistance)
    {
        return Physics2D.Raycast(from, direction, wallFilter, hits, maxDistance) > 0 ? hits[0].distance : maxDistance;
    }

    //What FindWall found.
    public Collider2D LastWall => hits[0].collider;

    //The first wall in a direction. The normal points away from the wall. Returns false if there is none.
    public bool FindWall(Vector2 from, Vector2 direction, float maxDistance, out Vector2 point, out Vector2 normal)
    {
        bool found = Physics2D.Raycast(from, direction, wallFilter, hits, maxDistance) > 0;
        point = found ? hits[0].point : Vector2.zero;
        normal = found ? hits[0].normal : Vector2.zero;
        return found;
    }

    //The direction in which the walls on both sides are closest, for things that go across a tunnel.
    //Returns false if they are further apart than maxWidth.
    public bool FindNarrowest(Vector2 position, float maxWidth, out Vector2 middle, out Vector2 direction, out float width)
    {
        middle = position;
        direction = Vector2.right;
        width = float.MaxValue;
        for (int angle = 0; angle < 180; angle += 15)
        {
            Vector2 side = Quaternion.Euler(0, 0, angle) * Vector2.right;
            float ahead = DistanceToWall(position, side, maxWidth);
            float behind = DistanceToWall(position, -side, maxWidth);
            if (ahead + behind < width)
            {
                width = ahead + behind;
                direction = side;
                middle = position + side * (ahead - behind) / 2;
            }
        }
        return width <= maxWidth;
    }

    //The target, or the last free position on the way there.
    public Vector2 StopBeforeWall(Vector2 from, Vector2 target)
    {
        Vector2 offset = target - from;
        float distance = DistanceToWall(from, offset, offset.magnitude);
        return distance < offset.magnitude ? from + offset.normalized * Mathf.Max(distance - 0.3f, 0) : target;
    }

    //Is a wall in the way of something as big as the player?
    public bool IsBlocked(Vector2 position)
    {
        return Physics2D.OverlapCircle(position, 0.42f, wallFilter, overlaps) > 0;
    }

    //The way from one position to another. Empty if there is none.
    public List<Vector2> FindPath(Vector2 from, Vector2 to, bool avoidLava = false)
    {
        List<Vector2> path = new List<Vector2>();
        if (!FindSpot(from, out Vector2Int start) || !FindSpot(to, out Vector2Int goal))
        {
            return path;
        }

        //Spread out from the goal until the start is reached. Every spot remembers where it was reached from,
        //so following those from the start leads to the goal.
        next.Clear();
        open.Clear();
        next[goal] = goal;
        open.Enqueue(goal);
        while (open.Count > 0 && next.Count < MostSpots && !next.ContainsKey(start))
        {
            Vector2Int spot = open.Dequeue();
            foreach (Vector2Int step in Steps)
            {
                Vector2Int neighbor = spot + step;
                //Don't cut corners diagonally.
                if (!next.ContainsKey(neighbor) && Map.IsOpenSpot(neighbor.x, neighbor.y)
                    && Map.IsOpenSpot(spot.x + step.x, spot.y) && Map.IsOpenSpot(spot.x, spot.y + step.y)
                    && !(avoidLava && neighbor != start && LavaPool.IsNear(CaveGenerator.SpotCenter(neighbor), LavaDistance)))
                {
                    next[neighbor] = spot;
                    open.Enqueue(neighbor);
                }
            }
        }
        if (!next.ContainsKey(start))
        {
            return path;
        }
        path.Add(CaveGenerator.SpotCenter(start));
        while (start != goal)
        {
            start = next[start];
            path.Add(CaveGenerator.SpotCenter(start));
        }
        return path;
    }

    //The open spot closest to a position.
    private bool FindSpot(Vector2 position, out Vector2Int nearest)
    {
        nearest = Vector2Int.zero;
        float nearestDistance = float.MaxValue;
        Vector2Int middle = Vector2Int.RoundToInt(position - Vector2.one);
        for (int x = middle.x - 2; x <= middle.x + 2; x++)
        {
            for (int y = middle.y - 2; y <= middle.y + 2; y++)
            {
                float distance = Vector2.Distance(position, new Vector2(x + 1, y + 1));
                if (distance < nearestDistance && Map.IsOpenSpot(x, y))
                {
                    nearest = new Vector2Int(x, y);
                    nearestDistance = distance;
                }
            }
        }
        return nearestDistance < float.MaxValue;
    }

    //A random open position within some distance, or the center itself if there is none.
    public Vector2 RandomPosition(Vector2 center, float distance)
    {
        for (int i = 0; i < 20; i++)
        {
            Vector2Int spot = Vector2Int.RoundToInt(center + Random.insideUnitCircle * distance - Vector2.one);
            if (Map.IsOpenSpot(spot.x, spot.y) && !LavaPool.IsNear(CaveGenerator.SpotCenter(spot), LavaDistance))
            {
                return CaveGenerator.SpotCenter(spot);
            }
        }
        return center;
    }

    //Narrow places within some distance, good for traps.
    public List<Vector2> GetTunnels(Vector2 center, float distance)
    {
        List<Vector2> tunnels = new List<Vector2>();
        foreach (CaveChunk chunk in Map.Chunks)
        {
            if (CaveChunk.DistanceTo(chunk.position, center) > distance)
            {
                continue;
            }
            foreach (Vector2Int spot in chunk.tunnels)
            {
                Vector2 position = CaveGenerator.SpotCenter(spot);
                if (Vector2.Distance(position, center) <= distance)
                {
                    tunnels.Add(position);
                }
            }
        }
        return tunnels;
    }
}