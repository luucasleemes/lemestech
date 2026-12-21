using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ResetExplode;

/// <summary>
/// Início junto com o Windows: registra a tarefa de logon (como administrador, sem console) e, quando aberto pelo
/// Windows com --startup, abre minimizado e minimiza na marra as janelas dos programas marcados como MINIMIZADO.
/// </summary>
public static class StartupBoot
{
    const string TaskName = "LemesTech";
    static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LemesTech", "inicializacao.log");
    static readonly object LogLock = new object();

    /// <summary>Aberto pela tarefa de logon (argumento --startup).</summary>
    public static bool IsStartupLaunch => Environment.GetCommandLineArgs().Skip(1)
        .Any(a => string.Equals(a, "--startup", StringComparison.OrdinalIgnoreCase));

    /// <summary>Mostra a janela principal. No logon ela abre minimizada, sem roubar o foco.</summary>
    public static void Show(System.Windows.Window window)
    {
        if (IsStartupLaunch)
        {
            try { File.WriteAllText(LogPath, ""); } catch { }
            Log("Iniciado pelo Windows (logon).");
            window.ShowActivated = false;
            window.WindowState = System.Windows.WindowState.Minimized;
            new Thread(Minimizer.Run) { IsBackground = true, Name = "LemesTech.Minimizer" }.Start();
        }

        // Garante a tarefa de logon toda vez que o programa abre (corrige caminho se o .exe mudou de lugar),
        // mas só depois que a pessoa respondeu nas Boas-Vindas se quer iniciar com o Windows.
        var s = AppSettings.Load();
        if (s.WelcomeDone) SyncLogonTask(s.StartWithWindows);

        window.Show();
    }

    internal static void Log(string msg)
    {
        try
        {
            lock (LogLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss ") + msg + Environment.NewLine);
            }
        }
        catch { }
    }

    /// <summary>Cria (ou corrige) a tarefa de logon quando <paramref name="enabled"/>, ou a remove. Roda em segundo plano.</summary>
    public static void SyncLogonTask(bool enabled)
        => ThreadPool.QueueUserWorkItem(_ => { if (enabled) EnsureLogonTask(); else RemoveLogonTask(); });

    static void RemoveLogonTask()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            // Build de desenvolvimento (pasta bin) nunca mexe na tarefa do .exe instalado.
            if (string.IsNullOrEmpty(exe) || exe.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase)) return;
            var psi = new ProcessStartInfo("schtasks.exe")
            {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (var a in new[] { "/Delete", "/TN", TaskName, "/F" }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            p.StandardError.ReadToEnd(); p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            Log("Iniciar com o Windows desligado: tarefa de logon removida.");
        }
        catch (Exception ex) { Log("Erro ao remover a tarefa de inicialização: " + ex.Message); }
    }

    static void EnsureLogonTask()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return;
            // Rodando do código (dotnet run / bin\Debug|Release): não troca a tarefa do .exe instalado.
            if (exe.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase)) return;
            string user = Environment.UserDomainName + "\\" + Environment.UserName;
            string xml =
