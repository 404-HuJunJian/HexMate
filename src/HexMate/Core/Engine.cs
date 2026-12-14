namespace HexMate.Core;

public sealed record Partnership(Augment Other, string Text, int Weight, int[] Needs);
public sealed record Rating(Augment Aug, int? Now, int? Potential, int? Difficulty,
    string[] Reasons, string[] Warnings, int[] Missing, Partnership[] Active,
    Partnership[] Future, Partnership[] Pending, int Rank);
public sealed record Analysis(Pathway? Build, Rating?[] Cards, Route Route, int? Highlight, string? Suggestion);

public sealed class Engine(Catalog c)
{
    public Shop Shop { get; } = new(c);
    private static readonly Dictionary<int, string> Prerequisites = new()
    {
        [1019] = "位移",
        [1027] = "位移",
        [1063] = "位移",
        [1315] = "位移",
        [1018] = "控制",
        [1136] = "控制",
        [1149] = "控制",
        [1323] = "控制",
        [1375] = "控制",
        [1104] = "召唤",
        [1214] = "旋转",
        [1204] = "成长",
        [1311] = "法力",
        [3051] = "法力"
    };
    // These rules are conditional. A build prediction is not evidence of an in-game proc.
    private static readonly HashSet<(int, int)> Strong = [
        (1047,1048),(1048,1077),(1048,1336),(1045,1092),(1036,1045),(1036,1092),
        (1029,1058),(1058,1225),(1029,1036),(1047,1118),(1047,2010),(1077,1336),
        (1030,1390),(1030,1097),(1097,1180),(1088,1349),(1088,3118),(3055,3118),
        (1019,1063),(1019,1027),(1056,1311),(1152,1181),(1152,1353),(1152,2102),
        (1156,1318),(1319,1361),(2140,2141),(1015,1037),(1076,1420),(1037,1118),
        (1996,3049),(1058,1996),(1113,1133),(1113,2103),(1098,1388),(1026,1081)
    ];
    private static int PairFit(Augment a, Augment b, HashSet<string> traits)
    {
        bool core = Strong.Contains((Math.Min(a.Id, b.Id), Math.Max(a.Id, b.Id)));
        int value = (core ? 8 : 4) + Math.Min(4, b.Tags.Count(traits.Contains) * 2);
        if (b.Tags.Contains("指定技能")) value -= 2;
        if (b.Id is 1004 or 1134 or 1325) value -= 3;
        return Math.Max(1, value);
    }
    public bool Clash(int a, int b) =>
        (a == 1004 && c.Ult.Contains(b)) || (b == 1004 && c.Ult.Contains(a)) ||
        c.Conflicts.Any(p => p.Contains(a) && p.Contains(b) && a != b);

    public Pathway? DefaultBuild(Match m)
    {
        if (!c.H.TryGetValue(m.Hero, out var hero)) return null;
        var selected = c.B[hero.Build];
        // Only switch away from a hero's normal build on clear signals.
        if (m.Owned.Contains(1205)) return c.B["burst"];
        if (m.Owned.Contains(1206)) return c.B[hero.Range > 300 ? "poke" : "bruiser"];
        if (m.Owned.Contains(1156) && selected.Tags.Contains("法强")) return c.B["burst"];
        if (m.Owned.Contains(1045) && selected.Key == "burst") return c.B["burn"];
        if (m.Owned.Contains(1336) && selected.Key is "poke" or "onhit") return c.B["crit"];
        if (m.Owned.Contains(1361) && selected.Key is "guard" or "bruiser") return c.B["tank"];
        return selected;
    }
    public Pathway? BuildOf(Match m) => c.B.GetValueOrDefault(m.Build) ?? DefaultBuild(m);
    public Analysis Evaluate(Match m)
    {
        var path = BuildOf(m);
        var hero = c.H.GetValueOrDefault(m.Hero);
        var cards = m.Choices.Select(id => id == 0 ? (Rating?)null : Rate(c.A[id], m, path, hero)).ToArray();
        int? pick = null;
        if (cards.All(x => x?.Now != null && x?.Potential != null))
        {
            var best = cards.OrderByDescending(x => x!.Rank).ToArray();
            if (best[0]!.Rank > best[1]!.Rank && best[0]!.Warnings.Length == 0) pick = best[0]!.Aug.Id;
        }
        var auto = DefaultBuild(m);
        var tip = m.Build.Length > 0 && auto != null && path != auto && hero?.Build != auto.Key ?
            $"已锁定{path!.Name}，可考虑{auto.Name}" : null;
        return new(path, cards, Shop.Recommend(m, path, hero), pick, tip);
    }
    public Rating Rate(Augment aug, Match m) => Rate(aug, m, BuildOf(m), c.H.GetValueOrDefault(m.Hero));

