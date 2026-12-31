using System.Collections.Generic;
using UnityEngine;

//Works out which tiles of one chunk are wall. Positions in here are relative to the chunk's corner.
//
//The robot nearly fills one tile, so everything is based on 2x2 "spots": a spot is open if all 4 of its tiles are floor.
//Moving between touching open spots always leaves enough room.
//
//Two rules make sure that the player can get from every chunk to all others, without looking at any other chunk:
//1. The openings in the edge between two chunks only depend on the seed, so both sides always agree on them.
//   There is at least one in every edge, and they stay the same when a chunk changes.
//2. Inside a chunk everything is connected, including all its openings.
public class CaveChunkBuilder
{
    const int Size = CaveChunk.Size;
    //Average distance between the tunnels in tight areas. Tunnels are 2 wide, so this leaves walls about 4 thick.
    const int TunnelSpacing = 6;
    //How often tight tunnels take a random step, from 0 (direct) to 1.
    const float TunnelWander = 0.08f;
    //Caves with fewer open spots than this get filled in instead of connected.
    const int SmallestCave = 12;
    //There are no openings this close to the corners of a chunk, because 4 chunks would have to agree there.
    const int CornerSize = 2;
    const float SecondOpeningChance = 0.4f;
    //Average distance between the straight tunnels in mines.
    const int MineSpacing = 9;
    const float MineRooms = 0.45f;
    const float MineLoops = 0.35f;
    //Every house has a square of this many tiles for itself and the street around it.
    const int LotSize = 12;
    const float EmptyLots = 0.12f;
    //The free space around the start, in spots to each side.
    const int StartRoom = 2;

    static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    public readonly bool[,] isWall = new bool[Size, Size];
    //Where the walls have straight edges instead of natural ones.
    public readonly bool[,] isBuilt = new bool[Size, Size];
    public readonly List<CaveHouse> houses = new List<CaveHouse>();
    public bool hasBuildings;

    readonly CaveLayout layout;
    readonly Vector2Int chunk;
    readonly int version;
    readonly System.Random random;
    readonly CaveType[,] types = new CaveType[Size, Size];
    readonly bool hasStart;

    public CaveChunkBuilder(CaveLayout layout, Vector2Int chunk, int version)
    {
        this.layout = layout;
        this.chunk = chunk;
        this.version = version;
        hasStart = chunk == Vector2Int.zero;
        random = new System.Random(unchecked(layout.seed + chunk.x * 73856093 ^ chunk.y * 19349663 ^ version * 83492791));
    }

    //Has to be done completely before anything else is used. The steps can be spread over several frames.
    public IEnumerable<object> Build()
    {
        if (layout.tutorial != null)
        {
            layout.tutorial.Build(chunk, isWall);
            FillNarrowGaps();
            yield break;
        }
        foreach (object step in MakeRoughCave())
        {
            yield return step;
        }
        if (layout.arena != null && layout.arena.chunk == chunk)
        {
            layout.arena.Build(isWall, CaveMap.RandomAt(chunk.x, chunk.y, layout.seed + 60) * 2 * Mathf.PI);
            FillNarrowGaps();
            yield break;
        }
        DigTightTunnels();
        DigMine();
        BuildHouses();
        yield return null;
        if (hasStart)
        {
            ClearStartRoom();
        }
        FillNarrowGaps();
        foreach (object step in ConnectCaves())
        {
            yield return step;
        }
        FillNarrowGaps();
        RemoveSpecks();
        AddRubble();
        FinishHouses();
    }

    //--- Open and rubble areas (cellular automata), and the openings to the other chunks ---