$@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Author>LemesTech</Author><Description>Inicia o LemesTech com o Windows (minimizado) e minimiza os programas marcados como MINIMIZADO.</Description><URI>\{TaskName}</URI></RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{Esc(user)}</UserId></LogonTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>{Esc(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
<MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
<AllowHardTerminate>true</AllowHardTerminate>
<StartWhenAvailable>false</StartWhenAvailable>
<RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
<IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
<AllowStartOnDemand>true</AllowStartOnDemand>
<Enabled>true</Enabled>
<Hidden>false</Hidden>
<RunOnlyIfIdle>false</RunOnlyIfIdle>
<WakeToRun>false</WakeToRun>
<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
<Priority>4</Priority>
  </Settings>
  <Actions Context=""Author""><Exec><Command>{Esc(exe)}</Command><Arguments>--startup</Arguments><WorkingDirectory>{Esc(Path.GetDirectoryName(exe) ?? "")}</WorkingDirectory></Exec></Actions>
</Task>";
            string tmp = Path.Combine(Path.GetTempPath(), "LemesTech-task.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            var psi = new ProcessStartInfo("schtasks.exe")
            {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (var a in new[] { "/Create", "/TN", TaskName, "/XML", tmp, "/F" }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            string err = p.StandardError.ReadToEnd(); p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            try { File.Delete(tmp); } catch { }
            if (p.ExitCode != 0) Log("Não consegui registrar a tarefa de inicialização: " + err.Trim());
        }
        catch (Exception ex) { Log("Erro ao registrar a tarefa de inicialização: " + ex.Message); }
    }

    static string Esc(string s) => System.Security.SecurityElement.Escape(s) ?? "";
}

static class Minimizer
{
    const int WatchSeconds = 180;          // fica de olho por 3 minutos após o logon
    const int SecondChanceSeconds = 20;    // apps que se restauram sozinhos após carregar
    const int MaxPerWindow = 3;

    sealed class Target { public string Exe = ""; public string? Tree; public string Name = ""; }
    sealed class Seen { public int Count; public DateTime First; }

    public static void Run()
    {
        try
        {
            var targets = LoadTargets();
            if (targets.Count == 0) { StartupBoot.Log("Nenhum programa marcado como MINIMIZADO."); return; }
            foreach (var t in targets) StartupBoot.Log("Vigiando: " + t.Name + " (" + t.Exe + ")" + (t.Tree != null ? " + pasta" : ""));

            int me = Environment.ProcessId;
            var seen = new Dictionary<IntPtr, Seen>();
            var pathCache = new Dictionary<int, string?>();
            var end = DateTime.UtcNow.AddSeconds(WatchSeconds);

            while (DateTime.UtcNow < end)
            {
                foreach (var h in TopWindows())
                {
                    if (!IsCandidate(h)) continue;
                    GetWindowThreadProcessId(h, out uint pid);
                    if (pid == 0 || pid == me) continue;
                    if (!pathCache.TryGetValue((int)pid, out var path)) pathCache[(int)pid] = path = ProcessPath(pid);
                    if (path == null) continue;
                    var t = targets.FirstOrDefault(x => Matches(x, path));
                    if (t == null) continue;

                    if (!seen.TryGetValue(h, out var s)) seen[h] = s = new Seen { First = DateTime.UtcNow };
                    if (s.Count >= MaxPerWindow) continue;
                    if (s.Count > 0 && (DateTime.UtcNow - s.First).TotalSeconds > SecondChanceSeconds) continue; // usuário abriu de propósito
                    ShowWindowAsync(h, SW_MINIMIZE);
                    s.Count++;
                    StartupBoot.Log($"Minimizei: {t.Name} — \"{Title(h)}\"" + (s.Count > 1 ? $" (de novo, {s.Count}x)" : ""));
                }
                Thread.Sleep(400);
            }
            StartupBoot.Log("Fim da vigilância de inicialização.");
        }
        catch (Exception ex) { StartupBoot.Log("Erro no minimizador: " + ex); }
    }

    static List<Target> LoadTargets()
    {
        var list = new List<Target>();
        var folders = new[] {
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup) };
        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        object? shell = shellType != null ? Activator.CreateInstance(shellType) : null;
        if (shellType == null || shell == null) return list;
        try
        {
            foreach (var dir in folders)
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                foreach (var lnk in Directory.GetFiles(dir, "*.lnk"))
                {
                    try
                    {
                        object sc = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk })!;
                        int style = Convert.ToInt32(sc.GetType().InvokeMember("WindowStyle", System.Reflection.BindingFlags.GetProperty, null, sc, null));
                        string? target = Convert.ToString(sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null));
                        Marshal.FinalReleaseComObject(sc);
                        if (style != 7 || string.IsNullOrWhiteSpace(target)) continue; // 7 = minimizado
                        target = Path.GetFullPath(Environment.ExpandEnvironmentVariables(target));
                        if (!target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                        list.Add(new Target { Exe = target, Tree = TreeFor(target), Name = Path.GetFileNameWithoutExtension(lnk) });
                    }
                    catch { }
                }
            }
        }
        finally { try { Marshal.FinalReleaseComObject(shell); } catch { } }
        return list;
    }

    // Pasta do programa, para pegar janelas de processos filhos (Discord/Update.exe, Steam/steamwebhelper...).
    // Nunca usa pastas genéricas, para não minimizar o que não foi marcado.
    static string? TreeFor(string exe)
    {
        string? dir = Path.GetDirectoryName(exe);
        if (string.IsNullOrEmpty(dir)) return null;
        dir = dir.TrimEnd('\\') + "\\";
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        if (dir.StartsWith(win, StringComparison.OrdinalIgnoreCase)) return null;
        var generic = new[] {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Path.GetPathRoot(dir) };
        foreach (var g in generic)
            if (!string.IsNullOrEmpty(g) && string.Equals(dir, g.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return null;
        return dir;
    }

    static bool Matches(Target t, string path) =>
        string.Equals(path, t.Exe, StringComparison.OrdinalIgnoreCase) ||
        (t.Tree != null && path.StartsWith(t.Tree, StringComparison.OrdinalIgnoreCase));

    static bool IsCandidate(IntPtr h)
    {
        if (!IsWindowVisible(h) || IsIconic(h)) return false;
        if (GetWindow(h, GW_OWNER) != IntPtr.Zero) return false;
        long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
        if ((ex & WS_EX_TOOLWINDOW) != 0 && (ex & WS_EX_APPWINDOW) == 0) return false;
        if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return false;
        if (!GetWindowRect(h, out RECT r) || r.Right - r.Left < 120 || r.Bottom - r.Top < 80) return false;
        return true;
    }

    static List<IntPtr> TopWindows()
    {
        var l = new List<IntPtr>();
        EnumWindows((h, _) => { l.Add(h); return true; }, IntPtr.Zero);
        return l;
    }

    static string? ProcessPath(uint pid)
    {
        IntPtr hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hp == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024); int n = sb.Capacity;
            return QueryFullProcessImageName(hp, 0, sb, ref n) ? sb.ToString(0, n) : null;
        }
        finally { CloseHandle(hp); }
    }

    static string Title(IntPtr h) { var sb = new StringBuilder(256); GetWindowText(h, sb, sb.Capacity); return sb.ToString(); }

    const int SW_MINIMIZE = 6, GW_OWNER = 4, GWL_EXSTYLE = -20, DWMWA_CLOAKED = 14;
    const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
    const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr hp, int flags, StringBuilder sb, ref int size);
}
