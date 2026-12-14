namespace HexMate;

public sealed partial class Shell
{
    private FrameworkElement Equipment(Analysis analysis)
    {
        var route = analysis.Route;
        var box = Col();
        var trigger = Btn(Row(Text(ThreatNames[(int)m.Threat], 12.5, Sub), Glyph("\uE70D", 11).Sp(7)), () =>
            Choose("对方阵容的主要威胁", ThreatNames, (int)m.Threat, i => Edit(() => m.Threat = (Threat)i)), "ghost");
        var money = Btn(Row(Glyph("\uE7BF", 15, Gold).Sp(0, 0, 7), Text(m.Gold == null ? "输入金币" : $"{m.Gold:N0} 金币", 13, Gold, true)),
            () => Number("当前金币", m.Gold, 0, 99999, n => Edit(() => m.Gold = n)), "default");
        box.Children.Add(Columns("a * a", Text("装备推荐", 17, Txt, true).Sp(0, 0, 15), Bag(), Row(trigger.Sp(0, 0, 9), money, Btn("完整路线  ›", () => RouteDialog(route), "ghost").Sp(7))));
        box.Children.Add(Rule(12));
        if (route.Buy is Purchase buy)
        {
            var first = route.Path[0];
            var title = Row(Text(first.Item.Name, 17, Txt, true), Tag(first.Tier, first.Tier == "机制必需" ? Gold : Aqua).Sp(9));
            var target = Col(title, Text(first.Why, 12, Sub, false, true).Sp(0, 5, 10));
            var pic = Btn(Pic(first.Item.Icon, 47, 8), () => ItemView(first.Item), "bare", first.Item.Desc);
            var price = Col(Text("合成还需", 12, Muted), Text($"{buy.Cost:N0} 金币", 15, Gold, true).Sp(0, 5));
            var afford = Col(Text("这次可买", 12, Muted).Sp(0, 0, 0, 4));
            if (buy.Steps.Length > 0)
            {
                var step = buy.Steps[0];
                string caption = buy.Steps.Length > 1 ? $"{step.Item.Name} 等 {buy.Steps.Length} 件" : step.Item.Name;
                var buyButton = Btn(Row(Pic(step.Item.Icon, 23, 5).Sp(0, 0, 6), Text(caption, 13, Aqua, true)), () => ApplySteps(buy), "bare", "点击确认背包变化。不会操作游戏。");
                afford.Children.Add(buyButton);
            }
            else afford.Children.Add(Text(buy.Blocked ? "栏位不足" : m.Gold == null ? "待确认金币" : $"还差 {buy.Gap:N0} 金币", 13, Sub, true));
            var progress = Row();
            foreach (var part in route.Path.Take(6))
            {
                if (progress.Children.Count > 0) progress.Children.Add(Glyph("\uE76C", 8, Muted).Sp(4, 0, 4));
                progress.Children.Add(Btn(Pic(part.Item.Icon, 29, 5), () => ItemView(part.Item), "bare", $"{part.Item.Name} · {part.Tier}\n{part.Why}"));
            }
            box.Children.Add(Columns("a 1.65* 100 1* a", pic.Sp(0, 0, 12), target.Mid(), price.Mid(), afford.Mid(), progress.Mid()));
        }
        else
        {
            var note = route.Notes.FirstOrDefault() ?? (m.Hero == 0 ? "选择英雄或添加已选海克斯，即可查看路线。" : "当前路线已完成，可手动指定下一件。");
            box.Children.Add(Columns("* a", Text(note, 13, Sub, false, true), Btn("指定目标", () => PickItem(goal: true), "soft")));
        }
        if (route.Buy != null && route.Notes.Length > 0)
            box.Children.Add(Text(string.Join("  ·  ", route.Notes.Take(2)), 12, Gold, false, true).Sp(0, 8));
        return Box(box, Surface, 16);
    }

    private FrameworkElement Bag()
    {
        var slots = Row(Text("背包", 12, Muted).Sp(0, 0, 8));
        for (int j = 0; j < 6; j++)
        {
            int idx = j;
            var item = j < m.Bag.Count ? c.I[m.Bag[j]] : null;
            var place = Box(item == null ? Glyph("\uE710", 12, Muted) : Pic(item.Icon, 28, 5), Bg, 0, 6, Stroke);
            place.Width = 30; place.Height = 30;
            var button = Btn(place, () => { if (item != null) EditBag(idx); else PickItem(); }, "bare", item == null ? "补充已拥有的装备" : item.Name + " · 查看、更换或移除");
            slots.Children.Add(button.Sp(0, 0, 5));
        }
        return slots.Mid();
    }

