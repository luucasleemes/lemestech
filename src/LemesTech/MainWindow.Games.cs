using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ResetExplode;

/// <summary>
/// Tela JOGOS: FPS, 1% low, frametime e temperaturas ao vivo do jogo na tela; análise da sessão (gráfico de FPS e
/// temperaturas, o que limitou o FPS, engasgos); histórico das sessões gravadas sozinhas e biblioteca de jogos instalados.
/// </summary>
public partial class MainWindow
{
    public sealed record SessionRow(GameSession S)
    {
        public string Game => S.Game;
        public string When => S.Start.Date == DateTime.Today ? $"hoje {S.Start:HH:mm}" : $"{S.Start:dd/MM HH:mm}";
        public string Duration => S.Minutes >= 60 ? $"{(int)(S.Minutes / 60)}h {(int)(S.Minutes % 60)}min" : $"{S.Minutes:0} min";
        public string Fps => $"{S.AvgFps:0}";
        public string Low => $"{S.Low1:0}";
        public string Temps => $"{(S.CpuTempMax > 0 ? $"{S.CpuTempMax:0}°" : "—")} / {(S.GpuTempMax > 0 ? $"{S.GpuTempMax:0}°" : "—")}";
        public string Limit => S.Limit.Length > 0 ? S.Limit : "—";
    }

    public sealed record LibRow(LibGame G, string Stats, double Bar)
    {
        public string Name => G.Name;
        public string Store => G.Store;
    }

    private readonly FrameMonitor _frames = new();
    private readonly GameTracker _tracker = new();
    private List<LibGame> _library = new();
    private bool _libLoading;
    private GameSession? _selectedSession;

    private void InitGames()
    {
        _tracker.SessionEnded += s =>
        {
            _settings.GameSessions.Insert(0, s);
            if (_settings.GameSessions.Count > 40) _settings.GameSessions.RemoveRange(40, _settings.GameSessions.Count - 40);
            _settings.Save();
            _selectedSession = s;
            AddEvent("\uE7FC", "Sessão de jogo", $"{s.Game} · {s.Minutes:0} min", $"{s.AvgFps:0} FPS");
            if (PageGames.IsVisible) ShowGameHistory();
        };
        if (SensorMonitor.IsElevated) _frames.Start();
        _ = Task.Delay(TimeSpan.FromSeconds(15)).ContinueWith(_ => Dispatcher.BeginInvoke(() => _ = LoadLibraryAsync()));
    }

    private async Task LoadLibraryAsync()
    {
        if (_libLoading) return;
        _libLoading = true;
        try { _library = await Task.Run(() => GameLibrary.Scan(_settings.CustomGames)); }
        catch { _library = new(); }
        _libLoading = false;
        var dirs = _library.Where(g => g.InstallDir.Length > 3)
                           .Select(g => (Dir: g.InstallDir.TrimEnd('\\') + "\\", g.Name)).ToList();
        _tracker.SetLibrary(path => dirs.FirstOrDefault(d => path.StartsWith(d.Dir, StringComparison.OrdinalIgnoreCase)).Name);
        if (PageGames.IsVisible) ShowLibrary();
    }

    /// <summary>Uma vez por segundo (timer principal), com ou sem a página aberta: é assim que as sessões são gravadas.</summary>
    private void GamesTick()
    {
        _tracker.Tick(_frames, _monitor.CpuTemperature, MainGpuTemp(), _monitor.CpuLoad, MainGpuLoad());
        if (PageGames.IsVisible) UpdateGamesLive();
    }

    private void OpenGames()
    {
        GameMonitorInfo.Text = (GameTracker.RefreshRate() is int hz and > 0 ? $"Monitor a {hz} Hz · " : "") +
                               "mede sozinho, mesmo com o LemesTech minimizado. Funciona com jogos DirectX 9 a 12.";
        if (!SensorMonitor.IsElevated) GameMonitorInfo.Text = "Para medir FPS, abra o LemesTech como administrador.";
        else if (_frames.Error != null) GameMonitorInfo.Text = $"Medição de FPS indisponível: {_frames.Error}";
        if (_library.Count == 0) _ = LoadLibraryAsync();
        ShowGameHistory();
        ShowLibrary();
        UpdateGamesLive();
    }

