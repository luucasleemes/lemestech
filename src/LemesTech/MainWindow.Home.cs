using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>
/// Tela INÍCIO: nota do PC, memória/processador/disco/tempo ligado, o que está pesando agora (com botão de fechar),
/// recomendações com ação, ações rápidas, automações e atualização do LemesTech.
/// </summary>
public partial class MainWindow
{
    private readonly HomeAnalyzer _home = new();
    private HomeAnalyzer.Snapshot? _homeSnap;
    private bool _homeReading, _homeBusy;
    private DateTime _homeReadAt = DateTime.MinValue;
    private int _startupOn = -1;
    private DateTime _startupAt = DateTime.MinValue;
    private DateTime _autoRamAt = DateTime.MinValue, _autoRamCheckAt = DateTime.MinValue;
    private bool _homeSortCpu;
    private Updater.Release? _update;
    private bool _updating;
    private DispatcherTimer? _updateTimer;

    // ---------------- abertura ----------------

    private void InitHome()
    {
        SideVersion.Text = Updater.CurrentText;
        HomeVersion.Text = $"Versão instalada: {Updater.CurrentText}";
        ChkAutoRam.IsChecked = _settings.AutoRamClean;
        ChkAutoUpdate.IsChecked = _settings.AutoUpdate;
        ChkStartWindows.IsChecked = _settings.StartWithWindows;
        ChkAutoRamText.Text = $"Limpar a memória sozinho quando passar de {_settings.AutoRamThreshold}%";

        if (Updater.JustUpdated)
            Dispatcher.BeginInvoke(() => Toast("LemesTech atualizado", $"Agora na versão {Updater.CurrentText}.", ""), DispatcherPriority.ApplicationIdle);

        // Sobras da atualização anterior e primeira verificação de versão, sem atrasar a abertura.
        _ = Task.Delay(TimeSpan.FromSeconds(8)).ContinueWith(_ => Updater.CleanupLeftovers());
        _ = Task.Delay(TimeSpan.FromSeconds(10)).ContinueWith(_ => Dispatcher.BeginInvoke(() => _ = CheckUpdateAsync(silent: true)));
        _updateTimer = new DispatcherTimer(TimeSpan.FromHours(6), DispatcherPriority.Background, (_, _) => _ = CheckUpdateAsync(silent: true), Dispatcher);
        _updateTimer.Start();

        HomeTick(force: true);
    }

