using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace ResetExplode;

/// <summary>
/// Navegação no estilo da referência: trilho estreito de vidro à esquerda (logo, atalhos, o PC, bolinhas que trocam a cor
/// do app e botões rotulados) e barra de vidro no topo, só com ícones, em que o selecionado abre com o nome.
/// Também: troca de página com fade + subida e o degradê de fundo que se move devagar.
/// </summary>
public partial class MainWindow
{
    private static readonly IEasingFunction EaseOut = new CubicEase { EasingMode = EasingMode.EaseOut };

    private void InitNavFx()
    {
        ThemeManager.AccentHex = _settings.AccentColor;
        ThemeManager.Apply(_settings.LightTheme);
        string m = Environment.MachineName;
        RailAvatar.Text = m.Length >= 2 ? m[..2].ToUpperInvariant() : m.ToUpperInvariant();
        RailPc.ToolTip = $"{m} · {Environment.UserName}";
        BuildAccentDots();
        StartOrbs();
    }

    // ---------------- bolinhas de cor ----------------

    private void BuildAccentDots()
    {
        AccentDots.Children.Clear();
        foreach (var (hex, name) in ThemeManager.Accents)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            bool on = hex.Equals(ThemeManager.AccentHex, StringComparison.OrdinalIgnoreCase);
            var dot = new Grid { Width = 26, Height = 26, Margin = new Thickness(0, 3, 0, 3), Cursor = Cursors.Hand, ToolTip = $"Cor do app: {name}", Background = Brushes.Transparent };
            var ring = new Ellipse { Width = 24, Height = 24, StrokeThickness = 2, Stroke = new SolidColorBrush(color), Opacity = on ? 1 : 0 };
            var core = new Ellipse { Width = 14, Height = 14, Fill = new SolidColorBrush(color), RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1) };
            if (on) core.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = color, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.8 };
            dot.Children.Add(ring);
            dot.Children.Add(core);
            dot.MouseEnter += (_, _) => Grow(core, 1.25);
            dot.MouseLeave += (_, _) => Grow(core, 1);
            dot.MouseLeftButtonUp += (_, _) => SetAccent(hex);
            AccentDots.Children.Add(dot);
        }
    }

    private static void Grow(FrameworkElement e, double to)
    {
        var s = (ScaleTransform)e.RenderTransform;
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(220)) { EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } };
        s.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        s.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    private void SetAccent(string hex)
    {
        _settings.AccentColor = hex;
        _settings.Save();
        ThemeManager.AccentHex = hex;
        ThemeManager.Apply(ThemeManager.IsLight);
        BuildAccentDots();
        HomeTick(force: true);
        if (PageGames.IsVisible) UpdateGamesLive();
        if (PageDash.IsVisible) UpdateDashboard();
    }

    // ---------------- botões do trilho ----------------

    private void RailPc_Click(object sender, MouseButtonEventArgs e) => NavSystem.IsChecked = true;
    private void RailTweaks_Click(object sender, RoutedEventArgs e) => NavOptimize.IsChecked = true;

    private void RailUpdate_Click(object sender, RoutedEventArgs e)
    {
        NavHome.IsChecked = true;
        _ = CheckUpdateAsync(silent: false);
    }

    /// <summary>Ponto do PC no trilho na cor da nota (verde, âmbar, vermelho).</summary>
    private void SetRailStatus(int score) => RailStatus.Fill = ThemeManager.B(score >= 85 ? "Ok" : score >= 65 ? "Warn" : "Danger");

    // ---------------- transições ----------------

    /// <summary>Página nova entra com fade e uma leve subida.</summary>
    private static void AnimatePageIn(FrameworkElement page)
    {
        var t = new TranslateTransform(0, 16);
        page.RenderTransform = t;
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)));
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(360)) { EasingFunction = EaseOut });
    }

    /// <summary>Degradê de fundo flutuando devagar (ida e volta), atrás do vidro.</summary>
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
        Float(Orb1, 160, 120, 16);
        Float(Orb2, 140, -120, 20);
        Float(Orb3, -180, -100, 24);
        // Parado com a janela minimizada (não gasta placa de vídeo à toa).
        StateChanged += (_, _) => Orbs.Visibility = WindowState == WindowState.Minimized ? Visibility.Hidden : Visibility.Visible;
    }
}
