using Microsoft.Win32;
namespace HexMate;

public sealed partial class Shell
{
    private FrameworkElement Records()
    {
        var list = Col();
        foreach (var row in store.History())
        {
            var snapshot = row.Value; snapshot.Fix(c);
            if (!c.H.TryGetValue(snapshot.Hero, out var hero)) continue;
            var card = Col(Columns("a * a", Pic(hero.Icon, 41, 7).Sp(0, 0, 12), Col(Text(hero.Name, 16, Txt, true),
                Text(row.Created + "  ·  " + engine.BuildOf(snapshot)?.Name, 12, Sub).Sp(0, 3)),
                Row(Btn("载入练习", () =>
                {
                    if (!Ask("载入练习", "将用该记录替换当前画面。可按 Ctrl+Z 恢复。练习不会写入历史。", "载入")) return;
                    ClearScan(); Edit(() => { m = snapshot.Copy(); m.Demo = true; });
                }, "soft"), Btn("删除", () =>
                {
                    if (Ask("删除本局记录", "这条历史记录将从本地删除。", "删除")) { store.Delete(row.Id); Render(); }
                }, "ghost"))));
            var chips = new WrapPanel();
            foreach (var id in snapshot.Owned) chips.Children.Add(Tag(c.A[id].Name, Quality(c.A[id])).Sp(0, 6, 6));
            foreach (var id in snapshot.Bag) chips.Children.Add(Pic(c.I[id].Icon, 28, 5).Sp(5, 6).Tip(c.I[id].Name));
            card.Children.Add(chips.Sp(0, 7));
            foreach (var log in snapshot.Log.AsEnumerable().Reverse()) card.Children.Add(Text(log, 12, Sub, false, true).Sp(0, 6));
            list.Children.Add(Box(card).Sp(0, 0, 0, 11));
        }
        if (list.Children.Count == 0) list.Children.Add(Empty("还没有对局记录", "选择自己的英雄并记录海克斯或装备，开始下一局时自动保存。示例不会写入记录。", "\uE81C"));
        return Layout("对局记录", "仅保存在这台电脑上，保留最近 100 局。", list, Btn(opt.SaveMatches ? "自动保存已开" : "自动保存已关", () => { opt.SaveMatches = !opt.SaveMatches; Save(); Render(); }, opt.SaveMatches ? "soft" : "default"));
    }