    /// <summary>Chamado a cada segundo pelo timer principal.</summary>
    private void HomeTick(bool force = false)
    {
        AutoRamCheck();
        if (!force && !PageHome.IsVisible) return;
        if (_homeReading || (!force && (DateTime.Now - _homeReadAt).TotalSeconds < 2)) return;
        _homeReading = true;
        _homeReadAt = DateTime.Now;
        bool needStartup = (DateTime.Now - _startupAt).TotalMinutes >= 2;
        if (needStartup) _startupAt = DateTime.Now;
        Task.Run(() =>
        {
            var snap = _home.Take();
            int startup = -1;
            if (needStartup)
                try { startup = StartupManager.List(_settings.StartupMinimized).Count(e => e.Enabled); } catch { }
            return (snap, startup);
        }).ContinueWith(t =>
        {
            _homeReading = false;
            if (t.IsFaulted) return;
            _homeSnap = t.Result.snap;
            if (t.Result.startup >= 0) _startupOn = t.Result.startup;
            ShowHome();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private long JunkBytes() => _clean.Where(c => c.Recommended && c.SizeBytes > 0).Sum(c => c.SizeBytes);

    private void ShowHome()
    {
        var s = _homeSnap;
        if (s == null) return;

        // Cartões
        HomeRamValue.Text = $"{s.RamUsed:P0}";
        HomeRamSub.Text = $"{(s.RamTotal - s.RamAvail) / 1073741824.0:0.0} de {s.RamTotal / 1073741824.0:0.0} GB";
        HomeRamBar.ScaleX = s.RamUsed;
        HomeCpuValue.Text = $"{s.CpuPercent:0}%";
        HomeCpuSub.Text = $"{Environment.ProcessorCount} núcleos · {s.ProcessCount} processos";
        HomeCpuBar.ScaleX = s.CpuPercent / 100;
        HomeDiskValue.Text = DiskCleaner.FormatSize(s.DiskFree);
        HomeDiskLabel.Text = $"LIVRE NO {s.Drive}";
        HomeDiskSub.Text = $"de {DiskCleaner.FormatSize(s.DiskTotal)} · {s.DiskUsed:P0} usado";
        HomeDiskBar.ScaleX = s.DiskUsed;
        HomeRamFill.Background = ThemeManager.Level(s.RamUsed, 0.75, 0.9);
        HomeCpuFill.Background = ThemeManager.Level(s.CpuPercent / 100, 0.6, 0.85);
        HomeDiskFill.Background = ThemeManager.Level(s.DiskUsed, 0.85, 0.92);
        HomeUpValue.Text = HomeAnalyzer.Fmt(s.Uptime);
        HomeUpSub.Text = _startupOn >= 0 ? $"{_startupOn} programas abrem com o Windows" : "contando programas da inicialização…";

        // Nota
        var (score, tips) = HomeAnalyzer.Evaluate(s, Math.Max(0, _startupOn), JunkBytes(), _update != null, _update?.Tag);
        HomeScore.Text = score.ToString();
        DrawScoreArc(score);
        SetRailStatus(score);
        HomeScoreArc.Stroke = ThemeManager.B(score >= 85 ? "Accent" : score >= 65 ? "Warn" : "Danger");
        (HomeStatus.Text, HomeSummary.Text) = score switch
        {
            >= 85 => ("PC leve", "Nada pesando agora. Se quiser, rode as ações rápidas abaixo para manter assim."),
            >= 65 => ("Dá para melhorar", "Algumas coisas estão pesando. Siga as recomendações ou clique em OTIMIZAR AGORA."),
            >= 40 => ("PC pesado", "Memória, disco ou programas estão deixando o PC lento. Clique em OTIMIZAR AGORA."),
            _ => ("PC sobrecarregado", "Vale otimizar agora e, se possível, reiniciar o PC.")
        };
        HomeTips.ItemsSource = tips.Take(5).ToList();
        UpdateHomeExplain();
        HomeTipsEmpty.Visibility = tips.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // O que está pesando
        var top = (_homeSortCpu ? s.Processes.OrderByDescending(p => p.CpuPercent) : s.Processes.OrderByDescending(p => p.MemoryBytes))
                  .Take(8).ToList();
        double max = _homeSortCpu ? Math.Max(1, top.FirstOrDefault()?.CpuPercent ?? 1) : Math.Max(1, top.FirstOrDefault()?.MemoryBytes ?? 1);
        HomeProcList.ItemsSource = top.Select(p => p with
        {
            Fraction = (_homeSortCpu ? p.CpuPercent : p.MemoryBytes) / max,
            ValueText = _homeSortCpu ? p.CpuText : p.MemoryText
        }).ToList();
        HomeProcSum.Text = _homeSortCpu
            ? $"estes {top.Count} usam {top.Sum(p => p.CpuPercent):0}% do processador"
            : $"estes {top.Count} usam {top.Sum(p => p.MemoryBytes) / 1073741824.0:0.0} GB de memória";
    }

    private void DrawScoreArc(int score)
    {
        const double r = 52, c = 60;
        double frac = Math.Clamp(score / 100.0, 0.001, 0.999);
        double a = frac * 2 * Math.PI;
        var start = new Point(c, c - r);
        var end = new Point(c + r * Math.Sin(a), c - r * Math.Cos(a));
        var fig = new PathFigure { StartPoint = start, IsClosed = false };
        fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, frac > 0.5, SweepDirection.Clockwise, true));
        HomeScoreArc.Data = new PathGeometry(new[] { fig });
    }

    // ---------------- "O que o OTIMIZAR faz?" ----------------

    public sealed record ExplainStep(string N, string Title, string Value, string Detail);

    private void HomeExplain_Changed(object sender, RoutedEventArgs e)
    {
        bool open = HomeExplainToggle.IsChecked == true;
        HomeExplain.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open) UpdateHomeExplain();
    }

