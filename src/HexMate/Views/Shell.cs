using System.Windows.Controls.Primitives;
using System.Windows.Interop;
namespace HexMate;

public sealed partial class Shell : Window
{
    private readonly Catalog c;
    private readonly Engine engine;
    private readonly Store store;
    private readonly Options opt;
    private readonly Link[] original;
    private readonly List<Fix> fixes;
    private readonly HashSet<string> favorites;
    private readonly Stack<Match> undo = [];
    private Match m;
    private int revision;
    private int screen;
    private readonly Grid frame = new() { Background = Ink(Bg) };
    private readonly StackPanel nav = new();
    private readonly ContentControl page = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly Border toast = Box(null, "#224942", 13, 10, "#367267");
    private readonly DispatcherTimer toastTimer = new() { Interval = TimeSpan.FromSeconds(3.3) };
    private readonly string[] tabs = ["对局推荐", "英雄图鉴", "海克斯图鉴", "装备图鉴", "联动组合", "对局记录", "识别调试", "知识库", "设置"];
    private readonly string[] symbols = ["\uE80F", "\uE77B", "\uE945", "\uE7B8", "\uE71B", "\uE81C", "\uE722", "\uE8F1", "\uE713"];
    private bool ready;
    private string search = "";
    private int filter;
    private string liveLabel = "本地模式";
    private readonly StackPanel statusBlock = new();
    private readonly Dictionary<string, TextBox> searchBoxes = [];
    private CancellationTokenSource? deepRequest;
    public Shell(Catalog catalog, Store local)
    {
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"); Background = Ink(Bg); Foreground = Ink(Txt);
        c = catalog; store = local; engine = new(c); original = c.Links;
        Title = "海克斯搭档"; DarkFrame(this);
        FitWindow(this, 1280, 890);
        MinWidth = Math.Min(1000, SystemParameters.WorkArea.Width);
        MinHeight = Math.Min(645, SystemParameters.WorkArea.Height);
        opt = store.Get("options", new Options());
        favorites = store.Get("favorites", new HashSet<string>());
        fixes = store.Get("corrections", new List<Fix>());
        try { c.SetLinks(store.Get("links." + c.Patch, original)); }
        catch (InvalidDataException) { c.SetLinks(original); }
        m = opt.Remember ? store.Get("match", Match.Example()) : new Match();
        m.Fix(c);
        var brand = Row(Pic(-1, 37).Sp(0, 0, 9), Col(Text("海克斯搭档", 17, Txt, true), Text("大乱斗构筑助手", 11, Muted).Sp(0, 2))).Sp(17, 24, 0, 12);
        var left = Box(Docked(brand, Scroll(nav), statusBlock), Side, 0, 0, null);
        left.BorderThickness = new(0, 0, 1, 0); left.BorderBrush = Ink(Stroke);
        var body = Columns("184 *", left, page);
        frame.Children.Add(body);
        toast.HorizontalAlignment = HorizontalAlignment.Center; toast.VerticalAlignment = VerticalAlignment.Bottom;
        toast.Sp(0, 0, 0, 36); toast.MaxWidth = 780; toast.Visibility = Visibility.Collapsed;
        toast.IsHitTestVisible = false; frame.Children.Add(toast);
        toastTimer.Tick += (_, _) => { toast.Visibility = Visibility.Collapsed; toastTimer.Stop(); };
        Content = frame;
        SourceInitialized += (_, _) => { if (!App.IsCheck) SetupShortcuts(); };
        Loaded += (_, _) =>
        {
            ready = true;
            if (store.Volatile) Notify("本地存储不可用，本次修改只能保留到关闭窗口。", true);
            if (!App.IsCheck) StartWatch();
        };
        Closed += (_, _) =>
        {
            StopWatch(); deepRequest?.Cancel();
            if (!App.IsCheck) Unbind();
            toastTimer.Stop();
            Save();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.FocusedElement is TextBox or PasswordBox) return;
            if (e.Key == Key.Escape && panel != null) { HideOverlay(); e.Handled = true; return; }
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            switch (e.Key)
            {
                case Key.Z: Undo(); break;
                case Key.N: Reset(); break;
                case Key.V: Paste(); break;
                case Key.O: LoadImage(); break;
                case Key.F: if (searchBoxes.TryGetValue("page", out var b)) { b.Focus(); b.SelectAll(); } else PickHero(); break;
                default: return;
            }
            e.Handled = true;
        };
        Navigate(0);
    }
    private void Status()
    {
        statusBlock.Children.Clear();
        statusBlock.Children.Add(Btn(Row(Glyph("\uE9CE", 14, Aqua).Sp(0, 0, 9), Text(opt.EnableLive ? "连接设置" : "连接游戏", 13, Aqua, true)), QuickConnect, "soft", "可选 · 仅在本机同步游戏资料").Sp(12, 5, 12, 12));
        statusBlock.Children.Add(Rule(0));
        statusBlock.Children.Add(Col(Row(Text("●", 11, Aqua).Sp(0, 0, 7), Text(liveLabel, 12, Sub)),
            Text("数据 " + c.Patch + "  ·  KIWI", 11, Muted).Sp(0, 5),
            Text("非官方玩家工具", 11, Muted).Sp(0, 4)).Sp(20, 15, 6, 18));
    }
    private void QuickConnect()
    {
        if (opt.EnableLive) { Navigate(8); return; }
        var dlg = Popup("连接游戏", 540, 396);
        var body = Col(Text("本机连接 · 试用功能", 19, Txt, true),
            Text("请先启动助手，再正常进入海克斯大乱斗。无需输入账号或游戏路径。", 14, Sub, false, true).Sp(0, 11),
            Text("开启后，助手尝试读取本机官方接口，用对局数据更新英雄、等级、金币和背包。仅当检测到 KIWI 对局且游戏位于前台时，才会在本机识别三选一画面。", 13, Sub, false, true).Sp(0, 10),
            Text("截图不上传。悬浮便签仅显示静态资料。国服接口和独占全屏兼容性待验证，连接失败时仍可粘贴截图或手动选择。", 13, Gold, false, true).Sp(0, 11),
            Text("可随时在「设置」关闭。", 12, Muted).Sp(0, 12));
        dlg.Content = Docked(null, Scroll(body), Columns("* a a", null, Btn("保持手动", dlg.Close, "ghost").Sp(0, 0, 9),
            Btn("开启本机连接", () => dlg.DialogResult = true, "primary")).Sp(0, 10)).Sp(22, 20, 22, 18);
        if (dlg.ShowDialog() != true) return;
        opt.EnableLive = true; opt.WatchCards = true; Save(); StartWatch(); Render();
        Notify("已开启本机连接，等待海克斯大乱斗。");
    }
    private void Navigation()
    {
        nav.Children.Clear();
        for (int i = 0; i < tabs.Length; i++)
        {
            if (i is 0 or 1 or 5)
                nav.Children.Add(Text(i == 0 ? "工作台" : i == 1 ? "构筑资料" : "工具与管理", 11, Muted, true).Sp(21, i == 0 ? 9 : 20, 0, 8));
            int idx = i;
            var color = screen == i ? Aqua : Sub;
            var b = Btn(Row(Glyph(symbols[i], 16, color).Sp(0, 0, 13), Text(tabs[i], 14, color, screen == i)), () => Navigate(idx), screen == i ? "chosen" : "nav");
            b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new(13, 10, 5, 10); b.Sp(10, 1, 10, 1);
            nav.Children.Add(b);
        }
        Status();
    }

    private void Navigate(int id)
    {
        if (screen != id) { search = ""; filter = 0; }
        screen = id; Navigation(); Render();
    }
    private void Render()
    {
        searchBoxes.Clear();
        page.Content = screen switch
        {
            0 => Dashboard(),
            1 or 2 or 3 or 4 => Library(),
            5 => Records(),
            6 => VisionPage(),
            7 => Knowledge(),
            _ => Settings()
        };
        UpdateOverlay();
    }
    private FrameworkElement Layout(string title, string description, UIElement body, UIElement? actions = null, bool scroll = true)
    {
        var header = Columns("* a", Col(Text(title, 24, Txt, true), Text(description, 12.5, Muted).Sp(0, 6)), actions).Sp(0, 0, 0, 20);
        var view = Docked(header, scroll ? Scroll(body) : body);
        return view.Sp(26, 23, 24, 16);
    }
    private void Notify(string message, bool warning = false)
    {
        toastTimer.Stop();
        toast.Child = Text(message, 13, warning ? Gold : Txt, true, true); toast.Visibility = Visibility.Visible;
        toast.Background = Ink(warning ? "#463122" : "#17443F"); toast.BorderBrush = Ink(warning ? "#806044" : "#35766C"); toastTimer.Start();
    }
    private void Save()
    {
        try
        {
            store.Put("options", opt);
            store.Put("match", opt.Remember ? m : new Match());
        }
        catch (Microsoft.Data.Sqlite.SqliteException) { Notify("未能写入本地记录，请检查磁盘空间。", true); }
    }
    private void Edit(Action change, bool back = true, bool toHome = true)
    {
        if (back)
        {
            if (undo.Count >= 60) undo.Clear();
            undo.Push(m.Copy());
        }
        change(); m.Fix(c);
        revision++;
        deepRequest?.Cancel();
        Save();
        if (toHome && screen != 0) Navigate(0); else Render();
    }
    private void Undo()
    {
        if (undo.Count == 0) { Notify("没有可以撤销的操作"); return; }
        Edit(() => m = undo.Pop(), false); Notify("已撤销上一步");
    }
    private void NewMatch(int hero = 0)
    {
        if (opt.SaveMatches && m.Hero != 0 && !m.Demo && (m.Owned.Count > 0 || m.Log.Count > 0 || m.Bag.Count > 0)) store.Archive(m);
        undo.Clear(); ClearScan(); HideOverlay();
        Edit(() => m = new Match { Hero = hero }, false);
    }
    private void Reset()
    {
        if (!m.Demo && (m.Owned.Count > 0 || m.Bag.Count > 0 || m.Choices.Any(i => i != 0)))
        {
            if (!Ask("开始新对局", opt.SaveMatches && m.Hero != 0 ? "将本局保存到本地记录，并清空英雄、海克斯、装备与金币。" : "清空当前选项、装备与金币，本局不会存档。", "开始新对局")) return;
        }
        NewMatch(); PickHero();
    }
    private void PickHero() => Pick("选择我的英雄", c.Heroes, h =>
    {
        if (m.Demo) { NewMatch(h.Id); Notify("示例已清空，接下来可以选择海克斯或导入截图。"); }
        else Edit(() => { m.Hero = h.Id; m.Build = ""; m.NextItem = null; });
    }, "输入英雄名、称号、拼音或昵称，如 EZ、小黄毛");
    private void PickAug(int? position = null, int? ownedIndex = null)
    {
        var taken = m.Owned.Where((id, i) => i != ownedIndex).ToHashSet();
        if (position != null) taken.UnionWith(m.Choices.Where((id, i) => i != position));
        var prefer = position is int i ? LastCandidates(i) : [];
        var choices = c.Augments.Where(a => !taken.Contains(a.Id)).OrderBy(a => prefer.Contains(a.Id) ? Array.IndexOf(prefer, a.Id) : 999);
        Pick(ownedIndex.HasValue ? "纠正已选海克斯" : position.HasValue ? $"选择第 {position + 1} 张海克斯" : "补充已选海克斯", choices, a =>
        {
            if (position is int col) RememberFix(col, a);
            Edit(() =>
            {
                if (position.HasValue) m.Choices[position.Value] = a.Id;
                else
                {
                    if (ownedIndex.HasValue)
                    {
                        int old = m.Owned[ownedIndex.Value];
                        if (old != a.Id) m.Log.Insert(0, $"更正已选  {c.A[old].Name} → {a.Name}");
                        m.Owned[ownedIndex.Value] = a.Id;
                    }
                    else m.Owned.Add(a.Id);
                    m.NextItem = null;
                }
            });
        }, prefer.Length > 0 ? "已优先排列相似结果，也可输入名称" : "输入名称或拼音，例如 珠光护手、zghs");
    }
    private void PickItem(int? pos = null, bool goal = false)
    {
        if (!pos.HasValue && !goal && m.Bag.Count >= 6) { Notify("背包已满，点击已有装备可替换或移除。", true); return; }
        Pick(goal ? "指定目标装备" : pos.HasValue ? "更换背包装备" : "添加已拥有的装备",
            c.Items.Where(i => !goal || i.Shop && !engine.Shop.Owns(m.Bag, i.Id)), i => Edit(() =>
            {
                if (goal) m.NextItem = i.Id;
                else if (pos.HasValue) m.Bag[pos.Value] = i.Id;
                else m.Bag.Add(i.Id);
            }), "输入装备名、拼音或简称，比如 大帽、金身");
    }
    private void PickBuild()
    {
        var labels = c.Builds.Select(x => x.Name).Prepend("自动匹配").ToArray();
        Choose("本局流派", labels, Array.FindIndex(c.Builds, b => b.Key == m.Build) + 1, i => Edit(() =>
        {
            m.Build = i == 0 ? "" : c.Builds[i - 1].Key;
            if (i == 0 && m.Strategy == Strategy.Path) m.Strategy = Strategy.Stable;
            else if (i > 0) m.Strategy = Strategy.Path;
        }));
    }
}