    // ---------------- ao vivo ----------------

    private void UpdateGamesLive()
    {
        var s = _tracker.Current;
        var cpuT = _monitor.CpuTemperature; var gpuT = MainGpuTemp(); var cpuL = _monitor.CpuLoad; var gpuL = MainGpuLoad();

        GameCpuT.Text = cpuT is float a ? $"{a:0}°" : "—";
        GameCpuL.Text = cpuL is float b ? $"carga {b:0}%" : "carga —";
        GameGpuT.Text = gpuT is float c ? $"{c:0}°" : "—";
        GameGpuL.Text = gpuL is float d ? $"carga {d:0}%" : "carga —";
        GameCpuT.Foreground = TempBrush(cpuT, 85, 95);
        GameGpuT.Foreground = TempBrush(gpuT, 80, 88);

        if (s == null)
        {
            GameStatusDot.Fill = ThemeManager.B("Faint");
            GameStatusText.Text = "Nenhum jogo na tela";
            GameFps.Text = "—"; GameFpsSub.Text = "abra um jogo: a medição começa sozinha em ~8 s";
            GameLow1.Text = "—"; GameLow01.Text = "—"; GameFrameMs.Text = "—"; GameStutter.Text = "—";
            GameLimit.Text = "—"; GameLimitSub.Text = "aparece durante o jogo";
            EmptyChart(GameFrameChart, "As barras aparecem quando um jogo estiver na tela.");
            GameTips.ItemsSource = null;
            GameTipsEmpty.Visibility = Visibility.Visible;
            ShowSessionAnalysis(_selectedSession ?? _settings.GameSessions.FirstOrDefault(), live: null);
            return;
        }

        var st = s.Last;
        GameStatusDot.Fill = ThemeManager.B(st != null ? "Ok" : "Warn");
        GameStatusText.Text = st != null ? $"Medindo: {s.Game} · {FmtMin(s.Minutes)}" : $"{s.Game} em segundo plano · {FmtMin(s.Minutes)}";
        GameFps.Text = st != null ? $"{st.Fps:0}" : "—";
        GameFpsSub.Text = $"média da sessão {GameTracker.AvgFps(s):0} FPS";
        GameLow1.Text = $"{GameTracker.LowFps(s, 0.99):0}";
        GameLow01.Text = $"{GameTracker.LowFps(s, 0.999):0}";
        GameFrameMs.Text = st != null ? $"{st.FrameTimeMs:0.0}" : "—";
        GameStutter.Text = s.Stutters.ToString();
        GameLimit.Text = s.LimitNow.Length > 0 ? s.LimitNow : "Equilibrado";
        GameLimitSub.Text = LimitExplain(s.LimitNow);
        if (st != null) DrawFrameTimes(st.RecentFrameTimes);

        var tips = GameTipsFor(s, cpuT, gpuT, gpuL);
        GameTips.ItemsSource = tips;
        GameTipsEmpty.Visibility = tips.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowSessionAnalysis(null, s);
    }

    private static string FmtMin(double m) => m >= 60 ? $"{(int)(m / 60)}h {(int)(m % 60)}min" : $"{(int)m} min";

    private static Brush TempBrush(float? t, double warn, double danger)
        => t is float v ? ThemeManager.B(v >= danger ? "Danger" : v >= warn ? "Warn" : "Fg") : ThemeManager.B("Fg");

