using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ResetExplode;

/// <summary>Programa (agrupado pelo executável) que está pesando agora: memória e processador.</summary>
public sealed record HeavyProcess(string Name, string Title, int Count, long MemoryBytes, double CpuPercent, bool CanClose, bool HasWindow)
{
    public string MemoryText => MemoryBytes >= 1073741824 ? $"{MemoryBytes / 1073741824.0:0.0} GB" : $"{MemoryBytes / 1048576.0:N0} MB";
    public string CpuText => CpuPercent >= 0.1 ? $"{CpuPercent:0.0}%" : "0%";
    public string Detail => (Count > 1 ? $"{Count} processos" : "1 processo") + (HasWindow ? " · aberto" : " · segundo plano");
    /// <summary>0..1, relativo ao maior da lista (para a barra).</summary>
    public double Fraction { get; init; }
    public string ValueText { get; init; } = "";
}

/// <summary>Recomendação da tela Início: o que fazer agora, com um botão de ação.</summary>
public sealed record HomeTip(string Icon, string Title, string Detail, string ActionLabel, string Action, int Weight);

/// <summary>
/// Fotografia do PC para a tela Início: memória, processador, disco, tempo ligado e os programas que mais pesam.
/// O uso de processador por programa é a diferença de tempo de CPU entre duas leituras.
/// </summary>
public sealed class HomeAnalyzer
{
    private Dictionary<int, TimeSpan> _lastCpu = new();
    private DateTime _lastAt = DateTime.MinValue;
    private readonly Dictionary<string, string> _titles = new(StringComparer.OrdinalIgnoreCase);
    private long _lastIdle, _lastKernel, _lastUser;

    public sealed record Snapshot(
        long RamTotal, long RamAvail, long CommitTotal, long CommitLimit,
        double CpuPercent, TimeSpan Uptime, long DiskFree, long DiskTotal, string Drive,
        int ProcessCount, List<HeavyProcess> Processes)
    {
        public double RamUsed => RamTotal == 0 ? 0 : (RamTotal - RamAvail) / (double)RamTotal;
        public double DiskUsed => DiskTotal == 0 ? 0 : (DiskTotal - DiskFree) / (double)DiskTotal;
        public double CommitUsed => CommitLimit == 0 ? 0 : CommitTotal / (double)CommitLimit;
    }

