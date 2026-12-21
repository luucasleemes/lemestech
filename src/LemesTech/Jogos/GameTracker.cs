using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ResetExplode;

/// <summary>Sessão de jogo gravada (fica em settings.json; as 40 mais recentes).</summary>
public sealed class GameSession
{
    public string Game { get; set; } = "";
    public string Process { get; set; } = "";
    public DateTime Start { get; set; }
    public double Minutes { get; set; }
    public double AvgFps { get; set; }
    public double Low1 { get; set; }
    public double Low01 { get; set; }
    public int Stutters { get; set; }
    public double CpuTempMax { get; set; }
    public double GpuTempMax { get; set; }
    public double CpuLoadAvg { get; set; }
    public double GpuLoadAvg { get; set; }
    public string Limit { get; set; } = "";
    /// <summary>FPS médio a cada 5 s (para o gráfico da sessão).</summary>
    public List<float> Timeline { get; set; } = new();
    public List<float> CpuTemps { get; set; } = new();
    public List<float> GpuTemps { get; set; } = new();
}

/// <summary>
/// Detecta o jogo na tela e grava a sessão sozinho: FPS, 1% low, 0,1% low, engasgos, temperaturas e o que limitou o FPS.
/// Considera jogo o programa em primeiro plano que entrega frames (DirectX) e está em tela cheia ou dentro da pasta de um
/// jogo instalado. Navegadores, Discord e afins ficam de fora.
/// </summary>
public sealed class GameTracker
{
    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "dwm", "chrome", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi", "Discord", "Spotify",
        "steamwebhelper", "steam", "EpicGamesLauncher", "EADesktop", "Battle.net", "GalaxyClient", "upc", "obs64", "obs32",
        "LemesTech", "Code", "devenv", "Orca", "Claude", "Teams", "ms-teams", "Zoom", "WhatsApp", "Telegram", "vlc", "mpc-hc64",
        "Photoshop", "Illustrator", "AfterFX", "Premiere Pro", "Resolve", "blender", "msedgewebview2", "ApplicationFrameHost",
        "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost", "NVIDIA App", "nvcontainer", "RadeonSoftware",
    };

    public sealed class Live
    {
        public int Pid;
        public string Game = "", Process = "";
        public DateTime Start;
        public DateTime LastFrame;
        public long Frames;
        public double FrameMsSum;
        public readonly int[] Hist = new int[1001];   // 0,25 ms por faixa até 250 ms; a última é "acima"
        public int Stutters;
        public double Ema;
        public readonly List<float> FpsSec = new();      // FPS por segundo (últimos 10 min, para o gráfico ao vivo)
        public readonly List<float> CpuTSec = new(), GpuTSec = new();
        public readonly List<float> Timeline = new(), CpuTemps = new(), GpuTemps = new();
        public double Acc5Fps; public int Acc5N; public double Acc5Cpu, Acc5Gpu; public int Acc5CpuN, Acc5GpuN;
        public double CpuTMax, GpuTMax, CpuLSum, GpuLSum; public int CpuLN, GpuLN;
        public readonly Dictionary<string, int> LimitVotes = new();
        public FrameStats? Last;
        public string LimitNow = "";
        public double Minutes => (DateTime.Now - Start).TotalMinutes;
    }

    public Live? Current { get; private set; }
    public event Action<GameSession>? SessionEnded;

    private int _candPid, _candCount;
    private Func<string, string?>? _libraryName;
    public void SetLibrary(Func<string, string?> nameByExePath) => _libraryName = nameByExePath;

    /// <summary>Uma vez por segundo, na thread da janela.</summary>
    public void Tick(FrameMonitor fm, float? cpuT, float? gpuT, float? cpuL, float? gpuL)
    {
        if (!fm.Running) return;
        var cur = Current;
        if (cur != null)
        {
            bool alive = IsAlive(cur.Pid);
            var st = fm.GetStats(cur.Pid);
            var ft = fm.DrainFrameTimes(cur.Pid);
            fm.DropPendingExcept(cur.Pid);
            if (st != null && ft.Count > 0)
            {
                cur.LastFrame = DateTime.Now;
                cur.Last = st;
                foreach (var d in ft) AddFrame(cur, d);
                Sample(cur, st.Fps, cpuT, gpuT, cpuL, gpuL);
            }
            else cur.Last = null;
            if (!alive || (DateTime.Now - cur.LastFrame).TotalSeconds > 90) End();
            return;
        }

        // Sem sessão: procura um jogo na tela (precisa entregar frames por 8 s seguidos).
        var fg = fm.GetForegroundStats();
        fm.DropPendingExcept(fg?.ProcessId ?? -1);
        if (fg == null || fg.Fps < 5 || !LooksLikeGame(fg.ProcessId, out var name)) { _candPid = 0; _candCount = 0; return; }
        if (fg.ProcessId != _candPid) { _candPid = fg.ProcessId; _candCount = 0; }
        if (++_candCount < 8) return;

        fm.DrainFrameTimes(fg.ProcessId); // começa limpo
        Current = new Live { Pid = fg.ProcessId, Game = name, Process = fg.ProcessName, Start = DateTime.Now, LastFrame = DateTime.Now };
        _candPid = 0; _candCount = 0;
    }

    private static void AddFrame(Live s, double ms)
    {
        if (ms <= 0 || ms > 5000) return;
        s.Frames++;
        s.FrameMsSum += ms;
        int bin = (int)Math.Min(1000, ms / 0.25);
        s.Hist[bin]++;
        s.Ema = s.Ema == 0 ? ms : s.Ema * 0.95 + ms * 0.05;
        if (ms > 25 && ms > s.Ema * 2.5 && s.Frames > 30) s.Stutters++;
    }

    private void Sample(Live s, double fps, float? cpuT, float? gpuT, float? cpuL, float? gpuL)
    {
        Push(s.FpsSec, (float)fps, 600);
        Push(s.CpuTSec, cpuT ?? float.NaN, 600);
        Push(s.GpuTSec, gpuT ?? float.NaN, 600);
        if (cpuT is float ct) { s.CpuTMax = Math.Max(s.CpuTMax, ct); s.Acc5Cpu += ct; s.Acc5CpuN++; }
        if (gpuT is float gt) { s.GpuTMax = Math.Max(s.GpuTMax, gt); s.Acc5Gpu += gt; s.Acc5GpuN++; }
        if (cpuL is float cl) { s.CpuLSum += cl; s.CpuLN++; }
        if (gpuL is float gl) { s.GpuLSum += gl; s.GpuLN++; }
        s.Acc5Fps += fps; s.Acc5N++;
        if (s.Acc5N >= 5)
        {
            s.Timeline.Add((float)(s.Acc5Fps / s.Acc5N));
            s.CpuTemps.Add(s.Acc5CpuN > 0 ? (float)(s.Acc5Cpu / s.Acc5CpuN) : float.NaN);
            s.GpuTemps.Add(s.Acc5GpuN > 0 ? (float)(s.Acc5Gpu / s.Acc5GpuN) : float.NaN);
            s.Acc5Fps = 0; s.Acc5N = 0; s.Acc5Cpu = 0; s.Acc5CpuN = 0; s.Acc5Gpu = 0; s.Acc5GpuN = 0;
        }
        s.LimitNow = Classify(fps, cpuT, gpuT, gpuL);
        if (s.LimitNow.Length > 0) s.LimitVotes[s.LimitNow] = s.LimitVotes.GetValueOrDefault(s.LimitNow) + 1;
    }

    /// <summary>O que está segurando o FPS agora.</summary>
    public static string Classify(double fps, float? cpuT, float? gpuT, float? gpuL)
    {
        if (cpuT >= 95 || gpuT >= 88) return "Temperatura";
        int hz = RefreshRate();
        if (hz > 0 && Math.Abs(fps - hz) <= Math.Max(2, hz * 0.03) && gpuL is < 90) return "Limite de FPS";
        foreach (int cap in new[] { 30, 60, 120, 144, 165, 240 })
            if (Math.Abs(fps - cap) <= 1.5 && gpuL is < 85) return "Limite de FPS";
        if (gpuL is float g)
        {
            if (g >= 93) return "Placa de vídeo";
            if (g < 80) return "Processador";
        }
        return "";
    }

    public void End()
    {
        var s = Current;
        Current = null;
        if (s == null || s.Frames < 300 || s.Minutes < 1) return;
        var session = new GameSession
        {
            Game = s.Game, Process = s.Process, Start = s.Start, Minutes = Math.Round(s.Minutes, 1),
            AvgFps = s.FrameMsSum > 0 ? s.Frames * 1000 / s.FrameMsSum : 0,
            Low1 = LowFps(s, 0.99), Low01 = LowFps(s, 0.999), Stutters = s.Stutters,
            CpuTempMax = s.CpuTMax, GpuTempMax = s.GpuTMax,
            CpuLoadAvg = s.CpuLN > 0 ? s.CpuLSum / s.CpuLN : 0, GpuLoadAvg = s.GpuLN > 0 ? s.GpuLSum / s.GpuLN : 0,
            Limit = s.LimitVotes.Count == 0 ? "" : s.LimitVotes.MaxBy(kv => kv.Value).Key,
            Timeline = Downsample(s.Timeline, 360), CpuTemps = Downsample(s.CpuTemps, 360), GpuTemps = Downsample(s.GpuTemps, 360),
        };
        SessionEnded?.Invoke(session);
    }

    /// <summary>FPS equivalente ao percentil do frametime (0,99 → 1% low).</summary>
    public static double LowFps(Live s, double pct)
    {
        if (s.Frames == 0) return 0;
        long target = (long)Math.Ceiling(s.Frames * pct), acc = 0;
        for (int i = 0; i < s.Hist.Length; i++)
        {
            acc += s.Hist[i];
            if (acc >= target) return 1000 / ((i + 0.5) * 0.25);
        }
        return 0;
    }

    public static double AvgFps(Live s) => s.FrameMsSum > 0 ? s.Frames * 1000 / s.FrameMsSum : 0;

    private static List<float> Downsample(List<float> src, int max)
    {
        if (src.Count <= max) return src.ToList();
        var r = new List<float>(max);
        double step = src.Count / (double)max;
        for (int i = 0; i < max; i++)
        {
            int a = (int)(i * step), b = Math.Max(a + 1, (int)((i + 1) * step));
            var seg = src.Skip(a).Take(b - a).Where(v => !float.IsNaN(v)).ToList();
            r.Add(seg.Count > 0 ? seg.Average() : float.NaN);
        }
        return r;
    }

    private static void Push(List<float> l, float v, int max) { l.Add(v); if (l.Count > max) l.RemoveAt(0); }

    private static bool IsAlive(int pid)
    {
        try { return !System.Diagnostics.Process.GetProcessById(pid).HasExited; } catch { return false; }
    }

    private bool LooksLikeGame(int pid, out string name)
    {
        name = "";
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById(pid);
            if (NotGames.Contains(p.ProcessName)) return false;
            string? path = null;
            try { path = p.MainModule?.FileName; } catch { }
            string? lib = path != null ? _libraryName?.Invoke(path) : null;
            if (lib != null) { name = lib; return true; }
            if (!IsFullscreen(p.MainWindowHandle)) return false;
            if (path != null && (path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase))) return false;
            string desc = "";
            try { desc = p.MainModule?.FileVersionInfo.ProductName ?? ""; } catch { }
            name = desc.Trim().Length > 1 ? desc.Trim() : !string.IsNullOrWhiteSpace(p.MainWindowTitle) ? p.MainWindowTitle : p.ProcessName;
            return true;
        }
        catch { return false; }
    }

    // ---------------- Win32 ----------------

    private static bool IsFullscreen(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var r)) return false;
        var mon = MonitorFromWindow(hwnd, 2);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(mon, ref mi)) return false;
        return r.L <= mi.rcMonitor.L && r.T <= mi.rcMonitor.T && r.R >= mi.rcMonitor.R && r.B >= mi.rcMonitor.B;
    }

    private static int _hz = -1;
    private static DateTime _hzAt;
    /// <summary>Taxa de atualização do monitor principal (Hz).</summary>
    public static int RefreshRate()
    {
        if (_hz >= 0 && (DateTime.Now - _hzAt).TotalMinutes < 1) return _hz;
        var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf<DEVMODE>() };
        _hz = EnumDisplaySettings(null, -1, ref dm) ? dm.dmDisplayFrequency : 0;
        _hzAt = DateTime.Now;
        return _hz;
    }

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettings(string? dev, int mode, ref DEVMODE dm);
}
