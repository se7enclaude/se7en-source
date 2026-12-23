using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using Forms = System.Windows.Forms;

namespace Se7enSource;

/// <summary>
/// Habillage « console » commun aux fenêtres : fond nuit graphite avec trame de points et halo de la couleur de l'appli
/// qui monte du bas, barre de titre maison, coins arrondis, keycaps.
/// </summary>
public static class Chrome
{
    public static T Res<T>(string key) => (T)Application.Current.FindResource(key);

    /// <summary>Typographie française : espaces insécables autour des guillemets et avant « : », « ? », « ! ».</summary>
    public static string Fr(string text) => text
        .Replace("« ", "«\u00A0").Replace(" »", "\u00A0»").Replace(" :", "\u00A0:").Replace(" ?", "\u00A0?").Replace(" !", "\u00A0!");

    /// <summary>Fenêtre sans cadre Windows : barre de titre maison de <paramref name="caption"/> px, bord redimensionnable.</summary>
    public static void Apply(Window w, double caption = 64, bool resizable = true)
    {
        w.WindowStyle = WindowStyle.None;
        w.ResizeMode = resizable ? ResizeMode.CanResize : ResizeMode.NoResize;
        w.Background = Res<Brush>("BgBrush");
        w.UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(w, TextRenderingMode.ClearType);
        WindowChrome.SetWindowChrome(w, new WindowChrome
        {
            CaptionHeight = caption, ResizeBorderThickness = new Thickness(resizable ? 6 : 0),
            GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false,
        });
        w.SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(w).Handle;
            int dark = 1, round = 2; // DWMWA_USE_IMMERSIVE_DARK_MODE, DWMWA_WINDOW_CORNER_PREFERENCE = arrondi
            DwmSetWindowAttribute(h, 20, ref dark, sizeof(int));
            DwmSetWindowAttribute(h, 33, ref round, sizeof(int));
        };
        // agrandie, la fenêtre déborde de quelques pixels : on les rend
        w.StateChanged += (_, _) =>
        {
            if (w.Content is FrameworkElement root)
                root.Margin = w.WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        };
    }

    /// <summary>Le fond de la console, à poser sous le contenu (premier enfant d'une Grid qui remplit la fenêtre).</summary>
    public static Grid Backdrop(double haloY = 0.92)
    {
        var acc = Res<Color>("AccColor");
        var g = new Grid { IsHitTestVisible = false };
        // nuit graphite
        g.Children.Add(new Border
        {
            Background = new LinearGradientBrush(
                [new GradientStop(Color.FromRgb(0x0C, 0x0E, 0x13), 0), new GradientStop(Color.FromRgb(0x07, 0x08, 0x0B), 0.55),
                 new GradientStop(Color.FromRgb(0x0A, 0x0B, 0x0F), 1)], 90),
        });
        // halo de la couleur de l'appli qui monte du bas
        g.Children.Add(new Border
        {
            Background = new RadialGradientBrush(
                [new GradientStop(Color.FromArgb(0x30, acc.R, acc.G, acc.B), 0), new GradientStop(Color.FromArgb(0x10, acc.R, acc.G, acc.B), 0.55),
                 new GradientStop(Color.FromArgb(0, acc.R, acc.G, acc.B), 1)])
            { Center = new Point(0.5, haloY), GradientOrigin = new Point(0.5, haloY), RadiusX = 0.75, RadiusY = 0.62 },
        });
        // trame de points très fine (22 px)
        var dot = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)), null, new RectangleGeometry(new Rect(1, 1, 1, 1)));
        var grid = new DrawingBrush(new DrawingGroup { Children = { new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 22, 22))), dot } })
        {
            TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 22, 22), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None,
        };
        grid.Freeze();
        g.Children.Add(new Border { Background = grid });
        // le sol s'assombrit tout en bas
        g.Children.Add(new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom, Height = 140,
            Background = new LinearGradientBrush(Colors.Transparent, Color.FromArgb(0x55, 0, 0, 0), 90),
        });
        return g;
    }

    /// <summary>La marque de la barre : voyant allumé + « SE7EN » + nom de l'écran dans la couleur de l'appli.</summary>
    public static StackPanel Brand(string second)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        p.Children.Add(Led(Res<Brush>("AccBrush"), 10, glow: true, margin: new Thickness(0, 0, 12, 0)));
        p.Children.Add(new TextBlock { Text = "SE7EN", Style = Res<Style>("TitleText"), FontSize = 21 });
        p.Children.Add(new TextBlock { Text = second, Style = Res<Style>("TitleText"), FontSize = 21, Foreground = Res<Brush>("AccBrush"), Margin = new Thickness(8, 0, 0, 0) });
        return p;
    }

    /// <summary>Un voyant rond (vert, orange, rouge, couleur de l'appli, éteint).</summary>
    public static Ellipse Led(Brush fill, double size = 8, bool glow = false, Thickness margin = default) => new()
    {
        Width = size, Height = size, Fill = fill, Margin = margin, VerticalAlignment = VerticalAlignment.Center,
        Effect = glow && fill is SolidColorBrush s
            ? new System.Windows.Media.Effects.DropShadowEffect { Color = s.Color, BlurRadius = size * 1.4, ShadowDepth = 0, Opacity = 0.9 }
            : null,
    };

    /// <summary>Une touche de clavier (« Entrée », « Échap », « F2 »…).</summary>
    public static Border Keycap(string key, bool onAccent = false)
    {
        var b = new Border
        {
            Style = Res<Style>("Keycap"),
            Child = new TextBlock { Text = key, Style = Res<Style>("KeycapText") },
        };
        if (onAccent)
        {
            b.Background = new SolidColorBrush(Color.FromArgb(0x2E, 0x03, 0x1A, 0x1C));
            b.BorderThickness = new Thickness(0);
            ((TextBlock)b.Child).Foreground = Res<Brush>("AccInkBrush");
        }
        return b;
    }

    /// <summary>Indice de commande façon console : keycaps puis libellé (« Entrée Passer dessus »).</summary>
    public static StackPanel Hint(string label, params string[] keys)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 6), VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < keys.Length; i++)
        {
            var k = Keycap(keys[i]);
            if (i > 0) k.Margin = new Thickness(4, 0, 0, 0);
            p.Children.Add(k);
        }
        p.Children.Add(new TextBlock { Text = label, Style = Res<Style>("LabelText"), FontSize = 12, Margin = new Thickness(8, 0, 0, 0) });
        return p;
    }

    /// <summary>Contenu d'une touche : keycap éventuel + icône + libellé.</summary>
    public static StackPanel ButtonContent(string text, string? glyph = null, string? key = null, bool onAccent = false)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        if (key != null) p.Children.Add(new ContentControl { Content = Keycap(key, onAccent), Margin = new Thickness(-6, 0, 10, 0), Focusable = false });
        if (glyph != null)
            p.Children.Add(new TextBlock { Text = glyph, FontFamily = Res<FontFamily>("FontIcons"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) });
        p.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return p;
    }

    /// <summary>Puce : voyant + texte (« principal », « Windows : écran 1 »).</summary>
    public static Border Chip(string text, Brush? led = null, bool strong = false)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(Led(led ?? Res<Brush>("LedOffBrush"), 7, glow: led != null, margin: new Thickness(0, 0, 8, 0)));
        p.Children.Add(new TextBlock
        {
            Text = text, FontFamily = Res<FontFamily>("FontHeavy"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center,
            Foreground = strong ? Res<Brush>("TextBrush") : Res<Brush>("Text2Brush"),
        });
        return new Border
        {
            Height = 26, Padding = new Thickness(10, 0, 11, 0), CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(0x0A, 0xFF, 0xFF, 0xFF)), BorderBrush = Res<Brush>(strong ? "AccLineBrush" : "Line2Brush"),
            BorderThickness = new Thickness(1), Child = p,
        };
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

