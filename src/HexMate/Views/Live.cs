namespace HexMate;

public sealed partial class Shell
{
    private readonly DispatcherTimer liveTimer = new() { Interval = TimeSpan.FromSeconds(1.35) };
    private CancellationTokenSource? watcher;
    private LiveClient? live;
    private bool observing, hadLive, hadCards;
    private int noCards, noData;
    private double seconds;
    private string lastTriplet = "";
    private string liveIssue = "";
    private string savedBoard = "";
    private int liveHero;
    private LiveFrame? latestFrame;
    private long readAfter, shopAfter;
    private bool shopVisible;
    private int[] lastDetected = [0, 0, 0];
    private void StopWatch()
    {
        liveTimer.Stop(); liveTimer.Tick -= Poll;
        watcher?.Cancel(); watcher?.Dispose(); watcher = null;
        live?.Dispose(); live = null;
        if (autoPanel) HideOverlay();
        readAfter = shopAfter = 0; latestFrame = null; shopVisible = false; hadCards = false; lastTriplet = "";
        liveLabel = "本地模式"; liveIssue = "";
        Status();
    }
    private void StartWatch()
    {
        StopWatch();
        if (!opt.EnableLive || App.IsCheck) return;
        try
        {
            watcher = new(); live = new();
            liveLabel = "等待 KIWI 对局"; Status();
            liveTimer.Tick += Poll; liveTimer.Start();
        }
        catch (Exception) { liveLabel = "请手动输入"; Status(); }
    }
    private void Indicate(string label, string issue = "")
    {
        if (liveLabel == label && liveIssue == issue) return;
        liveLabel = label; liveIssue = issue; Status();
    }
    private void ApplyLive(LiveFrame frame)
    {
        bool changedGame = !hadLive || frame.Seconds + 15 < seconds || liveHero != frame.Hero;
        if (changedGame)
        {
            if (hadLive || m.Demo || m.Hero != frame.Hero) NewMatch(frame.Hero);
            hadCards = false; lastTriplet = ""; savedBoard = ""; noCards = 0;
        }
        hadLive = true; liveHero = frame.Hero;
        seconds = frame.Seconds; noData = 0;
        string stamp = $"{frame.Hero}:{string.Join(',', frame.Items)}:{frame.Level}:{frame.Gold}:{frame.Complete}";
        bool fromOfficial = frame.Augments != null && frame.Augments.Length > m.Owned.Count;
        if (stamp != savedBoard || fromOfficial)
        {
            // Keep the current picker, screenshot revision and keyboard focus intact during passive updates.
            bool refresh = m.Level != frame.Level || !m.Bag.SequenceEqual(frame.Items) || m.Hero != frame.Hero ||
                m.Gold / 25 != frame.Gold / 25 || fromOfficial;
            m.Hero = frame.Hero; m.Gold = frame.Gold; m.Level = frame.Level;
            if (frame.Complete) m.Bag = [.. frame.Items];
            if (fromOfficial)
            {
                m.Owned = [.. frame.Augments!]; m.Choices = [0, 0, 0]; lastTriplet = ""; hadCards = false; ClearScan();
            }
            m.Fix(c); savedBoard = stamp;
            if (refresh) { Save(); if (screen == 0) Render(); else UpdateOverlay(); }
        }
        Indicate(frame.Complete ? "已连接本机对局" : "装备待确认");
    }
    private async void Poll(object? sender, EventArgs args)
    {
        if (observing || watcher == null || live == null || !IsEnabled || !ready) return;
        var ct = watcher.Token;
        observing = true;
        try
        {
            bool query = Environment.TickCount64 >= readAfter;
            LiveFrame? frame = latestFrame;
            if (query)
            {
                try { frame = await live.Read(c, ct); }
                catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException)
                { frame = null; Indicate("等待 KIWI 对局", "本机接口暂不可用，仍可使用截图和手动模式。"); }
                if (ct.IsCancellationRequested) return;
                latestFrame = frame;
                readAfter = Environment.TickCount64 + 1200;
                if (frame == null)
                {
                    if (autoPanel) HideOverlay();
                    liveTimer.Interval = TimeSpan.FromSeconds(1.35);
                    if (hadLive && ++noData >= 6)
                    {
                        hadLive = false; savedBoard = ""; lastTriplet = "";
                        if (autoPanel) HideOverlay();
                        NewMatch();
                    }
                    Indicate("等待 KIWI 对局", "未收到可用的 KIWI 数据。国服接口可能不同，请使用手动模式。");
                    return;
                }
                ApplyLive(frame);
            }
            if (frame == null) return;
            bool show = opt.AlwaysRoute || opt.ShowOnDeath && frame.Dead;
            IntPtr fg = Win.ForegroundGame();
            liveTimer.Interval = TimeSpan.FromMilliseconds(fg != 0 && opt.WatchCards ? 285 : 1200);
            if (fg == 0)
            {
                if (autoPanel) HideOverlay();
                return;
            }
            if (!scanning && (opt.WatchCards || opt.ShowOnShop))
            {
                var img = await Task.Run(() => Win.VisibleGame(fg), ct);
                if (img == null) { Indicate("画面暂不可用"); return; }
                int start = revision;
                if (opt.WatchCards)
                {
                    var detector = LocalScanner;
                    var matches = await Task.Run(() => detector.Icons(img, ct, !hadCards), ct);
                    if (ct.IsCancellationRequested || start != revision || Win.ForegroundGame() != fg) return;
                    var centers = matches.Where(h => h.Length > 0 && h[0].Score > .835).Select(h => h[0].Y).ToArray();
                    bool looksLikeCards = centers.Length >= 2 && centers.Max() - centers.Min() < .045;
                    if (looksLikeCards)
                    {
                        var key = await Task.Run(() => Scanner.FrameKey(img, matches), ct);
                        noCards = 0;
                        if (key != lastTriplet)
                        {
                            var result = await Task.Run(() => detector.Scan(img, ct, true, matches), ct);
                            if (ct.IsCancellationRequested || start != revision || Win.ForegroundGame() != fg) return;
                            int[] observed = result.Slots.Select(s => s.Id).ToArray();
                            if (observed.Count(n => n != 0) >= 2)
                            {
                                lastTriplet = key;
                                if (!hadCards || !observed.SequenceEqual(lastDetected))
                                {
                                    hadCards = true; lastDetected = observed;
                                    AcceptScan(result, true);
                                }
                            }
                            else if (hadCards && !observed.SequenceEqual(lastDetected))
                            {
                                // Never leave scores from a replaced slot visible when a new image is ambiguous.
                                lastDetected = observed; AcceptScan(result, true);
                            }
                        }
                        show |= hadCards;
                    }
                    else if (hadCards && ++noCards >= 2)
                    {
                        hadCards = false; lastTriplet = "";
                        Indicate("请确认实际选择");
                        // Disappearance is not a selection. Leave the last choices on the desktop for confirmation.
                    }
                }
                if (opt.ShowOnShop && !hadCards && Environment.TickCount64 >= shopAfter)
                {
                    var detector = LocalScanner;
                    var lines = await Task.Run(() => detector.ReadText(img, ct), ct);
                    if (ct.IsCancellationRequested || start != revision || Win.ForegroundGame() != fg) return;
                    string[] words = ["所有物品", "推荐装备", "所有装备", "物品配方", "可合成为", "收藏夹", "出售", "撤销", "购买"];
                    shopVisible = words.Count(w => lines.Any(l => l.Text.Contains(w))) >= 2;
                    shopAfter = Environment.TickCount64 + 850;
                }
            }
            show |= opt.ShowOnShop && !hadCards && shopVisible;
            if (show && panel == null) ShowOverlay(true);
            if (!show && autoPanel) HideOverlay();
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (!ct.IsCancellationRequested) Indicate("需手动确认", "本机连接或识别失败，可以继续手动操作。"); }
        finally { observing = false; }
    }
}
