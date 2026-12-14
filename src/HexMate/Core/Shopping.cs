namespace HexMate.Core;

public sealed record Step(Item Item, int Cost, int[] Consumes);
public sealed record Purchase(Item Target, int Cost, int Credit, int? Gap, Step[] Steps, int[] Components,
    bool Blocked, int? Left);
public sealed record RouteItem(Item Item, string Tier, string Why, int[] Sources);
public sealed record Route(RouteItem[] Path, RouteItem[] Alternatives, Purchase? Buy, string[] Notes);

/// <summary>
/// A recipe is a tree of occurrences. A Long Sword in the inventory can be
/// credited only once, even when two branches in the recipe both require it.
/// </summary>
public sealed class Shop(Catalog c)
{
    private sealed record Node(Item Item, int Cost, int[] Used, bool Complete);
    private static readonly int[][] UniqueGroups = [
        [3033,3036,6694,3071], [3135,3137], [3053,3156,6673], [3078,3100,3508,6662,2510],
        [3003,3004,3119,3040,3042,3121], [3074,3748,6698,6631],
        [3006,3008,3009,3020,3047,3111,3158], [3068,6664]
    ];
    private static readonly Dictionary<int, int> Transforms = new() { [3003] = 3040, [3004] = 3042, [3119] = 3121 };
    public bool Owns(IReadOnlyCollection<int> bag, int id) => bag.Contains(id) ||
        (Transforms.TryGetValue(id, out int upgraded) && bag.Contains(upgraded));
    public static bool Incompatible(int id, int other, IReadOnlyCollection<int> owned)
    {
        if (id == other) return false;
        foreach (var g in UniqueGroups)
        {
            if (g[0] == 3074 && owned.Contains(2141)) continue;
            if (g[0] == 3068 && owned.Contains(1361)) continue;
            if (g.Contains(id) && g.Contains(other)) return true;
        }
        return false;
    }
    private Node Walk(int id, List<int> available, List<Node> open, int depth = 0)
    {
        if (depth > 10) throw new InvalidDataException("装备合成树过深");
        var item = c.I[id];
        if (available.Remove(id)) return new(item, 0, [id], true);
        var used = new List<int>();
        // Prefer consuming a finished subtree over splitting its parts.
        foreach (int part in item.Parts.OrderByDescending(x => c.I[x].Price))
        {
            var child = Walk(part, available, open, depth + 1);
            used.AddRange(child.Used);
        }
        var node = new Node(item, Math.Max(0, item.Price - used.Sum(x => c.I[x].Price)), [.. used], false);
        open.Add(node);
        return node;
    }
    private (Node Root, List<Node> Nodes) Recipe(int id, IReadOnlyCollection<int> bag)
    {
        var open = new List<Node>();
        var root = Walk(id, [.. bag], open);
        return (root, open);
    }