    private FrameworkElement Knowledge()
    {
        FrameworkElement Stat(string label, string count, string color) => Box(Col(Text(label, 13, Sub), Digits(count, 28, color).Sp(0, 5)));
        var prior = store.Get<Link[]?>("previous." + c.Patch, null);
        var rollback = Btn("回到上一版", () =>
        {
            if (prior != null && Ask("恢复上一版规则", "保留当前版本，下次仍可切换回来。", "恢复"))
                Publish(prior);
        });
        rollback.IsEnabled = prior != null;
        var view = Col(
            Columns("* 10 * 10 * 10 *", Stat("英雄", c.Heroes.Length.ToString(), Aqua), null,
                Stat("海克斯", c.Augments.Length.ToString(), Violet), null, Stat("可购装备", c.Items.Count(i => i.Shop).ToString(), Gold), null,
                Stat("联动提示", c.Links.Length.ToString(), Ice)),
            Box(Col(Head("本地数据与规则", "基础资料已随程序一起安装，首次使用不用下载。", Tag(c.Patch + " · " + c.Mode)),
                Rule(), Text($"收录 {c.Items.Count(i => !i.Shop)} 条奖励及转化装备、{c.Augments.Count(a => a.NeedsItems)} 条指定装备条件。海克斯按常规 KIWI 数据筛选，未混入其他候选池。", 13, Sub, false, true),
                Text("联动提示来自效果文本与人工整理的机制推断，尚未逐条实测。规则、数值或可购买范围可能与国服热更新不同。", 13, Sub, false, true).Sp(0, 8),
                Text("基础资料更新请换用新版程序。下方导入只修改联动说明和配对，不更新游戏版本。", 13, Gold, false, true).Sp(0, 8))).Sp(0, 16),
            Box(Col(Head("我的联动规则", "导入前会核对模式、版本和重复配对。确认后只在本机生效。"),
                Row(Btn("新增或修改", RuleEditor, "primary").Sp(0, 0, 9), Btn("导出 JSON", Export).Sp(0, 0, 9), Btn("导入并检查", Import).Sp(0, 0, 9), rollback.Sp(0, 0, 9),
                Btn("恢复内置", () => { if (Ask("恢复内置联动", "本地配对将替换为随程序提供的版本。", "恢复")) Publish(original); }, "ghost")).Sp(0, 16))).Sp(0, 14),
            Box(Col(Head("数据出处与声明", null, Btn("第三方许可", () =>
            {
                using var input = new StreamReader(Catalog.Resource("Notices.txt"));
                ShowText("第三方许可", input.ReadToEnd());
            }, "ghost")),
                Text("英雄与装备来自 Riot Data Dragon。海克斯、图标和效果说明来自 CommunityDragon 的 KIWI 数据与简体中文资源。游戏资产及相关商标归 Riot Games 所有。", 13, Sub, false, true).Sp(0, 10),
                Text("海克斯搭档是非官方、非商业的玩家工具。Riot Games 未认可或赞助本项目。", 13, Txt, false, true).Sp(0, 9),
                Text("海克斯搭档 was created under Riot Games' “Legal Jibber Jabber” policy using assets owned by Riot Games. Riot Games does not endorse or sponsor this project.", 12, Muted, false, true).Sp(0, 7),
                Text("数据标识  " + c.Content, 11.5, Muted, false, true).Sp(0, 10))).Sp(0, 14));
        return Layout("知识库", "查看内置资料、维护联动与恢复上一版。", view);
    }
    private void Export()
    {
        var dlg = new SaveFileDialog { FileName = "海克斯搭档-联动-" + c.Patch + ".json", Filter = "联动数据|*.json" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var json = new JsonSerializerOptions(Catalog.Json) { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(new LinkSnapshot(c.Patch, c.Mode, c.Links), json));
            Notify("已导出联动数据，不包含密钥、对局或截图。");
        }
        catch (IOException) { Notify("导出失败，请换一个可写目录。", true); }
    }
    private void Publish(Link[] links)
    {
        try { store.Publish(c, links); revision++; Render(); Notify("联动规则已更新，上一版可以恢复。"); }
        catch (Exception ex) { Notify("未能应用改动，原版本已保留。" + ex.Message, true); }
    }
    private void Import()
    {
        var dlg = new OpenFileDialog { Filter = "联动数据|*.json", Title = "选择导出的联动文件" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dlg.FileName).Length > 2_000_000) throw new InvalidDataException();
            var snap = JsonSerializer.Deserialize<LinkSnapshot>(File.ReadAllText(dlg.FileName), Catalog.Json);
            if (snap?.Mode != c.Mode || snap.Patch != c.Patch || snap.Links.Length is 0 or > 2500)
                throw new InvalidDataException("不匹配的模式、版本或数量");
            var copy = Catalog.Load();
            copy.SetLinks(snap.Links);
            var old = c.Links.ToDictionary(l => l.Key, l => l.Hint);
            int adds = copy.Links.Count(l => !old.ContainsKey(l.Key));
            int changes = copy.Links.Count(l => old.ContainsKey(l.Key) && old[l.Key] != l.Hint);
            int drops = old.Count + adds - copy.Links.Length;
            if (Ask("核对联动变更", $"版本 {snap.Patch}，共 {copy.Links.Length} 组。新增 {adds} 组，修改 {changes} 组，移除 {drops} 组。\n请确认文件来源可靠，效果将基于导入内容重新计算。", "确认替换")) Publish(copy.Links);
        }
        catch (Exception) { Notify("文件无效或版本不符。原数据未改动。", true); }
    }
    private void RuleEditor()
    {
        int a = 0;
        Pick("选择第一个海克斯", c.Augments, x => a = x.Id, "输入海克斯名称");
        if (a == 0) return;
        int b = 0;
        Pick("选择与其联动的海克斯", c.Augments.Where(x => x.Id != a), x => b = x.Id, "输入海克斯名称");
        if (b == 0) return;
        if (engine.Clash(a, b)) { Notify("这两项存在已知机制冲突。", true); return; }
        var pair = c.Graph[a].FirstOrDefault(x => x.Other(a) == b);
        var dlg = Popup("编辑联动短语", 510, 268);
        var field = Input(pair?.Hint ?? ""); field.MaxLength = 36;
        var action = Btn("保存到本地", () =>
        {
            string hint = field.Text.Trim();
            if (hint.Length == 0) { field.Focus(); return; }
            dlg.Close(); Publish([.. c.Links.Where(l => l != pair), new(a, b, hint)]);
        }, "primary");
        dlg.Content = Docked(Col(Text(c.A[a].Name + " ＋ " + c.A[b].Name, 17, Txt, true),
            Text("填写效果短语，建议 12 字以内。保存后会影响本地评分。", 13, Sub).Sp(0, 10), field.Sp(0, 11)),
            new Grid(), Columns("a * a", pair == null ? null : Btn("移除此组", () => { dlg.Close(); if (Ask("移除联动", pair.Hint, "移除")) Publish(c.Links.Where(x => x != pair).ToArray()); }, "danger"), null, action)).Sp(22, 22, 22, 18);
        dlg.ShowDialog();
    }
}
