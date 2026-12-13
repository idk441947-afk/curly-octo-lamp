using System.Collections.Generic;

namespace Mines
{
    // Each decision uses one breadth-first tree, shared between all the actors.
    // Destinations and every intermediate node must be on the open side of a gate.
    internal sealed class TunnelPaths
    {
        readonly List<int> room;
        readonly List<List<int>> links;
        readonly int[] queue, previous, depth;
        int count;

        public TunnelPaths(List<int> room, List<List<int>> links)
        {
            this.room = room;
            this.links = links;
            queue = new int[room.Count];
            previous = new int[room.Count];
            depth = new int[room.Count];
        }

        public void Search(int start, bool[] allowed)
        {
            for (int i = 0; i < count; i++) depth[queue[i]] = 0;
            count = 0;
            if (start < 0 || !allowed[room[start]]) return;
            depth[start] = 1;
            previous[start] = -1;
            queue[count++] = start;
            for (int i = 0; i < count; i++)
            {
                int from = queue[i];
                foreach (int to in links[from])
                {
                    if (depth[to] != 0 || !allowed[room[to]]) continue;
                    previous[to] = from;
                    depth[to] = depth[from] + 1;
                    queue[count++] = to;
                }
            }
        }

        public int Steps(int node) => depth[node] - 1;

        // Ordered with the immediate next node at the top of the stack.
        public void Trace(Stack<int> path, int goal)
        {
            path.Clear();
            if (goal < 0 || depth[goal] == 0) return;
            for (int i = goal; i >= 0; i = previous[i]) path.Push(i);
        }
    }
}
