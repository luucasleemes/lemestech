using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ResetExplode;

/// <summary>
/// Caixa de confirmação/aviso no visual do app (substitui o MessageBox do Windows).
/// Mesma assinatura do MessageBox.Show; o texto é lido assim:
///   1ª linha            → título grande (se for curta)
///   "  • item (1,2 GB)" → linha de lista, com o que está entre parênteses à direita
///   "1. passo:"         → passo numerado
///   caminho / comando   → caixa monoespaçada
///   resto               → parágrafo
/// </summary>
public partial class Dialogo : Window
{
    private MessageBoxResult _result;
    private readonly MessageBoxResult _primary, _secondary, _escape;
    private bool _closing;

    private static readonly Regex Step = new(@"^(\d+)\.\s+(.*)$");
    private static readonly Regex Meta = new(@"^(.*?)\s*\(([^()]{1,24})\)$");

    // ---------- API igual à do MessageBox ----------

    public static MessageBoxResult Show(string text, string title = "LemesTech",
                                        MessageBoxButton buttons = MessageBoxButton.OK,
                                        MessageBoxImage image = MessageBoxImage.None, string? sim = null)
        => Show(null, text, title, buttons, image, sim);

    /// <param name="sim">Texto do botão principal (ex.: "APAGAR"). Sem ele: CONTINUAR / ENTENDI.</param>
    public static MessageBoxResult Show(Window? owner, string text, string title = "LemesTech",
                                        MessageBoxButton buttons = MessageBoxButton.OK,
                                        MessageBoxImage image = MessageBoxImage.None, string? sim = null)
    {
        owner ??= Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                  ?? Application.Current?.MainWindow;
        var d = new Dialogo(owner, text, title, buttons, image, sim);
        d.ShowDialog();
        return d._result;
    }

