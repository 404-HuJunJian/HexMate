namespace HexMate;

public sealed partial class Shell
{
    private FrameworkElement Toggle(string title, string description, bool value, Action<bool> action, bool enabled = true)
    {
        var b = Btn(value ? "已开启" : "已关闭", () => { action(!value); Save(); Render(); }, value ? "soft" : "default");
        b.Width = 85; b.IsEnabled = enabled;
        return Columns("* a", Col(Text(title, 14, enabled ? Txt : Muted, true),
            Text(description, 12.5, Muted, false, true).Sp(0, 4, 18)), b).Sp(0, 8, 0, 8);
    }
    private FrameworkElement Settings()
    {
        var top = Col(Head("本机对局连接", "可选功能 · 默认关闭，手动模式始终可用", Tag(liveLabel)),
            Toggle("读取本局英雄、等级、金币和背包", "只访问 127.0.0.1:2999。仅接收 KIWI 模式，接口不支持时可手动输入。连接后会用游戏状态更新本地对局。",
                opt.EnableLive, on => { opt.EnableLive = on; StartWatch(); }),
            Toggle("识别前台游戏的三选一画面", "仅在连接到对局、游戏位于前台时，在本机匹配可见卡片。无法确认选择时请手动记录。",
                opt.WatchCards, on => opt.WatchCards = on, opt.EnableLive),
            Toggle("识别商店并显示出装便签", "通过中文 OCR 查找商店文字，可能增加资源消耗。",
                opt.ShowOnShop, on => opt.ShowOnShop = on, opt.EnableLive),
            Toggle("死亡期间显示便签", "依赖本机接口的阵亡状态。", opt.ShowOnDeath, on => opt.ShowOnDeath = on, opt.EnableLive),
            Toggle("精简出装路线常驻", "连接后游戏在前台时常驻当前流派资料。", opt.AlwaysRoute, on => opt.AlwaysRoute = on, opt.EnableLive),
            Text("国服接入仍在验证。便签仅展示已有资料和条件，不代为选择或购买。请遵守游戏规则，独占全屏不保证可见。", 12.5, Gold, false, true).Sp(0, 8));
        if (liveIssue.Length > 0 && opt.EnableLive) top.Children.Add(Text(liveIssue, 12, Sub, false, true).Sp(0, 9));
        string[] keys = ["F6", "F7", "F8", "F9", "F10", "F11", "F12"];
        var displays = Win.Monitors();
        var overlay = Col(Head("悬浮便签", "正常模式下鼠标穿透。调整时拖动空白处，再点「完成」。",
            Row(Btn(panel == null ? "显示便签" : "收起便签", () => { ToggleOverlay(); Render(); }, "soft").Sp(0, 0, 9),
                Btn(moving ? "完成编辑" : "拖动位置", () => { EditOverlay(); Render(); }).Sp(0, 0, 9), Btn("位置复原", () => { opt.X = opt.Y = null; opt.Display = 0; PositionOverlay(); Save(); Render(); }))),
            Toggle("使用全局快捷键", $"Ctrl+{opt.Hotkey} 显示或收起，Ctrl+Shift+{opt.Hotkey} 调整位置。", opt.EnableShortcut, on => { opt.EnableShortcut = on; SetupShortcuts(); }),
            Toggle("折叠为出装条", "只显示流派路线和已选海克斯的装备条件。", opt.Compact, on => opt.Compact = on),
            WrapButtons(
                Btn("快捷键  Ctrl+" + opt.Hotkey, () => Choose("快捷键", keys.Select(k => "Ctrl+" + k).ToArray(), Array.IndexOf(keys, opt.Hotkey), i => { opt.Hotkey = keys[i]; SetupShortcuts(); Save(); Render(); })),
                Btn($"字号与缩放  {opt.Zoom}%", () => Number("便签缩放百分比", opt.Zoom, 65, 175, value => { opt.Zoom = value ?? 100; Save(); Render(); }, "默认 100，支持 65 至 175。")),
                Btn($"不透明度  {opt.Opacity}%", () => Number("不透明度百分比", opt.Opacity, 35, 100, value => { opt.Opacity = value ?? 95; Save(); Render(); }, "默认 95，支持 35 至 100。")),
                Btn("显示器 " + (Math.Min(opt.Display, Math.Max(0, displays.Count - 1)) + 1), () => Choose("选择显示器", displays.Select((r, i) => $"显示器 {i + 1}   {r.Width} × {r.Height}").ToArray(), opt.Display, i => { opt.Display = i; opt.X = opt.Y = null; Save(); Render(); }))));
        var ai = Col(Head("远程 AI · 可选", "默认不联网分析。仅在海克斯详情主动点击并确认后才会发送请求。",
                Btn("配置接口", ConfigureAI, "soft")),
            Text(opt.Model == "" ? "未配置 · 不影响双评分、联动和出装" : $"已配置 {opt.Model}  ·  {opt.Api}", 13, Sub, false, true).Sp(0, 12));
        var local = Col(Head("本地偏好"),
            Toggle("下次打开恢复当前对局", "只保存在当前 Windows 账户下。关闭后下次从空白对局开始。", opt.Remember, on => opt.Remember = on),
            Toggle("自动保存历史对局", "切换新对局时保存，最多保留 100 局。", opt.SaveMatches, on => opt.SaveMatches = on),
            WrapButtons(Btn("打开数据目录", () => Process.Start(new ProcessStartInfo { FileName = store.Folder, UseShellExecute = true })),
                Btn("载入示例", () => { ClearScan(); Edit(() => m = Match.Example()); }),
                Btn("新手指南", Help), Btn("数据出处", () => Navigate(7), "ghost")));
        return Layout("设置", "无需注册、服务器或模型密钥。选择性开启本机功能。", Col(Box(top), Box(overlay).Sp(0, 13), Box(ai).Sp(0, 13), Box(local).Sp(0, 13),
            Text($"海克斯搭档  {typeof(Shell).Assembly.GetName().Version?.ToString(3)}   ·   数据保存在 {store.Folder}", 12, Muted, false, true).Sp(0, 13)));
    }
    private static WrapPanel WrapButtons(params Button?[] buttons)
    {
        var wrap = new WrapPanel();
        foreach (var b in buttons) if (b != null) wrap.Children.Add(b.Sp(0, 8, 8));
        return wrap;
    }
    private void Help() => ShowText("三步开始", "1   选择英雄\n在对局推荐页点「选择我的英雄」，可搜中文、拼音或常用昵称。首次示例允许试用，不记入历史。\n\n2   添加三张候选\n点击空位，或用 Ctrl+O 打开截图、Ctrl+V 粘贴截图。未选英雄时不打分。点卡片标题可纠错，点详情查看完整条件。点击「选了这张」记录已经做出的选择。\n\n3   规划购买\n点击背包空位输入装备，点击金币填写余额。点「完整路线」对照购买，点「确认已购入」仅修改助手记录。Ctrl+Z 可以撤销。\n\nCtrl+N 新对局    Ctrl+F 搜索\n\n连接与便签均为可选。国服全屏和自动识别需要在具体版本上验证，无法读取时仍可离线手动使用。");
    private void ConfigureAI()
    {
        var dlg = Popup("远程模型设置", 560, 496);
        var endpoint = Input(opt.Api); var model = Input(opt.Model);
        var key = new PasswordBox { Background = Ink(Bg), Foreground = Ink(Txt), CaretBrush = Ink(Aqua), BorderBrush = Ink(Stroke), Padding = new(12, 9, 12, 9) };
        var warn = Text("仅支持 HTTPS。密钥在当前 Windows 账户下加密保存。调用费用由服务商决定。", 12, Gold, false, true);
        var save = Btn("保存配置", () =>
        {
            try
            {
                _ = Remote.Endpoint(endpoint.Text);
                if (model.Text.Trim().Length == 0) throw new ArgumentException("请输入模型名称。");
                if (key.Password.Length > 0) opt.SaveKey(key.Password.Trim());
                else if (!opt.Api.Equals(endpoint.Text.Trim(), StringComparison.OrdinalIgnoreCase)) opt.SaveKey("");
                opt.Api = endpoint.Text.Trim(); opt.Model = model.Text.Trim(); Save(); dlg.Close(); Render(); Notify("模型配置已保存在本机。");
            }
            catch (ArgumentException ex) { warn.Text = ex.Message; }
        }, "primary");
        var remove = Btn("清除配置", () => { opt.Api = opt.Model = opt.ProtectedKey = ""; Save(); dlg.Close(); Render(); }, "danger");
        dlg.Content = Docked(Col(Text("OpenAI 兼容接口", 18, Txt, true), Text("接口地址，通常以 /v1 结尾", 13, Sub).Sp(0, 14, 0, 6), endpoint,
            Text("模型名称", 13, Sub).Sp(0, 12, 0, 6), model, Text("API Key · 同地址留空则保留，更换地址需重填", 13, Sub).Sp(0, 12, 0, 6), key, warn.Sp(0, 14)),
            new Grid(), Columns("a * a a", remove, null, Btn("取消", dlg.Close, "ghost").Sp(0, 0, 6), save)).Sp(24, 20, 24, 22);
        dlg.ShowDialog();
    }
    private async void DeepDive(Augment a)
    {
        if (opt.Api.Length == 0 || opt.Model.Length == 0) { Navigate(8); ConfigureAI(); return; }
        var payload = Remote.Context(m, a, c);
        var dlg = Popup("AI 深度分析", 630, 520);
        var field = Input(payload); field.IsReadOnly = true; field.TextWrapping = TextWrapping.Wrap; field.VerticalContentAlignment = VerticalAlignment.Top;
        field.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var ok = Btn("发送本次分析", () => dlg.DialogResult = true, "primary");
        dlg.Content = Docked(Col(Text("发送前核对", 18, Txt, true), Text("这些字段将发送至 " + Remote.Endpoint(opt.Api).Host + "。不会发送截图、对局历史或玩家名称。服务商可能收费。", 13, Gold, false, true).Sp(0, 10, 0, 15)), field,
            Columns("* a a", null, Btn("取消", dlg.Close, "ghost").Sp(0, 0, 9), ok).Sp(0, 15)).Sp(23, 21, 23, 22);
        if (dlg.ShowDialog() != true) return;
        int start = revision;
        deepRequest?.Cancel(); var cancel = deepRequest = new();
        var wait = Popup("AI 深度分析", 480, 190);
        wait.Content = Col(Text("等待远程模型返回…", 16, Txt, true), Btn("取消请求", wait.Close, "soft").Sp(0, 20)).Sp(23, 23, 23, 20);
        wait.Closed += (_, _) => cancel.Cancel();
        wait.Show();
        try
        {
            var text = await Remote.Explain(opt, payload, cancel.Token);
            if (start == revision && !cancel.IsCancellationRequested) { wait.Close(); ShowText("AI 补充说明 · 未验证", text); }
        }
        catch (OperationCanceledException) { Notify("本次分析已取消或超时，本地计算未受影响。"); }
        catch (Exception) { Notify("远程服务不可用，请核对地址、模型和额度。", true); }
        finally { if (wait.IsVisible) wait.Close(); if (cancel == deepRequest) deepRequest = null; cancel.Dispose(); }
    }
}