    private static string LimitExplain(string limit) => limit switch
    {
        "Placa de vídeo" => "a GPU está no máximo: é ela que define o FPS",
        "Processador" => "a GPU sobra: o processador não entrega frames a tempo",
        "Limite de FPS" => "travado no V-Sync ou no limite do jogo",
        "Temperatura" => "quente demais: o hardware pode reduzir o clock",
        _ => "nada segurando o FPS agora"
    };

    private List<HomeTip> GameTipsFor(GameTracker.Live s, float? cpuT, float? gpuT, float? gpuL)
    {
        var tips = new List<HomeTip>();
        double avg = GameTracker.AvgFps(s), low = GameTracker.LowFps(s, 0.99);
        var (total, availRam) = Optimizer.MemoryStatus();
        double ram = total > 0 ? (total - availRam) / (double)total : 0;
        int hz = GameTracker.RefreshRate();

        if (cpuT >= 95) tips.Add(new("\uE9CA", $"Processador a {cpuT:0} °C", "Acima de 95 °C ele reduz o clock e o FPS cai. Limpe a poeira, confira o cooler e a pasta térmica.", "", "", 100));
        if (gpuT >= 88) tips.Add(new("\uE9CA", $"Placa de vídeo a {gpuT:0} °C", "Muito quente. Melhore a ventilação do gabinete ou limite o FPS no jogo.", "", "", 95));
        if (ram >= 0.85) tips.Add(new("\uE964", $"Memória em {ram:P0}", "Com a RAM cheia o jogo carrega do disco e engasga. Feche o que não usa.", "LIMPAR MEMÓRIA", "ram", 90));
        if (s.Frames > 600 && low > 0 && low < avg * 0.5)
            tips.Add(new("\uE7BA", "Engasgos (1% low baixo)", $"1% low {low:0} contra média {avg:0}: o jogo trava em picos. Modo Jogo fecha o que roda por trás e limpa a memória.", "MODO JOGO", "gamemode", 85));
        switch (s.LimitNow)
        {
            case "Placa de vídeo":
                tips.Add(new("\uE7F4", "A placa de vídeo é o limite", "Para ganhar FPS: baixe a resolução ou a qualidade das sombras, ou ative DLSS/FSR/XeSS no jogo.", "AJUSTES PARA JOGOS", "tweaks", 60)); break;
            case "Processador":
                tips.Add(new("\uE9D9", "O processador é o limite", $"A GPU está em {gpuL:0}%. Feche programas em segundo plano e use o plano Alto desempenho.", "MODO JOGO", "gamemode", 60)); break;
            case "Limite de FPS":
                if (hz > 0 && avg < hz - 5) tips.Add(new("\uE7F4", "FPS travado abaixo do monitor", $"O jogo está limitado em ~{avg:0} FPS e o monitor vai a {hz} Hz. Confira o V-Sync e o limite de FPS no jogo.", "", "", 50));
                break;
        }
        return tips.OrderByDescending(t => t.Weight).Take(4).ToList();
    }

    // ---------------- gráficos ----------------

    private void DrawFrameTimes(IReadOnlyList<double> ft)
    {
        var c = GameFrameChart;
        c.Children.Clear();
        double w = c.ActualWidth, h = c.ActualHeight;
        if (w < 10 || h < 10 || ft.Count < 2) return;
        var sorted = ft.OrderBy(x => x).ToList();
        double median = sorted[sorted.Count / 2];
        double max = Math.Max(40, Math.Min(120, ft.Max() * 1.15));
        RefLine(c, w, h, 16.7, max, "60 FPS");
        RefLine(c, w, h, 33.3, max, "30 FPS");
        double bw = w / ft.Count;
        for (int i = 0; i < ft.Count; i++)
        {
            double v = Math.Min(ft[i], max);
            double bh = Math.Max(1, v / max * h);
            var r = new Rectangle
            {
                Width = Math.Max(1, bw - 1), Height = bh, RadiusX = 1, RadiusY = 1,
                Fill = ThemeManager.B(ft[i] > median * 2.5 && ft[i] > 25 ? "Danger" : "Accent")
            };
            Canvas.SetLeft(r, i * bw); Canvas.SetTop(r, h - bh);
            c.Children.Add(r);
        }
    }

