using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Se7enSource.Core;

namespace Se7enSource;

/// <summary>
/// « se7en Source.exe --capture dossier » : rend chaque écran de l'interface en PNG avec des écrans fictifs, hors de
/// l'écran (aucun ordre DDC/CI, aucun raccourci pris, aucun réglage écrit). Sert à vérifier le design sans piloter l'écran.
/// </summary>
internal static class Capture
{
    private const int Off = -32000; // fenêtres posées hors du bureau

    /// <param name="real">Écrans réels (lecture seule : capacités et entrée affichée), réglages lus sans être réécrits.</param>
    public static async Task Run(string dir, bool real = false)
    {
        Directory.CreateDirectory(dir);
        Fx.Motion = false; // images nettes, sans état intermédiaire
        var log = new StringBuilder();

        var (monitors, settings) = real ? Real() : Demo();
        var main = new MainWindow(startMinimized: true, demo: monitors, demoSettings: settings);
        Place(main, 820, 720);
        await Settle();
        Save(main, dir, "1-principale.png", log);

        // navigation au clavier : ordre prévu par WPF entre les tuiles (sans prendre le focus de l'utilisateur)
        var tiles = main.CaptureTiles().ToList();
        log.AppendLine($"tuiles : {tiles.Count}");
        for (int i = 0; i < tiles.Count; i++)
        {
            var right = tiles[i].PredictFocus(FocusNavigationDirection.Right);
            var down = tiles[i].PredictFocus(FocusNavigationDirection.Down);
            log.AppendLine($"  tuile {i} → droite : {Describe(right, tiles)} · bas : {Describe(down, tiles)}");
        }

        main.CaptureState("focus");
        await Settle();
        Save(main, dir, "2-focus-clavier.png", log);

        main.CaptureState("rename");
        await Settle();
        Save(main, dir, "3-renommer.png", log);

        main.CaptureState("busy");
        await Settle();
        Save(main, dir, "4-operation-et-message.png", log);

        main.CaptureState("idle");
        main.Width = 660;
        main.Height = 560;
        await Settle();
        Save(main, dir, "5-fenetre-etroite.png", log);

        var diag = new DiagnosticWindow(main, new Services.Ddc(), settings, monitors, _ => false, () => { }, () => { });
        Place(diag, 800, 780);
        diag.CaptureSample();
        await Settle();
        Save(diag, dir, "6-diagnostic.png", log);

        var dialog = ConsoleDialog.Create(null, "Écran de gauche", "Essayer l'aller-retour",
            "L'écran de gauche va afficher HDMI 1 pendant 8 secondes, puis revenir tout seul sur DisplayPort 1.\n\n" +
            "Si rien n'est allumé sur HDMI 1, il affichera « pas de signal » : c'est normal.", "On essaie");
        Place(dialog, 520, double.NaN);
        await Settle();
        Save(dialog, dir, "7-confirmation.png", log);

        var id = new IdentifyWindow((Off, 0, Off + 1280, 720), "Écran de gauche", "AG276QZD2 · Windows : écran 1 · principal");
        id.ShowActivated = false;
        id.Show();
        await Settle();
        Save(id, dir, "8-identifier.png", log, id.Content as FrameworkElement);

        var empty = new MainWindow(startMinimized: true, demo: [], demoSettings: new Settings());
        Place(empty, 820, 520);
        await Settle();
        Save(empty, dir, "9-aucun-ecran.png", log);

        File.WriteAllText(Path.Combine(dir, "capture.txt"), log.ToString());
        Application.Current.Shutdown();
    }

    private static string Describe(DependencyObject? d, List<Button> tiles) =>
        d is Button b && tiles.IndexOf(b) is int i and >= 0 ? $"tuile {i}" : d is Button o ? $"bouton « {Words(o)} »" : d?.GetType().Name ?? "rien";

    private static string Words(Button b) =>
        b.Content is string s ? s : string.Join(" ", FindText(b).Take(3));

