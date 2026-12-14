using System.Numerics;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Cryptography;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using WpfPixel = System.Windows.Media.PixelFormats;
using Windows.Storage.Streams;

namespace HexMate.Services;

public sealed record Hit(int Id, double Score, double X, double Y, double Size);
public sealed record Seen(int Id, string Origin, string Label, Hit[] Similar, string Signature);
public sealed record ScanReport(Seen[] Slots, int Width, int Height, double Ms, string Info,
    IReadOnlyList<(string Text, double X, double Y)> Lines);

// Match normalized, low-resolution icon luminance. No process memory, hooks or input synthesis.
public sealed class Scanner
{
    private readonly Catalog c;
    private const int N = 12, Count = N * N;
    private readonly (int id, float[] template, ulong hash)[] templates;
    private readonly Dictionary<string, int> names;
    private readonly Dictionary<int, int> commonIcon;
    private readonly Dictionary<int, float[]> detailed;
    private readonly OcrEngine? ocr;
    private readonly NameShape shapes;
    public Scanner(Catalog catalog)
    {
        c = catalog; shapes = new NameShape(c);
        names = c.Augments.GroupBy(a => Catalog.Normalize(a.Name)).Where(g => g.Key.Length > 0 && g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().Id);
        // OCR frequently reads a separator dash as the Han character "一".
        foreach (var a in c.Augments.Where(a => a.Name.Contains('-') || a.Name.Contains('—')))
            names.TryAdd(Catalog.Normalize(a.Name.Replace('-', '一').Replace('—', '一')), a.Id);
        commonIcon = c.Augments.GroupBy(a => Convert.ToHexString(SHA256.HashData(Luma(Bitmap(a.Icon), true))))
            .SelectMany(g => g.Select(a => (a.Id, mark: g.First().Id))).ToDictionary(t => t.Id, t => t.mark);
        detailed = c.Augments.ToDictionary(a => a.Id, a => DetailedTemplate(Bitmap(a.Icon)));
        // Bitmap crops are created on the UI thread, then frozen before any background work.
        templates = c.Augments.Select(a =>
        {
            var t = Template(Bitmap(a.Icon));
            return (a.Id, t, Fingerprint(t));
        }).ToArray();
        try
        {
            var lang = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => l.LanguageTag.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase))
                ?? OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => l.LanguageTag.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
            if (lang != null) ocr = OcrEngine.TryCreateFromLanguage(lang);
        }
        catch (Exception) { ocr = null; }
    }
    public bool Chinese => ocr != null;
    private static BitmapSource Scale(BitmapSource src, int w)
    {
        if (w == src.PixelWidth) return src;
        var bmp = new TransformedBitmap(src, new ScaleTransform((double)w / src.PixelWidth, (double)w / src.PixelWidth));
        bmp.Freeze(); return bmp;
    }
    public static BitmapSource Read(string file)
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (s.Length > 50_000_000) throw new InvalidDataException("图片超过 50 MB，请先裁剪。");
        var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        if (frame.PixelWidth < 100 || frame.PixelHeight < 40 || (long)frame.PixelWidth * frame.PixelHeight > 50_000_000)
            throw new InvalidDataException("截图尺寸超出范围。请使用游戏画面或三张卡片的横向截图。");
        var img = new WriteableBitmap(frame);
        img.Freeze(); return img;
    }
    private static byte[] Luma(BitmapSource src, bool composite = false)
    {
        var bmp = new FormatConvertedBitmap(src, WpfPixel.Bgra32, null, 0);
        int pixels = bmp.PixelWidth * bmp.PixelHeight;
        byte[] buf = new byte[4 * pixels], values = new byte[pixels];
        bmp.CopyPixels(buf, 4 * bmp.PixelWidth, 0);
        for (int j = 0; j < pixels; j++)
        {
            int i = j * 4;
            int l = (buf[i] * 28 + buf[i + 1] * 150 + buf[i + 2] * 78) >> 8;
            values[j] = (byte)(composite ? (l * buf[i + 3] + 20 * (255 - buf[i + 3])) / 255 : l);
        }
        return values;
    }
    private static bool Normalize(Span<float> block)
    {
        float total = 0;
        for (int j = 0; j < Count; j++) total += block[j];
        float mean = total / Count, ss = 0;
        for (int j = 0; j < Count; j++) { block[j] -= mean; ss += block[j] * block[j]; }
        if (ss < Count * 100) return false;
        float factor = 1 / MathF.Sqrt(ss);
        for (int j = 0; j < Count; j++) block[j] *= factor;
        return true;
    }
    private static float[] Template(BitmapSource img)
    {
        var values = Luma(Scale(img, N), true).Select(v => (float)v).ToArray();
        Normalize(values);
        return values;
    }
    // The inner eight-square pattern rejects dissimilar shapes before the more costly correlation.
    private static ulong Fingerprint(ReadOnlySpan<float> t)
    {
        ulong bits = 0;
        for (int y = 2; y < 10; y++)
            for (int x = 2; x < 10; x++)
                bits = (bits << 1) | (t[y * N + x] > .035f ? 1UL : 0UL);
        return bits;
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        Vector<float> sum = Vector<float>.Zero;
        int k = 0;
        for (; k + Vector<float>.Count <= a.Length; k += Vector<float>.Count)
            sum += new Vector<float>(a[k..]) * new Vector<float>(b[k..]);
        float value = System.Numerics.Vector.Sum(sum);
        for (; k < a.Length; k++) value += a[k] * b[k];
        return value;
    }
    private static bool Sample(byte[] pixels, int width, int cx, int cy, int size, Span<float> result)
    {
        int x0 = cx - size / 2, y0 = cy - size / 2;
        if (x0 < 0 || y0 < 0 || x0 + size >= width || y0 + size >= pixels.Length / width) return false;
        int delta = Math.Max(1, size / 24);
        int k = 0;
        for (int y = 0; y < N; y++)
        {
            int r = (y0 + (4 * y + 1) * size / (4 * N)) * width;
            for (int x = 0; x < N; x++)
            {
                int p = r + x0 + (4 * x + 1) * size / (4 * N);
                int q = p + width * delta;
                result[k++] = (pixels[p] + pixels[p + delta] + pixels[q] + pixels[q + delta]) * .25f;
            }
        }
        return Normalize(result);
    }

    // Check a larger patch for the final match. Several icons share a central emblem
    // but differ in the subdued frame. Use local contrast to preserve that frame.
    private const int F = 28;
    private static float[] DetailedTemplate(BitmapSource src)
    {
        var gray = Luma(Scale(src, F), true);
        var arr = new float[F * F];
        for (int i = 0; i < arr.Length; i++) arr[i] = gray[i];
        NormalizeDetail(arr);
        return arr;
    }
    private static void NormalizeDetail(Span<float> pixels)
    {
        float mean = 0;
        foreach (float v in pixels) mean += v;
        mean /= pixels.Length;
        float sum = 0;
        for (int n = 0; n < pixels.Length; n++)
        {
            float value = pixels[n] - mean;
            value = Math.Clamp(value, -75, 125);
            pixels[n] = value;
            sum += value * value;
        }
        float inv = 1 / MathF.Sqrt(Math.Max(1, sum));
        for (int j = 0; j < pixels.Length; j++) pixels[j] *= inv;
    }
    private Hit[] Refine(Hit[] rough, byte[] gray, int width, int height)
    {
        var best = rough.FirstOrDefault();
        if (best == null || best.Score < .79) return rough;
        int bx = (int)Math.Round(best.X * width), by = (int)Math.Round(best.Y * height);
        int d = (int)Math.Round(best.Size * width);
        Span<float> sample = stackalloc float[F * F];
        var candidates = rough.Where(t => Math.Abs(t.Y - best.Y) < .04 && Math.Abs(t.X - best.X) < .035)
            .Select(r => r.Id).Concat(rough.Select(r => r.Id)).Distinct().Take(15).ToHashSet();
        // Include every ID sharing artwork so a repeated icon cannot ever be accepted alone.
        var groups = candidates.Select(i => commonIcon[i]).ToHashSet();
        var results = c.Augments.Where(a => groups.Contains(commonIcon[a.Id])).Select(a => new Hit(a.Id, 0, best.X, best.Y, best.Size)).ToArray();
        var score = new double[results.Length];
        for (int size = Math.Max(F, d - 8); size <= d + 8; size += 2)
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int x0 = bx + dx - size / 2, y0 = by + dy - size / 2;
                    if (x0 < 0 || y0 < 0 || x0 + size >= width || y0 + size >= height) continue;
                    int j = 0;
                    for (int y = 0; y < F; y++)
                    {
                        int src = (y0 + (2 * y + 1) * size / (2 * F)) * width + x0;
                        for (int x = 0; x < F; x++) sample[j++] = gray[src + (2 * x + 1) * size / (2 * F)];
                    }
                    NormalizeDetail(sample);
                    for (int n = 0; n < results.Length; n++)
                    {
                        float value = Dot(sample, detailed[results[n].Id]);
                        if (value > score[n]) score[n] = value;
                    }
                }
        return results.Select((p, i) => p with { Score = score[i] }).OrderByDescending(p => p.Score).ToArray();
    }

    public Hit[][] Icons(BitmapSource image, CancellationToken token, bool quickReject = false)
    {
        const int w = 540;
        var img = Scale(image, w);
        byte[] gray = Luma(img);
        int h = img.PixelHeight;
        var results = new Hit[3][];
        // Look for three aligned icons. Check the centre first to avoid a full-grid sweep of each side.
        Hit[] Search(int slot, Hit? anchor)
        {
            int left = slot == 0 ? 67 : slot == 1 ? 259 : 332;
            int right = slot == 0 ? 208 : slot == 1 ? 281 : 473;
            int top = (int)(h * .12), bottom = (int)(h * .63);
            bool aligned = anchor != null && anchor.Score > .72;
            if (aligned)
            {
                top = (int)(anchor!.Y * h) - 4;
                bottom = top + 8;
            }
            int minSize = aligned ? Math.Max(18, (int)(anchor!.Size * w) - 7) : Math.Max(18, (int)(Math.Min(1.0 * h, w * .56) * .065));
            int maxSize = aligned ? (int)(anchor!.Size * w) + 7 : Math.Min(120, Math.Max(66, (int)(h * .235)));
            if (h < 200) maxSize = Math.Min(146, (int)(h * .95));
            Span<float> samples = stackalloc float[Count];
            var scores = new Hit?[templates.Length];
            for (int size = minSize; size <= maxSize; size += Math.Max(3, size / 7))
            {
                token.ThrowIfCancellationRequested();
                int step = Math.Max(2, size / 11);
                for (int y = top; y <= bottom; y += aligned ? 2 : step)
                    for (int x = left; x <= right; x += step)
                    {
                        if (!Sample(gray, w, x, y, size, samples)) continue;
                        ulong fingerprint = Fingerprint(samples);
                        if (BitOperations.PopCount(fingerprint) is < 3 or > 52) continue;
                        for (int n = 0; n < templates.Length; n++)
                        {
                            var (id, v, hash) = templates[n];
                            if (BitOperations.PopCount(hash ^ fingerprint) > 12) continue;
                            float score = Dot(samples, v);
                            if (score < .66 || scores[n]?.Score >= score) continue;
                            scores[n] = new(id, score, (double)x / w, (double)y / h, (double)size / w);
                        }
                    }
            }
            var best = scores.Where(v => v != null).Select(v => v!).OrderByDescending(v => v.Score).Take(18).ToArray();
            for (int i = 0; i < best.Length; i++)
            {
                var v = best[i];
                var template = templates.First(t => t.id == v.Id).template;
                int x0 = (int)Math.Round(v.X * w), y0 = (int)Math.Round(v.Y * h), s0 = (int)Math.Round(v.Size * w);
                for (int size = Math.Max(16, s0 - 5); size <= s0 + 5; size += 2)
                    for (int y = y0 - 3; y <= y0 + 3; y++)
                        for (int x = x0 - 3; x <= x0 + 3; x++)
                        {
                            if (!Sample(gray, w, x, y, size, samples)) continue;
                            float score = Dot(samples, template);
                            if (score > best[i].Score) best[i] = new(v.Id, score, (double)x / w, (double)y / h, (double)size / w);
                        }
            }
            return best.OrderByDescending(v => v.Score).ToArray();
        }
        results[1] = Search(1, null);
        var anchor = results[1].FirstOrDefault();
        if (quickReject && !(anchor?.Score >= .78)) return [[], results[1], []];
        results[0] = Search(0, anchor);
        results[2] = Search(2, anchor ?? results[0].FirstOrDefault());
        if (results.Any(h => h.Length > 0 && h[0].Score >= .79))
        {
            var big = Scale(image, 1080); var detailedGray = Luma(big);
            for (int i = 0; i < results.Length; i++) results[i] = Refine(results[i], detailedGray, big.PixelWidth, big.PixelHeight);
        }
        return results;
    }
    public static string FrameKey(BitmapSource source, Hit[][] hits)
    {
        // Same art may be used for different augments. Cache by the layout of the title
        // strokes, not the icon alone. Only the small irreversible hash is retained.
        var src = Scale(source, 540);
        var lum = Luma(src);
        uint key = 2166136261;
        foreach (var row in hits)
        {
            if (row.Length == 0 || row[0].Score < .78) { key = unchecked(key * 16777619); continue; }
            var icon = row[0];
            int x = (int)(icon.X * src.PixelWidth), y = (int)(icon.Y * src.PixelHeight);
            int top = Math.Clamp(y + (int)(icon.Size * src.PixelWidth * .5), 0, src.PixelHeight);
            int bottom = Math.Min(top + Math.Max(20, (int)(icon.Size * src.PixelWidth * .98)), src.PixelHeight);
            for (int j = top; j < bottom; j += 2)
                for (int i = Math.Max(0, x - 53); i < Math.Min(x + 53, src.PixelWidth); i += 2)
                {
                    byte bin = lum[j * src.PixelWidth + i] > 135 ? (byte)1 : (byte)0;
                    key = unchecked((key ^ bin) * 16777619);
                }
        }
        return string.Join(',', hits.Select(r => r.FirstOrDefault()?.Id ?? 0)) + "-" + key;
    }
    public static bool Reliable(Hit[] hits) => hits.Length > 0 && hits[0].Score > .93 && (hits.Length == 1 || hits[0].Score - hits[1].Score > .023);
    public async Task<List<(string Text, double X, double Y)>> ReadText(BitmapSource image, CancellationToken ct)
    {
        var list = new List<(string, double, double)>();
        if (ocr == null) return list;
        int w = Math.Min(2350, Math.Max(1400, image.PixelWidth));
        var scaled = Scale(image, w);
        var src = new FormatConvertedBitmap(scaled, WpfPixel.Bgra32, null, 0);
        src.Freeze();
        var bytes = new byte[src.PixelWidth * 4 * src.PixelHeight];
        src.CopyPixels(bytes, src.PixelWidth * 4, 0);
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(), BitmapPixelFormat.Bgra8, src.PixelWidth, src.PixelHeight, BitmapAlphaMode.Ignore);
        var result = await ocr.RecognizeAsync(bitmap).AsTask(ct);
        foreach (var line in result.Lines)
        {
            // Windows may merge all three names into one text line. Split on wide gaps.
            var text = new StringBuilder(); double start = 0, last = 0, y = 0;
            void Flush()
            {
                if (text.Length > 0) list.Add((text.ToString(), (start + last) * .5 / src.PixelWidth, y / src.PixelHeight));
                text.Clear();
            }
            foreach (var word in line.Words)
            {
                var rect = word.BoundingRect;
                if (text.Length > 0 && rect.X - last > Math.Max(rect.Height * 1.4, 22)) Flush();
                if (text.Length == 0) { start = rect.X; y = rect.Y + rect.Height / 2; }
                text.Append(word.Text);
                last = rect.Right;
            }
            Flush();
        }
        return list;
    }
    // Retry only the text band below the icon. The white backing improves
    // segmentation of short Chinese names when Windows discarded the full line.
    private async Task<List<string>> ReadBand(BitmapSource image, Hit hit, int[] candidates, CancellationToken ct)
    {
        int width = image.PixelWidth, height = image.PixelHeight;
        double unit = hit.Size * width;
        int left = Math.Max(0, (int)((hit.X - .10) * width)), right = Math.Min(width, (int)((hit.X + .10) * width));
        int top = Math.Max(0, (int)(hit.Y * height + unit * .47)), bottom = Math.Min(height, (int)(hit.Y * height + unit * 1.48));
        if (right - left < 20 || bottom - top < 12) return [];
        var crop = new CroppedBitmap(image, new Int32Rect(left, top, right - left, bottom - top));
        var img = Scale(crop, 570);
        var luma = Luma(img);
        await Application.Current.Dispatcher.InvokeAsync(() => shapes.Prepare(candidates), DispatcherPriority.Background, ct);
        int visual = shapes.Recognize(luma, 570, candidates);
        if (visual != 0) return [Catalog.Normalize(c.A[visual].Name)];
        if (ocr == null) return [];
        var data = new byte[luma.Length * 4];
        for (int i = 0; i < luma.Length; i++)
        {
            byte v = (byte)Math.Clamp(255 - (luma[i] - 90) * 2, 0, 255);
            int offset = i * 4;
            data[offset] = data[offset + 1] = data[offset + 2] = v; data[offset + 3] = 255;
        }
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(data.AsBuffer(), BitmapPixelFormat.Bgra8, img.PixelWidth, img.PixelHeight, BitmapAlphaMode.Ignore);
        var response = await ocr.RecognizeAsync(bitmap).AsTask(ct);
        return response.Lines.Select(r => Catalog.Normalize(r.Text)).Where(t => t.Length > 0).ToList();
    }
    public int[] VisibleNames(IEnumerable<(string Text, double X, double Y)> lines)
    {
        // Keep punctuation when it distinguishes the two identically pronounced names.
        var matches = new List<int>();
        foreach (var line in lines)
        {
            var term = Catalog.Normalize(line.Text);
            if (term.Length < 2) continue;
            if (names.TryGetValue(term, out int id)) matches.Add(id);
            else
            {
                var exact = c.Augments.Where(a => a.Name.Normalize(NormalizationForm.FormKC) == line.Text.Trim().Normalize(NormalizationForm.FormKC)
                    && a.Name.Any(char.IsPunctuation)).ToArray();
                if (exact.Length == 1) matches.Add(exact[0].Id);
            }
        }
        return matches.Distinct().ToArray();
    }
    public static int Distance(string a, string b)
    {
        int[] row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            int prev = row[0]; row[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int next = row[j];
                row[j] = Math.Min(Math.Min(row[j - 1] + 1, row[j] + 1), prev + (a[i - 1] == b[j - 1] ? 0 : 1));
                prev = next;
            }
        }
        return row[^1];
    }
    public async Task<ScanReport> Scan(BitmapSource image, CancellationToken token, bool thorough = true, Hit[][]? precomputed = null)
    {
        var sw = Stopwatch.StartNew();
        if (image.PixelWidth < 100 || image.PixelHeight < 40 || image.PixelHeight > image.PixelWidth * 1.4 ||
            (long)image.PixelWidth * image.PixelHeight > 50_000_000)
            throw new InvalidDataException("请选择包含三张卡片的横向游戏截图。");
        var icons = precomputed ?? Icons(image, token);
        var lines = new List<(string Text, double X, double Y)>();
        bool used = thorough || !icons.All(Reliable);
        string info = ocr == null ? "本机缺少中文 OCR，已使用图标匹配" : used ? "图标与中文 OCR 交叉核对" : "图标匹配";
        if (used && ocr != null)
        {
            try { lines = await ReadText(image, token); }
            catch (Exception ex) when (ex is not OperationCanceledException) { info = "OCR 暂不可用，已使用图标匹配"; if (App.IsCheck) info += ex.Message; }
        }
        var found = new Seen[3];
        for (int i = 0; i < 3; i++)
        {
            var hits = icons[i];
            bool reliable = Reliable(hits);
            int iconId = reliable ? hits[0].Id : 0;
            var textRows = lines.Where(r => r.Y > .05 && r.Y < .85 && (r.X < .406 ? 0 : r.X > .594 ? 2 : 1) == i)
                .Select(r => (T: Catalog.Normalize(r.Text), r.X, r.Y))
                .Where(r => r.T.Length is >= 1 and <= 16).ToArray();
            var exact = textRows.Where(r => names.ContainsKey(r.T)).OrderBy(r => Math.Abs(r.Y - .435)).ToArray();
            int textId = exact.Length > 0 ? names[exact[0].T] : 0;
            bool correlated = false;
            string recovered = "";
            if (textId == 0 && hits.Length > 0 && hits[0].Score > .84)
            {
                // An OCR error may be repaired only if the best icon family and a unique near name agree.
                var family = hits.Where(h => h.Score > hits[0].Score - .025)
                    .Select(h => commonIcon[h.Id]).ToHashSet();
                var valid = c.Augments.Where(a => family.Contains(commonIcon[a.Id])).ToArray();
                var near = valid.Where(a =>
                {
                    string key = Catalog.Normalize(a.Name);
                    return textRows.Any(r => r.T == key || (r.T.Length >= 3 && key.Length >= 3 && Distance(r.T, key) <= (key.Length >= 6 ? 2 : 1)));
                }).ToArray();
                if (near.Length == 1) { textId = near[0].Id; correlated = true; }
            }
            if (textId == 0 && iconId == 0 && hits.Length > 0 && hits[0].Score > .84)
            {
                try
                {
                    var possibilities = hits.Where(h => h.Score >= hits[0].Score - .07).Select(h => h.Id).Distinct().ToArray();
                    var retried = await ReadBand(image, hits[0], possibilities, token);
                    var filtered = possibilities.Where(id => retried.Contains(Catalog.Normalize(c.A[id].Name))).ToArray();
                    if (filtered.Length == 1)
                    {
                        recovered = Catalog.Normalize(c.A[filtered[0]].Name);
                        textId = filtered[0]; correlated = true;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException) { }
            }
            int result = iconId != 0 && textId != 0 && iconId != textId ? 0 : iconId != 0 ? iconId : textId;
            string source = result == 0 ? (textId != 0 ? "图文不一致" : "待确认") : correlated ? "图文复核" : textId == iconId ? "图文一致" : iconId != 0 ? "图标" : "文字";
            string raw = recovered.Length != 0 ? recovered : exact.Length > 0 ? exact[0].T : textRows.OrderBy(r => Math.Abs(r.Y - .435)).FirstOrDefault().T ?? "";
            var close = textRows.Where(r => r.T.Length >= 3).SelectMany(r => names.Where(k => Math.Abs(k.Key.Length - r.T.Length) <= 1 && Distance(k.Key, r.T) == 1)
                .Select(k => new Hit(k.Value, .65, r.X, r.Y, 0)));
            var more = hits.Where(h => h.Score >= .60).Concat(close).OrderByDescending(h => h.Score).DistinctBy(t => t.Id).ToList();
            if (textId > 0 && !more.Any(t => t.Id == textId)) more.Insert(0, new(textId, 1, exact.FirstOrDefault().X, exact.FirstOrDefault().Y, 0));
            string signature = raw.Length == 0 && more.Count == 0 ? "" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{raw}/{string.Join('-', more.Take(2).Select(h => h.Id))}")))[..16];
            found[i] = new(result, source, raw, more.Take(5).ToArray(), signature);
        }
        foreach (var dup in found.Where(r => r.Id != 0).GroupBy(r => r.Id).Where(g => g.Count() > 1))
            for (int slot = 0; slot < 3; slot++)
                if (found[slot].Id == dup.Key) found[slot] = found[slot] with { Id = 0, Origin = "重复项待确认" };
        return new(found, image.PixelWidth, image.PixelHeight, sw.Elapsed.TotalMilliseconds, info, lines);
    }
}
