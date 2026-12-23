using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Se7enSource;

/// <summary>
/// Mouvement « console » : l'élément choisi au clavier grossit un peu (Scale) et s'allume (Lit : liseré et halo dans
/// les modèles de Source.xaml) ; les écrans entrent en glissé + fondu. Seules la transformation et l'opacité sont
/// animées (fluide), et rien ne bouge si Windows a coupé les animations (« Effets d'animation » désactivés).
/// </summary>
public static class Fx
{
    public static readonly Duration Fast = new(TimeSpan.FromMilliseconds(170));
    public static readonly Duration Normal = new(TimeSpan.FromMilliseconds(280));

    /// <summary>--ease : cubic-bezier(.2,.9,.25,1), une sortie douce.</summary>
    public static readonly IEasingFunction Ease = new PowerEase { EasingMode = EasingMode.EaseOut, Power = 4 };
    /// <summary>--spring : cubic-bezier(.34,1.5,.64,1), un léger rebond.</summary>
    public static readonly IEasingFunction Spring = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 };

    /// <summary>Animations voulues (réglage Windows « Effets d'animation »). Faux en mode capture : images nettes.</summary>
    public static bool Motion { get; set; } = SystemParameters.ClientAreaAnimation;

    /// <summary>Allumé : le focus vient du clavier (comme :focus-visible). Les modèles montrent alors le liseré.</summary>
    public static readonly DependencyProperty LitProperty =
        DependencyProperty.RegisterAttached("Lit", typeof(bool), typeof(Fx), new PropertyMetadata(false));
    public static bool GetLit(DependencyObject o) => (bool)o.GetValue(LitProperty);
    public static void SetLit(DependencyObject o, bool v) => o.SetValue(LitProperty, v);

    /// <summary>Taille prise au focus clavier (1 = aucun grossissement).</summary>
    public static readonly DependencyProperty ScaleProperty =
        DependencyProperty.RegisterAttached("Scale", typeof(double), typeof(Fx), new PropertyMetadata(1.0));
    public static double GetScale(DependencyObject o) => (double)o.GetValue(ScaleProperty);
    public static void SetScale(DependencyObject o, double v) => o.SetValue(ScaleProperty, v);

    /// <summary>Taille prise au survol de la souris (1 = aucun grossissement).</summary>
    public static readonly DependencyProperty HoverScaleProperty =
        DependencyProperty.RegisterAttached("HoverScale", typeof(double), typeof(Fx), new PropertyMetadata(1.0));
    public static double GetHoverScale(DependencyObject o) => (double)o.GetValue(HoverScaleProperty);
    public static void SetHoverScale(DependencyObject o, double v) => o.SetValue(HoverScaleProperty, v);

    /// <summary>À appeler une fois : tous les boutons et cases suivent le focus et le survol.</summary>
    public static void Install()
    {
        foreach (var type in new[] { typeof(ButtonBase) })
        {
            EventManager.RegisterClassHandler(type, UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnFocus));
            EventManager.RegisterClassHandler(type, UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnFocus));
            EventManager.RegisterClassHandler(type, UIElement.MouseEnterEvent, new MouseEventHandler(OnHover));
            EventManager.RegisterClassHandler(type, UIElement.MouseLeaveEvent, new MouseEventHandler(OnHover));
        }
    }

    private static void OnFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not FrameworkElement el || e.OriginalSource != sender) return;
        bool lit = el.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        SetLit(el, lit);
        Settle(el);
        if (lit) el.BringIntoView(new Rect(-16, -16, el.ActualWidth + 32, el.ActualHeight + 32));
    }

    private static void OnHover(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement el) Settle(el);
    }

    /// <summary>Le focus clavier s'éteint dès qu'on se sert de la souris (comme dans la console).</summary>
    public static void Unlit(FrameworkElement el)
    {
        if (!GetLit(el)) return;
        SetLit(el, false);
        Settle(el);
    }

    private static void Settle(FrameworkElement el)
    {
        double target = GetLit(el) ? GetScale(el) : el.IsMouseOver && el.IsEnabled ? GetHoverScale(el) : 1.0;
        ScaleTo(el, target, GetLit(el) ? Spring : Ease);
    }

    public static void ScaleTo(UIElement el, double target, IEasingFunction? ease = null)
    {
        var st = ScaleOf(el);
        if (!Motion || Math.Abs(st.ScaleX - target) < 0.0005 && st.HasAnimatedProperties == false)
        {
            st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            st.ScaleX = st.ScaleY = target;
            return;
        }
        var a = new DoubleAnimation(target, Normal) { EasingFunction = ease ?? Ease };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    private static ScaleTransform ScaleOf(UIElement el)
    {
        if (el.RenderTransform is ScaleTransform s && !s.IsFrozen) return s;
        var st = new ScaleTransform(1, 1);
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.RenderTransform = st;
        return st;
    }

    /// <summary>Entrée d'un bloc (carte d'écran, bulle) : glissé vers le haut + fondu, décalé de <paramref name="delayMs"/>.</summary>
    public static void Enter(UIElement el, int delayMs = 0, double dy = 14)
    {
        if (!Motion) return;
        var tt = new TranslateTransform(0, dy);
        el.RenderTransform = tt;
        el.Opacity = 0;
        var begin = TimeSpan.FromMilliseconds(delayMs);
        var fade = new DoubleAnimation(0, 1, Normal) { BeginTime = begin, EasingFunction = Ease, FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) => el.Opacity = 1;
        var slide = new DoubleAnimation(dy, 0, Normal) { BeginTime = begin, EasingFunction = Ease, FillBehavior = FillBehavior.Stop };
        slide.Completed += (_, _) => tt.Y = 0;
        el.BeginAnimation(UIElement.OpacityProperty, fade);
        tt.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    /// <summary>Apparition d'une fenêtre ou d'une bulle : léger zoom + fondu.</summary>
    public static void Pop(FrameworkElement el, double from = 0.96)
    {
        if (!Motion) return;
        var st = new ScaleTransform(from, from);
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.RenderTransform = st;
        var grow = new DoubleAnimation(from, 1, Normal) { EasingFunction = Spring };
        st.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        st.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Fast) { EasingFunction = Ease });
    }

    /// <summary>Voyant qui clignote (opacité seulement), pour « en cours ».</summary>
    public static void Blink(UIElement el, bool on)
    {
        if (!on || !Motion) { el.BeginAnimation(UIElement.OpacityProperty, null); el.Opacity = 1; return; }
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(700))
        {
            AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase(),
        });
    }

    /// <summary>Petites capitales espacées (WPF n'a pas d'espacement des lettres) : « ÉCRAN » → « É C R A N » en espaces fines.</summary>
    public static string Spaced(string text) =>
        string.Join("\u2002", text.ToUpperInvariant().Split(' ').Select(w => string.Join("\u200A", w.ToCharArray())));
}
