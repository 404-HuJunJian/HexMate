var c = Catalog.Load();
var e = new Engine(c);
int checks = 0;
void Check(bool pass, string test)
{
    if (!pass) throw new Exception($"Failure: {test}");
    checks++;
}
Check(c.Heroes.Length == 173 && c.Augments.Length == 243 && c.Items.Length == 197 && c.Links.Length == 391, "catalog version");
Check(Catalog.Find(c.Heroes, "小黄毛").First().Id == 81, "alias");
Check(Catalog.Find(c.Heroes, "ez").First().Id == 81, "en");
Check(Catalog.Find(c.Augments, "zghs").First().Id == 1048, "pinyin");
Check(Catalog.Find(c.Augments, "升级收集者").First().Id == 1320, "normalize");
Check(c.Augments.All(a => a.Name.Length > 0 && !string.IsNullOrWhiteSpace(a.Desc) && !a.Desc.Contains('□')), "no placeholders");
var m = Match.Example();
var res = e.Evaluate(m);
Check(res.Cards[2]!.Active.Any(x => x.Other.Id == 1133), "existing partner");
Check(res.Cards[0]!.Missing.SequenceEqual([3078]), "sheen path for EZ");
Check(res.Cards[1]!.Future.Length > 3, "more than 3");
var need = e.Rate(c.A[1996], m);
Check(need.Now < need.Potential, "locked gate");
m.Bag.Add(3057);
Check(e.Rate(c.A[1996], m).Missing.Length == 0, "sheen available");
m.Bag.Remove(3057);
m.Confirm(1996, c);
Check(m.Choices.All(i => i == 0) && m.Log.Count == 1 && m.Owned.Contains(1996), "confirm clears choices");
Check(e.Evaluate(m).Route.Path[0].Item.Id == 3078, "target sheen");
Check(e.Evaluate(m).Route.Buy!.Steps[0].Item.Id == 3057, "buy sheen component before spending down budget");
Check(e.Shop.Plan(3157, [], 1650, [1318]).Steps[0].Item.Id == 2420, "armguard first");
Check(e.Shop.Plan(3078, [2022], 750, [1996]).Steps[0].Item.Id == 3057, "sheen credit");
m.Owned.Remove(1996);
m.Owned.Add(1320);
Check(e.Evaluate(m).Route.Path[0].Item.Id == 6676, "correction re-plans");
m.Bag.Add(6676);
Check(e.Evaluate(m).Route.Path.All(x => x.Item.Id != 6676), "completed purchase");
m.Bag.Remove(6676);
Check(e.Evaluate(m).Route.Path[0].Item.Id == 6676, "sale reopens target");
m.Later = 0;
Check(e.Rate(c.A[1048], m).Future.Length == 0, "exhausted turns");
m.Owned = [1004];
Check(e.Rate(c.A[1088], m).Now == null, "ultimate conflict");
m = new Match { Hero = 99, Owned = [1156], Bag = [3157], Choices = [1318, 1048, 1152] };
Check(e.Evaluate(m).Route.Path.First().Item.Id == 3089, "quest second component");
m.Bag = [228002];
Check(e.Shop.Missing(c.A[1156], m.Bag, null).Length == 0, "reward");
Check(!e.Evaluate(m).Route.Path.Any(i => i.Item.Id is 3089 or 3157), "crafted reward replaces both items");
m.Owned = [2141]; m.Bag = [];
Check(e.Evaluate(m).Route.Path.Count(x => x.Sources.Contains(2141)) == 3, "hydra quest exception");
m = new Match { Hero = 81, Owned = [1048], Choices = [1336, 1092, 1113] };
var ie = e.Evaluate(m).Cards[0]!;
Check(ie.Active.Length == 0 && ie.Pending.Length == 1, "no activation before equipment");
m.Bag = [3031];
Check(e.Evaluate(m).Cards[0]!.Active.Length == 1, "activate on buy");
var s = e.Shop;
var plan = s.Plan(3084, [1011], 0);
Check(plan.Credit == c.I[1011].Price, "single belt credited once");
Check(s.Plan(3084, [1011, 1011], 0).Credit == 2 * c.I[1011].Price, "two belts both credited");
Check(s.Plan(3084, [], null).Steps.Length == 0 && s.Plan(3084, [], null).Gap == null, "gold unknown");
Check(s.Plan(3084, [1001, 1029, 1038, 1042, 1043, 1036], 6000).Blocked, "full bag");
Check(s.Plan(3084, [1001, 1029, 1038, 1042, 1043, 1011], 6000).Steps.Single().Item.Id == 3084, "merge while full");
Check(s.Plan(6676, [1036], 0).Credit == 350, "nested component");
var rng = new Random(666);
foreach (var item in c.Items.Where(t => t.Shop))
{
    Check(s.Plan(item.Id, [], item.Price).Steps.Single().Cost == item.Price, $"direct {item.Name}");
    for (int i = 0; i < 20; i++)
    {
        int[] bag = Enumerable.Range(0, rng.Next(7)).Select(_ => c.Items[rng.Next(c.Items.Length)].Id).ToArray();
        if (s.Owns(bag, item.Id)) continue;
        int gold = rng.Next(0, 4500);
        var p = s.Plan(item.Id, bag, gold);
        var count = gold;
        foreach (var step in p.Steps)
        {
            int original = bag.Sum(x => c.I[x].Price);
            bag = Shop.After(bag, step);
            count -= step.Cost;
            Check(count >= 0 && bag.Length <= 6 && bag.Sum(x => c.I[x].Price) == original + step.Cost, "conservation " + item.Name);
        }
        Check(p.Left == count, "gold " + item.Name);
        Check(!bag.Contains(item.Id) || s.Needed(item.Id, bag) == 0, "target cost");
    }
}
var times = new List<double>();
foreach (var h in c.Heroes)
{
    var ms = new Match { Hero = h.Id, Gold = 1400 };
    Check(e.Evaluate(ms).Route.Path.Length > 0, "base route " + h.Name);
    foreach (var a in c.Augments)
    {
        var rate = e.Rate(a, ms);
        Check(rate.Potential == null || rate.Potential >= rate.Now && rate.Potential <= 100 &&
              rate.Difficulty is >= 1 and <= 5, "rating bounds " + a.Name);
    }
    for (int j = 0; j < 10; j++)
    {
        ms.Choices = c.Augments.OrderBy(_ => rng.Next()).Take(3).Select(x => x.Id).ToArray();
        var sw = Stopwatch.StartNew();
        var output = e.Evaluate(ms);
        times.Add(sw.Elapsed.TotalMilliseconds);
        Check(output.Cards.Select(r => r!.Aug.Id).SequenceEqual(ms.Choices), "positional");
        Check(output.Route.Path.Select(i => i.Item.Id).Distinct().Count() == output.Route.Path.Length, "no duplicate target");
    }
}
times.Sort();
Console.WriteLine($"PASS  {checks:N0} assertions · {times.Count} typical three-card calculations · P95 {times[(int)(times.Count * 0.95)]:F3} ms (core only)");
