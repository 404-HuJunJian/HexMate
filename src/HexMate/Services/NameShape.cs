using System.Windows.Controls;
using Wpf = System.Windows.Media;
namespace HexMate.Services;

// Literal name templates are only used in the label strip directly under a strong
// icon match. They never choose between arbitrary entries from other parts of an image.
internal sealed class NameShape
{
    private const int X = 112, Y = 22;
    private readonly Dictionary<int, List<(double ratio, float[] mask)>> data = [];
    private readonly Dictionary<int, string> titles;
    public NameShape(Catalog c)
    {
        titles = c.Augments.ToDictionary(a => a.Id, a => a.Name);
    }
    private List<(double ratio, float[] mask)> Load(int id)
    {
        lock (data)
        {
            if (data.TryGetValue(id, out var cached)) return cached;
            var models = new List<(double ratio, float[] mask)>();
            foreach (var weight in new[] { FontWeights.Normal, FontWeights.Bold })
            {
                var text = new FormattedText(titles[id], CultureInfo.GetCultureInfo("zh-CN"), FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Microsoft YaHei UI, Microsoft YaHei"), FontStyles.Normal, weight, FontStretches.Normal),
                    40, Brushes.White, 1);
                int w = (int)Math.Ceiling(text.Width) + 12, h = (int)Math.Ceiling(text.Height) + 12;
                var visual = new DrawingVisual();
                using (var draw = visual.RenderOpen()) draw.DrawText(text, new Point(6, 6));
                var im = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                im.Render(visual);
                var argb = new byte[w * h * 4]; im.CopyPixels(argb, w * 4, 0);
                var px = new byte[w * h];
                for (int i = 0; i < px.Length; i++) px[i] = argb[i * 4 + 3];
                var rect = Bounds(px, w, 0, h - 1);
                if (rect.r > rect.l) models.Add(((rect.r - rect.l + 1.0) / (rect.b - rect.t + 1), Mask(px, w, rect)));
            }
            return data[id] = models;
        }
    }
    // Render WPF templates on the dispatcher. Cache only the sampled arrays, never visuals.
    public void Prepare(int[] ids)
    {
        foreach (int id in ids) Load(id);
    }
    private static (int l, int r, int t, int b) Bounds(byte[] src, int w, int top, int bottom)
    {
        int l = w, r = -1, t = bottom, b = top;
        for (int y = top; y <= bottom; y++) for (int x = 0; x < w; x++)
        {
            if (src[y * w + x] < 97) continue;
            l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y);
        }
        return (l, r, t, b);
    }
    private static float[] Mask(byte[] pixels, int w, (int l, int r, int t, int b) rect)
    {
        var cells = new float[X * Y];
        var counts = new int[cells.Length];
        int width = rect.r - rect.l + 1, height = rect.b - rect.t + 1;
        for (int y = 0; y < height; y++)
        {
            int row = ((2 * y + 1) * Y / (2 * height)) * X;
            for (int x = 0; x < width; x++)
            {
                int ix = row + ((2 * x + 1) * X / (2 * width));
                cells[ix] += pixels[(y + rect.t) * w + x + rect.l]; counts[ix]++;
            }
        }
        float sum = 0;
        for (int i = 0; i < cells.Length; i++)
        {
            if (counts[i] > 0) cells[i] /= counts[i];
            else cells[i] = i % X > 0 ? cells[i - 1] : 0;
            sum += cells[i];
        }
        float sq = 1;
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] -= sum / cells.Length; sq += cells[i] * cells[i];
        }
        float norm = 1f / MathF.Sqrt(sq);
        for (int i = 0; i < cells.Length; i++) cells[i] *= norm;
        return cells;
    }
    public int Recognize(byte[] gray, int width, int[] ids)
    {
        if (ids.Length == 0) return 0;
        var strength = new Dictionary<int, double>();
        var image = new byte[gray.Length];
        for (int i = 0; i < gray.Length; i++) image[i] = (byte)Math.Clamp((gray[i] - 90) * 2, 0, 255);
        int top = -1, rows = gray.Length / width;
        for (int y = 0; y <= rows; y++)
        {
            int count = 0;
            if (y < rows) for (int x = 0; x < width; x++) if (image[y * width + x] > 100) count++;
            if (count >= 3)
            {
                if (top < 0) top = y;
                continue;
            }
            if (top < 0) continue;
            int start = top; top = -1;
            if (y - start < 14 || y - start > 100) continue;
            var rect = Bounds(image, width, start, y - 1);
            if (Math.Abs((rect.l + rect.r) / 2 - width / 2) > width * .095 || rect.r - rect.l < 18) continue;
            var values = Mask(image, width, rect);
            double ratio = (rect.r - rect.l + 1.0) / (rect.b - rect.t + 1);
            foreach (var id in ids)
                foreach (var model in Load(id))
                {
                    if (Math.Abs(model.ratio - ratio) > Math.Max(.23, ratio * .16)) continue;
                    float similarity = 0;
                    for (int j = 0; j < values.Length; j++) similarity += values[j] * model.mask[j];
                    strength[id] = Math.Max(similarity, strength.GetValueOrDefault(id));
                }
        }
        var order = strength.OrderByDescending(v => v.Value).ToArray();
        if (order.Length == 0 || order[0].Value < .63 || order.Length > 1 && order[0].Value - order[1].Value < .13) return 0;
        return order[0].Key;
    }
}