    /// <summary>Os 3 passos do OTIMIZAR com o que ele faria agora neste PC (mesmas listas da tela Otimização).</summary>
    private void UpdateHomeExplain()
    {
        if (HomeExplain.Visibility != Visibility.Visible) return;
        var (total, avail) = Optimizer.MemoryStatus();
        double ram = total > 0 ? (total - avail) / (double)total : 0;

        var close = _apps.Where(a => a.Selected).ToList();
        string closeNames = close.Count == 0 ? "Nenhum programa marcado agora."
            : string.Join(", ", close.Take(4).Select(a => a.Title)) + (close.Count > 4 ? $" e mais {close.Count - 4}" : "") + ".";
        long closeMem = close.Sum(a => a.MemoryBytes);

        var clean = _clean.Where(c => c.Selected).ToList();
        long junk = clean.Where(c => c.SizeBytes > 0).Sum(c => c.SizeBytes);
        bool analyzing = _clean.Any(c => c.SizeBytes < 0);
        string cleanNames = clean.Count == 0 ? "Nenhuma categoria marcada."
            : string.Join(", ", clean.Where(c => c.SizeBytes != 0).Take(4).Select(c => c.Title)) + (clean.Count > 4 ? " e outras" : "") + ".";

        HomeExplainSteps.ItemsSource = new List<ExplainStep>
        {
            new("1", "Limpa a memória", total > 0 ? $"RAM em {ram:P0}" : "",
                "Esvazia a memória em espera (cache que o Windows guarda) e enxuga a RAM dos programas abertos. Não fecha nada e não perde nada."),
            new("2", "Fecha programas que rodam por trás", close.Count == 0 ? "nenhum" : $"{close.Count} · {closeMem / 1048576.0:N0} MB",
                closeNames + " Programas com janela recebem o pedido de fechar (como clicar no X), sem forçar."),
            new("3", "Apaga arquivos descartáveis", analyzing ? "calculando…" : DiskCleaner.FormatSize(junk),
                cleanNames + " São temporários e caches que se recriam sozinhos."),
        };
    }

    private void HomeSort_Checked(object sender, RoutedEventArgs e)
    {
        if (HomeProcList == null) return;
        _homeSortCpu = sender is FrameworkElement { Tag: "cpu" };
        ShowHome();
    }

    // ---------------- limpeza automática da memória ----------------

