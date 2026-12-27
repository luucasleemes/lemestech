using System.Windows;
using System.Windows.Controls;

namespace ResetExplode;

/// <summary>Aba FERRAMENTAS · Inicialização: programas que abrem junto com o Windows.</summary>
public partial class MainWindow
{
    private void ScanStartup()
    {
        List<StartupEntry> list;
        try { list = StartupManager.List(_settings.StartupMinimized); }
        catch (Exception ex) { StartupResult.Text = $"Não foi possível listar: {ex.Message}"; return; }

        StartupList.ItemsSource = list;
        int on = list.Count(e => e.Enabled);
        StartupSummary.Text = list.Count == 0 ? "NENHUM PROGRAMA NA INICIALIZAÇÃO"
                            : $"{list.Count} PROGRAMAS · {on} ATIVADOS · {list.Count - on} DESATIVADOS";
        var sug = StartupManager.Suggestions(list);
        StartupSuggestList.ItemsSource = sug;
        StartupSuggestEmpty.Visibility = sug.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnStartupRestore.IsEnabled = _settings.StartupRemoved.Count > 0;
        BtnStartupRestore.Content = _settings.StartupRemoved.Count > 0
            ? $"RESTAURAR REMOVIDOS ({_settings.StartupRemoved.Count})" : "RESTAURAR REMOVIDOS";
    }

