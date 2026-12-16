// Lay out every node of the server action SumBigOrders on a grid: branch-aware placement (If False, Switch conditions and For Each bodies in their own columns), merge points below their deepest branch, no shared cells, exception-handler paths in their own columns
// Context: written for the code sandbox (SKILL.md § 1.1): foreach is its only loop, with no while/for, local functions or recursion, and typed Model API only. Run it in the same lambda as the edit, or as a follow-up call, before omlMerge. Verified live 2026-10-17 (If merge + 3-way Switch + For Each + exception handler: 0 overlaps, 0 upward edges, 0 crossings; the previous BFS gave 6 overlaps / 6 crossings on the same flow). Checked in oml-tool's restricted sandbox on 2026-12-09: it places every node of that kind of flow exactly where the earlier, unsandboxed version did.

using OutSystems.Model;
using OutSystems.Model.Enumerations;
using OutSystems.Model.Expressions;
using OutSystems.Model.Factory;
using OutSystems.Model.Types;

eSpace => {
    var act = eSpace.ServerActions.Named("SumBigOrders");

    // Outgoing edges with their placement offset: (target, column offset, row offset).
    // If: True straight down, False one column right. Switch: condition i at +i columns, Otherwise straight down.
    // For Each: body one column right on the SAME row, exit straight down.
    var succ = new Dictionary<OutSystems.Model.Logic.Nodes.IActionNode, List<(OutSystems.Model.Logic.Nodes.IActionNode t, int dc, int dr)>>();
    foreach (var n in act.Nodes) {
        var r = new List<(OutSystems.Model.Logic.Nodes.IActionNode t, int dc, int dr)>();
        if (n is OutSystems.Model.Logic.Nodes.IIfNode i) {
            if (i.TrueTarget != null) r.Add((i.TrueTarget, 0, 1));
            if (i.FalseTarget != null) r.Add((i.FalseTarget, 1, 1));
        } else if (n is OutSystems.Model.Logic.Nodes.ISwitchNode s) {
            var k = 1;
            foreach (var c in s.Conditions) if (c.Target != null) r.Add((c.Target, k++, 1));
            if (s.OtherwiseTarget != null) r.Add((s.OtherwiseTarget, 0, 1));
        } else if (n is OutSystems.Model.Logic.Nodes.IForEachNode f) {
            if (f.CycleTarget != null) r.Add((f.CycleTarget, 1, 0));
            if (f.Target != null) r.Add((f.Target, 0, 1));
        } else {
            foreach (var c in n.Connectors) if (c.Target != null) r.Add((c.Target, 0, 1));
        }
        succ[n] = r;
    }

    // The sandbox has no while loop, so each walk iterates over a list sized to its worst case and
    // stops early with break. A DFS takes at most one step per node push, edge and pop.
    var steps = act.Nodes.SelectMany(n => succ[n].Select(e => 0).Concat(new[] { 0, 0 })).ToList();

    var col = new Dictionary<OutSystems.Model.Logic.Nodes.IActionNode, int>();
    var row = new Dictionary<OutSystems.Model.Logic.Nodes.IActionNode, int>();
    var used = new HashSet<(int, int)>();
    var back = new HashSet<(OutSystems.Model.Logic.Nodes.IActionNode, OutSystems.Model.Logic.Nodes.IActionNode)>();

    // Start first. Exception-handler paths are not reachable from Start: each gets its own columns to the right.
    var roots = act.Nodes.OfType<OutSystems.Model.Logic.Nodes.IStartNode>().Cast<OutSystems.Model.Logic.Nodes.IActionNode>()
        .Concat(act.Nodes.OfType<OutSystems.Model.Logic.Nodes.IExceptionHandlerNode>()).ToList();
    foreach (var root in roots) {
        if (col.ContainsKey(root)) continue;
        var rootCol = col.Count == 0 ? 0 : col.Values.Max() + 2;

        // 1) Back edges (For Each loop-backs) via a DFS on an explicit stack, so loops never inflate depth.
        var state = new Dictionary<OutSystems.Model.Logic.Nodes.IActionNode, int>();
        var next = new Dictionary<OutSystems.Model.Logic.Nodes.IActionNode, int>();
        var stack = new List<OutSystems.Model.Logic.Nodes.IActionNode>();
        state[root] = 1;
        next[root] = 0;
        stack.Add(root);
        foreach (var step in steps) {
            if (stack.Count == 0) break;
            var n = stack[stack.Count - 1];
            if (next[n] == succ[n].Count) {
                state[n] = 2;
                stack.RemoveAt(stack.Count - 1);
                continue;
            }
            var t = succ[n][next[n]].t;
            next[n] = next[n] + 1;
            if (col.ContainsKey(t)) continue;
            if (!state.ContainsKey(t)) {
                state[t] = 1;
                next[t] = 0;
                stack.Add(t);
            } else if (state[t] == 1) {
                back.Add((n, t));
            }
        }

        // 2) Topological placement over forward edges: row = max over predecessors (merges sit below the
        //    deepest branch), column = min over predecessors (merges return to the main column).
        var preds = state.Keys.ToDictionary(n => n, n => new List<(OutSystems.Model.Logic.Nodes.IActionNode p, int dc, int dr)>());
        foreach (var n in state.Keys)
            foreach (var e in succ[n])
                if (state.ContainsKey(e.t) && !back.Contains((n, e.t))) preds[e.t].Add((n, e.dc, e.dr));
        var pending = new List<OutSystems.Model.Logic.Nodes.IActionNode>(state.Keys);
        foreach (var step in state.Keys.ToList()) {
            var n = pending.FirstOrDefault(x => preds[x].All(p => col.ContainsKey(p.p)));
            if (n == null) break;   // not a DAG after removing back edges - leave the rest where it is
            pending.Remove(n);
            var c = preds[n].Count == 0 ? rootCol : preds[n].Min(p => col[p.p] + p.dc);
            var r = preds[n].Count == 0 ? 0 : preds[n].Max(p => row[p.p] + p.dr);
            // 3) Collision shift: never two nodes on one cell. It needs at most one shift per occupied cell.
            foreach (var cell in used.ToList()) {
                if (!used.Contains((c, r))) break;
                c++;
            }
            col[n] = c;
            row[n] = r;
            used.Add((c, r));
        }
    }

    // Final check (the completion gate): no shared cell, no forward edge pointing upward.
    var upward = col.Keys.SelectMany(n => succ[n].Where(e => col.ContainsKey(e.t) && !back.Contains((n, e.t)) && row[e.t] < row[n]).Select(e => n.GetType().Name + "->" + e.t.GetType().Name)).ToList();
    if (used.Count != col.Count || upward.Count > 0) throw new Exception("LAYOUT-CHECK failed: " + string.Join(",", upward));

    // Grid: 1828 x 1371 units, origin (3200, 800). Nodes never reached are left where they are.
    foreach (var n in col.Keys) {
        n.HorizontalPosition = 3200 + col[n] * 1828;
        n.VerticalPosition = 800 + row[n] * 1371;
    }
}
