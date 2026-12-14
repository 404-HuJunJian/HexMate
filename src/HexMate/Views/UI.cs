global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Media.Imaging;
global using System.Windows.Input;
global using System.Windows.Threading;
global using HexMate.Services;
global using static HexMate.UI;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace HexMate;

internal static class UI
{
    public const string Bg = "#0C111A", Side = "#101722", Surface = "#151E2C", Raised = "#1B2738",
        Stroke = "#253449", Txt = "#EFF4FA", Sub = "#B0BFD1", Muted = "#8597AF", Aqua = "#60E3CE",
        Gold = "#F9C77E", Violet = "#C0A5FC", Ice = "#91CAFF", Red = "#FF958C", Teal = "#153B3C";
    public static readonly string[] StrategyNames = ["稳健优先", "强度优先", "娱乐优先", "指定流派"];
    public static readonly string[] ThreatNames = ["默认阵容", "高回复", "高抗性", "法系爆发", "物理威胁"];
    private static readonly Dictionary<string, SolidColorBrush> brushes = [];
    private static readonly Dictionary<int, BitmapSource> pics = [];
    private static BitmapSource? sheet;
    public static SolidColorBrush Ink(string color)
    {
        if (!brushes.TryGetValue(color, out var b))
        {
            b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            b.Freeze(); brushes[color] = b;
        }
        return b;
    }
    public static LinearGradientBrush Blend(string a, string b, double angle = 0)
        => new(Ink(a).Color, Ink(b).Color, angle);
    private static BitmapSource Png(string file)
    {
        using var stream = Catalog.Resource(file);
        var img = new BitmapImage();
        img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad;
        img.StreamSource = stream; img.EndInit(); img.Freeze();
        return img;
    }
    public static BitmapSource Bitmap(int idx)
    {
        if (pics.TryGetValue(idx, out var bmp)) return bmp;
        if (idx < 0) return pics[idx] = Png("Mark.png");
        sheet ??= Png("Atlas.png");
        var source = new CroppedBitmap(sheet, new((idx % 32) * 80, (idx / 32) * 80, 80, 80));
        source.Freeze(); return pics[idx] = source;
    }
    public static T Sp<T>(this T elem, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement
    { elem.Margin = new(l, t, r, b); return elem; }
    public static T Tip<T>(this T elem, string? tip) where T : FrameworkElement
    {
        if (!string.IsNullOrWhiteSpace(tip)) elem.ToolTip = Text(tip, 13, Txt, false, true);
        ToolTipService.SetInitialShowDelay(elem, 320);
        ToolTipService.SetShowDuration(elem, 16000);
        return elem;
    }
    public static T Left<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
    public static T Mid<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Center; return e; }
    public static TextBlock Text(string content, double size = 14, string color = Txt, bool bold = false, bool wrap = false)
    {
        var label = new TextBlock
        {
            Text = content,
            FontSize = size,
            Foreground = Ink(color),
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (wrap) label.LineHeight = Math.Round(size * 1.65);
        return label;
    }
    public static TextBlock Glyph(string code, double size = 16, string color = Sub)
    {
        var t = Text(code, size, color);
        t.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.TextAlignment = TextAlignment.Center;
        return t;
    }
    public static TextBlock Digits(string value, double size = 28, string color = Txt)
    {
        var t = Text(value, size, color, true);
        t.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        t.FontWeight = FontWeights.Bold;
        return t;
    }
    public static Image Pic(int idx, double size, double radius = 0)
    {
        var pic = new Image { Source = Bitmap(idx), Width = size, Height = size, Stretch = Stretch.UniformToFill, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
        if (radius > 0) pic.Clip = new RectangleGeometry(new Rect(0, 0, size, size), radius, radius);
        return pic;
    }
    public static StackPanel Col(params UIElement?[] kids) => Stack(Orientation.Vertical, kids);
    public static StackPanel Row(params UIElement?[] kids) => Stack(Orientation.Horizontal, kids);
    private static StackPanel Stack(Orientation axis, UIElement?[] kids)
    {
        var box = new StackPanel { Orientation = axis };
        foreach (var e in kids) if (e != null) box.Children.Add(e);
        return box;
    }
    public static Grid Columns(string specs, params UIElement?[] children)
    {
        var grid = new Grid();
        foreach (var part in specs.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            GridLength w = part == "a" ? GridLength.Auto : part.EndsWith('*') ?
                new GridLength(part == "*" ? 1 : double.Parse(part[..^1], CultureInfo.InvariantCulture), GridUnitType.Star) :
                new GridLength(double.Parse(part, CultureInfo.InvariantCulture));
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        }
        for (int idx = 0; idx < children.Length; idx++)
            if (children[idx] is UIElement elem) { Grid.SetColumn(elem, idx); grid.Children.Add(elem); }
        return grid;
    }
    public static DockPanel Docked(UIElement? top, UIElement content, UIElement? bottom = null)
    {
        var pane = new DockPanel();
        if (top != null) { DockPanel.SetDock(top, Dock.Top); pane.Children.Add(top); }
        if (bottom != null) { DockPanel.SetDock(bottom, Dock.Bottom); pane.Children.Add(bottom); }
        pane.Children.Add(content);
        return pane;
    }
    public static Border Box(UIElement? e = null, string bg = Surface, double pad = 16, double radius = 12, string? border = Stroke)
       => new()
       {
           Child = e,
           Padding = new Thickness(pad),
           CornerRadius = new CornerRadius(radius),
           Background = Ink(bg),
           BorderThickness = new Thickness(border == null ? 0 : 1),
           BorderBrush = border == null ? null : Ink(border)
       };
    public static Border Rule(double margin = 12) => new Border { Height = 1, Background = Ink(Stroke) }.Sp(0, margin, 0, margin);
    public static Border Tag(string text, string color = Aqua, string? bg = null)
    {
        var tag = Box(Text(text, 11.5, color, true), bg ?? (color == Aqua ? Teal : color == Gold ? "#392F23" : color == Violet ? "#302845" : Raised), 0, 5, null);
        tag.Padding = new Thickness(8, 4, 8, 4); return tag.Mid();
    }
    public static string Quality(Augment a) => a.Quality switch { 1 => Gold, 2 => Violet, _ => "#C3D2E5" };
    public static Button Btn(object content, Action action, string kind = "default", string? help = null)
    {
        var button = new Button { Content = content, VerticalAlignment = VerticalAlignment.Center };
        if (kind == "primary")
        {
            button.Background = Ink(Aqua); button.BorderThickness = new(0); button.Foreground = Ink("#092325");
            button.FontWeight = FontWeights.SemiBold;
        }
        else if (kind is "ghost" or "bare" or "nav" or "chosen" or "tab" or "danger")
        {
            button.Background = Ink(kind == "chosen" ? Teal : kind == "tab" ? Raised : "#00000000");
            button.Foreground = Ink(kind == "chosen" ? Aqua : kind == "danger" ? Red : kind == "tab" ? Txt : Sub);
            button.BorderThickness = new(0);
            button.Padding = kind == "bare" ? new(0) : new(10, 6, 10, 6);
            if (kind == "bare") button.MinHeight = 0;
        }
        else if (kind == "soft")
        {
            button.Background = Ink(Teal); button.Foreground = Ink(Aqua); button.BorderBrush = Ink("#265554");
        }
        button.Click += (_, _) => action();
        return button.Tip(help);
    }
    public static Button IconBtn(string glyph, Action action, string tip, double size = 16) =>
        Btn(Glyph(glyph, size), action, "ghost", tip);
    public static Button LabelBtn(string icon, string name, Action click, string kind = "default")
        => Btn(Row(Glyph(icon, 15, kind == "primary" ? "#0C2D30" : kind == "soft" ? Aqua : Sub).Sp(0, 0, 7), Text(name, 13, kind == "primary" ? "#0C2D30" : kind == "soft" ? Aqua : Txt, true)), click, kind);
    public static ScrollViewer Scroll(UIElement content) => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };
    public static TextBox Input(string value = "", string? hint = null)
    {
        var t = new TextBox { Text = value, MinHeight = 36 };
        if (hint != null) t.Tip(hint);
        return t;
    }
    public static Border SearchBox(TextBox t, string hint)
    {
        var grid = new Grid();
        grid.Children.Add(t);
        var ph = Text(hint, 13, Muted); ph.IsHitTestVisible = false; ph.Sp(0, 0, 12);
        ph.Visibility = t.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        t.Background = Brushes.Transparent; t.Style = (Style)Application.Current.FindResource("SlimInput"); t.BorderThickness = new(0); t.BorderBrush = Brushes.Transparent; t.Padding = new(0, 8, 0, 8);
        grid.Children.Add(ph);
        var clear = IconBtn("\uE711", () => { t.Clear(); t.Focus(); }, "清空搜索", 12);
        clear.Visibility = Visibility.Hidden;
        t.TextChanged += (_, _) => { ph.Visibility = t.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; clear.Visibility = t.Text.Length == 0 ? Visibility.Hidden : Visibility.Visible; };
        var b = Box(Columns("a * a", Glyph("\uE721", 16, Muted).Sp(13, 0, 10), grid, clear), Bg, 1, 9, Stroke);
        t.GotFocus += (_, _) => b.BorderBrush = Ink(Aqua); t.LostFocus += (_, _) => b.BorderBrush = Ink(Stroke); return b;
    }
    public static FrameworkElement Head(string title, string? caption = null, UIElement? action = null) =>
        Columns("* a", Col(Text(title, 17, Txt, true), caption == null ? null : Text(caption, 12, Muted, true, true).Sp(0, 3)), action);
    public static FrameworkElement Empty(string title, string caption, string glyph = "\uE721")
        => Box(Row(Glyph(glyph, 25, Aqua).Sp(0, 0, 15), Col(Text(title, 15, Txt, true), Text(caption, 12.5, Sub).Sp(0, 5))), Surface, 23);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
    public static void DarkFrame(Window w)
    {
        w.Icon = Bitmap(-1);
        w.SourceInitialized += (_, _) => { int yes = 1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref yes, 4); };
    }
    public static void FitWindow(Window w, double width, double height)
    {
        var area = SystemParameters.WorkArea;
        w.Width = Math.Min(width, area.Width);
        w.Height = Math.Min(height, area.Height);
        w.WindowStartupLocation = w.Owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
    }
}
