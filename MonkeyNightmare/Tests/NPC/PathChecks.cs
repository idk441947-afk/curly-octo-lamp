using System;
using System.Collections.Generic;
using Mines;

// Exercise the exact route search used in Wildlife, without Unity.
class PathChecks
{
    static void Main()
    {
        // Direct shortcut 0-1-2 crosses a gate. Alternative 0-3-4-2
        // stays on the public loop. Node 5 represents the safe camp.
        var paths = new TunnelPaths(
            new List<int> {1, 3, 2, 1, 2, 0},
            new List<List<int>> {
                new() {1, 3, 5}, new() {0, 2}, new() {1, 4, 5},
                new() {0, 4}, new() {3, 2}, new() {0, 2}
            });
        var path = new Stack<int>();
        var open = new[] {false, true, true, false};
        int checks = 0;

        void Check(int from, int to, params int[] expected)
        {
            paths.Search(from, open);
            paths.Trace(path, to);
            if (paths.Steps(to) != expected.Length - 1 || path.Count != expected.Length)
                throw new Exception($"Bad route length from {from} to {to}");
            foreach (int step in expected)
                if (path.Pop() != step) throw new Exception($"Wrong hop from {from} to {to}");
            checks++;
        }

        Check(0, 2, 0, 3, 4, 2);
        Check(0, 1);
        Check(0, 5);
        Check(5, 0);
        Check(3, 3, 3);
        open[3] = true;
        Check(0, 2, 0, 1, 2);
        Check(2, 0, 2, 1, 0);
        open[3] = open[2] = false;
        Check(0, 2);
        Check(0, 4);
        Check(0, 3, 0, 3);
        Console.WriteLine($"{checks} path checks passed");
    }
}
