using System.Windows.Controls.Primitives;

namespace HexMate;

public sealed partial class Shell
{
    private FrameworkElement Library()
    {
        var input = Input(search); searchBoxes["page"] = input;
        var toolbar = SearchBox(input, screen == 4 ? "搜索两张海克斯中的任意一张或效果短语" : "输入名称、拼音首字母、属性或效果");
        var choices = screen switch
        {
            1 => new[] { "全部", "物理", "法强", "坦度", "辅助", "特效" },
            2 => ["全部", "白银", "黄金", "棱彩", "依赖装备"],
            3 => ["全部", "可购买", "攻击力", "法强", "生命值", "鞋子", "奖励 / 转化"],
            _ => ["全部组合", "已收藏", "本局相关"]
        };
        var row = Row();
        for (int i = 0; i < choices.Length; i++)
        {
            int idx = i;
            row.Children.Add(Btn(choices[i], () => { filter = idx; Render(); }, filter == i ? "chosen" : "ghost").Sp(0, 0, 6));
        }
        var count = Text("", 12, Muted);
        var grid = new UniformGrid { Columns = screen == 4 ? 2 : 3, VerticalAlignment = VerticalAlignment.Top };
        var scroll = Scroll(grid);
        var foot = Columns("* a", row, count).Sp(0, 12, 8, 13);
        var content = Docked(Col(toolbar, foot), scroll);
        void RenderRows()
        {
            var q = search = input.Text;
            grid.Children.Clear();
            List<Action> builders = [];
            if (screen == 4)
            {
                var names = Catalog.Find(c.Augments, q).Select(a => a.Id).ToHashSet();
                foreach (var l in c.Links.Where(l => (filter == 0 || filter == 1 && favorites.Contains(l.Key) || filter == 2 && (m.Owned.Contains(l.A) || m.Owned.Contains(l.B)))
                       && (names.Contains(l.A) || names.Contains(l.B) || l.Hint.Contains(q))))
                    builders.Add(() => grid.Children.Add(LinkTile(l).Sp(0, 0, 10, 10)));
            }
            else
            {
                IEnumerable<Entry> data = screen switch
                {
                    1 => c.Heroes.Where(h => filter == 0 || c.B[h.Build].Tags.Contains(choices[filter])),
                    2 => c.Augments.Where(a => filter == 0 || filter == 4 && a.NeedsItems || filter == a.Quality + 1),
                    _ => c.Items.Where(i => filter switch { 0 => true, 1 => i.Shop, 6 => !i.Shop, _ => i.Tags.Contains(new[] { "", "", "Damage", "SpellDamage", "Health", "Boots" }[filter]) })
                };
                foreach (var item in Catalog.Find(data, q))
                    builders.Add(() => grid.Children.Add(Tile(item).Sp(0, 0, 10, 10)));
            }
            count.Text = $"{builders.Count} 项";
            grid.Columns = builders.Count == 0 ? 1 : screen == 4 ? 2 : 3;
            if (builders.Count == 0) grid.Children.Add(Empty("暂无匹配内容", "可切换分类、删减搜索词，或先收藏感兴趣的组合。"));
            foreach (var add in builders) add();
            scroll.ScrollToTop();
        }
        var delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        delay.Tick += (_, _) => { delay.Stop(); if (input.IsLoaded) RenderRows(); };
        input.TextChanged += (_, _) => { delay.Stop(); delay.Start(); };
        RenderRows();
        string description = screen switch
        {
            1 => "查英雄默认玩法、特色机制和出装。点击卡片可以设为当前英雄。",
            2 => "按品质与装备条件筛选，查看联动与当前构筑下的双评分。",
            3 => "查看合成组件、价格、关联海克斯，奖励与转化装备单独标识。",
            _ => "共 " + c.Links.Length + " 条本地组合提示。点星标收藏，点卡片查看联动条件。"
        };
        return Layout(tabs[screen], description, content, null, false);
    }
    private FrameworkElement Tile(Entry e)
    {
        var (label, info, color) = e switch
        {
            Hero h => (c.B[h.Build].Name, h.Title + "  ·  " + h.Code, Ice),
            Augment a => (a.Grade, a.Desc, Quality(a)),
            Item i => (i.Shop ? i.Price + " 金币" : "奖励 / 转化", i.Desc, Gold),
            _ => ("", "", Sub)
        };
        var body = Columns("a *", Pic(e.Icon, 43, 8).Sp(0, 0, 12),
            Col(Columns("* a", Text(e.Name, 14, Txt, true).Sp(0, 0, 5), Tag(label, color)), Text(info, 12, Sub).Sp(0, 6)).Mid());
        var tile = Btn(body, () =>
        {
            if (e is Hero h) HeroView(h);
            if (e is Augment a) Details(a);
            if (e is Item i) ItemView(i);
        }, "nav", e.Name + "\n" + info);
        tile.Padding = new(14, 16, 14, 16); tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return Box(tile, Surface, 0, 10);
    }
    private FrameworkElement LinkTile(Link l)
    {
        var a = c.A[l.A]; var b = c.A[l.B];
        var card = Btn(Columns("a *", Row(Pic(a.Icon, 36), Glyph("\uE710", 11, Muted).Sp(4, 0, 4), Pic(b.Icon, 36)).Sp(0, 0, 12),
            Col(Text(l.Hint, 15, Aqua, true), Text(a.Name + " ＋ " + b.Name, 12.5, Sub).Sp(0, 6))), () => Combo(l), "nav", a.Name + " ＋ " + b.Name);
        card.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var fav = Btn(Text(favorites.Contains(l.Key) ? "★" : "☆", 21, Gold), () =>
        {
            if (!favorites.Add(l.Key)) favorites.Remove(l.Key);
            store.Put("favorites", favorites); Render();
        }, "ghost", "收藏或取消收藏");
        return Box(Columns("* a", card, fav), Surface, 7);
    }
    private void Combo(Link l)
    {
        var a = c.A[l.A]; var b = c.A[l.B];
        var info = Col(Text(l.Hint, 21, Aqua, true), Text("本地机制推断 · 实际触发受英雄技能与游戏版本影响", 12, Muted).Sp(0, 6));
        var dlg = Popup("联动组合", 630, 520);
        foreach (var aug in new[] { a, b })
        {
            var row = Col(Row(Text(aug.Name, 15, Txt, true), Tag(m.Owned.Contains(aug.Id) ? "已拥有" : "待获得", m.Owned.Contains(aug.Id) ? Aqua : Sub).Sp(10)),
                Text(aug.Desc, 13, Sub, false, true).Sp(0, 6));
            if (aug.NeedsItems) row.Children.Add(Text("装备条件  " + engine.Shop.Condition(aug), 12.5, Gold, false, true).Sp(0, 6));
            var btn = Btn(Columns("a *", Pic(aug.Icon, 45).Sp(0, 0, 12), row), () => { dlg.Close(); Details(aug); }, "nav");
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            info.Children.Add(Box(btn, Surface, 7).Sp(0, 15));
        }
        var missing = new[] { a, b }.Where(x => !m.Owned.Contains(x.Id)).Select(x => x.Name);
        var summary = missing.Any() ? "尚缺 " + string.Join("、", missing) : "两张海克斯已拥有，请核对触发与装备条件";
        dlg.Content = Docked(null, Scroll(info), Columns("* a", Text(summary, 13, Sub, false, true), Btn("关闭", dlg.Close, "primary")).Sp(0, 14)).Sp(22, 22, 22, 20);
        dlg.ShowDialog();
    }
    private void HeroView(Hero h)
    {
        var dlg = Popup(h.Title, 660, 570);
        var test = new Match { Hero = h.Id };
        var analysis = engine.Evaluate(test);
        var body = Col(EntryTitle(h, h.Title + "   ·   " + h.Code), Rule(), Text("默认玩法 · " + c.B[h.Build].Name, 16, Aqua, true),
            Text("特点   " + string.Join("、", h.Tags.Concat(c.B[h.Build].Tags).Distinct()), 13, Sub, false, true).Sp(0, 8));
        var icons = Row();
        foreach (var p in analysis.Route.Path)
            icons.Children.Add(Btn(Pic(p.Item.Icon, 39, 7), () => { dlg.Close(); ItemView(p.Item); }, "bare", p.Item.Name).Sp(0, 0, 9));
        body.Children.Add(icons.Sp(0, 15));
        body.Children.Add(Text("适配思路 · 默认路线，未计入本局装备", 15, Txt, true).Sp(0, 25, 0, 12));
        foreach (var r in c.Augments.Select(a => engine.Rate(a, test)).Where(a => a.Now != null && a.Warnings.Length == 0).OrderByDescending(a => a.Rank).Take(5))
        {
            var b = Btn(Columns("a * a", Pic(r.Aug.Icon, 26).Sp(0, 0, 10), Text(r.Aug.Name, 13, Txt, true), Text(string.Join(" · ", r.Reasons.Take(1)), 12, Sub)), () => { dlg.Close(); Details(r.Aug); }, "nav");
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch; body.Children.Add(b);
        }
        dlg.Content = Docked(null, Scroll(body), Columns("* a", null, Btn("设为当前英雄", () => { dlg.Close(); if (m.Demo) NewMatch(h.Id); else Edit(() => { m.Hero = h.Id; m.Build = ""; }); }, "primary")).Sp(0, 13)).Sp(23, 20, 23, 20);
        dlg.ShowDialog();
    }
    private static FrameworkElement EntryTitle(Entry e, string label) => Columns("a *", Pic(e.Icon, 53, 8).Sp(0, 0, 14), Col(Text(e.Name, 20, Txt, true), Text(label, 13, Muted).Sp(0, 4)));
    private void ItemView(Item item)
    {
        var dlg = Popup(item.Name, 640, 536);
        var body = Col(EntryTitle(item, item.Shop ? item.Price + " 金币" : "任务奖励或自动转化，不能直接购买"),
            Text(item.Desc.Length == 0 ? "具体效果请以游戏为准。" : item.Desc, 14, Sub, false, true).Sp(0, 16), Rule());
        if (item.Parts.Length > 0)
        {
            var row = new WrapPanel();
            foreach (int id in item.Parts)
            {
                var component = c.I[id];
                row.Children.Add(Btn(Row(Pic(component.Icon, 26, 4).Sp(0, 0, 8), Text(component.Name + "  " + component.Price, 13)),
                    () => { dlg.Close(); ItemView(component); }, "default").Sp(0, 0, 7, 6));
            }
            body.Children.Add(Text("合成组件", 15, Txt, true).Sp(0, 0, 0, 10));
            body.Children.Add(row);
        }
        var relevant = c.Augments.Where(a => a.Reward == item.Id || a.Requirements.Any(g => g.Contains(item.Id))).ToList();
        body.Children.Add(Text("关联海克斯", 15, Txt, true).Sp(0, 12, 0, 8));
        if (relevant.Count == 0) body.Children.Add(Text("暂无指定该装备的已收录条件。", 13, Muted));
        foreach (var a in relevant)
        {
            var b = Btn(Columns("a *", Pic(a.Icon, 30).Sp(0, 0, 9), Col(Text(a.Name, 14), Text(a.Gate, 12, Sub, false, true).Sp(0, 4))), () => { dlg.Close(); Details(a); }, "nav");
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch; body.Children.Add(b);
        }
        var purchase = Btn("设为下一件", () => { dlg.Close(); Edit(() => m.NextItem = item.Id); }, "primary");
        purchase.IsEnabled = item.Shop && !engine.Shop.Owns(m.Bag, item.Id);
        var plus = Btn("背包里已有", () =>
        {
            if (m.Bag.Count >= 6) { dlg.Close(); Notify("背包已满，请先更换或移除。", true); return; }
            dlg.Close(); Edit(() => m.Bag.Add(item.Id));
        });
        dlg.Content = Docked(null, Scroll(body), Columns("* a a", null, plus.Sp(0, 0, 8), purchase).Sp(0, 14)).Sp(24, 20, 24, 20);
        dlg.ShowDialog();
    }
    private void Details(Augment a)
    {
        var dlg = Popup("海克斯详情", 700, 733);
        var r = engine.Rate(a, m);
        var body = Col(Columns("* a", EntryTitle(a, a.Grade + "   ·   " + (m.Owned.Contains(a.Id) ? "已拥有" : "强化符文")),
           Row(MeasureStat("当前", r.Now, Aqua).Sp(0, 0, 24), MeasureStat("潜力", r.Potential, Violet).Sp(0, 0, 24), Difficulty(r.Difficulty))),
            Text(a.Desc, 14, Txt, false, true).Sp(0, 13), Rule());
        foreach (var w in r.Warnings) body.Children.Add(Text(w, 13, Gold, true, true).Sp(0, 0, 0, 6));
        body.Children.Add(Text("评分依据", 15, Txt, true));
        body.Children.Add(Text(r.Reasons.Length > 0 ? string.Join("  ·  ", r.Reasons) : "当前未发现额外匹配特征。", 13, Sub, false, true).Sp(0, 6));
        if (a.NeedsItems)
        {
            var gates = Col(Text(a.Gate, 14, Gold, true, true), Text("每行满足一项，同一行任选其一。", 12, Muted).Sp(0, 5));
            foreach (var g in a.Requirements)
            {
                var wrap = new WrapPanel();
                foreach (var id in g)
                {
                    var it = c.I[id];
                    var b = Btn(Row(Pic(it.Icon, 24, 5).Sp(0, 0, 6), Text(it.Name, 12.5)), () => { dlg.Close(); ItemView(it); }, m.Bag.Contains(id) ? "chosen" : "default");
                    wrap.Children.Add(b.Sp(0, 5, 6, 0));
                }
                gates.Children.Add(wrap);
            }
            body.Children.Add(Box(gates, Surface, 13).Sp(0, 12));
        }
        if (engine.Shop.Boost(a.Id, engine.BuildOf(m), c.H.GetValueOrDefault(m.Hero)) is { } boost)
        {
            var b = Btn(Columns("a *", Pic(boost.Item.Icon, 33, 6).Sp(0, 0, 12),
                Col(Text("可选搭配 · " + boost.Item.Name, 13.5, Aqua, true), Text(boost.Reason, 12, Sub).Sp(0, 4))), () => { dlg.Close(); ItemView(boost.Item); }, "nav");
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            body.Children.Add(Box(b, Raised, 6).Sp(0, 10));
        }
        body.Children.Add(Text("全部关联 · " + c.Graph[a.Id].Count, 15, Txt, true).Sp(0, 18, 0, 7));
        foreach (var l in c.Graph[a.Id].OrderByDescending(l => m.Owned.Contains(l.Other(a.Id))))
        {
            var other = c.A[l.Other(a.Id)];
            string status = r.Active.Any(x => x.Other.Id == other.Id) ? "已联动" : r.Pending.Any(x => x.Other.Id == other.Id) ? "还需装备" : r.Future.Any(x => x.Other.Id == other.Id) ? "后续可选" : "资料参考";
            var btn = Btn(Columns("a * * a", Pic(other.Icon, 26).Sp(0, 0, 7), Text(other.Name, 13.5, Txt, true), Text(l.Hint, 13, Sub), Tag(status, status == "已联动" ? Aqua : Muted)), () => { dlg.Close(); Combo(l); }, "nav");
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            body.Children.Add(btn);
        }
        body.Children.Add(Text("KIWI  " + c.Patch + "  ·  中文效果来自 CommunityDragon，联动为本地规则推断，未逐条实测。", 12, Muted, false, true).Sp(0, 14));
        var owned = Btn("加入已选", () => { dlg.Close(); Edit(() => { m.Owned.Add(a.Id); m.NextItem = null; }); }, "primary");
        owned.IsEnabled = !m.Owned.Contains(a.Id) && m.Owned.Count < 12;
        var next = Btn("放入三选一", () =>
        {
            dlg.Close(); Choose("放到哪个位置", m.Choices.Select((x, i) => $"第 {i + 1} 张  ·  " + (c.A.GetValueOrDefault(x)?.Name ?? "空位")).ToArray(), -1,
            i => Edit(() => { for (int k = 0; k < 3; k++) if (m.Choices[k] == a.Id) m.Choices[k] = 0; m.Choices[i] = a.Id; }));
        });
        next.IsEnabled = !m.Owned.Contains(a.Id);
        var footer = Columns("a * a a", Btn("AI 深度分析", () => { dlg.Close(); DeepDive(a); }, "ghost"), null, next.Sp(0, 0, 9), owned);
        dlg.Content = Docked(null, Scroll(body), footer.Sp(0, 14)).Sp(22, 21, 20, 18);
        dlg.ShowDialog();
    }
}