    private static void RefLine(Canvas c, double w, double h, double value, double max, string label)
    {
        if (value > max) return;
        double y = h - value / max * h;
        c.Children.Add(new Line { X1 = 0, X2 = w, Y1 = y, Y2 = y, Stroke = ThemeManager.B("Line"), StrokeDashArray = new DoubleCollection { 3, 3 } });
        var t = new TextBlock { Text = label, FontSize = 11, Foreground = ThemeManager.B("Faint") };
        Canvas.SetRight(t, 0); Canvas.SetTop(t, y - 14);
        c.Children.Add(t);
    }

    /// <summary>Análise da sessão: ao vivo (live) ou uma sessão gravada.</summary>
    private void ShowSessionAnalysis(GameSession? saved, GameTracker.Live? live)
    {
        List<float> fps, cpu, gpu;
        string secs;
        if (live != null)
        {
            fps = live.FpsSec; cpu = live.CpuTSec; gpu = live.GpuTSec;
            GameSessTitle.Text = $"SESSÃO ATUAL · {live.Game.ToUpperInvariant()}";
            secs = "último(s) " + (fps.Count >= 60 ? $"{fps.Count / 60} min" : $"{fps.Count} s") + " · 1 ponto por segundo";
            SetSessNumbers(GameTracker.AvgFps(live), GameTracker.LowFps(live, 0.99), GameTracker.LowFps(live, 0.999), live.Stutters,
                           live.CpuTMax, live.GpuTMax, live.LimitVotes.Count == 0 ? "" : live.LimitVotes.MaxBy(k => k.Value).Key);
        }
        else if (saved != null)
        {
            fps = saved.Timeline; cpu = saved.CpuTemps; gpu = saved.GpuTemps;
            GameSessTitle.Text = $"SESSÃO · {saved.Game.ToUpperInvariant()} · {saved.Start:dd/MM HH:mm}";
            secs = $"{saved.Minutes:0} min de jogo";
            SetSessNumbers(saved.AvgFps, saved.Low1, saved.Low01, saved.Stutters, saved.CpuTempMax, saved.GpuTempMax, saved.Limit);
        }
        else
        {
            GameSessTitle.Text = "ANÁLISE DA SESSÃO";
            GameSessSub.Text = "Jogue por pelo menos 1 minuto: a sessão é gravada sozinha e aparece aqui.";
            EmptyChart(GameFpsChart, "Sem sessão gravada ainda."); EmptyChart(GameTempChart, "");
            SetSessNumbers(0, 0, 0, 0, 0, 0, "");
            return;
        }
        GameSessSub.Text = secs;
        DrawLines(GameFpsChart, new[] { (fps, "Accent", true) }, 0, Math.Max(60, (fps.Where(v => !float.IsNaN(v)).DefaultIfEmpty(0).Max()) * 1.15), "FPS");
        DrawLines(GameTempChart, new[] { (cpu, "Data4", false), (gpu, "Data3", false) }, 30, 100, "°C", limit: 85);
    }

