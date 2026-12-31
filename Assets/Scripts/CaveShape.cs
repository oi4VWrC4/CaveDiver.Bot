using System.Collections.Generic;
using UnityEngine;

//Turns the square tiles of a CaveMap into smooth curves.
//
//It measures how much wall is around many points (several per tile), which gives a value that changes gradually from
//0 (floor) to 1 (wall). The edge of the cave is wherever that value crosses 0.5. This is called marching squares.
//The mesh you see and the outlines used for the collider both come from the same edge, so they always match.
//
//It only does the tiles it is asked for, so CaveWalls can build the cave in blocks and replace just a few of them.
public class CaveShape
{
    //Points measured per tile. More is smoother but slower.
    const int PointsPerTile = 4;

    //Outline points closer than this to a straight line are left out, to keep the collider simple.
    const float OutlineTolerance = 0.015f;
    //The colliders of neighboring blocks overlap by about this much, so there is never a gap between them.
    //Half of it has to be more than OutlineTolerance.
    const float Overlap = 0.06f;

    //The walls as triangles. depths has one value per vertex: 0 at the cave edge, up to 1 deep inside the rock.
    public readonly List<Vector3> vertices = new List<Vector3>();
    public readonly List<int> triangles = new List<int>();
    public readonly List<float> depths = new List<float>();
    //The edges between wall and floor, each one a closed loop.
    public readonly List<List<Vector2>> outlines = new List<List<Vector2>>();

    readonly RectInt tiles;
    //Includes one extra point on every side that always counts as floor. That closes the outlines at the edge of the block.
    readonly int columns;
    readonly int rows;
    readonly float[,] wallAmount;