    private void EditBag(int idx)
    {
        var item = c.I[m.Bag[idx]];
        Choose(item.Name, ["查看效果与合成路径", "更换这件装备", "已经卖出或移除"], -1, i =>
        {
            if (i == 0) ItemView(item);
            if (i == 1) PickItem(idx);
            if (i == 2)
            {
                var updated = m.Bag.ToList(); updated.RemoveAt(idx);
                var risk = m.Owned.Select(id => c.A[id]).Where(a =>
                    engine.Shop.Missing(a, m.Bag, null).Length < engine.Shop.Missing(a, updated, null).Length).Select(a => a.Name).ToList();
                if (risk.Count > 0 && !Ask("会中断装备联动", "该装备关联 " + string.Join("、", risk) + "。移除后需重新满足条件。", "从背包移除")) return;
                Edit(() => { m.Bag = updated; m.NextItem = null; }); Notify("背包已更新，金币请按游戏实际数值修正。");
            }
        });
    }
    private void ApplySteps(Purchase p)
    {
        string name = string.Join("、", p.Steps.Select(s => s.Item.Name));
        string desc = $"确认已经在游戏中购买 {name}？\n助手将更新本地背包，扣除 {p.Steps.Sum(s => s.Cost):N0} 金币，余额 {p.Left:N0}。不会操作游戏。";
        if (!Ask("同步已购买装备", desc, "我已购买")) return;
        Edit(() =>
        {
            foreach (var step in p.Steps) m.Bag = [.. Shop.After(m.Bag, step)];
            m.Gold = p.Left;
        });
    }
    private void RouteDialog(Route route)
    {
        var dlg = Popup("购买计划", 730, 735);
        var list = Col();
        if (route.Buy is Purchase p)
        {
            var steps = Col(Text($"{p.Target.Name}   ·   总价 {p.Target.Price:N0}", 18, Txt, true),
                Text($"已有组件抵扣 {p.Credit:N0}，合成还需 {p.Cost:N0} 金币。" + (p.Gap.HasValue ? (p.Gap == 0 ? "当前金币已足够。" : $"还差 {p.Gap:N0}。") : "金币未知。"), 13, Gold, false, true).Sp(0, 7));
            if (p.Steps.Length > 0)
            {
                foreach (var step in p.Steps) steps.Children.Add(Row(Pic(step.Item.Icon, 25, 5).Sp(0, 0, 8),
                    Text($"{step.Item.Name}    {step.Cost:N0} 金币", 13), Text(step.Consumes.Length == 0 ? "" : "   合并 " + string.Join("、", step.Consumes.Select(i => c.I[i].Name)), 12, Sub)).Sp(0, 9));
                steps.Children.Add(Columns("* a", Text($"本次购买后还剩 {p.Left:N0} 金币", 13, Sub), Btn("确认已购入", () => { dlg.Close(); ApplySteps(p); }, "soft")).Sp(0, 12));
            }
            else if (m.Gold != null) steps.Children.Add(Text("暂时买不了下一件，建议继续攒金币。", 13, Sub).Sp(0, 9));
            list.Children.Add(Box(steps).Sp(0, 0, 0, 13));
        }
        foreach (var note in route.Notes) list.Children.Add(Text(note, 13, Gold, false, true).Sp(0, 0, 0, 9));
        void AddList(string label, RouteItem[] rows)
        {
            if (rows.Length == 0) return;
            list.Children.Add(Text(label, 15, Txt, true).Sp(0, 7, 0, 10));
            int n = 1;
            foreach (var row in rows)
            {
                var b = Btn(Columns("28 a * a", Text((n++).ToString("00"), 12, Muted), Pic(row.Item.Icon, 38, 6).Sp(0, 0, 12),
                    Col(Row(Text(row.Item.Name, 14, Txt, true), Tag(row.Tier).Sp(9)), Text(row.Why, 12, Sub, false, true).Sp(0, 5, 16)), Text(row.Item.Price + " 金币", 13, Gold)),
                    () => { dlg.Close(); ItemView(row.Item); }, "nav");
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                list.Children.Add(b.Sp(0, 0, 7, 5));
            }
        }
        AddList("计划顺序", route.Path); AddList("备选与取舍", route.Alternatives);
        if (list.Children.Count == 0) list.Children.Add(Empty("未设置构筑", "先选择英雄、补充已选海克斯或指定目标。"));
        var footer = Columns("a * a a", Btn("切换流派", () => { dlg.Close(); PickBuild(); }), null,
            m.NextItem != null ? Btn("恢复自动路线", () => { dlg.Close(); Edit(() => m.NextItem = null); }, "ghost").Sp(0, 0, 7) : null,
            Btn("指定目标装备", () => { dlg.Close(); PickItem(goal: true); }, "primary"));
        dlg.Content = Docked(Head("购买计划", "可点击任意装备查看详情，游戏内请自行购买。").Sp(0, 0, 0, 17), Scroll(list), footer.Sp(0, 16)).Sp(23, 20, 22, 20);
        dlg.ShowDialog();
    }
}
