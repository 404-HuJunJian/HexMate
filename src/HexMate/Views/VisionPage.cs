using Microsoft.Win32;
namespace HexMate;

public sealed partial class Shell
{
    private ScanReport? scan;
    private BitmapSource? lastImage;
    private Scanner? scanner;
    private CancellationTokenSource? scanCancel;
    private bool scanning;
    private Scanner LocalScanner => scanner ??= new(c);
    private int[] LastCandidates(int slot)
    {
        if (scan == null) return [];
        var result = scan.Slots[slot];
        var previous = fixes.FirstOrDefault(f => result.Signature.Length > 0 && f.Fingerprint == result.Signature && f.Patch == c.Patch);
        var chosen = c.Augments.FirstOrDefault(a => a.Name == previous?.Now);
        return result.Similar.Select(h => h.Id).Prepend(chosen?.Id ?? 0).Where(id => id > 0).Distinct().ToArray();
    }
    private void ClearScan()
    {
        scanCancel?.Cancel(); scan = null; lastImage = null;
    }
    private void RememberFix(int slot, Augment aug)
    {
        if (scan == null) return;
        var read = scan.Slots[slot];
        if (m.Choices[slot] == aug.Id) return;
        fixes.Insert(0, new(DateTime.Now.ToString("MM-dd HH:mm"), c.Patch, c.A.GetValueOrDefault(m.Choices[slot])?.Name ?? "未识别", aug.Name, read.Signature));
        if (fixes.Count > 150) fixes.RemoveRange(150, fixes.Count - 150);
        store.Put("corrections", fixes);
    }
    private async void LoadImage()
    {
        var dlg = new OpenFileDialog { Title = "选择包含三张候选卡片的横向截图", Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.webp" };
        if (dlg.ShowDialog(this) != true) return;
        try { await OnImage(Scanner.Read(dlg.FileName)); }
        catch (Exception e) { Notify("无法读取图片，试试 PNG 或 JPG。" + e.Message, true); }
    }
    private async void Paste()
    {
        try
        {
            if (!Clipboard.ContainsImage()) { Notify("剪贴板里还没有截图。", true); return; }
            var bitmap = Clipboard.GetImage(); if (bitmap == null) return;
            bitmap.Freeze(); await OnImage(bitmap);
        }
        catch (Exception) { Notify("未能读取剪贴板图片，请改用打开图片。", true); }
    }

    private async Task OnImage(BitmapSource image)
    {
        if (m.Demo) NewMatch();
        scanCancel?.Cancel();
        var tokenSource = scanCancel = new CancellationTokenSource();
        var start = revision;
        var reader = LocalScanner;
        Notify("正在本机检查三张卡片…");
        scanning = true;
        try
        {
            var result = await Task.Run(() => reader.Scan(image, tokenSource.Token), tokenSource.Token);
            if (start != revision || tokenSource.IsCancellationRequested)
            { Notify("候选已变化，忽略较早的识别结果。"); return; }
            lastImage = image;
            AcceptScan(result);
            var found = m.Choices.Count(id => id != 0);
            Notify($"已识别 {found}/3 张，耗时 {result.Ms:N0} ms。" + (found < 3 ? "可点击待确认位置补充。" : m.Hero == 0 ? "请选择英雄计算评分。" : "点击卡片名称可纠错。"), found < 3);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Notify("图片识别未完成。" + ex.Message, true); }
        finally { if (scanCancel == tokenSource) { scanCancel = null; scanning = false; } tokenSource.Dispose(); }
    }
    private async void ReadOwned()
    {
        var dialog = new OpenFileDialog { Title = "选择只含本人已获得海克斯的截图", Filter = "截图|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var state = revision;
            var img = Scanner.Read(dialog.FileName);
            var local = LocalScanner;
            if (!local.Chinese) { Notify("本机没有中文 OCR，可用「已选海克斯」手动补充。", true); return; }
            var data = await Task.Run(() => local.ReadText(img, CancellationToken.None));
            if (state != revision) return;
            var names = local.VisibleNames(data).Where(id => m.Demo || !m.Owned.Contains(id)).Take(8).ToArray();
            if (names.Length == 0) { Notify("未找到可补充的中文名称，请裁剪到已选列表，或在首页手动添加。", true); return; }
            string items = string.Join("、", names.Select(id => c.A[id].Name));
            if (!Ask("请核对自己的已选项", items + "\n只会补充已选记录，不会根据截图自动购买装备。", "确认补充")) return;
            if (m.Demo) NewMatch();
            ClearScan();
            Edit(() =>
            {
                var actual = names.Intersect(m.Choices).ToArray();
                if (actual.Length == 1) m.Confirm(actual[0], c);
                m.Owned.AddRange(names.Where(id => !m.Owned.Contains(id))); m.NextItem = null;
            });
        }
        catch (Exception) { Notify("无法读取，请使用 PNG、JPG 或手动补充。", true); }
    }
    private void AcceptScan(ScanReport result, bool automatic = false)
    {
        scan = result;
        int[] choices = result.Slots.Select(r => r.Id).ToArray();
        Edit(() => m.Choices = choices, !automatic, !automatic || screen == 0);
    }

    private FrameworkElement VisionPage()
    {
        var actions = Row(Btn("识别已选列表", ReadOwned, "soft").Sp(0, 0, 8), LabelBtn("\uE77F", "粘贴图片", Paste).Sp(0, 0, 9), LabelBtn("\uE8E5", "选择图片", LoadImage, "primary"));
        var info = Col();
        var drop = Box(null, Bg, 12, 12, "#38506A");
        drop.AllowDrop = true;
        drop.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        drop.Drop += async (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                try { await OnImage(Scanner.Read(files[0])); } catch (Exception) { Notify("请拖入有效截图。", true); }
        };
        if (lastImage == null)
        {
            drop.Height = 184;
            var label = Col(Glyph("\uEB9F", 34, Aqua), Text("将三选一截图拖到这里", 17, Txt, true).Sp(0, 15, 0, 7),
                Text("支持 PNG、JPG、BMP，也可以按 Ctrl + V 粘贴", 12.5, Muted));
            foreach (FrameworkElement control in label.Children) control.HorizontalAlignment = HorizontalAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            drop.Child = label;
        }
        else
        {
            var image = new Image { Source = lastImage, Stretch = Stretch.Uniform, MaxHeight = 280 };
            drop.Child = image;
        }
        info.Children.Add(drop);
        if (scan != null)
        {
            var summary = $"{scan.Width} × {scan.Height}    ·    {scan.Info}    ·    {scan.Ms:N0} ms";
            var redo = Row(lastImage == null ? null : Btn("再次识别", async () => await OnImage(lastImage), "ghost"), Btn("清除预览", () => { ClearScan(); Render(); }, "ghost"));
            info.Children.Add(Columns("* a", Text(summary, 13, Sub), redo).Sp(0, 8));
            var cards = Columns("* 10 * 10 *");
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var read = scan.Slots[i]; var result = c.A.GetValueOrDefault(m.Choices[i]);
                var item = Col(Columns("* a", Text("位置 " + (i + 1), 13, Sub, true), Tag(read.Origin, read.Id == 0 ? Gold : Aqua)),
                    Row(result == null ? null : Pic(result.Icon, 32).Sp(0, 0, 9), Text(result?.Name ?? "未确认", 15, Txt, true)).Sp(0, 11),
                    Text(string.IsNullOrEmpty(read.Label) ? "未读到名称" : "文字  " + read.Label, 12, Sub).Sp(0, 8),
                    Text("相近图标 / 名称", 12, Muted).Sp(0, 12, 0, 5));
                foreach (var h in read.Similar.Take(3))
                {
                    var a = c.A[h.Id];
                    var row = Btn(Columns("a * a", Pic(a.Icon, 21).Sp(0, 0, 7), Text(a.Name, 12.5), Text(h.Size > 0 ? $"{h.Score:F2}" : "文字", 11, Muted)),
                        () => { RememberFix(idx, a); Edit(() => m.Choices[idx] = a.Id); }, "nav", "使用此结果");
                    row.HorizontalContentAlignment = HorizontalAlignment.Stretch; item.Children.Add(row);
                }
                item.Children.Add(Btn("手动纠错", () => PickAug(idx), "soft").Sp(0, 10));
                var tile = Box(item);
                Grid.SetColumn(tile, i * 2); cards.Children.Add(tile);
            }
            info.Children.Add(cards.Sp(0, 9));
        }
        info.Children.Add(Box(Col(Head("本机识别", LocalScanner.Chinese ? "中文 OCR 已就绪 · 图标与名称交叉核对" : "中文 OCR 语言包不可用，仍可识别图标和手动搜索"),
            Text("建议保留三张完整卡片和名称，避免竖图和遮挡。截图只在内存中处理，切换对局或清除预览时释放。纠错仅记录配对与摘要。", 13, Sub, false, true).Sp(0, 10)), Surface).Sp(0, 14));
        info.Children.Add(Head($"本地纠错记录 · {fixes.Count}", null,
            Btn("全部清除", () => { if (Ask("清除纠错记录", "清除本地保存的纠错配对，不影响已选海克斯。", "清除")) { fixes.Clear(); store.Put("corrections", fixes); Render(); } }, "ghost")).Sp(0, 18, 0, 8));
        foreach (var fix in fixes.Take(30))
            info.Children.Add(Columns("a * a", Text(fix.Time, 12, Muted).Sp(0, 0, 16), Text(fix.Was + "   →   " + fix.Now, 13),
                Btn("移除", () => { fixes.Remove(fix); store.Put("corrections", fixes); Render(); }, "ghost")));
        return Layout("识别调试", "手动截图只在本机识别，识别结果会填入对局推荐页。", info, actions);
    }
}