    private void AutoRamCheck()
    {
        if (!_settings.AutoRamClean || (DateTime.Now - _autoRamCheckAt).TotalSeconds < 15) return;
        _autoRamCheckAt = DateTime.Now;
        if ((DateTime.Now - _autoRamAt).TotalMinutes < 10 || _homeBusy) return;
        var (total, avail) = Optimizer.MemoryStatus();
        if (total == 0) return;
        double used = (total - avail) / (double)total;
        if (used * 100 < _settings.AutoRamThreshold) return;
        _autoRamAt = DateTime.Now;
        Task.Run(Optimizer.CleanMemory).ContinueWith(t =>
        {
            if (t.IsFaulted) return;
            AddEvent("", "Memória limpa sozinha", $"RAM estava em {used:P0}", $"+{t.Result.FreedBytes / 1048576.0:N0} MB");
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private void ChkAutoRam_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoRamClean = ChkAutoRam.IsChecked == true;
        _settings.Save();
    }

    private void ChkAutoUpdate_Click(object sender, RoutedEventArgs e)
    {
        _settings.AutoUpdate = ChkAutoUpdate.IsChecked == true;
        _settings.Save();
    }

    private void ChkStartWindows_Click(object sender, RoutedEventArgs e)
    {
        _settings.StartWithWindows = ChkStartWindows.IsChecked == true;
        _settings.WelcomeDone = true;
        _settings.Save();
        StartupBoot.SyncLogonTask(_settings.StartWithWindows);
    }

    // ---------------- ações ----------------

    private void HomeAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string action }) _ = RunHomeAction(action);
    }

    private void HomeOptimize_Click(object sender, RoutedEventArgs e) => _ = RunHomeAction("optimize");

    private async Task RunHomeAction(string action)
    {
        switch (action)
        {
            case "optimize":
                NavOptimize.IsChecked = true;
                BtnOptimize_Click(BtnOptimize, new RoutedEventArgs());
                return;
            case "startup": NavStartup.IsChecked = true; return;
            case "tweaks": NavOptimize.IsChecked = true; return;
            case "gamemode": await GameModeAsync(); return;
            case "cpu": HomeSortCpu.IsChecked = true; return;
            case "update": await ApplyUpdateAsync(ask: true); return;
            case "restore": await HomeRun("Criando ponto de restauração (até 1 minuto)…", () => DriverManager.TryRestorePointAsync("LemesTech - ponto manual").GetAwaiter().GetResult()); return;
            case "ram":
                await HomeRun("Limpando a memória…", () =>
                {
                    var r = Optimizer.CleanMemory();
                    return $"Memória liberada: {r.FreedBytes / 1048576.0:N0} MB" + (r.StandbyPurged ? " (incluindo a memória em espera)." : $". Memória em espera não limpa: {r.StandbyError}.");
                });
                return;
            case "disk":
                {
                    var sel = _clean.Where(c => c.Recommended && c.SizeBytes != 0).ToList();
                    if (_cleanBusy) { HomeResult.Text = "Aguarde a análise do disco terminar."; return; }
                    string list = string.Join("\n", sel.Select(c => $"  • {c.Title} ({c.SizeText})"));
                    if (Dialogo.Show($"Apagar os arquivos descartáveis recomendados?\n\n{list}\n\nDocumentos, fotos e programas não são tocados. Arquivos em uso são pulados.",
                                        "Limpar disco", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "APAGAR") != MessageBoxResult.Yes) return;
                    _cleanBusy = true;
                    await HomeRun("Limpando o disco…", () =>
                    {
                        var r = DiskCleaner.Clean(sel);
                        return $"Disco liberado: {DiskCleaner.FormatSize(r.FreedBytes)} ({r.FilesDeleted:N0} arquivos" + (r.FilesSkipped > 0 ? $", {r.FilesSkipped:N0} em uso pulados)." : ").");
                    });
                    _cleanBusy = false;
                    _ = AnalyzeCleanAsync();
                    return;
                }
            case "dns": await HomeRun("Limpando o cache de DNS…", QuickActions.FlushDns); return;
            case "explorer": await HomeRun("Reiniciando a barra de tarefas…", QuickActions.RestartExplorer); return;
            case "apps":
                if (Dialogo.Show("Atualizar todos os programas instalados (Chrome, 7-Zip, etc.) pelo winget, em silêncio?\n\nPode levar alguns minutos. Feche os programas antes.",
                                    "Atualizar programas", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "ATUALIZAR") != MessageBoxResult.Yes) return;
                await HomeRun("Atualizando programas…", () => QuickActions.UpdateAllApps(HomeProgress));
                return;
            case "repair":
                if (Dialogo.Show("Reparar arquivos do Windows (DISM + SFC)?\n\nLeva de 10 a 30 minutos e usa a internet. Dá para continuar usando o PC enquanto isso.",
                                    "Reparar Windows", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "REPARAR") != MessageBoxResult.Yes) return;
                await HomeRun("Reparando o Windows…", () => QuickActions.RepairWindows(HomeProgress));
                return;
            case "reboot":
                if (Dialogo.Show("Reiniciar o PC em 1 minuto? Salve o que estiver aberto.", "Reiniciar", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "REINICIAR") != MessageBoxResult.Yes) return;
                HomeResult.Text = QuickActions.Reboot();
                BtnCancelReboot.Visibility = Visibility.Visible;
                return;
            case "cancelreboot":
                HomeResult.Text = QuickActions.CancelReboot();
                BtnCancelReboot.Visibility = Visibility.Collapsed;
                return;
        }
    }

    private void HomeProgress(string text) => Dispatcher.BeginInvoke(() => HomeResult.Text = text);

    /// <summary>Roda uma ação demorada fora da janela, com os botões travados e o resultado na tela.</summary>
    private async Task HomeRun(string busyText, Func<string> work)
    {
        if (_homeBusy) { HomeResult.Text = "Aguarde a ação anterior terminar."; return; }
        _homeBusy = true;
        HomeActions.IsEnabled = false;
        HomeResult.Text = busyText;
        try { HomeResult.Text = await Task.Run(work); }
        catch (Exception ex) { HomeResult.Text = $"Falhou: {ex.Message}"; }
        finally
        {
            _homeBusy = false;
            HomeActions.IsEnabled = true;
            HomeTick(force: true);
        }
    }

    private async void HomeClose_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: HeavyProcess p }) return;
        var r = Dialogo.Show($"Fechar {p.Title}?\n\n" +
                                (p.HasWindow ? "Ele recebe o pedido de fechar, como clicar no X. Salve o que estiver aberto nele antes."
                                             : "Ele roda em segundo plano e será encerrado."),
                                "Fechar programa", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "FECHAR");
        if (r != MessageBoxResult.Yes) return;
        HomeResult.Text = $"Fechando {p.Title}…";
        bool ok = await Task.Run(() => Optimizer.CloseByName(p.Name, force: !p.HasWindow));
        if (!ok && p.HasWindow &&
            Dialogo.Show($"{p.Title} não fechou (pode estar pedindo para salvar algo).\n\nForçar o fechamento? O que não foi salvo nele será perdido.",
                            "Fechar programa", MessageBoxButton.YesNo, MessageBoxImage.Warning, sim: "FORÇAR") == MessageBoxResult.Yes)
            ok = await Task.Run(() => Optimizer.CloseByName(p.Name, force: true));
        HomeResult.Text = ok ? $"{p.Title} fechado: {p.MemoryText} de memória liberados." : $"{p.Title} não fechou.";
        HomeTick(force: true);
    }

    // ---------------- atualização do LemesTech ----------------

    private void BtnCheckUpdate_Click(object sender, RoutedEventArgs e) => _ = CheckUpdateAsync(silent: false);
    private void BtnHomeUpdate_Click(object sender, RoutedEventArgs e) => _ = ApplyUpdateAsync(ask: false);

    private async Task CheckUpdateAsync(bool silent)
    {
        if (_updating) return;
        if (!silent) HomeUpdateStatus.Text = "Procurando nova versão…";
        try
        {
            _update = await Updater.CheckAsync();
        }
        catch (Exception ex)
        {
            if (!silent) HomeUpdateStatus.Text = $"Não foi possível verificar: {ex.Message}";
            return;
        }

        if (_update == null)
        {
            HomeUpdateBanner.Visibility = Visibility.Collapsed;
            HomeUpdateStatus.Text = $"Você está na versão mais nova ({Updater.CurrentText}). Verificado às {DateTime.Now:HH:mm}.";
            return;
        }

        HomeUpdateBanner.Visibility = Visibility.Visible;
        HomeUpdateText.Text = $"Nova versão {_update.Tag} disponível (você tem {Updater.CurrentText}).";
        HomeUpdateNotes.Text = FirstLines(_update.Notes, 3);
        HomeUpdateStatus.Text = $"Nova versão {_update.Tag} disponível.";
        ShowHome();

        // Aberto pelo Windows no logon: atualiza sozinho, sem perguntar (se a opção estiver ligada).
        if (_settings.AutoUpdate && StartupBoot.IsStartupLaunch && !_stress.Running)
            await ApplyUpdateAsync(ask: false);
    }

    private static string FirstLines(string text, int n)
        => string.Join("\n", text.Replace("\r", "").Split('\n').Select(l => l.Trim().TrimStart('#', '*', '-', ' ')).Where(l => l.Length > 0).Take(n));

    private async Task ApplyUpdateAsync(bool ask)
    {
        if (_update == null || _updating) return;
        if (ask && Dialogo.Show($"Instalar o LemesTech {_update.Tag} agora? O programa fecha e abre de novo sozinho.",
                                   "Atualizar LemesTech", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "INSTALAR") != MessageBoxResult.Yes) return;
        _updating = true;
        BtnHomeUpdate.IsEnabled = false;
        try
        {
            await Updater.DownloadAndSwapAsync(_update, f => Dispatcher.BeginInvoke(() =>
            {
                BtnHomeUpdate.Content = $"BAIXANDO {f:P0}";
                HomeUpdateStatus.Text = $"Baixando {_update.Tag}… {f:P0}";
            }));
            StartupBoot.Log($"Atualizado para {_update.Tag}; reabrindo.");
            Updater.Restart(minimized: StartupBoot.IsStartupLaunch && WindowState == WindowState.Minimized);
        }
        catch (Exception ex)
        {
            HomeUpdateStatus.Text = $"A atualização falhou: {ex.Message}";
            BtnHomeUpdate.Content = "TENTAR DE NOVO";
            BtnHomeUpdate.IsEnabled = true;
            _updating = false;
        }
    }
}
