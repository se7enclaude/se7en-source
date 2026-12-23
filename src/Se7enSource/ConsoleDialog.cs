using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Se7enSource.Chrome;

namespace Se7enSource;

/// <summary>Question avant une séquence qui change l'entrée de l'écran (remplace la boîte Windows) : Entrée valide, Échap annule.</summary>
public sealed class ConsoleDialog : Window
{
    private ConsoleDialog(Window? owner, string kicker, string title, string message, string ok)
    {
        if (owner is { IsVisible: true }) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Title = title;
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ShowInTaskbar = false;
        FontFamily = Res<FontFamily>("FontSans");
        Apply(this, caption: 40, resizable: false);

        var card = new StackPanel { Margin = new Thickness(34, 30, 34, 28) };
        var k = new StackPanel { Orientation = Orientation.Horizontal };
        k.Children.Add(new Border { Width = 22, Height = 2, CornerRadius = new CornerRadius(1), Background = Res<Brush>("AccBrush"), Effect = Res<System.Windows.Media.Effects.Effect>("AccGlowSmall"), Margin = new Thickness(0, 0, 10, 0) });
        k.Children.Add(new TextBlock { Text = Fx.Spaced(kicker), Style = Res<Style>("KickerText") });
        card.Children.Add(k);
        card.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), Style = Res<Style>("TitleText"), FontSize = 34, Margin = new Thickness(0, 10, 0, 14), TextWrapping = TextWrapping.Wrap });
        card.Children.Add(new TextBlock { Text = Fr(message), Style = Res<Style>("BodyText"), FontSize = 14, LineHeight = 21 });

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 26, 0, 0) };
        var cancel = new Button { Style = Res<Style>("KeyButton"), Content = ButtonContent("Annuler", key: "Échap"), IsCancel = true, Margin = new Thickness(0, 0, 12, 0) };
        var go = new Button { Style = Res<Style>("PrimaryButton"), Content = ButtonContent(ok, key: "Entrée", onAccent: true), IsDefault = true };
        go.Click += (_, _) => { DialogResult = true; };
        row.Children.Add(cancel);
        row.Children.Add(go);
        card.Children.Add(row);

        var root = new Grid();
        root.Children.Add(Backdrop(0.05));
        root.Children.Add(new Border { BorderBrush = Res<Brush>("Line2Brush"), BorderThickness = new Thickness(1), IsHitTestVisible = false });
        root.Children.Add(card);
        Content = root;
        Loaded += (_, _) => { Fx.Pop(card, 0.97); go.Focus(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; } };
    }

    /// <summary>Mode capture : la boîte sans l'afficher en modal.</summary>
    internal static Window Create(Window? owner, string kicker, string title, string message, string ok) => new ConsoleDialog(owner, kicker, title, message, ok);

    /// <returns>Vrai si l'utilisateur a validé.</returns>
    public static bool Ask(Window? owner, string kicker, string title, string message, string ok = "On y va") =>
        new ConsoleDialog(owner, kicker, title, message, ok).ShowDialog() == true;
}
