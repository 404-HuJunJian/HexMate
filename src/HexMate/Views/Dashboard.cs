namespace HexMate;

public sealed partial class Shell
{
    private FrameworkElement Dashboard()
    {
        var result = engine.Evaluate(m);
        var actions = Row(IconBtn("\uE7A7", Undo, "撤销上一步  Ctrl+Z").Sp(0, 0, 4), LabelBtn("\uE722", "识别截图", LoadImage).Sp(0, 0, 8),
            LabelBtn("\uE8A7", panel == null ? "悬浮便签" : "收起便签", ToggleOverlay).Sp(0, 0, 8),
            LabelBtn("\uE710", m.Demo ? "选择我的英雄" : "新对局", m.Demo ? PickHero : Reset, "primary"));
        var stack = Col(BaseInfo(result), OwnedLinks(result.Build));
        if (result.Suggestion != null) stack.Children.Add(Text(result.Suggestion, 13, Gold).Sp(0, 8));
        var change = Btn(Row(Text($"后续 {m.Remaining} 次", 12, Sub), Glyph("\uE70D", 11, Sub).Sp(8)), () =>
            Number("本轮之后还有几次选择", m.Later, 0, 10, n => Edit(() => m.Later = n), "留空按常规四次选择估计。特殊模式可自行修正。"), "ghost", "只影响潜力估算，不涉及刷新决策");
        var extra = Row(change, Btn("更换三项", () => Edit(() => { ClearScan(); m.Choices = [0, 0, 0]; }), "ghost", "清空候选，保留英雄、已选和背包"));
        var stage = Row(Text("海克斯三选一", 17, Txt, true),
            Text(m.Demo ? "试选一张，看看出装变化" : "点击卡片名称可更换候选", 12.5, Muted).Sp(13, 2));
        stack.Children.Add(Columns("* a", stage, extra).Sp(0, 12, 0, 8));
        var cards = Columns("* 12 * 12 *");
        for (int i = 0; i < 3; i++)
        {
            var card = result.Cards[i] == null ? Blank(i) : Card(i, result.Cards[i]!, result.Highlight == m.Choices[i]);
            Grid.SetColumn(card, i * 2); cards.Children.Add(card);
        }
        stack.Children.Add(cards);
        stack.Children.Add(Equipment(result).Sp(0, 17, 0, 0));
        stack.Children.Add(Columns("* a", Text("本地规则估算，非胜率。装备价格、触发条件以游戏内为准。", 12, Muted),
            Btn("评分说明", Explain, "ghost"), null).Sp(0, 7));
        var title = m.Demo ? "示例对局" : "对局推荐";
        var desc = m.Demo ? "这是可操作的示例。选择自己的英雄，即可清空示例开始。" : "对照三个候选项，查看现有收益、后续联动与出装路线。";
        return Layout(title, desc, stack, actions);
    }