    private void SetSessNumbers(double avg, double low1, double low01, int stutters, double cpuMax, double gpuMax, string limit)
    {
        SessAvg.Text = avg > 0 ? $"{avg:0}" : "—";
        SessLow1.Text = low1 > 0 ? $"{low1:0}" : "—";
        SessLow01.Text = low01 > 0 ? $"{low01:0}" : "—";
        SessStutter.Text = avg > 0 ? stutters.ToString() : "—";
        SessCpuMax.Text = cpuMax > 0 ? $"{cpuMax:0}°" : "—";
        SessGpuMax.Text = gpuMax > 0 ? $"{gpuMax:0}°" : "—";
        SessLimit.Text = limit.Length > 0 ? limit : "—";
        SessCpuMax.Foreground = TempBrush(cpuMax > 0 ? (float)cpuMax : null, 85, 95);
        SessGpuMax.Foreground = TempBrush(gpuMax > 0 ? (float)gpuMax : null, 80, 88);
        // Nota de fluidez: quão perto o 1% low fica da média (100% = sem engasgo)
        double smooth = avg > 0 && low1 > 0 ? Math.Clamp(low1 / avg, 0, 1) : 0;
        SessSmooth.Text = avg > 0 ? $"{smooth:P0}" : "—";
        SessSmooth.Foreground = avg > 0 ? ThemeManager.B(smooth >= 0.7 ? "Ok" : smooth >= 0.5 ? "Warn" : "Danger") : ThemeManager.B("Fg");
    }

    private static void DrawLines(Canvas c, (List<float> Data, string Brush, bool Fill)[] series, double min, double max, string unit, double? limit = null)
    {
        c.Children.Clear();
        double w = c.ActualWidth, h = c.ActualHeight;
        if (w < 10 || h < 10) return;
        // grade horizontal com rótulos
        for (int i = 0; i <= 3; i++)
        {
            double v = min + (max - min) * i / 3, y = h - (v - min) / (max - min) * h;
            c.Children.Add(new Line { X1 = 0, X2 = w, Y1 = y, Y2 = y, Stroke = ThemeManager.B("Line"), StrokeThickness = 1 });
            var t = new TextBlock { Text = $"{v:0}{(i == 3 ? " " + unit : "")}", FontSize = 11, Foreground = ThemeManager.B("Faint") };
            Canvas.SetLeft(t, 2); Canvas.SetTop(t, Math.Max(0, y - 14));
            c.Children.Add(t);
        }
        if (limit is double lim)
        {
            double y = h - (lim - min) / (max - min) * h;
            c.Children.Add(new Line { X1 = 0, X2 = w, Y1 = y, Y2 = y, Stroke = ThemeManager.B("Danger"), StrokeDashArray = new DoubleCollection { 4, 3 }, Opacity = 0.7 });
        }
        foreach (var (data, brush, fill) in series)
        {
            if (data.Count < 2) continue;
            var pts = new PointCollection();
            double step = w / (data.Count - 1);
            for (int i = 0; i < data.Count; i++)
            {
                if (float.IsNaN(data[i])) continue;
                double y = h - (Math.Clamp(data[i], min, max) - min) / (max - min) * h;
                pts.Add(new Point(i * step, y));
            }
            if (pts.Count < 2) continue;
            var b = ThemeManager.B(brush);
            if (fill)
            {
                var area = new PointCollection(pts) { new Point(pts[^1].X, h), new Point(pts[0].X, h) };
                var grad = new LinearGradientBrush(((SolidColorBrush)b).Color, Color.FromArgb(0, ((SolidColorBrush)b).Color.R, ((SolidColorBrush)b).Color.G, ((SolidColorBrush)b).Color.B), 90) { Opacity = 0.35 };
                c.Children.Add(new Polygon { Points = area, Fill = grad });
            }
            c.Children.Add(new Polyline { Points = pts, Stroke = b, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round });
        }
    }

    private static void EmptyChart(Canvas c, string text)
    {
        c.Children.Clear();
        if (text.Length == 0 || c.ActualWidth < 10) return;
        var t = new TextBlock { Text = text, Width = c.ActualWidth, TextAlignment = TextAlignment.Center, Foreground = ThemeManager.B("Faint"), FontSize = 14 };
        Canvas.SetTop(t, c.ActualHeight / 2 - 10);
        c.Children.Add(t);
    }

    private void GameChart_SizeChanged(object sender, SizeChangedEventArgs e) { if (PageGames.IsVisible) UpdateGamesLive(); }

    // ---------------- histórico e biblioteca ----------------

