using System.Windows.Controls.Primitives;

namespace HexMate;

// Standalone release smoke check. No client, network, credentials or user data are used.
public sealed partial class Shell
{
    private static BitmapSource Snapshot(FrameworkElement view)
    {
        view.UpdateLayout();
        int w = (int)Math.Ceiling(view.ActualWidth), h = (int)Math.Ceiling(view.ActualHeight);
        var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        target.Render(view); target.Freeze();
        return target;
    }
    private static void SaveImage(BitmapSource image, string file)
    {
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(image));
        using var stream = File.Create(file); enc.Save(stream);
    }
    private BitmapSource Fixture(int width, int[] ids, double row, double spacing, int hidden = -1, bool noIcons = false, double scale = 1, int style = 0)
    {
        int height = width * 9 / 16;
        var canvas = new Canvas { Width = width, Height = height, Background = Blend(style % 2 == 0 ? "#162D45" : "#10171B", style % 2 == 0 ? "#131E2C" : "#252234") };
        for (int i = 0; i < 3; i++)
        {
            double x = width * (.5 + (i - 1) * spacing), y = height * row;
            var a = c.A[ids[i]];
            var size = width * .068 * scale;
            if (i == hidden) continue;
            if (!noIcons)
            {
                var img = Pic(a.Icon, size); Canvas.SetLeft(img, x - size / 2); Canvas.SetTop(img, y - size / 2); canvas.Children.Add(img);
            }
            var t = Text(style == -1 ? new[] { "英雄图鉴", "商店", "近期购买" }[i] : a.Name, width * .016 * scale, style % 3 == 1 ? Gold : Txt, style % 2 == 0);
            t.FontFamily = new FontFamily("Microsoft YaHei UI");
            t.TextAlignment = TextAlignment.Center; t.Width = width * Math.Min(spacing - .01, .225);
            Canvas.SetLeft(t, x - t.Width / 2); Canvas.SetTop(t, y + size * .66); canvas.Children.Add(t);
        }
        canvas.Measure(new Size(width, height)); canvas.Arrange(new Rect(0, 0, width, height));
        return Snapshot(canvas);
    }
    public async Task Check(string folder)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "results.txt");
        File.WriteAllText(path, "HexMate · offline desktop checks\n");
        void Report(string msg) => File.AppendAllText(path, msg + Environment.NewLine);
        void CheckThat(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("Failed: " + name);
            Report("PASS " + name);
        }
        CheckThat(!store.Volatile && m.Demo && m.Choices.Length == 3, "first start and SQLite");
        CheckThat(c.Augments.All(x => Bitmap(x.Icon).PixelWidth == 80), "all icons load locally");
        Width = 1280; Height = 890;
        for (int n = 0; n < tabs.Length; n++)
        {
            Navigate(n);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            SaveImage(Snapshot(frame), Path.Combine(folder, $"view-{n}.png"));
            if (n == 1 || n == 3)
            {
                searchBoxes["page"].Text = n == 1 ? "ez" : "无尽";
                await Task.Delay(180);
            }
        }
        Report("PASS nine page renders");
        Navigate(0);
        InspectDialog(folder, "detail", () => Details(c.A[1996]));
        InspectDialog(folder, "route", () => RouteDialog(engine.Evaluate(m).Route));
        InspectDialog(folder, "picker", PickHero);
        InspectDialog(folder, "item", () => ItemView(c.I[3078]));
        InspectDialog(folder, "hero", () => HeroView(c.H[81]));
        InspectDialog(folder, "combo", () => Combo(c.Links[0]));
        InspectDialog(folder, "connect", QuickConnect);
        InspectDialog(folder, "api", ConfigureAI);
        Report("PASS eight action dialogs");
        ShowOverlay(false); panel!.UpdateLayout();
        SaveImage(Snapshot((FrameworkElement)panel.Content), Path.Combine(folder, "memo.png"));
        HideOverlay();
        Report("PASS overlay construction and dismissal");
        Navigate(0);
        Edit(() => m.Confirm(1996, c));
        CheckThat(m.Choices.All(i => i == 0) && m.Owned.Last() == 1996, "confirm updates both views");
        CheckThat(store.Get("match", new Match()).Owned.Contains(1996), "persistence");
        SaveImage(Snapshot(frame), Path.Combine(folder, "after.png"));
        Undo(); toast.Visibility = Visibility.Collapsed;
        CheckThat(m.Choices[0] == 1996, "undo");
        m.Demo = false; store.Archive(m); var hist = store.History(); CheckThat(hist.Count == 1, "history");
        store.Delete(hist[0].Id);
        var orig = c.Links;
        store.Publish(c, orig[..^1]); CheckThat(c.Links.Length == orig.Length - 1, "rule release");
        store.Publish(c, store.Get("previous." + c.Patch, Array.Empty<Link>())); CheckThat(c.Links.Length == orig.Length, "rollback");
        try { store.Publish(c, [new(4, 4, "bad")]); } catch (InvalidDataException) { }
        CheckThat(c.Links.Length == orig.Length, "invalid update rejected");
        const string data = """
            {"activePlayer":{"riotId":"fixture","currentGold":348.45,"level":8},
             "allPlayers":[{"riotId":"fixture","rawChampionName":"game_character_displayname_Ezreal","items":[{"itemID":3057,"slot":0}],"isDead":false}],
             "gameData":{"gameMode":"KIWI","gameTime":123,"mapNumber":12}}
            """;
        using (var local = new LiveClient())
        {
            var lf = LiveClient.Parse(Encoding.UTF8.GetBytes(data), c);
            CheckThat(lf is { Hero: 81, Gold: 348, Items: [3057] }, "local KIWI sample");
            CheckThat(LiveClient.Parse(Encoding.UTF8.GetBytes(data.Replace("KIWI", "CLASSIC")), c) == null, "mode guard");
        }
        var example = Match.Example();
        example.Log.Add("private");
        CheckThat(!Remote.Context(example, c.A[1996], c).Contains("private"), "no history in AI payload");
        opt.SaveKey("dummy-test"); CheckThat(opt.GetKey() == "dummy-test" && opt.ProtectedKey != "dummy-test", "DPAPI"); opt.SaveKey("");
        Width = 1030; Height = 728;
        m = Match.Example(); m.Choices = [1156, 1318, 1996]; m.Bag = [3113, 1058, 1052, 1001, 1058, 1042]; Render();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        SaveImage(Snapshot(frame), Path.Combine(folder, "small.png"));
        NewMatch();
        CheckThat(m.Hero == 0 && m.Owned.Count == 0 && m.Gold == null && m.Bag.Count == 0, "reset");
        TestWorkflow(CheckThat);
        var detector = LocalScanner;
        Report("Chinese OCR " + detector.Chinese);
        int nCase = 0;
        foreach (var (size, ids, cy, spacing, hidden, textOnly) in new (int, int[], double, double, int, bool)[]{
            (2560,[1996,1048,1113],.33,.21,-1,false),
            (3840,[1152,1018,1361],.38,.22,-1,false),
            (1920,[1048,1113,1320],.31,.18,1,false),
            (1920,[1077,1320,1048],.33,.23,-1,true)
        })
        {
            var image = Fixture(size, ids, cy, spacing, hidden, textOnly);
            if (nCase == 0) SaveImage(image, Path.Combine(folder, "input.png"));
            var scanResult = await Task.Run(() => detector.Scan(image, default));
            Report($"Fixture {nCase} expected {string.Join(',', ids)} hidden {hidden}  got {string.Join(" / ", scanResult.Slots.Select(x => $"{x.Id}-{x.Origin}:{x.Label} [{x.Similar.FirstOrDefault()?.Score:F2}]"))} {scanResult.Ms:F1} ms");
            Report(scanResult.Info);
            if (nCase == 0) { lastImage = image; scan = scanResult; }
            if (detector.Chinese)
                CheckThat(scanResult.Slots.Select(s => s.Id).SequenceEqual(ids.Select((id, i) => i == hidden ? 0 : id)), "fixture " + nCase);
            if (hidden >= 0) CheckThat(scanResult.Slots[hidden].Id == 0, "no guess on blank");
            nCase++;
        }
        m = Match.Example(); Navigate(6);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        SaveImage(Snapshot(frame), Path.Combine(folder, "review.png"));
        if (Environment.GetCommandLineArgs().Contains("--matrix")) await Matrix(folder, Report);
        if (Environment.GetCommandLineArgs().Contains("--stress")) await Stress(folder, Report);
        Report("END");
    }
    private static IEnumerable<T> Visuals<T>(DependencyObject element) where T : DependencyObject
    {
        if (element is T root) yield return root;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            foreach (var kid in Visuals<T>(VisualTreeHelper.GetChild(element, i))) yield return kid;
    }
    private void TestWorkflow(Action<bool, string> check)
    {
        static void Click(Button b) { if (!b.IsEnabled) throw new InvalidOperationException("Disabled action"); b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        void InDialog(Action<Window> interact, Action open)
        {
            Exception? failed = null;
            bool called = false;
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                var dlg = OwnedWindows.OfType<Window>().First();
                try { interact(dlg); called = true; }
                catch (Exception e) { failed = e; }
                finally { if (dlg.IsVisible) dlg.Close(); }
            });
            open();
            if (failed != null || !called) throw new InvalidOperationException("Dialog not operational", failed);
        }
        void PickText(string value, Action open)
        {
            InDialog(dialog =>
            {
                Visuals<TextBox>(dialog).First().Text = value;
                dialog.UpdateLayout();
                var selected = Visuals<Button>(dialog).First(x => x.Content is Grid);
                Click(selected);
            }, open);
        }
        PickText("ez", PickHero);
        check(m.Hero == 81 && m.Owned.Count == 0 && m.Bag.Count == 0, "select hero by alias from empty state");
        PickText("升级耀光", () => PickAug(0));
        PickText("zghs", () => PickAug(1));
        PickText("老练狙神", () => PickAug(2));
        check(m.Choices.SequenceEqual([1996, 1048, 1113]), "three picker dialogs and pinyin");
        frame.UpdateLayout();
        var choose = Visuals<Button>(frame).First(b => b.Content as string == "选了这张"); Click(choose);
        check(m.Owned.SequenceEqual([1996]) && engine.Evaluate(m).Route.Path[0].Item.Id == 3078, "actual card button and gear");
        InDialog(dlg =>
        {
            Visuals<TextBox>(dlg).Single().Text = "1450"; Click(Visuals<Button>(dlg).First(b => b.IsDefault));
        }, () => Number("金币", null, 0, 99999, n => Edit(() => m.Gold = n)));
        var p = engine.Evaluate(m).Route.Buy!;
        check(p.Steps[0].Item.Id == 3057 && p.Gap == 1883, "prioritize sheen activation");
        InDialog(dlg => Click(Visuals<Button>(dlg).Single(b => b.Content as string == "我已购买")), () => ApplySteps(p));
        check(m.Bag.Contains(3057) && m.Gold == p.Left && engine.Rate(c.A[1996], m).Missing.Length == 0, "record purchase");
        Undo(); check(m.Bag.Count == 0 && m.Gold == 1450, "undo purchase");
        PickText("升级收集者", () => PickAug(ownedIndex: 0));
        check(m.Owned.SequenceEqual([1320]) && engine.Evaluate(m).Route.Path[0].Item.Id == 6676, "selected-item correction");
        m.Choices = [1336, 1048, 1113];
        Edit(() => m.Confirm(1336, c));
        frame.UpdateLayout();
        check(Visuals<TextBlock>(frame).Any(t => t.Text.Contains("还缺 收集者") && t.Text.Contains("无尽之刃")), "owned pair still needs two items");
        Edit(() => m.Bag = [6676, 3031]);
        frame.UpdateLayout();
        check(Visuals<TextBlock>(frame).Any(t => t.Text == "已联动"), "owned pair activated by equipment");
        Edit(() => m.Bag.Remove(3031));
        frame.UpdateLayout();
        check(Visuals<TextBlock>(frame).Any(t => t.Text == "还缺 无尽之刃"), "sale restores gate warning");
        NewMatch();
        check(m.Hero == 0 && store.History().First().Value.Owned.Contains(1320), "archived match");
        toast.Visibility = Visibility.Collapsed;
    }
    private sealed record StressCase(string File, string Font, int Width, int[] Ids);
    private async Task Stress(string folder, Action<string> report)
    {
        var list = JsonSerializer.Deserialize<StressCase[]>(await File.ReadAllTextAsync(Path.Combine(folder, "cases.json")), Catalog.Json)!;
        var detail = new List<string> { "file;font;slot;actual;detected;label;origin;lead;score;time" };
        int total = 0, correct = 0, wrong = 0, blanks = 0, falsePos = 0, full = 0, region = 0;
        var times = new List<double>();
        foreach (var t in list)
        {
            if (Path.GetFileName(t.File) != t.File || !t.File.EndsWith(".jpg")) throw new InvalidDataException();
            var bmp = Scanner.Read(Path.Combine(folder, t.File));
            var scanResult = await Task.Run(() => LocalScanner.Scan(bmp, default));
            times.Add(scanResult.Ms);
            if (scanResult.Slots.Select(v => v.Id).SequenceEqual(t.Ids)) full++;
            for (int i = 0; i < t.Ids.Length; i++)
            {
                var s = scanResult.Slots[i]; int id = t.Ids[i];
                if (id == 0) { blanks++; if (s.Id > 0) falsePos++; }
                else
                {
                    total++;
                    if (s.Id == id) correct++;
                    else if (s.Id > 0) wrong++;
                }
                if (s.Similar.Any(p => p.Score > .835 && p.Size > 0)) region++;
                detail.Add($"{t.File};{t.Font};{i};{c.A.GetValueOrDefault(id)?.Name};{c.A.GetValueOrDefault(s.Id)?.Name};{s.Label};{s.Origin};{s.Similar.FirstOrDefault()?.Id};{s.Similar.FirstOrDefault()?.Score:F3};{scanResult.Ms:F1}");
            }
        }
        times.Sort();
        report($"JPEG correct={correct}/{total}, wrong={wrong}, pending={total - correct - wrong}, blanks={blanks}, falsePositives={falsePos}, fullScreens={full}/{list.Length}, aligned={region}, P95={times[(int)(times.Count * .95)]:F1}ms");
        File.WriteAllLines(Path.Combine(folder, "stress.csv"), detail, Encoding.UTF8);
    }
    private void InspectDialog(string folder, string name, Action open)
    {
        bool shown = false;
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            var dlg = OwnedWindows.OfType<Window>().First(x => x.IsVisible);
            try
            {
                var visual = (FrameworkElement)dlg.Content;
                var root = visual;
                while (VisualTreeHelper.GetParent(root) is FrameworkElement parent) root = parent;
                SaveImage(Snapshot(root), Path.Combine(folder, name + ".png")); shown = true;
            }
            finally { dlg.Close(); }
        });
        open();
        if (!shown) throw new InvalidOperationException(name + " dialog did not render");
    }
    private async Task Matrix(string folder, Action<string> report)
    {
        var detector = LocalScanner;
        m = new Match { Hero = 81, Gold = 1500 }; Width = 1280; Height = 890; Navigate(0); toast.Visibility = Visibility.Collapsed;
        var lines = new List<string> { "width;case;slot;id;expected;read;result;source;label;topIcon;ms" };
        foreach (int width in new[] { 2560, 3840 })
        {
            var rng = new Random(width);
            var ordered = c.Augments.OrderBy(_ => rng.Next()).Select(a => a.Id).ToArray();
            int pending = 0, wrong = 0, ok = 0, groups = 0, blind = 0, confident = 0, wrongIcon = 0;
            List<double> times = [];
            foreach (int[] ids in ordered.Chunk(3))
            {
                int n = times.Count;
                double space = new[] { .182, .202, .215, .236 }[n % 4];
                double scale = new[] { .78, .88, 1.0, 1.1 }[n / 4 % 4];
                double y = new[] { .263, .312, .356, .401 }[n / 8 % 4];
                var img = Fixture(width, ids, y, space, scale: scale, style: n);
                var sw = Stopwatch.StartNew();
                var hits = await Task.Run(() => detector.Icons(img, default));
                var r = await Task.Run(() => detector.Scan(img, default, true, hits));
                AcceptScan(r, true);
                frame.UpdateLayout();
                var render = Snapshot(frame);
                double ms = sw.Elapsed.TotalMilliseconds;
                times.Add(ms);
                bool all = true;
                for (int slot = 0; slot < 3; slot++)
                {
                    var s = r.Slots[slot];
                    int id = ids[slot];
                    if (s.Id == id) ok++;
                    else
                    {
                        all = false;
                        if (s.Id == 0) pending++; else wrong++;
                    }
                    if (hits[slot].Length > 0 && hits[slot][0].Score > .835) blind++;
                    if (Scanner.Reliable(hits[slot]))
                    {
                        confident++;
                        if (hits[slot][0].Id != id) wrongIcon++;
                    }
                    lines.Add($"{width};{n};{slot};{id};{c.A[id].Name};{s.Id};{c.A.GetValueOrDefault(s.Id)?.Name};{s.Origin};{s.Label};{hits[slot].FirstOrDefault()?.Id};{ms:F1}");
                }
                if (all) groups++;
                else if (wrong + pending <= 5) SaveImage(img, Path.Combine(folder, $"case-{width}-{n}.png"));
                if (n % 10 == 9) await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
            times.Sort();
            report($"MATRIX {width}  correct={ok}, pending={pending}, wrong={wrong}, complete={groups}/{times.Count}, candidates={blind}, iconOnly={confident}, iconOnlyWrong={wrongIcon}, median={times[times.Count / 2]:F1} P95={times[(int)(times.Count * .95)]:F1} ms");
            File.WriteAllLines(Path.Combine(folder, "matrix.csv"), lines, Encoding.UTF8);
            int blanks = 0, falsePositives = 0;
            for (int k = 0; k < 12; k++)
            {
                int hidden = k % 3;
                bool negative = k >= 6;
                var test = Fixture(width, ordered.Skip(k * 3).Take(3).ToArray(), .32, .205, negative ? -1 : hidden, negative, .95, negative ? -1 : 1);
                var result = await Task.Run(() => detector.Scan(test, default));
                blanks += negative ? 3 : 1;
                falsePositives += negative ? result.Slots.Count(s => s.Id != 0) : result.Slots[hidden].Id == 0 ? 0 : 1;
            }
            report($"NEGATIVE {width} empty={blanks} false positives={falsePositives}");
            if (falsePositives > 0) throw new InvalidOperationException("Unrecognized content assigned a card ID");
        }
    }
}