    private void StartupAdd_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: StartupSuggestion s }) return;
        AddToStartup(s.Name, s.Exe, s.Args);
    }

    private void BtnStartupAddOther_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Programa que deve abrir com o Windows",
            Filter = "Programas (*.exe)|*.exe",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        };
        if (dlg.ShowDialog(this) != true) return;
        string name = System.Diagnostics.FileVersionInfo.GetVersionInfo(dlg.FileName).FileDescription?.Trim() is { Length: > 0 } d
            ? d : System.IO.Path.GetFileNameWithoutExtension(dlg.FileName);
        AddToStartup(name, dlg.FileName, "");
    }

    private void AddToStartup(string name, string exe, string args)
    {
        try
        {
            StartupManager.AddProgram(name, exe, args, minimized: true);
            StartupResult.Text = $"{name}: vai abrir minimizado junto com o Windows. Vale na próxima inicialização.";
        }
        catch (Exception ex) { StartupResult.Text = $"{name}: não foi possível adicionar ({ex.Message})."; }
        ScanStartup();
    }

    private void BtnStartupScan_Click(object sender, RoutedEventArgs e)
    {
        StartupResult.Text = "";
        ScanStartup();
    }

    private void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { Tag: StartupEntry item } box) return;
        bool turnOn = box.IsChecked == true;
        if (item.Machine && !RequireAdmin()) { box.IsChecked = item.Enabled; return; }
        try
        {
            StartupManager.SetEnabled(item, turnOn);
            StartupResult.Text = $"{item.Name}: {(turnOn ? "ativado" : "desativado")}. Vale na próxima inicialização do Windows.";
        }
        catch (Exception ex) { StartupResult.Text = $"{item.Name}: falhou ({ex.Message})."; }
        ScanStartup();
    }

    private MinimizedRecord? FindMinRecord(StartupEntry item)
        => item.FilePath == null ? null
         : _settings.StartupMinimized.FirstOrDefault(r => r.Lnk.Equals(item.FilePath, StringComparison.OrdinalIgnoreCase));

    private void StartupMinimized_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { Tag: StartupEntry item } box) return;
        bool turnOn = box.IsChecked == true;
        if (item.Machine && !RequireAdmin()) { box.IsChecked = item.Minimized; return; }
        try
        {
            if (turnOn)
            {
                var rec = StartupManager.EnableMinimized(item);
                _settings.StartupMinimized.RemoveAll(r => r.Lnk.Equals(rec.Lnk, StringComparison.OrdinalIgnoreCase));
                _settings.StartupMinimized.Add(rec);
                StartupResult.Text = $"{item.Name}: vai abrir minimizado" +
                                     (item.MinimizeFlag != null ? $" (com {item.MinimizeFlag})" : "") +
                                     ". Vale na próxima inicialização do Windows. Se esse programa ignorar o pedido, desligue aqui e use a opção dentro dele.";
            }
            else
            {
                var rec = FindMinRecord(item);
                StartupManager.DisableMinimized(item, rec);
                if (rec != null) _settings.StartupMinimized.Remove(rec);
                StartupResult.Text = $"{item.Name}: voltou a abrir normalmente.";
            }
            _settings.Save();
        }
        catch (Exception ex) { StartupResult.Text = $"{item.Name}: falhou ({ex.Message})."; }
        ScanStartup();
    }

    private void BtnStartupMinAll_Click(object sender, RoutedEventArgs e)
    {
        var all = StartupManager.List(_settings.StartupMinimized);
        var todo = all.Where(x => x.Enabled && !x.Minimized && x.CanMinimize).ToList();
        if (todo.Count == 0) { StartupResult.Text = "Nenhum programa ativado precisa ser minimizado."; return; }
        if (todo.Any(x => x.Machine) && !RequireAdmin()) return;
        string names = string.Join("\n", todo.Take(15).Select(x => $"  • {x.Name}")) + (todo.Count > 15 ? $"\n  … e mais {todo.Count - 15}" : "");
        var r = Dialogo.Show($"Fazer {todo.Count} programas abrirem minimizados quando o Windows iniciar?\n\n{names}\n\n" +
                                "Entradas do registro viram atalhos na pasta Inicializar (o valor original fica guardado). " +
                                "Dá para desfazer um a um no interruptor MINIMIZADO.",
                                "Inicialização", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "MINIMIZAR");
        if (r != MessageBoxResult.Yes) return;

        var failed = new List<string>();
        foreach (var item in todo)
        {
            try
            {
                var rec = StartupManager.EnableMinimized(item);
                _settings.StartupMinimized.RemoveAll(x => x.Lnk.Equals(rec.Lnk, StringComparison.OrdinalIgnoreCase));
                _settings.StartupMinimized.Add(rec);
            }
            catch (Exception ex) { failed.Add($"{item.Name} ({ex.Message})"); }
        }
        _settings.Save();
        StartupResult.Text = $"{todo.Count - failed.Count} programas vão abrir minimizados na próxima inicialização." +
                             (failed.Count > 0 ? $" Não foi possível: {string.Join("; ", failed)}" : "");
        ScanStartup();
    }

    private void StartupRemove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: StartupEntry item }) return;
        if (item.Machine && !RequireAdmin()) return;
        var r = Dialogo.Show($"Remover \"{item.Name}\" da inicialização do Windows?\n\n{item.Command}\n\n" +
                                "O programa continua instalado, só deixa de abrir sozinho. " +
                                "Dá para desfazer em \"Restaurar removidos\".\n\n" +
                                "Se só quiser testar, prefira desligar o interruptor.",
                                "Inicialização", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "REMOVER");
        if (r != MessageBoxResult.Yes) return;
        try
        {
            _settings.StartupRemoved.Add(StartupManager.Remove(item));
            _settings.Save();
            StartupResult.Text = $"{item.Name} removido da inicialização.";
        }
        catch (Exception ex) { StartupResult.Text = $"{item.Name}: não foi possível remover ({ex.Message})."; }
        ScanStartup();
    }

    private void BtnStartupRestore_Click(object sender, RoutedEventArgs e)
    {
        var removed = _settings.StartupRemoved;
        if (removed.Count == 0) return;
        if (removed.Any(b => b.Machine) && !RequireAdmin()) return;
        string names = string.Join("\n", removed.Take(12).Select(b => $"  • {b.Name}"))
                       + (removed.Count > 12 ? $"\n  … e mais {removed.Count - 12}" : "");
        var r = Dialogo.Show($"Devolver {removed.Count} programas à inicialização do Windows?\n\n{names}",
                                "Inicialização", MessageBoxButton.YesNo, MessageBoxImage.Question, sim: "DEVOLVER");
        if (r != MessageBoxResult.Yes) return;

        var failed = new List<string>();
        foreach (var b in removed.ToList())
        {
            try { StartupManager.Restore(b); removed.Remove(b); }
            catch (Exception ex) { failed.Add($"{b.Name} ({ex.Message})"); }
        }
        _settings.Save();
        StartupResult.Text = failed.Count == 0 ? "Programas restaurados." : $"Não restaurados: {string.Join("; ", failed)}";
        ScanStartup();
    }
}
