using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 轻量网格 A* 寻路：只覆盖栏杆内的房间/缘侧，自动把家具和墙体标成障碍。
/// 用于点击移动和动作触发点的“先走过去再表演”。
/// </summary>
public static class NavGrid
{
    private const float MinX = -2.1384f;
    private const float MaxX = 2.106f;
    private const float MinZ = -2.1384f;
    private const float MaxZ = 2.106f;
    private const float CellSize = 0.15f;
    private const float Clearance = 0.302f;

    private static bool[,] blocked;
    private static int cols;
    private static int rows;
    private static bool built;
    private static Collider[] overlapBuffer = new Collider[24];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        built = false;
        blocked = null;
    }

    public static bool IsReady => built;

    private static void EnsureBuilt()
    {
        if (built)
        {
            return;
        }

        cols = Mathf.CeilToInt((MaxX - MinX) / CellSize) + 1;
        rows = Mathf.CeilToInt((MaxZ - MinZ) / CellSize) + 1;
        blocked = new bool[cols, rows];

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                Vector3 world = CellToWorld(c, r);
                world.y = 0.486f;
                int count = Physics.OverlapSphereNonAlloc(world, Clearance, overlapBuffer,
                    ~0, QueryTriggerInteraction.Ignore);

                bool isBlocked = false;
                for (int i = 0; i < count; i++)
                {
                    Collider col = overlapBuffer[i];
                    if (IsObstacle(col))
                    {
                        isBlocked = true;
                        break;
                    }
                }

                blocked[c, r] = isBlocked;
            }
        }

        built = true;
    }

    private static bool IsObstacle(Collider col)
    {
        if (col == null || col.isTrigger)
        {
            return false;
        }

        string name = col.name;
        if (name.StartsWith("PlayBound") || name.StartsWith("CloudEdge")
            || name == "IslandWalkSurface" || name == "Island")
        {
            return false;
        }

        Transform root = col.transform.root;
        if (root != null && (root.name == "Player" || root.CompareTag("Player")))
        {
            return false;
        }

        if (col.GetComponent<CharacterController>() != null)
        {
            return false;
        }

        return true;
    }

    private static Vector3 CellToWorld(int c, int r)
    {
        return new Vector3(MinX + c * CellSize, 0f, MinZ + r * CellSize);
    }

    private static Vector2Int WorldToCell(Vector3 world)
    {
        int c = Mathf.RoundToInt((world.x - MinX) / CellSize);
        int r = Mathf.RoundToInt((world.z - MinZ) / CellSize);
        return new Vector2Int(Mathf.Clamp(c, 0, cols - 1), Mathf.Clamp(r, 0, rows - 1));
    }

    private static bool Inside(int c, int r)
    {
        return c >= 0 && c < cols && r >= 0 && r < rows;
    }

    private static Vector2Int NearestFree(Vector2Int origin)
    {
        if (Inside(origin.x, origin.y) && !blocked[origin.x, origin.y])
        {
            return origin;
        }

        for (int radius = 1; radius < 16; radius++)
        {
            for (int dc = -radius; dc <= radius; dc++)
            {
                for (int dr = -radius; dr <= radius; dr++)
                {
                    if (Mathf.Abs(dc) != radius && Mathf.Abs(dr) != radius)
                    {
                        continue;
                    }

                    int c = origin.x + dc;
                    int r = origin.y + dr;
                    if (Inside(c, r) && !blocked[c, r])
                    {
                        return new Vector2Int(c, r);
                    }
                }
            }
        }

        return origin;
    }

    /// <summary>返回一条从 from 到 to 的折线路径（已拉直）；失败返回 false。</summary>
    public static bool FindPath(Vector3 from, Vector3 to, List<Vector3> result)
    {
        EnsureBuilt();
        result.Clear();

        Vector2Int start = NearestFree(WorldToCell(from));
        Vector2Int goal = NearestFree(WorldToCell(to));

        if (!Inside(start.x, start.y) || !Inside(goal.x, goal.y))
        {
            return false;
        }

        int total = cols * rows;
        int[] parent = new int[total];
        float[] gScore = new float[total];
        bool[] closed = new bool[total];
        bool[] inOpen = new bool[total];

        for (int i = 0; i < total; i++)
        {
            parent[i] = -1;
            gScore[i] = float.MaxValue;
        }

        int startIndex = start.y * cols + start.x;
        int goalIndex = goal.y * cols + goal.x;
        gScore[startIndex] = 0f;
        inOpen[startIndex] = true;

        List<int> open = new List<int> { startIndex };

        while (open.Count > 0)
        {
            int bestPos = 0;
            float bestF = float.MaxValue;

            for (int i = 0; i < open.Count; i++)
            {
                int idx = open[i];
                int c = idx % cols;
                int r = idx / cols;
                float h = Octile(c, r, goal.x, goal.y);
                float f = gScore[idx] + h;
                if (f < bestF)
                {
                    bestF = f;
                    bestPos = i;
                }
            }

            int current = open[bestPos];
            open.RemoveAt(bestPos);
            inOpen[current] = false;

            if (current == goalIndex)
            {
                BuildPath(startIndex, goalIndex, parent, from, to, result);
                return true;
            }

            closed[current] = true;
            int cc = current % cols;
            int cr = current / cols;

            for (int dc = -1; dc <= 1; dc++)
            {
                for (int dr = -1; dr <= 1; dr++)
                {
                    if (dc == 0 && dr == 0)
                    {
                        continue;
                    }

                    int nc = cc + dc;
                    int nr = cr + dr;
                    if (!Inside(nc, nr) || blocked[nc, nr])
                    {
                        continue;
                    }

                    // 不允许斜穿墙角。
                    if (dc != 0 && dr != 0 && (blocked[cc + dc, cr] || blocked[cc, cr + dr]))
                    {
                        continue;
                    }

                    int ni = nr * cols + nc;
                    if (closed[ni])
                    {
                        continue;
                    }

                    float step = dc != 0 && dr != 0 ? 1.4142f : 1f;
                    float tentative = gScore[current] + step;
                    if (tentative < gScore[ni])
                    {
                        gScore[ni] = tentative;
                        parent[ni] = current;

                        if (!inOpen[ni])
                        {
                            open.Add(ni);
                            inOpen[ni] = true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private static void BuildPath(int startIndex, int goalIndex, int[] parent,
                                  Vector3 from, Vector3 to, List<Vector3> result)
    {
        List<Vector2Int> cells = new List<Vector2Int>();
        int current = goalIndex;

        while (current != -1)
        {
            cells.Add(new Vector2Int(current % cols, current / cols));
            if (current == startIndex)
            {
                break;
            }

            current = parent[current];
        }

        cells.Reverse();

        if (cells.Count == 0)
        {
            return;
        }

        // 拉直路径：能直走就不绕格子。
        int index = 0;
        while (index < cells.Count - 1)
        {
            int farthest = cells.Count - 1;
            while (farthest > index + 1 && !LineClear(cells[index], cells[farthest]))
            {
                farthest--;
            }

            Vector3 point = CellToWorld(cells[farthest].x, cells[farthest].y);
            point.y = 0f;
            result.Add(point);
            index = farthest;
        }

        if (result.Count > 0)
        {
            // 终点用实际坐标，避免格子中心造成偏移。
            Vector3 last = result[result.Count - 1];
            bool goalFree = !blocked[WorldToCell(to).x, WorldToCell(to).y];
            float flatDistance = Vector3.Distance(new Vector3(last.x, 0f, last.z),
                new Vector3(to.x, 0f, to.z));
            if (goalFree || flatDistance < 0.486f)
            {
                result[result.Count - 1] = new Vector3(to.x, 0f, to.z);
            }
        }
    }

    private static bool LineClear(Vector2Int a, Vector2Int b)
    {
        int x0 = a.x;
        int y0 = a.y;
        int x1 = b.x;
        int y1 = b.y;

        int dx = Mathf.Abs(x1 - x0);
        int dy = Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;

        while (true)
        {
            if (!Inside(x0, y0) || blocked[x0, y0])
            {
                return false;
            }

            if (x0 == x1 && y0 == y1)
            {
                return true;
            }

            int e2 = err * 2;
            if (e2 > -dy)
            {
                err -= dy;
                x0 += sx;
            }
            if (e2 < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    private static float Octile(int x0, int y0, int x1, int y1)
    {
        int dx = Mathf.Abs(x1 - x0);
        int dy = Mathf.Abs(y1 - y0);
        return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
    }
}