/// <summary>Menu de l'icône près de l'horloge, aux couleurs de la console.</summary>
public sealed class TrayRenderer : Forms.ToolStripProfessionalRenderer
{
    private static readonly System.Drawing.Color Shell = System.Drawing.Color.FromArgb(0x1C, 0x1F, 0x27);
    private static readonly System.Drawing.Color Hover = System.Drawing.Color.FromArgb(0x25, 0x29, 0x34);
    private static readonly System.Drawing.Color Text = System.Drawing.Color.FromArgb(0xF3, 0xF4, 0xF7);
    private static readonly System.Drawing.Color Dim = System.Drawing.Color.FromArgb(0x8C, 0x91, 0x9C);
    private static readonly System.Drawing.Color Acc = System.Drawing.Color.FromArgb(0x1F, 0xD6, 0xDD);

    public TrayRenderer() : base(new Colors()) { RoundedEdges = false; }

    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? (e.Item is Forms.ToolStripMenuItem { Checked: true } ? Acc : Text) : Dim;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(Forms.ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle;
        int d = 8;
        using var b = new System.Drawing.SolidBrush(Acc);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        e.Graphics.FillEllipse(b, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);
    }

    private sealed class Colors : Forms.ProfessionalColorTable
    {
        public override System.Drawing.Color ToolStripDropDownBackground => Shell;
        public override System.Drawing.Color ImageMarginGradientBegin => Shell;
        public override System.Drawing.Color ImageMarginGradientMiddle => Shell;
        public override System.Drawing.Color ImageMarginGradientEnd => Shell;
        public override System.Drawing.Color MenuBorder => System.Drawing.Color.FromArgb(0x33, 0x37, 0x42);
        public override System.Drawing.Color MenuItemBorder => Hover;
        public override System.Drawing.Color MenuItemSelected => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientBegin => Hover;
        public override System.Drawing.Color MenuItemSelectedGradientEnd => Hover;
        public override System.Drawing.Color SeparatorDark => System.Drawing.Color.FromArgb(0x2C, 0x30, 0x3B);
        public override System.Drawing.Color SeparatorLight => Shell;
        public override System.Drawing.Color CheckBackground => Shell;
        public override System.Drawing.Color CheckSelectedBackground => Hover;
        public override System.Drawing.Color CheckPressedBackground => Hover;
    }
}