    private static IEnumerable<string> FindText(DependencyObject root)
    {
        foreach (var c in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (c is TextBlock t && !string.IsNullOrWhiteSpace(t.Text)) yield return t.Text;
            foreach (var x in FindText(c)) yield return x;
        }
    }

    private static void Place(Window w, double width, double height)
    {
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = Off;
        w.Top = 0;
        w.Width = width;
        if (!double.IsNaN(height)) w.Height = height;
        w.ShowActivated = false;
        w.ShowInTaskbar = false;
        w.Show();
    }

    private static async Task Settle()
    {
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Task.Delay(250);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
    }

    private static void Save(Window w, string dir, string name, StringBuilder log, FrameworkElement? element = null)
    {
        var e = element ?? (FrameworkElement)w.Content;
        e.UpdateLayout();
        const double scale = 1.5;
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(e.ActualWidth * scale), (int)Math.Ceiling(e.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        // fond plein derrière (la fenêtre l'a ; l'élément seul serait transparent)
        var host = new DrawingVisual();
        using (var dc = host.RenderOpen())
            dc.DrawRectangle(element == null ? Chrome.Res<Brush>("BgBrush") : new SolidColorBrush(Color.FromRgb(0x30, 0x34, 0x40)), null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        bmp.Render(host);
        bmp.Render(e);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(Path.Combine(dir, name));
        enc.Save(f);
        log.AppendLine($"{name} : {e.ActualWidth:0}×{e.ActualHeight:0} · débordements : {Overflow(e)}");
    }

    /// <summary>Textes coupés ou éléments qui sortent de leur parent (largeur) : à vérifier sur les images.</summary>
    private static string Overflow(FrameworkElement root)
    {
        var found = new List<string>();
        void Walk(DependencyObject d)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is TextBlock t && t.IsVisible && t.TextTrimming == TextTrimming.None && t.TextWrapping == TextWrapping.NoWrap
                    && t.DesiredSize.Width - t.Margin.Left - t.Margin.Right > t.ActualWidth + 0.5 && !string.IsNullOrWhiteSpace(t.Text))
                    found.Add($"« {t.Text} »");
                Walk(c);
            }
        }
        Walk(root);
        return found.Count == 0 ? "aucun" : string.Join(", ", found.Distinct());
    }

    private static (IReadOnlyList<Services.Monitor>, Settings) Real()
    {
        var settings = Settings.Load(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Se7enSource", "settings.json"));
        var ddc = new Services.Ddc();
        ddc.SetKnownInputs(settings.Names.Keys.Concat(settings.Signals.Keys).Distinct().ToDictionary(k => k, settings.KnownInputs));
        return (ddc.Refresh(), settings);
    }

    private static (IReadOnlyList<Services.Monitor>, Settings) Demo()
    {
        const string a = "DEMO-AOC", b = "DEMO-ASUS";
        var left = new Services.Monitor
        {
            Key = a, Device = @"\\.\DISPLAY1", Name = "AG276QZD2", IsPrimary = true, Number = 1, Bounds = (0, 0, 2560, 1440),
            Position = "de gauche", Caps = "(prot(monitor)type(LCD)model(AG276QZD2)vcp(60(0F 11 12)))", Current = 0x0F,
        };
        left.Inputs = [0x0F, 0x11, 0x12, 0x10];
        var right = new Services.Monitor
        {
            Key = b, Device = @"\\.\DISPLAY2", Name = "VG27A", IsPrimary = false, Number = 2, Bounds = (2560, 0, 5120, 1440), Position = "de droite",
        };
        var s = new Settings();
        s.Rename(a, 0x0F, "Ce PC");
        s.SetSignal(a, 0x0F, Signal.Present);
        s.Rename(a, 0x11, "PS5");
        s.SetSignal(a, 0x11, Signal.Present);
        s.SetSignal(a, 0x10, Signal.Absent);
        s.Remember(a, 0x11, 0x0F);
        return ([left, right], s);
    }
}