    private FrameworkElement BaseInfo(Analysis result)
    {
        var hero = c.H.GetValueOrDefault(m.Hero);
        var icon = hero == null ? Box(Glyph("\uE77B", 23, Sub), Raised, 13, 9) : Box(Pic(hero.Icon, 52, 8), Raised, 0, 8, null);
        var change = Btn(Row(icon.Sp(0, 0, 12),
            Col(Row(Text(hero?.Name ?? "选择英雄", 17, Txt, true), Glyph("\uE70D", 12, Sub).Sp(9)), Text(hero?.Title ?? "输入名称或昵称", 12, Muted).Sp(0, 4))), PickHero, "bare", "更换英雄");
        var owned = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        for (int p = 0; p < m.Owned.Count; p++)
        {
            int pos = p;
            var aug = c.A[m.Owned[p]];
            var tag = Btn(Box(Pic(aug.Icon, 30), Raised, 2, 7, Stroke), () => EditOwned(pos), "bare", $"{aug.Name} · 点击纠错或移除");
            owned.Children.Add(tag.Sp(0, 0, 6, 1));
        }
        if (m.Owned.Count < 12)
            owned.Children.Add(Btn(m.Owned.Count == 0 ? "＋ 已选海克斯" : "＋", () => PickAug(), "default", "手动添加已拥有的海克斯"));
        var selected = Col(Text("已选海克斯", 11.5, Muted).Sp(0, 0, 0, 5), owned).Mid();
        var strategy = Btn(Row(Text(StrategyNames[(int)m.Strategy], 13, Sub), Glyph("\uE70D", 10).Sp(7)), () => Choose("推荐策略", StrategyNames, (int)m.Strategy, i =>
        {
            if (i == 3) { PickBuild(); return; }
            Edit(() => { m.Strategy = (Strategy)i; if (m.Build.Length > 0 && i != 3) m.Build = ""; });
        }), "ghost");
        var build = Btn(Row(Text((m.Build.Length > 0 ? "锁定 · " : "") + (result.Build?.Name ?? "选择流派"), 13, Aqua, true), Glyph("\uE70D", 11, Aqua).Sp(9)), PickBuild, "soft");
        var levelBtn = Btn(m.Level != null ? $"等级 {m.Level}" : "＋ 等级", () => Number("当前等级", m.Level, 1, 30, n => Edit(() => m.Level = n), "未确认可留空。"), "ghost");
        var line = Columns("a 1 * a", change.Sp(0, 0, 20), new Border { Background = Ink(Stroke), Height = 40 }.Mid(),
            selected.Sp(20, 0, 8), Row(levelBtn, strategy.Sp(0, 0, 4), build));
        var banner = Box(line, Surface, 14, 12, Stroke);
        banner.Padding = new(18, 13, 17, 13); banner.Background = Blend("#172A35", Surface);
        return banner;
    }
    private FrameworkElement? OwnedLinks(Pathway? path)
    {
        var wrap = new WrapPanel();
        foreach (var link in c.Links.Where(l => m.Owned.Contains(l.A) && m.Owned.Contains(l.B)))
        {
            var a = c.A[link.A]; var b = c.A[link.B];
            var missing = engine.Shop.Missing(a, m.Bag, path).Concat(engine.Shop.Missing(b, m.Bag, path)).Distinct().ToArray();
            var valid = !m.Owned.Any(x => engine.Clash(x, a.Id) || engine.Clash(x, b.Id));
            string note = !valid ? "机制冲突" : missing.Length > 0 ? "还缺 " + string.Join("、", missing.Select(i => c.I[i].Name)) : "已联动";
            var color = valid && missing.Length == 0 ? Aqua : Gold;
            var entry = Btn(Row(Pic(a.Icon, 21), Pic(b.Icon, 21).Sp(1, 0, 6), Text(link.Hint, 12, Txt, true), Text(note, 12, color).Sp(10)),
                () => Combo(link), "nav", $"{a.Name} ＋ {b.Name} · {note}。点击核对限制条件");
            wrap.Children.Add(Box(entry, Raised, 0, 8, null).Sp(0, 7, 8));
        }
        return wrap.Children.Count == 0 ? null : wrap;
    }
    private void EditOwned(int index)
    {
        var a = c.A[m.Owned[index]];
        Choose(a.Name, ["查看效果和联动", "纠正为其他海克斯", "从已选中移除"], -1, i =>
        {
            if (i == 0) Details(a);
            if (i == 1) PickAug(ownedIndex: index);
            if (i == 2) Edit(() => { m.Log.Insert(0, $"移除误选  {a.Name}"); m.Owned.RemoveAt(index); m.NextItem = null; });
        });
    }
    private FrameworkElement Blank(int position)
    {
        var hint = LastCandidates(position).Length > 0 ? "识别待确认，查看相似候选" : "名称、简称或拼音首字母";
        var body = Col(Glyph("\uE710", 26, Aqua).Sp(0, 0, 0, 12), Text("选择第 " + (position + 1) + " 张", 16, Txt, true),
            Text(hint, 12, Muted).Sp(0, 7));
        foreach (FrameworkElement child in body.Children) child.HorizontalAlignment = HorizontalAlignment.Center;
        var b = Btn(body, () => PickAug(position), "nav"); b.Height = 201; b.VerticalAlignment = VerticalAlignment.Stretch;
        return Box(b, Surface, 4, 12, Stroke);
    }
    private static FrameworkElement MeasureStat(string title, int? value, string color)
    {
        var num = Digits(value?.ToString() ?? "—", 27, value == null ? Muted : color);
        return Col(Text(title, 11.5, Sub), num.Sp(0, 0));
    }
    private static FrameworkElement Difficulty(int? value)
    {
        var bars = Row();
        for (int j = 1; j <= 5; j++)
        {
            var r = new Border
            {
                CornerRadius = new(1.5),
                Width = 7,
                Height = 7 + 2 * j,
                Background = Ink(j <= value ? Gold : "#324055"),
                VerticalAlignment = VerticalAlignment.Bottom
            };
            bars.Children.Add(r.Sp(0, 0, 3));
        }
        return Col(Text("成型难度", 11.5, Sub), bars.Sp(0, 9, 0, 9)).Tip(value.HasValue ? $"{value}/5 · 亮起越多越难成型" : "条件待确认");
    }
    private FrameworkElement Card(int slot, Rating rating, bool first)
    {
        var a = rating.Aug;
        var content = Col();
        var label = Row(Tag(a.Grade, Quality(a)), first ? Tag("首选").Sp(5) : null);
        var edit = Btn(Columns("a *", Pic(a.Icon, 43).Sp(0, 0, 10),
            Col(Text(a.Name, 15.5, Txt, true).Sp(0, 0, 0, 5), label)), () => PickAug(slot), "bare", a.Name + "\n" + a.Desc + "\n点击更换或纠错");
        edit.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        content.Children.Add(Columns("* a", edit, IconBtn("\uE946", () => Details(a), "查看详情与全部联动")));
        content.Children.Add(Columns("* * a", MeasureStat("当前评分", rating.Now, Aqua), MeasureStat("潜力评分", rating.Potential, Violet), Difficulty(rating.Difficulty)).Sp(0, 15, 4));
        content.Children.Add(Rule(9));
        if (rating.Warnings.Length > 0)
            content.Children.Add(Text(rating.Warnings[0], 12, Gold, true, true).Sp(0, 0, 0, 5));
        if (rating.Now == null && rating.Warnings.Length == 0)
            content.Children.Add(Text(m.Hero == 0 ? "选英雄后计算评分" : "评分依据不足", 12, Gold).Sp(0, 0, 0, 4));
        foreach (var p in rating.Active)
            content.Children.Add(LinkRow(p, true).Sp(0, 0, 0, 3));
        foreach (var p in rating.Pending)
            content.Children.Add(Text("待激活 · " + p.Other.Name + "  缺 " + string.Join(" / ", p.Needs.Select(i => c.I[i].Name)), 12, Gold).Tip(p.Text).Sp(0, 0, 0, 4));
        content.Children.Add(Text("后续联动", 11.5, Muted, true).Sp(0, 1, 0, 3));
        if (rating.Future.Length == 0) content.Children.Add(Text(m.Remaining == 0 ? "没有后续选择机会" : "暂无可达的已知联动", 12.5, Sub, true, true).Sp(0, 4));
        foreach (var p in rating.Future.Take(3)) content.Children.Add(LinkRow(p, false));
        var bottom = Col();
        if (a.NeedsItems)
        {
            int firstItem = rating.Missing.FirstOrDefault();
            int pic = firstItem > 0 ? firstItem : a.Requirements.SelectMany(x => x).FirstOrDefault(i => m.Bag.Contains(i), a.Reward);
            string line = firstItem == 0 ? "装备已满足" : (a.Id switch
            {
                1996 => "缺咒刃 · 推荐 ",
                1319 => "缺献祭 · 推荐 ",
                1318 => "缺凝滞 · 推荐 ",
                _ => "尚缺 "
            }) + string.Join("、", rating.Missing.Select(i => c.I[i].Name));
            var need = Columns("a *", c.I.TryGetValue(pic, out var it) ? Pic(it.Icon, 20, 4).Sp(0, 0, 6) : null, Text(line, 12, firstItem > 0 ? Gold : Aqua, true, true));
            bottom.Children.Add(need.Tip(a.Gate + "\n" + engine.Shop.Condition(a)).Sp(0, 8, 0, 0));
        }
        else if (engine.Shop.Boost(a.Id, engine.BuildOf(m), c.H.GetValueOrDefault(m.Hero)) is { } boost)
        {
            var (item, reason) = boost;
            bool owned = engine.Shop.Owns(m.Bag, item.Id);
            var link = Columns("a *", Pic(item.Icon, 20, 4).Sp(0, 0, 6), Text((owned ? "已搭配 " : "搭配 ") + item.Name, 12, owned ? Aqua : Sub, true));
            var button = Btn(link, () => ItemView(item), "bare", "可选搭配 · " + reason);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            bottom.Children.Add(button.Sp(0, 8));
        }
        var select = Btn("选了这张", () => { Edit(() => { m.Confirm(a.Id, c); ClearScan(); }); Notify("已记录「" + a.Name + "」，出装路线已更新。"); }, first ? "primary" : "default");
        var detail = Btn("详情", () => Details(a), "ghost");
        bottom.Children.Add(Columns("* a", select, detail.Sp(6)).Sp(0, 12));
        var card = Box(Docked(null, content, bottom), Surface, 15, 12, first ? "#3A998F" : Stroke);
        card.Background = Blend(first ? "#173639" : "#1B293B", Surface, 90);
        return card;
    }
    private FrameworkElement LinkRow(Partnership p, bool active)
    {
        string text = (active ? "已联动 · " : "") + p.Other.Name;
        string condition = p.Needs.Length > 0 ? " ＊" : "";
        var detail = p.Needs.Length == 0 ? "" : "\n需要 " + string.Join("、", p.Needs.Select(i => c.I[i].Name));
        var b = Btn(Columns("a * 1.25*", Pic(p.Other.Icon, 21).Sp(0, 0, 5), Text(text, 12.5, active ? Aqua : Txt),
            Text(p.Text + condition, 12.5, active ? Aqua : Sub).Sp(5)), () => Details(p.Other), "bare", text + " · " + p.Text + detail + "\n" + p.Other.Desc);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Height = 25; return b;
    }

    private void Explain() => ShowText("如何读懂推荐", "当前评分\n只评估选下这张后的可用收益。依赖特定装备的效果，在你买到相应装备前不会计入。分数是本地启发式估计，不表示胜率。\n\n潜力评分\n在当前模式资料、剩余选择次数和装备栏限制下，查找可达的已知组合。默认按常规四次选择估计，在「后续」中可调整。\n\n成型难度\n亮起条数越多，代表还缺的海克斯、装备或金币越多。＊ 表示联动另有装备门槛。\n\n首选\n只在本地规划页为三个完整、可评分且无并列的选项标出策略偏好。资料不够时不强行排序。点击卡片上的详情可查看依据。\n\n数据范围\n使用 KIWI 的中文条目与本地整理的路线。未实测的联动属于机制推断。技能限定、热更新、任务进度请以游戏为准。");
}