    private Dialogo(Window? owner, string text, string title, MessageBoxButton buttons, MessageBoxImage image, string? sim)
    {
        InitializeComponent();

        // ----- posição: cobre a janela dona (escurecendo-a) ou, sem ela, fica no centro da tela -----
        if (owner is { IsVisible: true } && owner.WindowState != WindowState.Minimized)
        {
            Owner = owner;
            var src = PresentationSource.FromVisual(owner);
            var tl = owner.PointToScreen(new Point(0, 0));
            if (src?.CompositionTarget != null) tl = src.CompositionTarget.TransformFromDevice.Transform(tl);
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = tl.X; Top = tl.Y;
            Width = owner.ActualWidth; Height = owner.ActualHeight;
            Card.MaxHeight = Math.Max(260, owner.ActualHeight - 64);
        }
        else
        {
            Dim.Visibility = Visibility.Collapsed;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Topmost = true;
            Card.Width = 520;
            Card.MaxHeight = SystemParameters.WorkArea.Height - 80;
        }

        // ----- cor e ícone pelo tipo -----
        var (toneKey, glyph) = image switch
        {
            MessageBoxImage.Warning => ("Warn", "\uE7BA"),
            MessageBoxImage.Error => ("Danger", "\uEA39"),
            MessageBoxImage.Information => ("Data2", "\uE946"),
            MessageBoxImage.Question => ("Accent", "\uE9CE"),
            _ => ("Accent", "\uE946"),
        };
        var tone = (TryFindResource(toneKey) as SolidColorBrush)?.Color ?? Color.FromRgb(0xD0, 0xF4, 0x66);
        Badge.Background = Soft(tone, 0x26);
        Badge.BorderBrush = Soft(tone, 0x40);
        BadgeIcon.Text = glyph;
        BadgeIcon.Foreground = new SolidColorBrush(tone);
        Glow.Background = new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb(0x2E, tone.R, tone.G, tone.B), 0),
            new(Color.FromArgb(0, tone.R, tone.G, tone.B), 1),
        })
        { Center = new Point(0.12, 0), GradientOrigin = new Point(0.12, 0), RadiusX = 0.75, RadiusY = 0.55 };

        if (toneKey != "Accent")
        {
            var tb = new SolidColorBrush(tone);
            BtnPrimary.Background = tb;
            BtnPrimary.BorderBrush = tb;
            BtnPrimary.Foreground = new SolidColorBrush(Ink(tone));
        }

        // ----- texto -----
        Kicker.Text = (string.IsNullOrWhiteSpace(title) ? "LemesTech" : title).ToUpperInvariant();
        BuildText(text.Replace("\r\n", "\n"));

        // ----- botões -----
        bool warn = image is MessageBoxImage.Warning or MessageBoxImage.Error;
        switch (buttons)
        {
            case MessageBoxButton.OK:
                BtnPrimary.Content = sim ?? "ENTENDI";
                BtnSecondary.Visibility = Visibility.Collapsed;
                _primary = _escape = MessageBoxResult.OK;
                break;
            case MessageBoxButton.OKCancel:
                BtnPrimary.Content = sim ?? (warn ? "CONTINUAR MESMO ASSIM" : "CONTINUAR");
                BtnSecondary.Content = "Cancelar";
                _primary = MessageBoxResult.OK;
                _secondary = _escape = MessageBoxResult.Cancel;
                break;
            case MessageBoxButton.YesNoCancel:
                BtnPrimary.Content = sim ?? "SIM";
                BtnSecondary.Content = "Não";
                _primary = MessageBoxResult.Yes;
                _secondary = MessageBoxResult.No;
                _escape = MessageBoxResult.Cancel;
                break;
            default: // YesNo
                BtnPrimary.Content = sim ?? (warn ? "CONTINUAR MESMO ASSIM" : "CONTINUAR");
                BtnSecondary.Content = "Cancelar";
                _primary = MessageBoxResult.Yes;
                _secondary = _escape = MessageBoxResult.No;
                break;
        }
        _result = _escape;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Finish(_escape); }
        };
        Loaded += (_, _) => { BtnPrimary.Focus(); Animate(true, null); };
    }

    // ---------- montagem do texto ----------

    private void BuildText(string text)
    {
        var blocks = text.Split("\n\n").Select(b => b.TrimEnd('\n')).Where(b => b.Trim().Length > 0).ToList();
        if (blocks.Count == 0) { Headline.Visibility = Visibility.Collapsed; return; }

        // Título grande = 1ª linha, se for curta e não for item de lista.
        var firstLines = blocks[0].Split('\n').ToList();
        string head = firstLines[0].Trim();
        if (head.Length <= 170 && !IsListLine(firstLines[0]))
        {
            Headline.Text = head;
            firstLines.RemoveAt(0);
            if (firstLines.Count == 0) blocks.RemoveAt(0);
            else blocks[0] = string.Join("\n", firstLines);
        }
        else Headline.Visibility = Visibility.Collapsed;

        bool first = true;
        foreach (var block in blocks)
        {
            AddBlock(block, first ? 14 : 12);
            first = false;
        }
        if (Body.Children.Count == 0) BodyScroll.Visibility = Visibility.Collapsed;
    }

    private static bool IsListLine(string line)
        => line.StartsWith("  ") || line.TrimStart().StartsWith('•');

    private void AddBlock(string block, double top)
    {
        StackPanel? list = null;
        bool inStep = false, firstLine = true;
        foreach (var raw in block.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            double gap(double inner) => firstLine ? top : inner;

            if (IsListLine(raw))
            {
                if (list == null)
                {
                    list = new StackPanel();
                    var box = new Border
                    {
                        CornerRadius = new CornerRadius(12),
                        BorderThickness = new Thickness(1),
                        Padding = new Thickness(14, 6, 14, 6),
                        Margin = new Thickness(inStep ? 34 : 0, gap(8), 0, 0),
                        Child = list,
                    };
                    box.SetResourceReference(Border.BackgroundProperty, "Hover");
                    box.SetResourceReference(Border.BorderBrushProperty, "Line");
                    Body.Children.Add(box);
                }
                list.Children.Add(ListRow(line, list.Children.Count > 0));
                firstLine = false;
                continue;
            }

            list = null;
            var m = Step.Match(line);
            if (m.Success)
            {
                inStep = true;
                Body.Children.Add(StepRow(m.Groups[1].Value, m.Groups[2].Value, gap(12)));
            }
            else if (LooksLikeCode(line))
            {
                var code = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, gap(8), 0, 0),
                    Child = Txt(line, 12.5, "Fg", mono: true),
                };
                code.SetResourceReference(Border.BackgroundProperty, "Bg");
                Body.Children.Add(code);
            }
            else
            {
                inStep = false;
                var p = Txt(line, 14, "Muted");
                p.Margin = new Thickness(0, gap(4), 0, 0);
                Body.Children.Add(p);
            }
            firstLine = false;
        }
    }

    private static UIElement ListRow(string line, bool divider)
    {
        bool bullet = line.StartsWith('•');
        string t = bullet ? line.TrimStart('•').Trim() : line;
        var row = new Grid { Margin = new Thickness(0, 0, 0, 0) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        if (bullet)
        {
            var dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 12, 0),
                                   VerticalAlignment = VerticalAlignment.Center };
            dot.SetResourceReference(Border.BackgroundProperty, "AccentText");
            row.Children.Add(dot);

            string? meta = null;
            var mm = Meta.Match(t);
            if (mm.Success) { t = mm.Groups[1].Value; meta = mm.Groups[2].Value; }
            var name = Txt(t, 13.5, "Fg");
            Grid.SetColumn(name, 1);
            row.Children.Add(name);
            if (meta != null)
            {
                var mt = Txt(meta, 12.5, "Muted", mono: true);
                mt.TextWrapping = TextWrapping.NoWrap;
                mt.Margin = new Thickness(12, 0, 0, 0);
                mt.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(mt, 2);
                row.Children.Add(mt);
            }
        }
        else
        {
            var note = Txt(t, 13, "Faint");
            note.FontStyle = FontStyles.Italic;
            Grid.SetColumn(note, 1);
            Grid.SetColumnSpan(note, 2);
            row.Children.Add(note);
        }

        var wrap = new Border { Padding = new Thickness(0, 8, 0, 8), BorderThickness = new Thickness(0, divider ? 1 : 0, 0, 0), Child = row };
        wrap.SetResourceReference(Border.BorderBrushProperty, "Line");
        return wrap;
    }

    private static UIElement StepRow(string n, string text, double top)
    {
        var g = new Grid { Margin = new Thickness(0, top, 0, 0) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var num = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = n, FontSize = 12, FontWeight = FontWeights.Bold,
                                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        num.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        ((TextBlock)num.Child).SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
        g.Children.Add(num);
        var t = Txt(text, 14, "Fg");
        t.FontWeight = FontWeights.SemiBold;
        t.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(t, 1);
        g.Children.Add(t);
        return g;
    }

    private static bool LooksLikeCode(string line)
        => line.StartsWith("winget ", StringComparison.OrdinalIgnoreCase)
           || (line.Contains(":\\") && !line.Contains(". ") && line.Length < 400)
           || (line.StartsWith('"') && line.Contains(".exe", StringComparison.OrdinalIgnoreCase));

    private static TextBlock Txt(string text, double size, string brushKey, bool mono = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, LineHeight = size + 6 };
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        if (mono) t.SetResourceReference(TextBlock.FontFamilyProperty, "Mono");
        return t;
    }

    private static SolidColorBrush Soft(Color c, byte alpha) => new(Color.FromArgb(alpha, c.R, c.G, c.B));

    private static Color Ink(Color c)
        => (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255 > 0.55 ? Color.FromRgb(0x18, 0x1A, 0x1C) : Colors.White;

    // ---------- botões e animação ----------

    private void Primary_Click(object sender, RoutedEventArgs e) => Finish(_primary);
    private void Secondary_Click(object sender, RoutedEventArgs e) => Finish(_secondary);

    private void Finish(MessageBoxResult r)
    {
        if (_closing) return;
        _closing = true;
        _result = r;
        Animate(false, Close);
    }

    private void Animate(bool show, Action? done)
    {
        var ease = new CubicEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn };
        var dur = TimeSpan.FromMilliseconds(show ? 220 : 140);
        var fade = new DoubleAnimation(show ? 0 : 1, show ? 1 : 0, dur);
        if (done != null) fade.Completed += (_, _) => done();
        BeginAnimation(OpacityProperty, fade);
        var s = new DoubleAnimation(show ? 0.94 : 1, show ? 1 : 0.97, dur) { EasingFunction = ease };
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, s);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, s);
        CardShift.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(show ? 14 : 0, show ? 0 : 6, dur) { EasingFunction = ease });
    }
}
