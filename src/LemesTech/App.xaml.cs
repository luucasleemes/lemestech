using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace ResetExplode;

public partial class App : Application
{
    // Uma única instância: abrir o LemesTech de novo só traz a janela que já está aberta para a frente.
    private static Mutex? _single;
    // Build de desenvolvimento (pasta bin) usa outra trava: dá para testar com o LemesTech instalado aberto.
    private static string MutexName => (Environment.ProcessPath ?? "").Contains(@"\bin\", StringComparison.OrdinalIgnoreCase)
        ? @"Local\LemesTech.SingleInstance.Dev" : @"Local\LemesTech.SingleInstance";

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string title);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

    protected override void OnStartup(StartupEventArgs e)
    {
        bool first = false;
        // Logo depois de uma atualização a versão antiga ainda está fechando: espera ela soltar a trava (até 20 s).
        var wait = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            try { _single = new Mutex(true, MutexName, out first); }
            catch (UnauthorizedAccessException) { first = false; } // criado por outra instância com outro nível de permissão
            if (first || !Updater.JustUpdated) break;
            _single?.Dispose();
            _single = null;
            Thread.Sleep(300);
        } while (wait.Elapsed.TotalSeconds < 20);

        if (!first)
        {
            // Aberto pelo Windows no logon com outra instância já rodando: não traz nada para a frente.
            if (StartupBoot.IsStartupLaunch) { Shutdown(); return; }
            IntPtr h = FindWindow(null, "LemesTech");
            if (h != IntPtr.Zero)
            {
                if (IsIconic(h)) ShowWindow(h, 9); // SW_RESTORE
                SetForegroundWindow(h);
            }
            Shutdown();
            return;
        }
        base.OnStartup(e);
        StartupBoot.Show(new MainWindow()); // no logon (--startup) abre minimizado e minimiza os programas marcados
    }
}