    //This also needs the tiles just outside the chunk. Every step looks one tile further, so the result at the edge
    //depends on tiles up to "steps" away. All of those use version 0, on both sides, and so never change.
    IEnumerable<object> MakeRoughCave()
    {
        int steps = layout.settings.smoothingSteps;
        int margin = steps + 2;
        int size = Size + margin * 2;
        Vector2Int corner = chunk * Size - Vector2Int.one * margin;
        bool[,] rough = new bool[size, size];
        //Parts that aren't made out of noise. Mines and tight tunnels are dug out of solid rock, towns start completely open.
        bool[,] isFixed = new bool[size, size];
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                CaveType type = layout.TypeAt(corner.x + x, corner.y + y);
                isFixed[x, y] = type == CaveType.Tight || type == CaveType.Mine || type == CaveType.Town;
                int localX = x - margin;
                int localY = y - margin;
                bool isInside = localX > steps && localY > steps && localX < Size - 1 - steps && localY < Size - 1 - steps;
                int noiseSeed = layout.seed + 100 + (isInside ? version * 7919 : 0);
                float wallAmount = type == CaveType.Open ? layout.settings.openWallAmount : layout.settings.rubbleWallAmount;
                rough[x, y] = isFixed[x, y] ? type != CaveType.Town : CaveMap.RandomAt(corner.x + x, corner.y + y, noiseSeed) < wallAmount;
                if (localX >= 0 && localY >= 0 && localX < Size && localY < Size)
                {
                    types[localX, localY] = type;
                }
            }
            if (x % 8 == 7)
            {
                yield return null;
            }
        }
        for (int i = 0; i < steps; i++)
        {
            rough = Smooth(rough, isFixed);
        }
        yield return null;

        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                bool isEdge = x == 0 || y == 0 || x == Size - 1 || y == Size - 1;
                isWall[x, y] = isEdge || rough[x + margin, y + margin];
            }
        }
        MakeOpenings(new Vector3Int(chunk.x, chunk.y, 0), i => !rough[margin, margin + i] && !rough[margin - 1, margin + i],
            (i, depth) => isWall[depth, i] = false);
        MakeOpenings(new Vector3Int(chunk.x + 1, chunk.y, 0), i => !rough[margin + Size - 1, margin + i] && !rough[margin + Size, margin + i],
            (i, depth) => isWall[Size - 1 - depth, i] = false);
        MakeOpenings(new Vector3Int(chunk.x, chunk.y, 1), i => !rough[margin + i, margin] && !rough[margin + i, margin - 1],
            (i, depth) => isWall[i, depth] = false);
        MakeOpenings(new Vector3Int(chunk.x, chunk.y + 1, 1), i => !rough[margin + i, margin + Size - 1] && !rough[margin + i, margin + Size],
            (i, depth) => isWall[i, Size - 1 - depth] = false);
    }

    //Every tile copies what most of its neighbors are, which turns the noise into caves.
    static bool[,] Smooth(bool[,] before, bool[,] isFixed)
    {
        int size = before.GetLength(0);
        bool[,] after = (bool[,])before.Clone();
        for (int x = 1; x < size - 1; x++)
        {
            for (int y = 1; y < size - 1; y++)
            {
                if (isFixed[x, y])
                {
                    continue;
                }
                int walls = 0;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if ((dx != 0 || dy != 0) && before[x + dx, y + dy])
                        {
                            walls++;
                        }
                    }
                }
                if (walls != 4)
                {
                    after[x, y] = walls > 4;
                }
            }
        }
        return after;
    }

    //edge is the chunk to the right of it or above it, and whether it's a vertical (0) or horizontal (1) edge.
    //So the chunks on both sides use the same one.
    void MakeOpenings(Vector3Int edge, System.Func<int, bool> isOpenOnBothSides, System.Action<int, int> clear)
    {
        bool[] isOpen = new bool[Size];
        for (int i = CornerSize; i < Size - CornerSize; i++)
        {
            isOpen[i] = isOpenOnBothSides(i);
        }
        //Openings of one tile are too narrow.
        for (int i = 1; i < Size - 1; i++)
        {
            isOpen[i] = isOpen[i] && (isOpen[i - 1] || isOpen[i + 1]);
        }

        int edgeSeed = layout.seed + 200 + edge.z * 10;
        int count = CaveMap.RandomAt(edge.x, edge.y, edgeSeed) < SecondOpeningChance ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            float place = CaveMap.RandomAt(edge.x, edge.y, edgeSeed + 1 + i);
            int first = Mathf.RoundToInt(Mathf.Lerp(CornerSize + 1, Size - CornerSize - 3, place));
            isOpen[first] = true;
            isOpen[first + 1] = true;
        }

        //Two tiles deep, so every opening is also an open spot inside this chunk.
        for (int i = 0; i < Size; i++)
        {
            if (isOpen[i])
            {
                clear(i, 0);
                clear(i, 1);
            }
        }
    }

    //--- Tight areas ---

    //Digs a small maze: keep walking to a random undug neighbor, and go back when there are none left.
    void DigTightTunnels()
    {
        //The points the tunnels run between, on a loose grid. Moving them around a bit makes the tunnels less regular.
        Dictionary<Vector2Int, Vector2Int> points = new Dictionary<Vector2Int, Vector2Int>();
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int x = 2; x < Size - 4; x += TunnelSpacing)
        {
            for (int y = 2; y < Size - 4; y += TunnelSpacing)
            {
                Vector2Int point = new Vector2Int(x + random.Next(3), y + random.Next(3));
                if (types[point.x, point.y] == CaveType.Tight)
                {
                    Vector2Int cell = new Vector2Int(x / TunnelSpacing, y / TunnelSpacing);
                    points[cell] = point;
                    cells.Add(cell);
                }
            }
        }
        DigMaze(points, cells, TunnelWander, layout.settings.tunnelLoops);
    }

    //Connects the points with tunnels.
    void DigMaze(Dictionary<Vector2Int, Vector2Int> points, List<Vector2Int> cells, float wander, float loops)
    {
        HashSet<Vector2Int> dug = new HashSet<Vector2Int>();
        foreach (Vector2Int firstCell in cells)
        {
            if (!dug.Add(firstCell))
            {
                continue;
            }
            Stack<Vector2Int> path = new Stack<Vector2Int>();
            path.Push(firstCell);
            while (path.Count > 0)
            {
                Vector2Int cell = path.Peek();
                List<Vector2Int> undug = new List<Vector2Int>();
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbor = cell + direction;
                    if (points.ContainsKey(neighbor) && !dug.Contains(neighbor))
                    {
                        undug.Add(neighbor);
                    }
                }
                if (undug.Count == 0)
                {
                    path.Pop();
                    continue;
                }
                Vector2Int next = undug[random.Next(undug.Count)];
                Dig(points[cell], points[next], wander);
                dug.Add(next);
                path.Push(next);
            }
        }

        foreach (Vector2Int cell in cells)
        {
            Vector2Int neighbor = cell + Directions[random.Next(2)];
            if (points.ContainsKey(neighbor) && random.NextDouble() < loops)
            {
                Dig(points[cell], points[neighbor], wander);
            }
        }
    }

    //--- Mines ---

    //Like the tight tunnels, but the points are exactly in line, so the tunnels are straight. Some points get a square room.
    void DigMine()
    {
        Dictionary<Vector2Int, Vector2Int> points = new Dictionary<Vector2Int, Vector2Int>();
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int x = 3; x < Size - 4; x += MineSpacing)
        {
            for (int y = 3; y < Size - 4; y += MineSpacing)
            {
                if (types[x, y] == CaveType.Mine)
                {
                    Vector2Int cell = new Vector2Int(x / MineSpacing, y / MineSpacing);
                    points[cell] = new Vector2Int(x, y);
                    cells.Add(cell);
                }
            }
        }
        foreach (Vector2Int cell in cells)
        {
            if (random.NextDouble() < MineRooms)
            {
                Vector2Int point = points[cell];
                int width = random.Next(1, 3);
                int height = random.Next(1, 3);
                for (int x = point.x - width; x <= point.x + width; x++)
                {
                    for (int y = point.y - height; y <= point.y + height; y++)
                    {
                        ClearSpot(new Vector2Int(x, y));
                    }
                }
            }
        }
        DigMaze(points, cells, 0, MineLoops);

        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                if (types[x, y] == CaveType.Mine)
                {
                    isBuilt[x, y] = true;
                    hasBuildings = true;
                }
            }
        }
    }

    //--- The buried town ---

    void BuildHouses()
    {
        for (int x = 0; x < Size; x += LotSize)
        {
            for (int y = 0; y < Size; y += LotSize)
            {
                bool isEmpty = random.NextDouble() < EmptyLots;
                int width = random.Next(7, 9);
                int height = random.Next(7, 9);
                RectInt house = new RectInt(x + 2 + random.Next(9 - width), y + 2 + random.Next(9 - height), width, height);
                if (!isEmpty && IsInTown(house))
                {
                    BuildHouse(house);
                }
            }
        }
    }

    //With one tile of street around it.
    bool IsInTown(RectInt house)
    {
        for (int x = house.xMin - 1; x <= house.xMax; x++)
        {
            for (int y = house.yMin - 1; y <= house.yMax; y++)
            {
                if (types[x, y] != CaveType.Town)
                {
                    return false;
                }
            }
        }
        return true;
    }

    void BuildHouse(RectInt house)
    {
        //Some houses are L-shaped, others have a wall between two rooms.
        double kind = random.NextDouble();
        RectInt missing = new RectInt();
        if (kind < 0.35)
        {
            missing = new RectInt(random.Next(2) == 0 ? house.xMin : house.xMax - 3, random.Next(2) == 0 ? house.yMin : house.yMax - 3, 3, 3);
        }
        bool IsPart(int x, int y) => house.Contains(new Vector2Int(x, y)) && !missing.Contains(new Vector2Int(x, y));
        bool IsRoom(int x, int y)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (!IsPart(x + dx, y + dy))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        for (int x = house.xMin - 1; x <= house.xMax; x++)
        {
            for (int y = house.yMin - 1; y <= house.yMax; y++)
            {
                isWall[x, y] = IsPart(x, y) && !IsRoom(x, y);
                isBuilt[x, y] = true;
            }
        }
        hasBuildings = true;
        if (kind > 0.6 && house.width == 8)
        {
            //One room is 2 wide, the other one 3. The way through is at the top or at the bottom.
            int wallX = house.xMin + 3 + random.Next(2);
            int gap = random.Next(2) == 0 ? house.yMin + 1 : house.yMax - 3;
            for (int y = house.yMin + 1; y < house.yMax - 1; y++)
            {
                isWall[wallX, y] = y != gap && y != gap + 1;
            }
        }

        CaveHouse result = new CaveHouse();
        AddDoor(result, house, house.yMin, 1);
        if (random.NextDouble() < 0.5 || result.doors.Count == 0)
        {
            AddDoor(result, house, house.yMax - 1, -1);
        }
        for (int x = house.xMin + 1; x < house.xMax - 1; x++)
        {
            bool isFree = isWall[x, house.yMin] && !isWall[x, house.yMin + 1] && !result.windows.Contains(new Vector2Int(x - 1, house.yMin));
            if (isFree && random.NextDouble() < 0.6)
            {
                result.windows.Add(new Vector2Int(x, house.yMin));
            }
        }
        for (int x = house.xMin + 1; x < house.xMax - 2; x++)
        {
            for (int y = house.yMin + 1; y < house.yMax - 2; y++)
            {
                result.spots.Add(new Vector2Int(x, y));
            }
        }
        houses.Add(result);
    }

    //In a horizontal wall, where there is a room on the inside and a street on the outside.
    void AddDoor(CaveHouse house, RectInt outline, int y, int inward)
    {
        List<int> options = new List<int>();
        for (int x = outline.xMin + 1; x < outline.xMax - 2; x++)
        {
            if (isWall[x, y] && isWall[x + 1, y] && !isWall[x, y + inward] && !isWall[x + 1, y + inward]
                && !isWall[x, y - inward] && !isWall[x + 1, y - inward])
            {
                options.Add(x);
            }
        }
        if (options.Count > 0)
        {
            int x = options[random.Next(options.Count)];
            isWall[x, y] = false;
            isWall[x + 1, y] = false;
            house.doors.Add(new Vector2Int(x, y));
        }
    }

    //Connecting the caves can have changed the houses a bit.
    void FinishHouses()
    {
        foreach (CaveHouse house in houses)
        {
            house.doors.RemoveAll(door => !isWall[door.x - 1, door.y] || !isWall[door.x + 2, door.y]);
            house.windows.RemoveAll(window => !isWall[window.x, window.y]);
            house.spots.RemoveAll(spot => !IsOpenSpot(spot.x, spot.y));
        }
    }

    //Digs a 2 wide tunnel. A higher wander (0 to 1) makes it take more detours. Never digs through the edge of the chunk.
    void Dig(Vector2Int from, Vector2Int to, float wander)
    {
        Vector2Int position = from;
        ClearSpot(position);
        while (position != to)
        {
            Vector2Int step;
            Vector2Int difference = to - position;
            if (random.NextDouble() < wander)
            {
                step = Directions[random.Next(4)];
            }
            else
            {
                bool moveSideways = random.Next(Mathf.Abs(difference.x) + Mathf.Abs(difference.y)) < Mathf.Abs(difference.x);
                step = moveSideways
                    ? new Vector2Int(System.Math.Sign(difference.x), 0)
                    : new Vector2Int(0, System.Math.Sign(difference.y));
            }
            Vector2Int next = position + step;
            //Openings are part of the edge, so tunnels do start and end there. In between they stay inside.
            if (next == to || (next.x >= 1 && next.y >= 1 && next.x <= Size - 3 && next.y <= Size - 3))
            {
                position = next;
            }
            else
            {
                //Along the edge isn't possible, so go inward first.
                Vector2Int inward = new Vector2Int(Mathf.Clamp(position.x, 1, Size - 3), Mathf.Clamp(position.y, 1, Size - 3));
                if (inward == position)
                {
                    position = StepTowards(position, to);
                }
                else
                {
                    position = inward;
                }
            }
            if (IsInside(position))
            {
                ClearSpot(position);
            }
        }
    }

    //One step that stays inside the edge, or onto the target itself.
    static Vector2Int StepTowards(Vector2Int position, Vector2Int to)
    {
        Vector2Int goal = new Vector2Int(Mathf.Clamp(to.x, 1, Size - 3), Mathf.Clamp(to.y, 1, Size - 3));
        if (position == goal)
        {
            //Only the last step into the opening is left. It's already open.
            return to;
        }
        return position.x != goal.x
            ? position + new Vector2Int(System.Math.Sign(goal.x - position.x), 0)
            : position + new Vector2Int(0, System.Math.Sign(goal.y - position.y));
    }

    static bool IsInside(Vector2Int spot)
    {
        return spot.x >= 1 && spot.y >= 1 && spot.x <= Size - 3 && spot.y <= Size - 3;
    }

    void ClearSpot(Vector2Int spot)
    {
        isWall[spot.x, spot.y] = false;
        isWall[spot.x + 1, spot.y] = false;
        isWall[spot.x, spot.y + 1] = false;
        isWall[spot.x + 1, spot.y + 1] = false;
    }

    //--- Making sure everything can be reached ---

    void ClearStartRoom()
    {
        for (int x = -StartRoom; x <= StartRoom; x++)
        {
            for (int y = -StartRoom; y <= StartRoom; y++)
            {
                ClearSpot(CaveLayout.Start + new Vector2Int(x, y));
            }
        }
    }

    public bool IsOpenSpot(int x, int y)
    {
        return x >= 0 && y >= 0 && x + 1 < Size && y + 1 < Size
            && !isWall[x, y] && !isWall[x + 1, y] && !isWall[x, y + 1] && !isWall[x + 1, y + 1];
    }

    List<Vector2Int> GetOpenSpots()
    {
        List<Vector2Int> spots = new List<Vector2Int>();
        for (int x = 0; x < Size - 1; x++)
        {
            for (int y = 0; y < Size - 1; y++)
            {
                if (IsOpenSpot(x, y))
                {
                    spots.Add(new Vector2Int(x, y));
                }
            }
        }
        return spots;
    }

    List<List<Vector2Int>> FindCaves()
    {
        List<List<Vector2Int>> caves = new List<List<Vector2Int>>();
        bool[,] visited = new bool[Size, Size];
        foreach (Vector2Int first in GetOpenSpots())
        {
            if (visited[first.x, first.y])
            {
                continue;
            }
            List<Vector2Int> cave = new List<Vector2Int> { first };
            visited[first.x, first.y] = true;
            //The list grows while we go through it, until there are no new neighbors left to add.
            for (int i = 0; i < cave.Count; i++)
            {
                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = cave[i] + direction;
                    if (IsOpenSpot(next.x, next.y) && !visited[next.x, next.y])
                    {
                        visited[next.x, next.y] = true;
                        cave.Add(next);
                    }
                }
            }
            caves.Add(cave);
        }
        return caves;
    }

    //Fills in floor that isn't part of any open spot, because the player couldn't fit there.
    void FillNarrowGaps()
    {
        KeepOnly(GetOpenSpots());
    }

    void KeepOnly(List<Vector2Int> spots)
    {
        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                isWall[x, y] = true;
            }
        }
        spots.ForEach(ClearSpot);
    }

    static bool IsOpening(Vector2Int spot)
    {
        return spot.x == 0 || spot.y == 0 || spot.x == Size - 2 || spot.y == Size - 2;
    }

    IEnumerable<object> ConnectCaves()
    {
        //Fill in the tiny caves, but never an opening or the start.
        List<Vector2Int> spotsToKeep = new List<Vector2Int>();
        foreach (List<Vector2Int> cave in FindCaves())
        {
            if (cave.Count >= SmallestCave || cave.Exists(IsOpening) || (hasStart && cave.Contains(CaveLayout.Start)))
            {
                spotsToKeep.AddRange(cave);
            }
        }
        KeepOnly(spotsToKeep);

        //A couple of extra ways out of the tight parts, so they aren't always dead ends.
        List<Vector2Int> inside = spotsToKeep.FindAll(spot => types[spot.x, spot.y] == CaveType.Tight);
        List<Vector2Int> outside = spotsToKeep.FindAll(spot => types[spot.x, spot.y] != CaveType.Tight);
        for (int i = 0; i < 2 && inside.Count > 0 && outside.Count > 0; i++)
        {
            DigBetweenClosest(new List<Vector2Int> { inside[random.Next(inside.Count)] }, outside);
        }
        yield return null;

        //Keep joining the biggest cave to its closest neighbor until there is only one cave left.
        List<List<Vector2Int>> caves = FindCaves();
        while (caves.Count > 1)
        {
            caves.Sort((a, b) => b.Count.CompareTo(a.Count));
            List<Vector2Int> others = new List<Vector2Int>();
            for (int i = 1; i < caves.Count; i++)
            {
                others.AddRange(caves[i]);
            }
            DigBetweenClosest(caves[0], others);
            caves = FindCaves();
            yield return null;
        }
    }

    void DigBetweenClosest(List<Vector2Int> fromSpots, List<Vector2Int> toSpots)
    {
        Vector2Int bestFrom = fromSpots[0];
        Vector2Int bestTo = toSpots[0];
        int bestDistance = int.MaxValue;
        foreach (Vector2Int from in fromSpots)
        {
            foreach (Vector2Int to in toSpots)
            {
                int distance = (to - from).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestFrom = from;
                    bestTo = to;
                }
            }
        }
        Dig(bestFrom, bestTo, 0.3f);
    }

    //Removes single wall tiles, because rounding shrinks them to barely visible specks.
    void RemoveSpecks()
    {
        for (int x = 1; x < Size - 1; x++)
        {
            for (int y = 1; y < Size - 1; y++)
            {
                if (isWall[x, y] && !isWall[x + 1, y] && !isWall[x - 1, y] && !isWall[x, y + 1] && !isWall[x, y - 1])
                {
                    isWall[x, y] = false;
                }
            }
        }
    }

    //--- Rubble ---

    void AddRubble()
    {
        //Try the tiles in a random order.
        List<Vector2Int> tiles = new List<Vector2Int>();
        for (int x = 0; x < Size; x++)
        {
            for (int y = 0; y < Size; y++)
            {
                if (types[x, y] == CaveType.Rubble)
                {
                    tiles.Add(new Vector2Int(x, y));
                }
            }
        }
        for (int i = tiles.Count - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (tiles[i], tiles[other]) = (tiles[other], tiles[i]);
        }

        foreach (Vector2Int tile in tiles)
        {
            int rubbleWidth = random.Next(1, 3);
            //A single tile disappears when the walls are rounded, so 1 wide boulders are always 2 tall.
            int rubbleHeight = rubbleWidth == 1 ? 2 : random.Next(1, 3);
            if (HasRoomForRubble(tile, rubbleWidth, rubbleHeight) && random.NextDouble() < layout.settings.rubbleAmount)
            {
                for (int x = 0; x < rubbleWidth; x++)
                {
                    for (int y = 0; y < rubbleHeight; y++)
                    {
                        isWall[tile.x + x, tile.y + y] = true;
                    }
                }
            }
        }
    }

    //There has to be 2 tiles of floor all around a boulder, so the player can always walk around it.
    bool HasRoomForRubble(Vector2Int tile, int rubbleWidth, int rubbleHeight)
    {
        for (int x = tile.x - 2; x < tile.x + rubbleWidth + 2; x++)
        {
            for (int y = tile.y - 2; y < tile.y + rubbleHeight + 2; y++)
            {
                bool isInStartRoom = hasStart && Mathf.Abs(x - CaveLayout.Start.x) <= StartRoom + 1 && Mathf.Abs(y - CaveLayout.Start.y) <= StartRoom + 1;
                if (x < 0 || y < 0 || x >= Size || y >= Size || isWall[x, y] || isInStartRoom)
                {
                    return false;
                }
            }
        }
        return true;
    }

    //--- Good places for things ---

    //Spots where every way onward leads back, like the end of a tunnel or the far corner of a cave.
    public List<Vector2Int> FindDeadEnds()
    {
        //Count the steps from an opening to every open spot.
        List<Vector2Int> reached = new List<Vector2Int> { GetOpenSpots().Find(IsOpening) };
        Dictionary<Vector2Int, int> steps = new Dictionary<Vector2Int, int> { [reached[0]] = 0 };
        for (int i = 0; i < reached.Count; i++)
        {
            foreach (Vector2Int direction in Directions)
            {
                Vector2Int next = reached[i] + direction;
                if (IsOpenSpot(next.x, next.y) && !steps.ContainsKey(next))
                {
                    steps[next] = steps[reached[i]] + 1;
                    reached.Add(next);
                }
            }
        }

        return reached.FindAll(spot =>
        {
            //The openings lead to another chunk, so those aren't dead ends.
            if (IsOpening(spot))
            {
                return false;
            }
            for (int x = -2; x <= 2; x++)
            {
                for (int y = -2; y <= 2; y++)
                {
                    if (steps.TryGetValue(spot + new Vector2Int(x, y), out int nearby) && nearby > steps[spot])
                    {
                        return false;
                    }
                }
            }
            return true;
        });
    }

    //Narrow places. Leaves out the ones close to the edge, because what's behind it isn't known here.
    public List<Vector2Int> FindTunnels(int openness)
    {
        return GetOpenSpots().FindAll(spot =>
        {
            if (spot.x < 3 || spot.y < 3 || spot.x > Size - 5 || spot.y > Size - 5)
            {
                return false;
            }
            int openSpots = 0;
            for (int x = -3; x <= 3; x++)
            {
                for (int y = -3; y <= 3; y++)
                {
                    if (IsOpenSpot(spot.x + x, spot.y + y))
                    {
                        openSpots++;
                    }
                }
            }
            return openSpots <= openness;
        });
    }
}
