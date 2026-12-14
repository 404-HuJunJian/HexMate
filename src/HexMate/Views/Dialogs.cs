namespace HexMate;

public sealed partial class Shell
{
    private Window Popup(string title, double width = 530, double height = 425)
    {
        var dialog = new Window { Owner = this, Title = title, ResizeMode = ResizeMode.CanResizeWithGrip, ShowInTaskbar = false, MinWidth = Math.Min(width, 435), MinHeight = Math.Min(height, 245) };
        DarkFrame(dialog); FitWindow(dialog, width, height);
        if (App.IsCheck) { dialog.ShowActivated = false; dialog.WindowStartupLocation = WindowStartupLocation.Manual; dialog.Left = -20000; dialog.Top = -20000; }
        dialog.KeyDown += (_, e) => { if (e.Key == Key.Escape) { dialog.Close(); e.Handled = true; } };
        return dialog;
    }
    private bool Ask(string title, string note, string action)
    {
        var dlg = Popup(title, 490, 250);
        var ok = Btn(action, () => dlg.DialogResult = true, "primary");
        dlg.Content = Docked(Text(title, 19, Txt, true), Text(note, 14, Sub, false, true),
            Columns("* a a", null, Btn("取消", dlg.Close, "ghost").Sp(0, 0, 9), ok)).Sp(24, 23, 24, 23);
        return dlg.ShowDialog() == true;
    }
    private void Pick<T>(string title, IEnumerable<T> entries, Action<T> apply, string placeholder) where T : Entry
    {
        var all = entries.ToArray();
        var dlg = Popup(title, 705, 675);
        var input = Input();
        var count = Text("", 12, Muted);
        var results = new StackPanel();
        var scroll = Scroll(results);
        int cursor = 0, shown = 0;
        T[] found = [];
        var buttons = new List<Button>();
        void Select(T row) { dlg.Close(); apply(row); }
        var more = Btn("加载更多", () => { }, "ghost");
        void AddBatch()
        {
            results.Children.Remove(more);
            int end = Math.Min(shown + 30, found.Length);
            for (int j = shown; j < end; j++)
            {
                var row = found[j];
                var (detail, label, color) = row switch
                {
                    Hero h => (h.Title + "   ·   " + c.B[h.Build].Name, h.Code, Ice),
                    Augment a => (a.Desc, a.Grade, Quality(a)),
                    Item i => (i.Desc, i.Shop ? i.Price + " 金币" : "转化 / 奖励", Gold),
                    _ => ("", "", Sub)
                };
                var b = Btn(Columns("a * a", Pic(row.Icon, 39, 7).Sp(0, 0, 13),
                    Col(Text(row.Name, 14, Txt, true), Text(detail, 12, Sub).Sp(0, 3, 14)), Tag(label, color)), () => Select(row), "nav", detail);
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.Padding = new(12, 9, 12, 9); b.Sp(0, 0, 7, 3);
                if (j == cursor) b.Background = Ink(Teal);
                results.Children.Add(b); buttons.Add(b);
            }
            shown = end;
            if (shown < found.Length) results.Children.Add(more);
        }
        more.Click += (_, _) => AddBatch();
        void Refresh()
        {
            scroll.ScrollToTop(); cursor = shown = 0;
            found = Catalog.Find(all, input.Text).ToArray();
            count.Text = $"{found.Length} 项";
            results.Children.Clear(); buttons.Clear(); AddBatch();
            if (found.Length == 0) results.Children.Add(Empty("没有找到匹配项", "换用一两个关键字或拼音首字母试试。"));
        }
        dlg.Content = Docked(Col(Columns("* a", Text(title, 20, Txt, true), count),
            SearchBox(input, placeholder).Sp(0, 15, 0, 13)), scroll,
            Text("↑ ↓  切换选项       Enter  确认       Esc  取消", 12, Muted).Sp(0, 12)).Sp(22, 20, 17, 17);
        input.TextChanged += (_, _) => Refresh();
        input.PreviewKeyDown += (_, e) =>
        {
            if (found.Length == 0) return;
            if (e.Key == Key.Enter) { e.Handled = true; Select(found[cursor]); }
            if (e.Key is Key.Up or Key.Down)
            {
                e.Handled = true;
                buttons[cursor].Background = Brushes.Transparent;
                cursor = Math.Clamp(cursor + (e.Key == Key.Down ? 1 : -1), 0, found.Length - 1);
                if (cursor >= shown) AddBatch();
                buttons[cursor].Background = Ink(Teal); buttons[cursor].BringIntoView();
            }
        };
        scroll.ScrollChanged += (_, e) =>
        {
            if (e.VerticalChange > 0 && scroll.ScrollableHeight - scroll.VerticalOffset < 100 && shown < found.Length) AddBatch();
        };
        dlg.Loaded += (_, _) => { input.Focus(); Keyboard.Focus(input); };
        Refresh(); dlg.ShowDialog();
    }
    private void Choose(string title, string[] options, int selected, Action<int> choose)
    {
        var dlg = Popup(title, 430, Math.Min(667, 130 + options.Length * 49));
        var choices = Col();
        for (int i = 0; i < options.Length; i++)
        {
            int idx = i;
            var b = Btn(Columns("* a", Text(options[i], 14, idx == selected ? Aqua : Txt), idx == selected ? Glyph("\uE73E", 15, Aqua) : null),
                () => { dlg.Close(); choose(idx); }, idx == selected ? "chosen" : "nav");
            b.Height = 43; b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            choices.Children.Add(b.Sp(0, 0, 6, 4));
        }
        dlg.Content = Docked(Text(title, 19, Txt, true).Sp(0, 0, 0, 14), Scroll(choices)).Sp(20, 19, 14, 12);
        dlg.ShowDialog();
    }
    private void Number(string title, int? current, int low, int high, Action<int?> done, string description = "留空表示未知，此时不判断可负担金额。")
    {
        var dlg = Popup(title, 430, 264);
        var t = Input(current?.ToString() ?? "");
        var message = Text(description, 12, Sub, false, true);
        void Apply()
        {
            int? number = null;
            if (!string.IsNullOrWhiteSpace(t.Text))
            {
                if (!int.TryParse(t.Text, out var v) || v < low || v > high)
                { message.Text = $"请输入 {low} 至 {high} 之间的整数。"; message.Foreground = Ink(Red); return; }
                number = v;
            }
            dlg.Close(); done(number);
        }
        var ok = Btn("确认", Apply, "primary"); ok.IsDefault = true;
        dlg.Content = Docked(Col(Text(title, 18, Txt, true), t.Sp(0, 14, 0, 6)), message, Columns("a * a a", Btn("清空", () => { t.Clear(); t.Focus(); }, "ghost"), null, Btn("取消", dlg.Close, "ghost").Sp(0, 0, 8), ok)).Sp(22, 20, 22, 20);
        dlg.Loaded += (_, _) => { t.Focus(); t.SelectAll(); };
        dlg.ShowDialog();
    }
    private void ShowText(string title, string body)
    {
        var dlg = Popup(title, 650, 520);
        var field = Input(body);
        field.IsReadOnly = true; field.TextWrapping = TextWrapping.Wrap;
        field.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        field.VerticalContentAlignment = VerticalAlignment.Top; field.Padding = new(15);
        dlg.Content = Docked(Text(title, 19, Txt, true).Sp(0, 0, 0, 12), field, Columns("* a", null, Btn("关闭", dlg.Close, "primary").Sp(0, 13))).Sp(23, 22, 23, 20);
        dlg.ShowDialog();
    }
}