    private void ShowGameHistory()
    {
        var rows = _settings.GameSessions.Select(s => new SessionRow(s)).ToList();
        GameHistory.ItemsSource = rows;
        GameHistoryEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        GameHistorySum.Text = rows.Count == 0 ? "" :
            $"{rows.Count} {(rows.Count == 1 ? "sessão" : "sessões")} · {_settings.GameSessions.Sum(s => s.Minutes) / 60:0.0} h de jogo · {_settings.GameSessions.Select(s => s.Game).Distinct().Count()} jogos";
    }

    private void GameSession_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SessionRow r })
        {
            _selectedSession = r.S;
            if (_tracker.Current == null) ShowSessionAnalysis(r.S, null);
        }
    }

    private void ShowLibrary()
    {
        double best = Math.Max(60, _settings.GameSessions.Select(s => s.AvgFps).DefaultIfEmpty(0).Max());
        var rows = _library.Select(g =>
        {
            var ss = _settings.GameSessions.Where(s => s.Game.Equals(g.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            string stats = ss.Count == 0 ? "ainda não medido"
                : $"{ss.Count} {(ss.Count == 1 ? "sessão" : "sessões")} · média {ss.Average(s => s.AvgFps):0} FPS · 1% low {ss.Average(s => s.Low1):0}";
            return new LibRow(g, stats, ss.Count == 0 ? 0 : ss.Average(s => s.AvgFps) / best);
        }).OrderByDescending(r => r.Bar > 0).ThenBy(r => r.Name).ToList();
        GameLib.ItemsSource = rows;
        GameLibSum.Text = _libLoading ? "procurando jogos…" : rows.Count == 0 ? "nenhum jogo encontrado (Steam, Epic, GOG, Ubisoft)" : $"{rows.Count} jogos instalados";
    }

    private void GamePlay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: LibRow r }) return;
        var g = r.G;
        string? target = g.LaunchUri ?? (g.IsSteam ? $"steam://rungameid/{g.Id}" : g.ExePath);
        if (target == null) { GameResult.Text = $"Não sei como abrir {g.Name}. Abra pela loja dele."; return; }
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true, Arguments = g.LaunchUri == null && !g.IsSteam ? g.Args : "" });
            GameResult.Text = $"Abrindo {g.Name}… a medição começa sozinha quando o jogo aparecer na tela.";
        }
        catch (Exception ex) { GameResult.Text = $"Não abriu: {ex.Message}"; }
    }

    private void BtnLibRefresh_Click(object sender, RoutedEventArgs e) { _ = LoadLibraryAsync(); ShowLibrary(); }

    // ---------------- modo jogo ----------------

    private async Task GameModeAsync()
    {
        var apps = Optimizer.ListApps().Where(a => a.Selected).ToList();
        string list = apps.Count == 0 ? "  nenhum programa de segundo plano para fechar" : string.Join("\n", apps.Select(a => $"  • {a.Title} ({a.MemoryText})"));
        if (Dialogo.Show($"MODO JOGO vai:\n\n1. Fechar o que roda por trás:\n{list}\n2. Limpar a memória.\n\nContinuar?",
                            "Modo jogo", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "ATIVAR") != MessageBoxResult.Yes) return;
        GameResult.Text = "Preparando o PC para jogar…";
        BtnGameMode.IsEnabled = false;
        var closed = await Task.Run(() => Optimizer.CloseApps(apps));
        var mem = await Task.Run(Optimizer.CleanMemory);
        BtnGameMode.IsEnabled = true;
        GameResult.Text = $"Pronto: {closed.Closed.Count} programa(s) fechado(s), {mem.FreedBytes / 1048576.0:N0} MB de memória liberados. Bom jogo.";
        AddEvent("\uE7FC", "Modo jogo", $"{closed.Closed.Count} fechados", $"+{mem.FreedBytes / 1048576.0:N0} MB");
    }

    private void BtnGameMode_Click(object sender, RoutedEventArgs e) => _ = GameModeAsync();
}
