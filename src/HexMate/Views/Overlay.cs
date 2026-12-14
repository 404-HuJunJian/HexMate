using System.Windows.Interop;
using System.Windows.Shell;
namespace HexMate;

public sealed partial class Shell
{
    private Window? panel;
    private HwndSource? source;
    private bool moving;
    private bool autoPanel;
    private int? lastHotkey;
    private const int KeyToggle = 0x4841, KeyEdit = 0x4842;
    private void SetupShortcuts()
    {
        Unbind();
        if (!opt.EnableShortcut) return;
        var h = new WindowInteropHelper(this).Handle;
        if (!Enum.TryParse<Key>(opt.Hotkey, out var key)) key = Key.F8;
        int vkey = KeyInterop.VirtualKeyFromKey(key);
        if (!Win.RegisterHotKey(h, KeyToggle, 0x4002, (uint)vkey))
        {
            Notify("快捷键已被占用，可以在设置换一个组合键。", true); return;
        }
        lastHotkey = vkey;
        source = HwndSource.FromHwnd(h);
        source?.AddHook(OnMessage);
        if (!Win.RegisterHotKey(h, KeyEdit, 0x4006, (uint)vkey)) Notify("悬浮位置编辑快捷键已被占用，请在设置中调整。", true);
    }
    private void Unbind()
    {
        if (!lastHotkey.HasValue) return;
        var h = new WindowInteropHelper(this).Handle;
        Win.UnregisterHotKey(h, KeyToggle); Win.UnregisterHotKey(h, KeyEdit);
        source?.RemoveHook(OnMessage); source = null; lastHotkey = null;
    }
    private IntPtr OnMessage(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x0312 && (w == KeyToggle || w == KeyEdit))
        {
            handled = true;
            Dispatcher.BeginInvoke(() => { if (w == KeyToggle) ToggleOverlay(); else EditOverlay(); });
        }
        return IntPtr.Zero;
    }
    private void ToggleOverlay()
    {
        if (panel == null) ShowOverlay(false); else HideOverlay();
        if (screen == 0) Render();
    }
    private void HideOverlay()
    {
        var p = panel; panel = null; moving = false; autoPanel = false;
        p?.Close();
    }
    private void ShowOverlay(bool automatic)
    {
        if (panel != null) return;
        autoPanel = automatic;
        var p = new Window
        {
            Title = "构筑便签",
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Opacity = opt.Opacity / 100.0
        };
        panel = p;
        if (App.IsCheck) { p.Left = -20000; p.Top = -20000; }
        p.SourceInitialized += (_, _) => Win.ClickThrough(p, true);
        p.MouseLeftButtonDown += (_, args) =>
        {
            if (!moving || args.ButtonState != MouseButtonState.Pressed || args.Handled) return;
            p.DragMove(); opt.X = p.Left; opt.Y = p.Top; Save();
        };
        p.Closed += (_, _) => { if (panel == p) { panel = null; moving = false; autoPanel = false; } };
        UpdateOverlay(); p.Show(); PositionOverlay();
    }
    private void PositionOverlay()
    {
        if (panel == null) return;
        if (App.IsCheck) { panel.Left = -20000; panel.Top = -20000; return; }
        panel.UpdateLayout();
        var areas = Win.Monitors();
        if (areas.Count == 0) return;
        int index = opt.Display >= areas.Count ? 0 : opt.Display;
        var b = areas[index];
        var dpi = VisualTreeHelper.GetDpi(panel);
        var size = new Size(b.Width / dpi.DpiScaleX, b.Height / dpi.DpiScaleY);
        double left = b.X / dpi.DpiScaleX, top = b.Y / dpi.DpiScaleY;
        var maxX = left + Math.Max(0, size.Width - panel.ActualWidth);
        var maxY = top + Math.Max(0, size.Height - panel.ActualHeight);
        panel.Left = Math.Clamp(opt.X ?? (left + (size.Width - panel.ActualWidth) / 2), left, maxX);
        panel.Top = Math.Clamp(opt.Y ?? (maxY - size.Height * .12), top, maxY);
    }
    private void EditOverlay()
    {
        if (panel == null) ShowOverlay(false);
        autoPanel = false;
        moving = !moving;
        Win.ClickThrough(panel!, !moving); UpdateOverlay();
        if (!moving) { PositionOverlay(); Save(); }
    }
    private void UpdateOverlay()
    {
        if (panel == null) return;
        panel.Opacity = opt.Opacity / 100.0;
        var content = Col();
        bool cards = m.Choices.Any(id => id > 0);
        bool preview = m.Demo || App.IsCheck;
        string hint = moving ? "按住空白处拖动" : opt.EnableShortcut ? $"Ctrl+{opt.Hotkey} 收起   ·   Ctrl+Shift+{opt.Hotkey} 调位置" : "在助手设置中收起";
        var title = Columns("a * a", Row(Pic(-1, 22).Sp(0, 0, 7), Text(preview ? "示例预览" : "海克斯便签", 13, Aqua, true)),
            Text(hint, 11, Sub).Sp(14), moving ? Btn("完成", EditOverlay, "soft") : null);
        content.Children.Add(title);
        if (cards && !opt.Compact)
        {
            var layout = Columns("* 10 * 10 *");
            for (int i = 0; i < 3; i++)
            {
                var a = c.A.GetValueOrDefault(m.Choices[i]);
                var block = Col();
                if (a == null) block.Children.Add(Text("第 " + (i + 1) + " 张待确认", 12, Muted));
                else
                {
                    block.Children.Add(Columns("a *", Pic(a.Icon, 30).Sp(0, 0, 6), Text(a.Name, 14, Quality(a), true)));
                    if (preview)
                    {
                        var r = engine.Rate(a, m);
                        block.Children.Add(Text($"当前 {r.Now?.ToString() ?? "—"}    潜力 {r.Potential?.ToString() ?? "—"}    难度 {r.Difficulty?.ToString() ?? "—"}/5", 12, Aqua, true).Sp(0, 7));
                        foreach (var other in r.Active) block.Children.Add(Text("已有 · " + other.Text, 12, Aqua).Sp(0, 4));
                        foreach (var p in r.Future.Take(3)) block.Children.Add(Text(p.Other.Name + "  ·  " + p.Text, 12, Txt).Sp(0, 4));
                    }
                    else
                    {
                        // This strip only looks up pre-existing, static references for the named augments.
                        foreach (var l in c.Graph[a.Id].Take(3))
                            block.Children.Add(Text(c.A[l.Other(a.Id)].Name + "  ·  " + l.Hint, 12, Sub).Sp(0, 4));
                        if (c.Graph[a.Id].Count == 0)
                        {
                            var note = Text(a.Desc, 12, Sub, false, true);
                            note.MaxHeight = 59; note.TextTrimming = TextTrimming.CharacterEllipsis; block.Children.Add(note.Sp(0, 5));
                        }
                    }
                    if (a.NeedsItems) block.Children.Add(Text("条件 · " + engine.Shop.Condition(a), 12, Gold, false, true).Sp(0, 5));
                }
                var tile = Box(block, Raised, 10, 8, null); Grid.SetColumn(tile, 2 * i); layout.Children.Add(tile);
            }
            content.Children.Add(layout.Sp(0, 9));
        }
        var path = engine.BuildOf(m);
        if (!cards || opt.Compact || opt.AlwaysRoute)
        {
            var row = Row(Text(path?.Name ?? "请在主页面选择英雄", 13, Sub, true).Sp(0, 0, 10));
            foreach (var id in path?.Items ?? []) row.Children.Add(Pic(c.I[id].Icon, 27, 4).Sp(3, 0, 3));
            content.Children.Add(row.Sp(0, 8));
            var gates = m.Owned.Select(id => c.A[id]).Where(a => a.NeedsItems).ToList();
            foreach (var a in gates.Take(4)) content.Children.Add(Text(a.Name + " · " + engine.Shop.Condition(a), 12, Gold, false, true).Sp(0, 5));
        }
        var frame = Box(content, "#0F1927", 12, 12, moving ? Aqua : "#324558");
        frame.Width = cards && !opt.Compact ? 795 : 490;
        frame.LayoutTransform = new ScaleTransform(opt.Zoom / 100.0, opt.Zoom / 100.0);
        panel.Content = frame;
        if (panel.IsVisible) PositionOverlay();
    }
}