    public CaveShape(CaveMap map, float roughness, int seed, RectInt tiles)
    {
        this.tiles = tiles;
        columns = tiles.width * PointsPerTile + 3;
        rows = tiles.height * PointsPerTile + 3;
        wallAmount = new float[columns, rows];
        MeasureWalls(map, roughness, seed);
        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                int nearX = Mathf.Clamp(x, 1, columns - 2);
                int nearY = Mathf.Clamp(y, 1, rows - 2);
                if (nearX != x || nearY != y)
                {
                    //The opposite of the point next to it, so the outline always goes exactly halfway between them.
                    wallAmount[x, y] = Mathf.Min(1 - wallAmount[nearX, nearY], 0.5f);
                }
            }
        }
        BuildMeshAndOutlines();
    }

    //The points only have a few different places inside a tile, so their weights are worked out once.
    static readonly float[] Weights = MakeWeights(-1, 4, Weight);
    static readonly float[] SquareWeights = MakeWeights(0, 2, SquareWeight);

    static float[] MakeWeights(int first, int count, System.Func<float, float> weight)
    {
        float[] weights = new float[PointsPerTile * count];
        for (int place = 0; place < PointsPerTile; place++)
        {
            for (int i = 0; i < count; i++)
            {
                weights[place * count + i] = weight((float)place / PointsPerTile - (first + i));
            }
        }
        return weights;
    }

    //How much wall there is around every point, from 0 to 1. Above 0.5 is inside a wall.
    void MeasureWalls(CaveMap map, float roughness, int seed)
    {
        //Copying the tiles first is a lot faster than asking the map for them again for every point.
        const int margin = 2;
        int tileColumns = tiles.width + margin * 2;
        int tileRows = tiles.height + margin * 2;
        bool[] isWall = new bool[tileColumns * tileRows];
        bool[] isBuilt = map.hasBuildings ? new bool[isWall.Length] : null;
        for (int x = 0; x < tileColumns; x++)
        {
            for (int y = 0; y < tileRows; y++)
            {
                isWall[x * tileRows + y] = map.IsWall(tiles.x - margin + x, tiles.y - margin + y);
                if (isBuilt != null)
                {
                    isBuilt[x * tileRows + y] = map.IsBuilt(tiles.x - margin + x, tiles.y - margin + y);
                }
            }
        }

        //Tiles are measured from their center, which is half a tile further.
        const int half = PointsPerTile / 2;
        for (int x = 1; x < columns - 1; x++)
        {
            //The first of the 4 columns of tiles around the point, and where in the tile it is.
            int firstX = (x - 1 + half) / PointsPerTile;
            int placeX = (x - 1 + half) % PointsPerTile * 4;
            for (int y = 1; y < rows - 1; y++)
            {
                int firstY = (y - 1 + half) / PointsPerTile;
                int placeY = (y - 1 + half) % PointsPerTile * 4;

                //Average the 4x4 tiles around the point, where closer tiles count for more.
                float amount = 0;
                float built = 0;
                int walls = 0;
                for (int i = 0; i < 4; i++)
                {
                    float weightX = Weights[placeX + i];
                    int first = (firstX + i) * tileRows + firstY;
                    for (int j = 0; j < 4; j++)
                    {
                        if (isWall[first + j])
                        {
                            amount += weightX * Weights[placeY + j];
                            walls++;
                        }
                        if (isBuilt != null && isBuilt[first + j])
                        {
                            built += weightX * Weights[placeY + j];
                        }
                    }
                }
                //Most points are completely in the open or deep in the rock.
                if (walls == 0 || walls == 16)
                {
                    wallAmount[x, y] = walls == 0 ? 0 : 1;
                    continue;
                }

                if (built > 0)
                {
                    //Halfway at the edge of what was built it already has completely straight edges.
                    built = Mathf.Clamp01(built * 2);
                    float square = 0;
                    for (int i = 0; i <= 1; i++)
                    {
                        for (int j = 0; j <= 1; j++)
                        {
                            if (isWall[(firstX + 1 + i) * tileRows + firstY + 1 + j])
                            {
                                square += SquareWeights[placeX / 2 + i] * SquareWeights[placeY / 2 + j];
                            }
                        }
                    }
                    amount = Mathf.Lerp(amount, square, built);
                }

                //Push the edge in and out a little so the rock looks uneven.
                if (amount > 0.01f && amount < 0.99f)
                {
                    Vector2 position = PointPosition(x, y);
                    amount += (CaveMap.SmoothNoise(position.x * 1.3f, position.y * 1.3f, seed) - 0.5f) * roughness * (1 - built * 0.8f);
                }
                wallAmount[x, y] = amount;
            }
        }
    }

    //1 on a tile and 0 next to it, with only a short slope in between. That keeps the shape of the tiles.
    static float SquareWeight(float distance)
    {
        return Mathf.Clamp01((0.75f - Mathf.Abs(distance)) * 2);
    }

    //A smooth bump that is highest at 0 and fades out at a distance of 2 (a cubic B-spline).
    static float Weight(float distance)
    {
        distance = Mathf.Abs(distance);
        if (distance < 1)
        {
            return (4 - 6 * distance * distance + 3 * distance * distance * distance) / 6;
        }
        if (distance < 2)
        {
            float left = 2 - distance;
            return left * left * left / 6;
        }
        return 0;
    }


    Vector2 PointPosition(int x, int y)
    {
        return new Vector2(tiles.x + PointOffset(x, columns), tiles.y + PointOffset(y, rows));
    }

    static float PointOffset(int index, int count)
    {
        if (index == 0)
        {
            return -Overlap;
        }
        if (index == count - 1)
        {
            return (float)(count - 3) / PointsPerTile + Overlap;
        }
        return (float)(index - 1) / PointsPerTile;
    }

    void BuildMeshAndOutlines()
    {
        //Neighboring squares share vertices. Each point has up to 3: itself, the edge to its right, and the edge above it.
        //0 means there is none yet, so the numbers in here are one higher.
        int[] vertexIndices = new int[columns * rows * 3];
        Dictionary<int, int> nextOnOutline = new Dictionary<int, int>();
        int[] cornerX = { 0, 0, 1, 1 };
        int[] cornerY = { 0, 1, 1, 0 };
        List<int> polygon = new List<int>();

        for (int x = 0; x < columns - 1; x++)
        {
            for (int y = 0; y < rows - 1; y++)
            {
                //Walk around the square and collect the part of it that is wall.
                polygon.Clear();
                int leftWallAt = -1;
                int firstEntry = -1;
                for (int i = 0; i < 4; i++)
                {
                    int ax = x + cornerX[i], ay = y + cornerY[i];
                    int bx = x + cornerX[(i + 1) % 4], by = y + cornerY[(i + 1) % 4];
                    bool aIsWall = wallAmount[ax, ay] > 0.5f;
                    bool bIsWall = wallAmount[bx, by] > 0.5f;
                    if (aIsWall)
                    {
                        polygon.Add(CornerVertex(ax, ay, vertexIndices));
                    }
                    if (aIsWall != bIsWall)
                    {
                        int edge = EdgeVertex(ax, ay, bx, by, vertexIndices);
                        polygon.Add(edge);
                        if (aIsWall)
                        {
                            leftWallAt = edge;
                        }
                        else if (leftWallAt >= 0)
                        {
                            nextOnOutline[leftWallAt] = edge;
                            leftWallAt = -1;
                        }
                        else
                        {
                            firstEntry = edge;
                        }
                    }
                }
                //We left the wall but only came back in at the edge we passed first.
                if (leftWallAt >= 0)
                {
                    nextOnOutline[leftWallAt] = firstEntry;
                }
                //The extra points are only there for the outlines.
                bool isExtra = x == 0 || y == 0 || x == columns - 2 || y == rows - 2;
                for (int i = 2; i < polygon.Count && !isExtra; i++)
                {
                    triangles.Add(polygon[0]);
                    triangles.Add(polygon[i - 1]);
                    triangles.Add(polygon[i]);
                }
            }
        }
        CollectOutlines(nextOnOutline);
    }

    int CornerVertex(int x, int y, int[] vertexIndices)
    {
        int key = (y * columns + x) * 3;
        if (vertexIndices[key] == 0)
        {
            vertexIndices[key] = AddVertex(PointPosition(x, y), (wallAmount[x, y] - 0.5f) * 2) + 1;
        }
        return vertexIndices[key] - 1;
    }

    int EdgeVertex(int ax, int ay, int bx, int by, int[] vertexIndices)
    {
        int key = (Mathf.Min(ay, by) * columns + Mathf.Min(ax, bx)) * 3 + (ay == by ? 1 : 2);
        if (vertexIndices[key] == 0)
        {
            float a = wallAmount[ax, ay];
            float b = wallAmount[bx, by];
            //Keep a tiny distance from the corners so no two vertices end up in the same place.
            float t = Mathf.Clamp((0.5f - a) / (b - a), 0.02f, 0.98f);
            vertexIndices[key] = AddVertex(PointPosition(ax, ay) * (1 - t) + PointPosition(bx, by) * t, 0) + 1;
        }
        return vertexIndices[key] - 1;
    }

    int AddVertex(Vector2 position, float depth)
    {
        vertices.Add(new Vector3(position.x, position.y, 0));
        depths.Add(Mathf.Clamp(depth, 0f, 1f));
        return vertices.Count - 1;
    }

    //Follows the edge pieces from one to the next until they loop around.
    void CollectOutlines(Dictionary<int, int> nextOnOutline)
    {
        HashSet<int> used = new HashSet<int>();
        foreach (int first in nextOnOutline.Keys)
        {
            if (used.Contains(first))
            {
                continue;
            }
            List<Vector2> loop = new List<Vector2>();
            int current = first;
            while (used.Add(current))
            {
                loop.Add(vertices[current]);
                current = nextOnOutline[current];
            }
            List<Vector2> simplified = Simplify(loop);
            if (simplified.Count >= 3)
            {
                outlines.Add(simplified);
            }
        }
    }

    //Removes points that are almost on a straight line between the points around them.
    static List<Vector2> Simplify(List<Vector2> loop)
    {
        List<Vector2> result = new List<Vector2> { loop[0] };
        int lastKept = 0;
        for (int i = 2; i <= loop.Count; i++)
        {
            Vector2 from = loop[lastKept];
            Vector2 to = loop[i % loop.Count];
            Vector2 line = to - from;
            bool isStraight = line.sqrMagnitude > 0.0001f && line.sqrMagnitude < 4f;
            for (int j = lastKept + 1; j < i && isStraight; j++)
            {
                Vector2 offset = loop[j] - from;
                float distance = Mathf.Abs(line.x * offset.y - line.y * offset.x) / line.magnitude;
                isStraight = distance < OutlineTolerance;
            }
            if (!isStraight)
            {
                lastKept = i - 1;
                result.Add(loop[lastKept]);
            }
        }
        return result;
    }
}