    public int Needed(int id, IReadOnlyCollection<int> bag) => Recipe(id, bag).Root.Cost;
    public static int[] After(IReadOnlyCollection<int> bag, Step step)
    {
        var current = bag.ToList();
        foreach (var id in step.Consumes)
            if (!current.Remove(id)) throw new InvalidOperationException("背包已变化，请重新计算");
        if (current.Count >= 6) throw new InvalidOperationException("请先腾出装备栏");
        current.Add(step.Item.Id);
        return [.. current];
    }
    // Find an affordable sequence by exploring only unfinished subtrees of the target.
    // Rebuild after each purchase so slots released by a merge are available immediately.
    public Purchase Plan(int target, IReadOnlyCollection<int> bag, int? budget, IReadOnlyCollection<int>? selected = null)
    {
        if (!c.I[target].Shop || Owns(bag, target)) throw new InvalidOperationException("目标不可购或已持有");
        var (root, open) = Recipe(target, bag);
        var possible = open.Where(x => x.Item.Shop && (bag.Count < 6 || x.Used.Length > 0)).ToArray();
        var steps = new List<Step>();
        var best = Array.Empty<Step>();
        int bestSpend = -1, bestUtility = -1, bestActivations = -1;
        var goals = (selected ?? []).Select(id => c.A[id]).Where(a => a.NeedsItems && (a.Reward == 0 || !bag.Contains(a.Reward)))
            .SelectMany(a => a.Requirements).Where(group => !group.Any(id => Owns(bag, id))).ToArray();
        int Unlocks(int[] inventory) => goals.Count(group => group.Any(id => Owns(inventory, id)));
        var visited = new HashSet<string>();
        void Search(int[] now, int spent)
        {
            string key = string.Join(",", now.Order());
            if (!visited.Add(key) || visited.Count > 300) return;
            int utility = steps.Sum(x => x.Item.Price) - steps.Count * 10;
            int activated = Unlocks(now);
            if (activated > bestActivations || activated == bestActivations && (spent > bestSpend || spent == bestSpend && utility > bestUtility))
            {
                best = steps.ToArray();
                bestSpend = spent; bestUtility = utility; bestActivations = activated;
            }
            var (need, nodes) = Recipe(target, now);
            if (need.Complete || spent >= budget || steps.Count >= 6) return;
            foreach (var n in nodes.OrderByDescending(n => goals.Any(g => g.Contains(n.Item.Id))).ThenByDescending(n => n.Item.Price))
            {
                if (!n.Item.Shop || n.Cost <= 0 || n.Cost + spent > budget || (now.Length >= 6 && n.Used.Length == 0)) continue;
                var step = new Step(n.Item, n.Cost, n.Used);
                steps.Add(step);
                Search(After(now, step), spent + n.Cost);
                steps.RemoveAt(steps.Count - 1);
            }
        }
        if (budget is not null && possible.Length > 0)
        {
            if (budget >= root.Cost) best = [new(root.Item, root.Cost, root.Used)];
            else Search([.. bag], 0);
        }
        return new(root.Item, root.Cost, root.Item.Price - root.Cost, budget.HasValue ? Math.Max(root.Cost - budget.Value, 0) : null,
            best, root.Used, possible.Length == 0, budget - best.Sum(x => x.Cost));
    }

    public int[] Missing(Augment a, IReadOnlyCollection<int> bag, Pathway? path)
    {
        if (a.Reward > 0 && bag.Contains(a.Reward)) return [];
        var list = new List<int>();
        foreach (var group in a.Requirements)
        {
            if (group.Any(id => Owns(bag, id))) continue;
            var best = group.Where(i => c.I[i].Shop)
                .OrderByDescending(i => path?.Items.Contains(i) == true)
                .ThenByDescending(i => a.Id == 1996 && i == (path?.Tags.Contains("法强") == true ? 3100 : path?.Tags.Contains("暴击") == true ? 3508 : path?.Tags.Contains("坦度") == true ? 6662 : 3078))
                .ThenBy(i => group.Length > 1 && i is 3057 or 2420 ? 1 : 0)
                .ThenBy(i => Needed(i, bag)).First();
            list.Add(best);
        }
        return [.. list];
    }

    public string Condition(Augment a) => string.Join(" ＋ ", a.Requirements.Select(g =>
        string.Join(" / ", g.Select(i => c.I[i].Name))));

    public bool Fits(IEnumerable<int> targets, IReadOnlyCollection<int> owned, IReadOnlyCollection<int> bag)
    {
        var inventory = bag.ToList();
        foreach (int id in targets.Distinct())
        {
            if (Owns(inventory, id)) continue;
            if (inventory.Any(o => Incompatible(id, o, owned))) return false;
            var recipe = Recipe(id, inventory).Root;
            if (inventory.Count >= 6 && recipe.Used.Length == 0) return false;
            inventory = [.. After(inventory, new(recipe.Item, recipe.Cost, recipe.Used))];
        }
        return true;
    }

