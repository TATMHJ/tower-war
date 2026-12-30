using System.Collections.Generic;
using UnityEngine;

// A* 网格寻路(纯算法,不关心规则细节)
// 规则由调用方传入 isWalkable 函数决定
public static class Astar
{
    public class Node
    {
        public int x, y;
        public int G;           // 从起点到当前格的步数
        public int H;           // 启发:到终点的曼哈顿距离
        public int F => G + H;  // 总估值
        public Node parent;     // 回溯路径用
    }

    // 查找从 (startX,startY) 到 (endX,endY) 的路径
    // isWalkable: 传入判断某格是否可走的函数(坐标版,已处理越界/null)
    public static List<Vector2Int> FindPath(GridMap grid, int startX, int startY, int endX, int endY, System.Func<int, int, bool> isWalkable)
    {
        if (grid == null) return null;
        if (!grid.InBounds(startX, startY) || !grid.InBounds(endX, endY)) return null;

        List<Node> open = new List<Node>();
        HashSet<int> closed = new HashSet<int>();
        Dictionary<int, Node> allNodes = new Dictionary<int, Node>();

        Node startNode = new Node { x = startX, y = startY, G = 0, H = Heuristic(startX, startY, endX, endY) };
        open.Add(startNode);
        allNodes[Key(startX, startY)] = startNode;

        int[] dx = { 0, 0, 1, -1 };
        int[] dy = { 1, -1, 0, 0 };

        while (open.Count > 0)
        {
            // 取 F 最小的(简单实现:线性查找,地图小够用)
            int bestIdx = 0;
            for (int i = 1; i < open.Count; i++)
                if (open[i].F < open[bestIdx].F) bestIdx = i;

            Node current = open[bestIdx];

            // 到达终点
            if (current.x == endX && current.y == endY)
                return ReconstructPath(current);

            open.RemoveAt(bestIdx);
            closed.Add(Key(current.x, current.y));

            // 遍历 4 个邻居
            for (int i = 0; i < 4; i++)
            {
                int nx = current.x + dx[i];
                int ny = current.y + dy[i];

                if (!grid.InBounds(nx, ny)) continue;
                if (closed.Contains(Key(nx, ny))) continue;
                if (!isWalkable(nx, ny)) continue;

                int newG = current.G + 1;
                int key = Key(nx, ny);

                if (allNodes.TryGetValue(key, out Node neighbor))
                {
                    if (newG < neighbor.G)
                    {
                        neighbor.G = newG;
                        neighbor.parent = current;
                    }
                }
                else
                {
                    neighbor = new Node
                    {
                        x = nx,
                        y = ny,
                        G = newG,
                        H = Heuristic(nx, ny, endX, endY),
                        parent = current
                    };
                    allNodes[key] = neighbor;
                    open.Add(neighbor);
                }
            }
        }

        return null;  // 没找到路径
    }

    static int Heuristic(int x, int y, int endX, int endY)
    {
        return Mathf.Abs(x - endX) + Mathf.Abs(y - endY);
    }

    static int Key(int x, int y) => x * 100000 + y;

    static List<Vector2Int> ReconstructPath(Node endNode)
    {
        List<Vector2Int> path = new List<Vector2Int>();
        Node n = endNode;
        while (n != null)
        {
            path.Add(new Vector2Int(n.x, n.y));
            n = n.parent;
        }
        path.Reverse();
        return path;
    }
}
