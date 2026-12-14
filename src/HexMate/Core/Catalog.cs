global using System.IO;
global using System.Text.Json;
global using System.Diagnostics;
global using System.Text;
global using System.Globalization;
global using System.Collections.ObjectModel;
global using HexMate.Core;

namespace HexMate.Core;

public abstract record Entry
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public int Icon { get; init; }
    public string Search { get; init; } = "";
    public string[] Tags { get; init; } = [];
    public string Desc { get; init; } = "";
    public string Code { get; init; } = "";
}

public sealed record Hero : Entry
{
    public required string Build { get; init; }
    public required string Title { get; init; }
    public int Range { get; init; }
}

public sealed record Augment : Entry
{
    public int Quality { get; init; }
    public int[][] Requirements { get; init; } = [];
    public string Gate { get; init; } = "";
    public int Reward { get; init; }
    public string Instant { get; init; } = "";
    public string Grade => Quality switch { 0 => "白银", 1 => "黄金", _ => "棱彩" };
    public bool NeedsItems => Requirements.Length > 0;
}

public sealed record Item : Entry
{
    public int Price { get; init; }
    public bool Shop { get; init; }
    public int[] Parts { get; init; } = [];
}

public sealed record Pathway(string Key, string Name, string[] Tags, int[] Items);
public sealed record Link(int A, int B, string Hint)
{
    public int Other(int id) => id == A ? B : A;
    public string Key => $"{Math.Min(A, B)}-{Math.Max(A, B)}";
}

public sealed class Catalog
{
    public required string Patch { get; init; }
    public required string Content { get; init; }
    public required string Mode { get; init; }
    public required Hero[] Heroes { get; init; }
    public required Item[] Items { get; init; }
    public required Augment[] Augments { get; init; }
    public required Pathway[] Builds { get; init; }
    public required Link[] Links { get; set; }
    public required int[][] Conflicts { get; init; }
    public required int[] Ult { get; init; }
    public Dictionary<int, Hero> H { get; private set; } = [];
    public Dictionary<int, Item> I { get; private set; } = [];
    public Dictionary<int, Augment> A { get; private set; } = [];
    public Dictionary<string, Pathway> B { get; private set; } = [];
    public Dictionary<int, List<Link>> Graph { get; private set; } = [];
    public static Stream Resource(string name) =>
        typeof(Catalog).Assembly.GetManifestResourceStream("HexMate.Assets." + name)
        ?? throw new InvalidDataException($"内置数据缺失 {name}");
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Catalog Load()
    {
        using var input = Resource("Catalog.json");
        var catalog = JsonSerializer.Deserialize<Catalog>(input, Json)!;
        catalog.H = catalog.Heroes.ToDictionary(h => h.Id);
        catalog.I = catalog.Items.ToDictionary(i => i.Id);
        catalog.A = catalog.Augments.ToDictionary(a => a.Id);
        catalog.B = catalog.Builds.ToDictionary(b => b.Key);
        catalog.SetLinks(catalog.Links);
        foreach (var hero in catalog.Heroes) _ = catalog.B[hero.Build];
        foreach (var b in catalog.Builds)
            if (b.Items.Any(i => !catalog.I[i].Shop)) throw new InvalidDataException("路线含不可购买项");
        foreach (var a in catalog.Augments)
            if (a.Requirements.Any(g => !g.Any(i => catalog.I[i].Shop))) throw new InvalidDataException("无法满足的装备条件");
        return catalog;
    }

    public void SetLinks(Link[] links)
    {
        var dict = Augments.ToDictionary(a => a.Id, _ => new List<Link>());
        var unique = new HashSet<string>();
        foreach (var l in links)
        {
            if (l.A == l.B || !dict.ContainsKey(l.A) || !dict.ContainsKey(l.B) || !unique.Add(l.Key) ||
                string.IsNullOrWhiteSpace(l.Hint) || l.Hint.Length > 36 || l.Hint.Any(char.IsControl))
                throw new InvalidDataException("联动名称、配对或编号无效");
            dict[l.A].Add(l);
            dict[l.B].Add(l);
        }
        Links = links;
        Graph = dict;
    }

    public static string Normalize(string? s) => new((s ?? "").Normalize(NormalizationForm.FormKC)
        .ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    public static IEnumerable<T> Find<T>(IEnumerable<T> rows, string query) where T : Entry
    {
        string term = Normalize(query);
        if (term.Length == 0) return rows;
        return rows.Select(r =>
        {
            int rank = Normalize(r.Name) == term || r.Id.ToString() == term || r.Code.Equals(term, StringComparison.OrdinalIgnoreCase) ? 0 :
                Normalize(r.Name).StartsWith(term, StringComparison.Ordinal) ? 1 :
                r.Search.Split(' ').Contains(term) ? 2 :
                Normalize(r.Name).Contains(term) || r.Search.Contains(term) ? 3 :
                r.Tags.Any(t => t.Contains(term)) || r.Desc.Contains(term) ? 4 : 9;
            return (r, rank);
        }).Where(t => t.rank < 9).OrderBy(t => t.rank).Select(t => t.r);
    }
}

public enum Strategy { Stable, Power, Fun, Path }
public enum Threat { None, Healing, Armor, Magic, Attack }

public sealed class Match
{
    public int Hero { get; set; }
    public int[] Choices { get; set; } = [0, 0, 0];
    public List<int> Owned { get; set; } = [];
    public List<int> Bag { get; set; } = [];
    public int? Gold { get; set; }
    public int? Level { get; set; }
    public string Build { get; set; } = "";
    public Strategy Strategy { get; set; }
    public Threat Threat { get; set; }
    public int? Later { get; set; }
    public int Remaining => Later ?? Math.Max(0, 3 - Owned.Count);
    public int? NextItem { get; set; }
    public List<string> Log { get; set; } = [];
    public bool Demo { get; set; }

    public static Match Example() => new()
    {
        Hero = 81,
        Choices = [1996, 1048, 1113],
        Bag = [1036, 1028],
        Owned = [1133],
        Gold = 1450,
        Level = 7,
        Demo = true
    };

    public Match Copy() => JsonSerializer.Deserialize<Match>(JsonSerializer.Serialize(this))!;
    public void Fix(Catalog c)
    {
        if (!c.H.ContainsKey(Hero)) Hero = 0;
        if (!c.B.ContainsKey(Build)) Build = "";
        Owned = Owned.Where(c.A.ContainsKey).Distinct().Take(12).ToList();
        Bag = Bag.Where(c.I.ContainsKey).Take(6).ToList();
        if (Choices.Length != 3) Choices = new int[3];
        var seen = Owned.ToHashSet();
        for (int i = 0; i < 3; i++)
            if (!c.A.ContainsKey(Choices[i]) || !seen.Add(Choices[i])) Choices[i] = 0;
        if (NextItem is int target && (!c.I.TryGetValue(target, out var item) || !item.Shop || Bag.Contains(target))) NextItem = null;
        if (Gold is < 0 or > 99999) Gold = null;
        if (Level is < 1 or > 30) Level = null;
        if (Later is < 0 or > 10) Later = null;
    }

    public void Confirm(int id, Catalog c)
    {
        if (id == 0 || !Choices.Contains(id) || Owned.Contains(id)) return;
        Log.Insert(0, $"选择 {c.A[id].Name}   ·   当时选项  " +
            string.Join(" / ", Choices.Select(a => c.A.GetValueOrDefault(a)?.Name ?? "待确认")));
        Owned.Add(id);
        Choices = [0, 0, 0];
        NextItem = null;
        Later = null;
    }
}
