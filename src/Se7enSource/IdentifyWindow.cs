using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Se7enSource;

/// <summary>« Identifier » : un grand nom au centre de chaque écran pendant 3 secondes (comme dans Windows).</summary>
public sealed class IdentifyWindow : Window
{
    private readonly (int Left, int Top, int Right, int Bottom) _bounds;

    public IdentifyWindow((int Left, int Top, int Right, int Bottom) bounds, string title, string detail)
    {
        _bounds = bounds;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        IsHitTestVisible = false;

        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var led = Chrome.Led(Chrome.Res<Brush>("AccBrush"), 12, glow: true);
        led.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(led);
        stack.Children.Add(new TextBlock
        {
            Text = title.ToUpperInvariant(), FontFamily = Chrome.Res<FontFamily>("FontDisplay"), FontSize = 76,
            Foreground = Chrome.Res<Brush>("TextBrush"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0),
        });
        stack.Children.Add(new TextBlock
        {
            Text = detail, FontFamily = Chrome.Res<FontFamily>("FontBold"), FontSize = 22,
            Foreground = Chrome.Res<Brush>("Text2Brush"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0),
        });
        var card = new Border
        {
            Background = Chrome.Res<Brush>("CartBrush"), CornerRadius = new CornerRadius(30),
            BorderBrush = Chrome.Res<Brush>("AccLineBrush"), BorderThickness = new Thickness(2),
            Padding = new Thickness(64, 40, 64, 44), Child = stack, Effect = Chrome.Res<System.Windows.Media.Effects.Effect>("AccGlow"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        Content = card;
        Loaded += (_, _) => Fx.Pop(card, 0.92);

        SourceInitialized += (_, _) =>
        {
            // en pixels, sur l'écran visé (WPF ajuste ensuite à la mise à l'échelle de cet écran)
            var h = new WindowInteropHelper(this).Handle;
            SetWindowPos(h, new IntPtr(-1), _bounds.Left, _bounds.Top, _bounds.Right - _bounds.Left, _bounds.Bottom - _bounds.Top, 0x0010 | 0x0040);
        };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) => { timer.Stop(); Close(); };
        Loaded += (_, _) => timer.Start();
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