    private Rating Rate(Augment aug, Match m, Pathway? path, Hero? hero)
    {
        var traits = new HashSet<string>(hero?.Tags ?? []);
        traits.UnionWith(path?.Tags ?? []);
        if (hero != null && hero.Range <= 250) traits.Add("近战");
        if (hero != null && !traits.Contains("辅助")) traits.Add("通用输出");
        if (m.Level is < 12) traits.Add("经济");
        if (m.Threat is Threat.Magic or Threat.Attack) traits.Add("保命");
        var warnings = new List<string>();
        var reasons = new List<string>();
        var missing = Shop.Missing(aug, m.Bag, path);
        var all = m.Owned.Append(aug.Id).Distinct().ToArray();
        bool blocked = false;
        foreach (var a in m.Owned)
            if (Clash(aug.Id, a))
            {
                warnings.Add($"与「{c.A[a].Name}」机制冲突");
                blocked = true;
            }
        bool uncertain = Prerequisites.TryGetValue(aug.Id, out string? key) && hero != null && !hero.Tags.Contains(key!);
        if (uncertain) warnings.Add($"需确认英雄能否触发「{key}」");
        if (aug.Id == 1004 && !blocked) warnings.Add("代价是无法使用终极技能");
        if (aug.Id == 1134) warnings.Add("牺牲攻击距离，转为近战");
        if (aug.Id == 1311) warnings.Add("法力消耗翻倍");
        if (aug.Id == 1152) warnings.Add("还需心之钢达到任务层数");
        if (aug.Id == 1325) warnings.Add("降低最大生命值");
        if (aug.Id == 1205 || aug.Id == 1206) warnings.Add("属性转化后请核对当前流派");
        if (aug.Id == 1156 && hero?.Code == "Ornn") warnings.Add("注意升级装备对任务的影响");
        if (aug.Id == 12317) warnings.Add("会替换已有强化，需重新确认");
        if (m.Owned.Contains(aug.Id)) warnings.Add("本局已经拥有");
        bool viable = Shop.Fits(missing, all, m.Bag);
        if (!viable) warnings.Add("当前栏位或装备互斥，需先调整背包");

        var match = aug.Tags.Where(traits.Contains).Distinct().ToArray();
        bool unknown = aug.Tags.Length == 0 && !aug.NeedsItems && c.Graph[aug.Id].Count == 0;
        if (match.Length > 0) reasons.Add("适配 " + string.Join("、", match.Take(4)));
        if (unknown) reasons.Add("已收录效果，评分依据不足");
        if (aug.Instant != "") reasons.Add(aug.Instant);
        if (aug.NeedsItems) reasons.Add(missing.Length == 0 ? "装备条件已满足" :
            "还需 " + string.Join("、", missing.Select(id => c.I[id].Name)));
        var active = new List<Partnership>();
        var future = new List<Partnership>();
        var pending = new List<Partnership>();
        foreach (var edge in c.Graph[aug.Id])
        {
            int other = edge.Other(aug.Id);
            var partner = c.A[other];
            if (all.Any(i => Clash(other, i))) continue;
            var partnerNeeds = Shop.Missing(partner, m.Bag, path);
            var needs = missing.Concat(partnerNeeds).Distinct().ToArray();
            var synergy = new Partnership(partner, edge.Hint, PairFit(aug, partner, traits), needs);
            if (m.Owned.Contains(other))
            {
                if (needs.Length == 0) active.Add(synergy);
                else pending.Add(synergy);
            }
            else if (m.Remaining > 0 && !blocked && viable &&
                    Shop.Fits(needs, [.. all, other], m.Bag) &&
                    !(Prerequisites.TryGetValue(other, out var feature) && hero != null && !hero.Tags.Contains(feature)))
                future.Add(synergy);
        }
        if (active.Count > 0) reasons.Add("已有联动 " + string.Join("、", active.Select(a => a.Text)));
        if (pending.Count > 0) reasons.Add("已有搭档，仍缺装备");
        future = future.OrderByDescending(x => x.Weight).ThenBy(x => x.Needs.Length).ThenBy(x => x.Other.Id).ToList();
        int? now = null, high = null, difficulty = null;
        int rank = 0;
        if (path != null && hero != null && !unknown && !blocked && !uncertain)
        {
            // Scores describe fit on a fixed scale. No user outcome, random value or win rate enters the calculation.
            int fit = match.Length switch { 0 => -5, 1 => 8, 2 => 15, 3 => 20, _ => 23 };
            int affinity = path.Tags.Intersect(aug.Tags).Count();
            if (m.Strategy == Strategy.Path) fit += Math.Min(6, affinity * 3);
            int bagFit = m.Bag.Any(i => HasStat(c.I[i], aug)) ? 4 : 0;
            int baseScore = 54 + fit + bagFit;
            if (bagFit > 0) reasons.Add(missing.Length == 0 ? "已有装备属性协同" : "成型后可利用已有装备属性");
            if (aug.Id is 1004 or 1134 or 1325) baseScore -= m.Strategy == Strategy.Stable ? 8 : 3;
            if (aug.Id == 1004 && hero.Tags.Contains("大招")) baseScore -= 10;
            if (aug.Tags.Contains("成长") && m.Level is >= 15) { baseScore -= 4; reasons.Add("对局后段，叠层时间有限"); }
            if (aug.Tags.Contains("指定技能")) reasons.Add("须核对本局强化的具体技能");
            if (m.Threat == Threat.Magic && aug.Id == 3264 || m.Threat == Threat.Attack && aug.Id == 3265)
            { baseScore += 9; reasons.Add("符合当前威胁类型"); }
            int ifComplete = baseScore + (aug.NeedsItems ? 8 : 0);
            if (missing.Length > 0)
            {
                // Do not include the locked item's benefit or future partner in the current score.
                baseScore = aug.Instant.Length > 0 ? 48 : 36;
            }
            else baseScore = ifComplete;
            now = Math.Clamp(baseScore + Math.Min(22, active.Sum(p => p.Weight)), 1, 99);
            int budget = missing.Sum(i => Shop.Needed(i, m.Bag));
            var reachable = pending.Where(x => Shop.Fits(x.Needs, all, m.Bag)).ToList();
            int best = now.Value;
            int bestSteps = 0;
            int bestItems = missing.Length;
            int bestPrice = budget;
            if (viable)
            {
                // Small bounded search of actual partners. Do not add two mutually exclusive outcomes.
                int before = Math.Max(now.Value, ifComplete + Math.Min(22, active.Sum(x => x.Weight)));
                void Explore(List<Partnership> entries, int idx, int count, int[] ids, int[] needs, int gain)
                {
                    // Avoid treating a long list of weak pairings as several independent full bonuses.
                    int predicted = Math.Min(100, before + gain);
                    if (predicted > best)
                    {
                        best = predicted; bestSteps = count; bestItems = needs.Length;
                        bestPrice = needs.Sum(i => Shop.Needed(i, m.Bag));
                    }
                    if (predicted == 100) return;
                    for (int j = idx; j < entries.Count; j++)
                    {
                        var v = entries[j];
                        int nxt = count + (m.Owned.Contains(v.Other.Id) ? 0 : 1);
                        if (nxt > m.Remaining || ids.Any(i => Clash(i, v.Other.Id))) continue;
                        var newNeeds = needs.Concat(v.Needs).Distinct().ToArray();
                        int[] together = [.. ids, v.Other.Id];
                        if (!Shop.Fits(newNeeds, together, m.Bag)) continue;
                        int addition = (int)Math.Ceiling(v.Weight * (count == 0 ? 1 : count == 1 ? .56 : .34));
                        Explore(entries, j + 1, nxt, together, newNeeds, gain + addition);
                    }
                }
                Explore(reachable.Concat(future).Take(12).ToList(), 0, 0, all, missing, 0);
            }
            high = best;
            difficulty = Math.Clamp(1 + bestSteps + Math.Min(2, bestItems) + (bestSteps > 0 && bestSteps == m.Remaining ? 1 : 0)
                + (bestPrice - (m.Gold ?? 0) > 2500 ? 1 : 0) + (aug.Id == 1152 ? 1 : 0), 1, 5);
            if (!viable) difficulty = 5;
            rank = m.Strategy switch
            {
                Strategy.Fun => now.Value + high.Value * 3,
                Strategy.Power => now.Value * 2 + high.Value * 2,
                Strategy.Path => now.Value * 3 + high.Value + Math.Min(16, affinity * 4),
                _ => now.Value * 3 + high.Value - 3 * difficulty.Value
            };
        }
        else if (hero == null) reasons.Add("选定英雄后显示双评分");
        return new(aug, now, high, difficulty, [.. reasons], [.. warnings], missing, [.. active], [.. future], [.. pending], rank);
    }
    private static bool HasStat(Item i, Augment a)
    {
        foreach (var tag in a.Tags)
        {
            string? stat = tag switch
            {
                "法强" => "SpellDamage",
                "物理" => "Damage",
                "攻速" => "AttackSpeed",
                "生命" => "Health",
                "法力" => "Mana",
                "暴击" => "CriticalStrike",
                "急速" => "AbilityHaste",
                "双抗" => "Armor",
                _ => null
            };
            if (stat != null && i.Tags.Contains(stat)) return true;
        }
        return false;
    }
}
