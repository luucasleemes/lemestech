using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ResetExplode;

/// <summary>
/// Movimento do menu lateral de vidro: pílula que desliza até o item selecionado, categorias que abrem com os itens
/// entrando em cascata, troca de página com fade + subida e as luzes de fundo que flutuam devagar.
/// </summary>
public partial class MainWindow
{
    private static readonly IEasingFunction EaseOut = new CubicEase { EasingMode = EasingMode.EaseOut };
    private static readonly IEasingFunction Spring = new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut };

    private void InitNavFx()
    {
        foreach (var items in new[] { GrpToolsItems, GrpExplodeItems, GrpPerfItems })
            items.IsVisibleChanged += (s, e) => { if ((bool)e.NewValue) Cascade((Panel)s); };
        NavStack.SizeChanged += (_, _) => MovePill(animate: true);
        NavHost.Loaded += (_, _) => MovePill(animate: false);
        StartOrbs();
    }

    /// <summary>Leva a pílula de vidro até o item marcado (some se o item está dentro de uma categoria fechada).</summary>
    private void MovePill(bool animate)
    {
        var rb = NavStack.FindDescendants<RadioButton>().FirstOrDefault(r => r.IsChecked == true);
        if (rb == null || !rb.IsVisible || rb.ActualHeight == 0)
        {
            NavPill.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)));
            return;
        }
        var p = rb.TranslatePoint(new Point(0, 0), NavHost);
        NavPill.Margin = new Thickness(p.X, 0, 0, 0);
        NavPill.Width = rb.ActualWidth;
        NavPill.Height = rb.ActualHeight;
        if (!animate || NavPill.Opacity < 0.05)
        {
            NavPillMove.BeginAnimation(TranslateTransform.YProperty, null);
            NavPillMove.Y = p.Y;
        }
        else
            NavPillMove.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(p.Y, TimeSpan.FromMilliseconds(420)) { EasingFunction = Spring });
        NavPill.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)));
    }

    /// <summary>Itens da categoria entram um depois do outro (fade + desliza da esquerda).</summary>
    private static void Cascade(Panel items)
    {
        int i = 0;
        foreach (UIElement child in items.Children)
        {
            var t = new TranslateTransform(-10, 0);
            child.RenderTransform = t;
            child.Opacity = 0;
            var delay = TimeSpan.FromMilliseconds(40 * i++);
            child.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { BeginTime = delay });
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(320)) { BeginTime = delay, EasingFunction = EaseOut });
        }
    }

    /// <summary>Página nova entra com fade e uma leve subida.</summary>
    private static void AnimatePageIn(FrameworkElement page)
    {
        var t = new TranslateTransform(0, 14);
        page.RenderTransform = t;
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(340)) { EasingFunction = EaseOut });
    }

    /// <summary>Luzes de fundo flutuando devagar (ida e volta), atrás do vidro do menu.</summary>
    private void StartOrbs()
    {
        void Float(FrameworkElement orb, double dx, double dy, double seconds)
        {
            var t = (TranslateTransform)orb.RenderTransform;
            var d = new Duration(TimeSpan.FromSeconds(seconds));
            var ease = new SineEase { EasingMode = EasingMode.EaseInOut };
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, dx, d) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, dy, d) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = ease });
        }
        Float(Orb1, 90, 140, 14);
        Float(Orb2, 120, -160, 18);
        Float(Orb3, -140, 120, 22);
        // Some com a janela minimizada (não gasta GPU à toa).
        StateChanged += (_, _) => Orbs.Visibility = WindowState == WindowState.Minimized ? Visibility.Hidden : Visibility.Visible;
    }
}

internal static class VisualTreeExt
{
    public static IEnumerable<T> FindDescendants<T>(this DependencyObject root) where T : DependencyObject
    {
        int n = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is T t) yield return t;
            foreach (var d in FindDescendants<T>(c)) yield return d;
        }
    }
}