    public (Item Item, string Reason)? Boost(int id, Pathway? build, Hero? hero)
    {
        if (build == null || hero == null) return null;
        bool magic = build.Tags.Contains("法强"), physical = build.Tags.Contains("物理");
        (int key, string reason) = id switch
        {
            1048 or 3123 or 1077 or 1328 when physical => (3031, "提升暴击收益"),
            1048 or 3123 when magic => (3089, "放大可暴击技能的法强收益"),
            1045 or 1092 when magic => (6653, "补充持续灼烧"),
            1029 or 1225 or 2010 or 2016 when magic => (3115, "强化攻击特效"),
            1029 or 1225 or 2010 or 2016 when physical => (3153, "追加攻击特效"),
            1181 or 1353 or 2102 when build.Key is "tank" or "bruiser" => (3084, "最大生命值成长"),
            1030 or 1180 or 1390 when magic => (3089, "放大法强收益"),
            1076 or 1095 or 1118 or 1141 or 2004 when build.Key == "enchant" => (6617, "补强治疗护盾"),
            1056 or 1311 or 3051 when hero.Tags.Contains("法力") => (magic ? 3003 : physical ? 3004 : 3119, "补充法力储量"),
            1058 or 1036 or 1051 or 3016 when build.Tags.Contains("普攻") => (6672, "普攻叠加特效"),
            1133 or 1113 or 2103 when build.Key == "ez" => (3078, "远程 Q 搭配咒刃"),
            1133 or 1113 or 2103 when magic => (4628, "配合远距离技能消耗"),
            1088 or 3118 or 3055 or 1194 when magic => (3118, "提高终极技能急速"),
            1088 or 3118 or 3055 or 1194 when physical => (6696, "参与击杀缩短大招冷却"),
            1037 or 1015 or 1138 or 2143 when build.Key is "bruiser" or "tank" => (3065, "加强自身治疗与护盾"),
            1074 or 1087 or 1225 when build.Key == "onhit" => (3124, "提高攻击特效频率"),
            1018 or 1149 or 1323 when build.Key == "guard" => (3050, "控制进场补强"),
            1002 when magic => (3157, "缩短主动凝滞间隔"),
            1002 when build.Key == "tank" => (3084, "缩短装备效果间隔"),
            1324 when build.Key == "guard" => (3190, "兼顾双抗与群体护盾"),
            1324 when build.Key == "tank" => (6665, "叠加双抗"),
            1044 when magic => (3116, "技能附带减速"),
            1081 when build.Key is "crit" or "onhit" => (3046, "移动速度补强攻速"),
            1047 or 1077 or 2010 when build.Tags.Contains("暴击") => (3031, "强化暴击收益"),
            _ => (0, "")
        };
        return key == 0 ? null : (c.I[key], reason);
    }

