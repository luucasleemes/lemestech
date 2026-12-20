using System.Diagnostics;
using System.IO;

namespace ResetExplode;

/// <summary>
/// Ações rápidas da tela Início. Tudo roda escondido (sem janela de console) e devolve um texto curto do resultado.
/// </summary>
public static class QuickActions
{
    /// <summary>Roda um programa sem janela e espera terminar. Devolve o código de saída e a última linha útil da saída.</summary>
    public static (int Code, string LastLine) RunHidden(string file, string args, TimeSpan timeout, Action<string>? onLine = null)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var p = new Process { StartInfo = psi };
        string last = "";
        void Handle(string? line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            string clean = new string(line.Where(c => c >= ' ' && c != '\0').ToArray()).Trim();
            if (clean.Length < 3) return;
            last = clean;
            onLine?.Invoke(clean);
        }
        p.OutputDataReceived += (_, e) => Handle(e.Data);
        p.ErrorDataReceived += (_, e) => Handle(e.Data);
        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        if (!p.WaitForExit((int)timeout.TotalMilliseconds))
        {
            try { p.Kill(true); } catch { }
            return (-1, "demorou demais e foi interrompido");
        }
        p.WaitForExit();
        return (p.ExitCode, last);
    }

    private static string Sys(string exe) => Path.Combine(Environment.SystemDirectory, exe);

    public static string FlushDns()
    {
        var (code, _) = RunHidden(Sys("ipconfig.exe"), "/flushdns", TimeSpan.FromSeconds(30));
        return code == 0 ? "Cache de DNS limpo. Sites que não abriam podem voltar a funcionar." : $"Não foi possível limpar o DNS (código {code}).";
    }

    /// <summary>Reinicia o Explorer (barra de tarefas e pastas). O Windows o reabre sozinho; se não reabrir, abrimos.</summary>
    public static string RestartExplorer()
    {
        foreach (var p in Process.GetProcessesByName("explorer")) try { p.Kill(); } catch { }
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 6)
        {
            Thread.Sleep(500);
            if (Process.GetProcessesByName("explorer").Length > 0) return "Barra de tarefas e Explorer reiniciados.";
        }
        try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = true }); } catch { }
        return "Explorer reiniciado.";
    }

    /// <summary>DISM (repara a imagem do Windows) e depois SFC (repara arquivos do sistema). Pode levar 10 a 30 minutos.</summary>
    public static string RepairWindows(Action<string> progress)
    {
        progress("Reparando a imagem do Windows (DISM)… pode levar vários minutos.");
        var (dism, _) = RunHidden(Sys("dism.exe"), "/Online /Cleanup-Image /RestoreHealth", TimeSpan.FromMinutes(60),
            l => { if (l.Contains('%')) progress($"DISM: {l}"); });
        progress("Verificando os arquivos do sistema (SFC)…");
        var (sfc, _) = RunHidden(Sys("sfc.exe"), "/scannow", TimeSpan.FromMinutes(60));
        string d = dism == 0 ? "imagem do Windows OK" : $"DISM terminou com código {dism}";
        string s = sfc switch
        {
            0 => "arquivos do sistema OK",
            1 => "arquivos corrompidos encontrados e reparados (reinicie o PC)",
            2 => "foram encontrados problemas que o SFC não conseguiu reparar",
            _ => $"SFC terminou com código {sfc}"
        };
        return $"Reparo concluído: {d}; {s}. Detalhes em C:\\Windows\\Logs\\CBS\\CBS.log.";
    }

    /// <summary>Atualiza todos os programas instalados pelo winget, em silêncio.</summary>
    public static string UpdateAllApps(Action<string> progress)
    {
        string winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
        if (!File.Exists(winget)) return "O winget (Instalador de Aplicativo) não está instalado. Atualize-o pela Microsoft Store.";
        progress("Procurando atualizações dos programas (winget)…");
        int done = 0;
        var (code, last) = RunHidden(winget,
            "upgrade --all --silent --accept-package-agreements --accept-source-agreements --disable-interactivity",
            TimeSpan.FromMinutes(60),
            l =>
            {
                if (l.StartsWith("Instalado com êxito", StringComparison.OrdinalIgnoreCase) || l.StartsWith("Successfully installed", StringComparison.OrdinalIgnoreCase)) done++;
                if (l.Length < 120 && !l.Contains('█') && !l.Contains('▒')) progress($"winget: {l}");
            });
        if (done > 0) return $"{done} programa(s) atualizado(s).";
        return code == 0 ? "Programas verificados: nada para atualizar (ou já estavam em dia)." : $"winget terminou: {last}";
    }

    public static string Reboot()
    {
        RunHidden(Sys("shutdown.exe"), "/r /t 60 /c \"LemesTech: o PC vai reiniciar em 1 minuto. Salve o que estiver aberto.\"", TimeSpan.FromSeconds(15));
        return "O PC vai reiniciar em 1 minuto. Para cancelar: botão CANCELAR REINÍCIO.";
    }

    public static string CancelReboot()
    {
        var (code, _) = RunHidden(Sys("shutdown.exe"), "/a", TimeSpan.FromSeconds(15));
        return code == 0 ? "Reinício cancelado." : "Não havia reinício agendado.";
    }
}