    /// <summary>Lê tudo (rode fora da thread da janela: percorre todos os processos).</summary>
    public Snapshot Take()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref mem);
        var (free, total, drive) = DiskCleaner.SystemDrive();

        var now = DateTime.UtcNow;
        double elapsedMs = _lastAt == DateTime.MinValue ? 0 : (now - _lastAt).TotalMilliseconds;
        var cpuNow = new Dictionary<int, TimeSpan>();
        var groups = new Dictionary<string, (int Count, long Mem, double CpuMs, bool Window, Process First)>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        int self = Environment.ProcessId;

        foreach (var p in Process.GetProcesses())
        {
            count++;
            try
            {
                if (p.Id <= 4 || p.Id == self) continue;
                string name = p.ProcessName;
                long ws = 0;
                try { ws = p.WorkingSet64; } catch { }
                double cpuMs = 0;
                try
                {
                    var t = p.TotalProcessorTime;
                    cpuNow[p.Id] = t;
                    if (elapsedMs > 0 && _lastCpu.TryGetValue(p.Id, out var before)) cpuMs = Math.Max(0, (t - before).TotalMilliseconds);
                }
                catch { }
                bool win = false;
                try { win = p.MainWindowHandle != IntPtr.Zero; } catch { }
                if (groups.TryGetValue(name, out var g)) groups[name] = (g.Count + 1, g.Mem + ws, g.CpuMs + cpuMs, g.Window || win, g.First);
                else groups[name] = (1, ws, cpuMs, win, p);
            }
            catch { }
        }

        int cores = Environment.ProcessorCount;
        var list = new List<HeavyProcess>();
        foreach (var (name, g) in groups)
        {
            if (!_titles.TryGetValue(name, out var title))
            {
                title = name;
                try { if (g.First.MainModule?.FileVersionInfo.FileDescription is { Length: > 0 } d) title = d; } catch { }
                _titles[name] = title;
            }
            double cpu = elapsedMs > 0 ? g.CpuMs / (elapsedMs * cores) * 100 : 0;
            list.Add(new HeavyProcess(name, title, g.Count, g.Mem, Math.Min(100, cpu), !Optimizer.IsProtected(name), g.Window));
        }

        _lastCpu = cpuNow;
        _lastAt = now;

        return new Snapshot((long)mem.ullTotalPhys, (long)mem.ullAvailPhys,
            (long)(mem.ullTotalPageFile - mem.ullAvailPageFile), (long)mem.ullTotalPageFile,
            SystemCpu(), TimeSpan.FromMilliseconds(Environment.TickCount64), free, total, drive, count, list);
    }

    /// <summary>Uso total do processador desde a última leitura (GetSystemTimes; não precisa do driver de sensores).</summary>
    private double SystemCpu()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return 0;
        long di = idle - _lastIdle, dk = kernel - _lastKernel, du = user - _lastUser;
        bool first = _lastKernel == 0;
        _lastIdle = idle; _lastKernel = kernel; _lastUser = user;
        long totalT = dk + du;
        if (first || totalT <= 0) return 0;
        return Math.Clamp((totalT - di) * 100.0 / totalT, 0, 100);
    }

    /// <summary>Nota de 0 a 100 (100 = leve) e as recomendações, da mais importante para a menos.</summary>
    public static (int Score, List<HomeTip> Tips) Evaluate(Snapshot s, int startupOn, long junkBytes, bool updateAvailable, string? updateVersion)
    {
        int score = 100;
        var tips = new List<HomeTip>();

        double ram = s.RamUsed;
        if (ram >= 0.90) { score -= 30; tips.Add(new("", "Memória quase cheia", $"{ram:P0} da RAM em uso. O PC começa a usar o disco no lugar da memória e fica lento.", "LIMPAR MEMÓRIA", "ram", 100)); }
        else if (ram >= 0.80) { score -= 18; tips.Add(new("", "Memória alta", $"{ram:P0} da RAM em uso. Limpar a memória e fechar o que não usa ajuda.", "LIMPAR MEMÓRIA", "ram", 80)); }
        else if (ram >= 0.70) score -= 6;

        if (s.CpuPercent >= 85) { score -= 15; tips.Add(new("", "Processador no limite", $"{s.CpuPercent:0}% em uso. Veja na lista ao lado qual programa está puxando.", "VER PROCESSADOR", "cpu", 75)); }
        else if (s.CpuPercent >= 60) score -= 6;

        double freePct = s.DiskTotal == 0 ? 1 : s.DiskFree / (double)s.DiskTotal;
        if (freePct < 0.08 || s.DiskFree < 10L * 1073741824) { score -= 20; tips.Add(new("", $"Disco {s.Drive} quase cheio", $"Só {DiskCleaner.FormatSize(s.DiskFree)} livres. Com pouco espaço o Windows trava e não atualiza.", "LIMPAR DISCO", "disk", 90)); }
        else if (freePct < 0.15) { score -= 8; tips.Add(new("", $"Disco {s.Drive} ficando cheio", $"{DiskCleaner.FormatSize(s.DiskFree)} livres ({freePct:P0}).", "LIMPAR DISCO", "disk", 50)); }

        if (junkBytes >= 1073741824L) tips.Add(new("", "Arquivos descartáveis", $"{DiskCleaner.FormatSize(junkBytes)} em temporários e caches podem ser apagados com segurança.", "LIMPAR DISCO", "disk", 45));

        if (s.Uptime.TotalDays >= 7) { score -= 12; tips.Add(new("", "PC ligado há muitos dias", $"Ligado há {Fmt(s.Uptime)}. Reiniciar limpa a memória de verdade e termina atualizações pendentes.", "REINICIAR", "reboot", 70)); }
        else if (s.Uptime.TotalDays >= 3) { score -= 5; tips.Add(new("", "Hora de reiniciar", $"Ligado há {Fmt(s.Uptime)}. Um reinício por semana deixa o Windows mais leve.", "REINICIAR", "reboot", 40)); }

        if (startupOn >= 12) { score -= 10; tips.Add(new("", "Muitos programas abrem com o Windows", $"{startupOn} programas abrem junto com o PC e deixam a inicialização lenta.", "REVISAR", "startup", 60)); }
        else if (startupOn >= 7) { score -= 4; tips.Add(new("", "Inicialização carregada", $"{startupOn} programas abrem com o Windows. Desative os que não usa todo dia.", "REVISAR", "startup", 35)); }

        if (s.CommitUsed >= 0.90) { score -= 8; tips.Add(new("", "Memória virtual no limite", $"{s.CommitUsed:P0} da memória virtual em uso: risco de programas fecharem sozinhos.", "LIMPAR MEMÓRIA", "ram", 85)); }

        if (updateAvailable) tips.Add(new("", "Nova versão do LemesTech", $"A versão {updateVersion} está disponível.", "ATUALIZAR", "update", 95));

        return (Math.Clamp(score, 0, 100), tips.OrderByDescending(t => t.Weight).ToList());
    }

    public static string Fmt(TimeSpan t) => t.TotalDays >= 1 ? $"{(int)t.TotalDays}d {t.Hours}h" : t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes}min" : $"{t.Minutes} min";

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}