    public Route Recommend(Match m, Pathway? build, Hero? hero)
    {
        List<(int Id, int Order, string Tier, string Note, int Source)> ideas = [];
        var notes = new List<string>();
        void Add(int id, int order, string tier, string why, int source = 0)
        {
            if (!c.I.TryGetValue(id, out var item) || !item.Shop || Owns(m.Bag, id)) return;
            if (m.Bag.Contains(228002) && id is 3089 or 3157) return;
            if (m.Bag.Contains(223069) && id is 3068 or 6664) return;
            if (m.Bag.Contains(226668) && id is 3074 or 6698 or 3748) return;
            if (item.Tags.Contains("Boots") && (hero?.Code == "Cassiopeia" || m.Owned.Contains(1343))) return;
            ideas.Add((id, order, tier, why, source));
        }
        if (m.NextItem.HasValue) Add(m.NextItem.Value, -100, "手动目标", "你已指定此件装备");
        foreach (var id in m.Owned)
        {
            var aug = c.A[id];
            var missing = Missing(aug, m.Bag, build);
            foreach (var item in missing)
            {
                int focus = (build?.Items.Contains(item) == true ? 4 : 0) + (c.I[item].Price > Needed(item, m.Bag) ? 5 : 0);
                Add(item, 10 - focus, "机制必需", $"{aug.Name} · {aug.Gate}", id);
            }
            if (aug.NeedsItems && missing.Length == 0) notes.Add($"{aug.Name} · 装备条件已满足");
            if (Boost(id, build, hero) is { } buff)
            {
                var (equipment, why) = buff;
                Add(equipment.Id, 35, "强力联动", aug.Name + " · " + why, id);
            }
        }
        if (build != null)
        {
            int priority = 29;
            foreach (int item in build.Items)
            {
                if (m.Owned.Contains(1004) && item is 6696 or 3118) continue;
                if (item is 3003 or 3004 or 3119 && hero?.Tags.Contains("法力") == false) continue;
                Add(item, priority, "流派核心", build.Name + " · 默认出装顺序");
                priority += 10;
            }
            bool magic = build.Tags.Contains("法强") || build.Key == "enchant";
            bool tank = build.Tags.Contains("坦度");
            switch (m.Threat)
            {
                case Threat.Healing: Add(tank ? 3075 : magic ? 3165 : build.Key == "bruiser" ? 6609 : 3033, 33, "阵容针对", "针对高回复，补充重伤"); break;
                case Threat.Armor: Add(magic ? 3135 : build.Key == "bruiser" ? 3071 : 3036, 34, "阵容针对", "针对高抗性，补充穿透"); break;
                case Threat.Magic: Add(tank ? 2504 : magic ? 3102 : 3156, 34, "阵容针对", "针对魔法爆发，提高魔抗"); break;
                case Threat.Attack: Add(tank ? 3143 : magic ? 3157 : 6333, 34, "阵容针对", "针对物理威胁，补足防护"); break;
            }
            Add(tank ? 4401 : magic ? 3157 : 3072, 120, "可选补充", "根据生存压力调整");
        }
        var path = new List<RouteItem>();
        var alternatives = new List<RouteItem>();
        var planned = m.Bag.ToList();
        foreach (var g in ideas.OrderBy(x => x.Order).GroupBy(x => x.Id))
        {
            var item = c.I[g.Key];
            var choice = new RouteItem(item, g.OrderBy(x => x.Tier == "流派核心" ? 1 : 0).First().Tier, string.Join("；", g.OrderBy(x => x.Tier == "流派核心" ? 1 : 0).Select(x => x.Note).Distinct()), g.Select(x => x.Source).Where(x => x > 0).Distinct().ToArray());
            if (planned.Any(i => Incompatible(i, item.Id, m.Owned)))
            {
                var conflict = planned.First(i => Incompatible(i, item.Id, m.Owned));
                alternatives.Add(choice with { Why = $"与{c.I[conflict].Name}冲突 · " + choice.Why });
                if (choice.Sources.Length > 0 || choice.Tier == "手动目标") notes.Add($"{item.Name}与{c.I[conflict].Name}冲突，需取舍");
                continue;
            }
            if (g.First().Tier == "可选补充") { alternatives.Add(choice); continue; }
            var recipe = Recipe(item.Id, planned).Root;
            if (planned.Count >= 6 && recipe.Used.Length == 0)
            {
                alternatives.Add(choice with { Why = "需腾出栏位 · " + choice.Why });
                continue;
            }
            path.Add(choice);
            planned = [.. After(planned, new(item, recipe.Cost, recipe.Used))];
        }
        if (path.Count == 0 && alternatives.Count > 0 && m.Bag.Count >= 6) notes.Add("背包已满 · 替换前检查会中断的联动");
        return new([.. path], [.. alternatives], path.Count == 0 ? null : Plan(path[0].Item.Id, m.Bag, m.Gold, m.Owned), [.. notes]);
    }
}
