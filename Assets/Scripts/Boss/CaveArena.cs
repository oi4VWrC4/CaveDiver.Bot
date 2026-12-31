using System.Collections.Generic;
using UnityEngine;

//The shape of the place where the boss lives. It fills exactly one chunk, so all of it is always there while the player
//is inside. A tunnel goes all around it and touches the openings to the other chunks. One gate leads in.
//Used from the background, so nothing in here may need Unity's main thread.
public class CaveArena
{
    public const float Radius = 12f;
    //The tunnel is this many tiles away from the edge of the chunk, and 2 wide.
    const int TunnelDepth = 2;
    const int Pillars = 5;
    const float PillarDistance = 6.5f;

    public readonly Vector2Int chunk;
    //From the middle to the gate. Always straight up, down, left or right.
    public readonly Vector2Int gateSide;

    public Vector2 Center => chunk * CaveChunk.Size + Vector2.one * (CaveChunk.Size / 2f);
    //In the tunnel, right in front of the gate.
    public Vector2 BeforeGate => Center + (Vector2)gateSide * (CaveChunk.Size / 2f - TunnelDepth - 1);
    //Where the rock of the closed gate begins, coming from the tunnel.
    public Vector2 GateFront => Center + (Vector2)gateSide * (CaveChunk.Size / 2f - TunnelDepth - 2);

    //The gate is on the side of the lift.
    public CaveArena(Vector2Int chunk)
    {
        this.chunk = chunk;
        gateSide = Mathf.Abs(chunk.x) >= Mathf.Abs(chunk.y)
            ? new Vector2Int(-System.Math.Sign(chunk.x), 0)
            : new Vector2Int(0, -System.Math.Sign(chunk.y));
    }

    //The tiles that are rock while the gate is closed.
    public List<Vector2Int> GetGateTiles()
    {
        List<Vector2Int> tiles = new List<Vector2Int>();
        Vector2Int side = new Vector2Int(gateSide.y, gateSide.x);
        for (int depth = TunnelDepth + 2; depth < CaveChunk.Size / 2 - Radius; depth++)
        {
            //Positions of tiles are their bottom left corners, so the middle is between two of them.
            Vector2 middle = Center + (Vector2)gateSide * (CaveChunk.Size / 2f - depth - 0.5f);
            tiles.Add(Vector2Int.FloorToInt(middle + (Vector2)side * 0.5f));
            tiles.Add(Vector2Int.FloorToInt(middle - (Vector2)side * 0.5f));
        }
        return tiles;
    }

    //The tiles that turn into rock when the walls move in to this distance, sorted around the circle.
    public List<Vector2Int> GetTilesOutside(float radius, CaveMap map)
    {
        List<Vector2Int> tiles = new List<Vector2Int>();
        Vector2Int middle = Vector2Int.FloorToInt(Center);
        int reach = Mathf.CeilToInt(Radius);
        for (int x = middle.x - reach; x < middle.x + reach; x++)
        {
            for (int y = middle.y - reach; y < middle.y + reach; y++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Center);
                if (distance > radius && distance <= Radius && !map.IsWall(x, y))
                {
                    tiles.Add(new Vector2Int(x, y));
                }
            }
        }
        tiles.Sort((a, b) => AngleOf(a).CompareTo(AngleOf(b)));
        return tiles;
    }

    private float AngleOf(Vector2Int tile)
    {
        return Mathf.Atan2(tile.y + 0.5f - Center.y, tile.x + 0.5f - Center.x);
    }

    //x and y are relative to the corner of the chunk. The openings in the outer two rows stay as they are.
    public void Build(bool[,] isWall, float pillarAngle)
    {
        const int size = CaveChunk.Size;
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                int depth = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                if (depth >= TunnelDepth)
                {
                    float distance = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
                    isWall[x, y] = depth > TunnelDepth + 1 && distance > Radius;
                }
            }
        }
        for (int i = 0; i < Pillars; i++)
        {
            float angle = pillarAngle + i * 2 * Mathf.PI / Pillars;
            int left = Mathf.RoundToInt(size / 2f + Mathf.Cos(angle) * PillarDistance) - 1;
            int bottom = Mathf.RoundToInt(size / 2f + Mathf.Sin(angle) * PillarDistance) - 1;
            for (int x = left; x < left + 2; x++)
            {
                for (int y = bottom; y < bottom + 2; y++)
                {
                    isWall[x, y] = true;
                }
            }
        }
    }
}