using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>
/// Ajuste do Windows (PC lento/escritório e jogos): lê o estado atual, aplica e guarda o valor original (em AppSettings.TweakBackup)
/// na primeira vez que é alterado, para "Restaurar originais" desfazer tudo.
/// Só ajustes documentados e reversíveis; nada que reduza a segurança (Defender, VBS/HVCI, UAC, Windows Update).
/// </summary>
public sealed class Tweak : INotifyPropertyChanged
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Effect { get; init; } = "";
    public bool NeedsRestart { get; init; }
    /// <summary>Seção em que aparece na tela: "PC LENTO E ESCRITÓRIO" ou "JOGOS".</summary>
    public string Group { get; init; } = GroupOffice;
    public const string GroupOffice = "PC LENTO E ESCRITÓRIO";
    public const string GroupGames = "JOGOS";
    internal Func<bool?> Read { get; init; } = () => null;
    internal Action<bool, AppSettings> Write { get; init; } = (_, _) => { };
    internal Action<AppSettings> Restore { get; init; } = _ => { };

    private bool _isOn;
    public bool IsOn { get => _isOn; set { _isOn = value; Changed(nameof(IsOn)); } }
    private string _status = "";
    public string Status { get => _status; set { _status = value; Changed(nameof(Status)); } }
    public string Badge => NeedsRestart ? "REQUER REINICIAR" : "";

    public void Refresh() => IsOn = Read() ?? false;

    private void Changed(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
    public event PropertyChangedEventHandler? PropertyChanged;
}

public static class WindowsTweaks
{
    private const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    public static List<Tweak> All() => new()
    {
        new Tweak
        {
            Id = "power", Title = "Plano de energia: Alto desempenho",
            Description = "Mantém a CPU pronta para subir o clock na hora, sem economia agressiva de energia.",
            Effect = "Em PC de mesa não há desvantagem. Em notebook gasta mais bateria e esquenta mais: use ligado na tomada.",
            Read = () => ActiveScheme()?.Equals(HighPerformance, StringComparison.OrdinalIgnoreCase),
            Write = (on, s) =>
            {
                if (!s.TweakBackup.ContainsKey("power")) s.TweakBackup["power"] = ActiveScheme();
                if (on)
                {
                    // Alguns PCs vêm sem o plano listado: duplicar o modelo padrão o recria com o mesmo GUID.
                    if (!PowerCfg("/list").Contains(HighPerformance, StringComparison.OrdinalIgnoreCase))
                        PowerCfg($"-duplicatescheme {HighPerformance} {HighPerformance}");
                    PowerCfg($"/setactive {HighPerformance}");
                }
                else if (s.TweakBackup["power"] is string prev && !prev.Equals(HighPerformance, StringComparison.OrdinalIgnoreCase))
                    PowerCfg($"/setactive {prev}");
                else PowerCfg("/setactive 381b4222-f694-41f0-9685-ff5bb260df2e"); // Equilibrado
            },
            Restore = s => { if (s.TweakBackup.GetValueOrDefault("power") is string prev) PowerCfg($"/setactive {prev}"); },
        },
        // ---- PC lento / escritório ----
        new Tweak
        {
            Id = "fx", Title = "Efeitos visuais leves (sem animações)",
            Description = "Desliga animações de janelas e menus, fade, sombras do cursor e rolagem suave. Equivale a \"Ajustar para obter melhor desempenho\".",
            Effect = "Janelas e menus abrem na hora; alivia CPU e placa de vídeo em PCs fracos. Sem nenhum risco.",
            Read = () => FxStates().All(v => v == 0),
            Write = (on, s) =>
            {
                if (!s.TweakBackup.ContainsKey("fx")) s.TweakBackup["fx"] = string.Join(",", FxStates());
                if (on) ApplyFx(Enumerable.Repeat(0, FxItems.Length + 1).ToArray());
                else ApplyFx(ParseFx(s.TweakBackup["fx"]) ?? Enumerable.Repeat(1, FxItems.Length + 1).ToArray());
            },
            Restore = s => { if (ParseFx(s.TweakBackup.GetValueOrDefault("fx")) is { } v) ApplyFx(v); },
        },
        RegTweak("transp", "Desativar transparência",
            "Tira o efeito de vidro/transparência da barra de tarefas, do menu Iniciar e das janelas.",
            "Poupa a placa de vídeo e a bateria; melhora a fluidez em PCs com vídeo integrado fraco.",
            Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", on: 0, off: 1, absentMeansOn: false),
        RegTweak("bgapps", "Bloquear apps em segundo plano",
            "Impede que apps da Microsoft Store (Fotos, Clima, Notícias, Email...) fiquem rodando sem você abrir.",
            "Libera memória e processador, e economiza bateria. Funciona melhor no Windows 10.",
            Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", on: 1, off: 0, absentMeansOn: false),
        new Tweak
        {
            Id = "tips", Title = "Desligar dicas, sugestões e anúncios do Windows",
            Description = "Para de baixar e mostrar sugestões de apps, dicas e conteúdo promovido no Iniciar, na tela de bloqueio e nas notificações.",
            Effect = "Menos atividade de rede e processos em segundo plano; Iniciar mais limpo.",
            Read = () => TipNames.All(n => (ReadDword(Registry.CurrentUser, CdmPath, n) ?? 1) == 0),
            Write = (on, s) =>
            {
                foreach (var n in TipNames) SetDword(s, $"tips.{n}", Registry.CurrentUser, CdmPath, n, on ? 0 : 1);
            },
            Restore = s => { foreach (var n in TipNames) RestoreDword(s, $"tips.{n}", Registry.CurrentUser, CdmPath, n); },
        },
        new Tweak
        {
            Id = "hiber", Title = "Desligar hibernação (libera espaço em disco)",
            Description = "Apaga o arquivo hiberfil.sys, que ocupa cerca de 40% do tamanho da RAM no disco C: (ex.: 3 a 6 GB num PC de 8 a 16 GB de RAM).",
            Effect = "Bom para SSD pequeno ou disco cheio. Também desliga a Inicialização Rápida: o boot pode demorar um pouco mais em HDD.",
            Read = () => ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled") == 0,
            Write = (on, s) =>
            {
                if (!s.TweakBackup.ContainsKey("hiber"))
                    s.TweakBackup["hiber"] = (ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled") ?? 1).ToString();
                PowerCfg(on ? "/hibernate off" : "/hibernate on");
            },
            Restore = s => { if (s.TweakBackup.GetValueOrDefault("hiber") is string prev) PowerCfg(prev == "0" ? "/hibernate off" : "/hibernate on"); },
        },
        RegTweak("gamemode", "Modo de Jogo",
            "Dá prioridade ao jogo e evita que o Windows Update instale ou reinicie durante a partida.",
            "Recomendado ligado (é o padrão do Windows 11).",
            Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", on: 1, off: 0, absentMeansOn: true, group: Tweak.GroupGames),
        new Tweak
        {
            Id = "gamedvr", Title = "Desativar gravação em segundo plano (Game DVR)",
            Description = "Desliga a captura contínua do Xbox Game Bar, que grava os últimos minutos de jogo o tempo todo.",
            Effect = "Recupera alguns FPS e reduz uso de GPU/disco. Você perde o \"gravar o que aconteceu\" do Game Bar.",
            Read = () => (ReadDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled") ?? 1) == 0 &&
                         (ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled") ?? 1) == 0,
            Write = (on, s) =>
            {
                SetDword(s, "gamedvr.a", Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", on ? 0 : 1);
                SetDword(s, "gamedvr.b", Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", on ? 0 : 1);
            },
            Restore = s =>
            {
                RestoreDword(s, "gamedvr.a", Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled");
                RestoreDword(s, "gamedvr.b", Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled");
            },
        },
        RegTweak("hags", "Agendamento de GPU acelerado por hardware",
            "A própria placa de vídeo gerencia sua fila de trabalho, em vez da CPU.",
            "Necessário para o Frame Generation do DLSS 3/4. Pode reduzir latência. Requer GPU e driver compatíveis.",
            Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", on: 2, off: 1,
            absentMeansOn: false, needsRestart: true, group: Tweak.GroupGames),
        new Tweak
        {
            Group = Tweak.GroupGames, Id = "windowed", Title = "Otimizações para jogos em janela",
            Description = "Faz jogos DirectX 10/11 em janela ou \"sem bordas\" usarem o modelo de apresentação moderno (flip).",
            Effect = "Menor latência e suporte a VRR/G-Sync em janela. Recurso do Windows 11.",
            Read = () => DxSettings().GetValueOrDefault("SwapEffectUpgradeEnable") == "1",
            Write = (on, s) =>
            {
                if (!s.TweakBackup.ContainsKey("windowed"))
                    s.TweakBackup["windowed"] = Registry.CurrentUser.OpenSubKey(DxPath)?.GetValue("DirectXUserGlobalSettings") as string ?? "<ausente>";
                var d = DxSettings();
                d["SwapEffectUpgradeEnable"] = on ? "1" : "0";
                using var k = Registry.CurrentUser.CreateSubKey(DxPath);
                k.SetValue("DirectXUserGlobalSettings", string.Concat(d.Select(kv => $"{kv.Key}={kv.Value};")));
            },
            Restore = s =>
            {
                if (s.TweakBackup.GetValueOrDefault("windowed") is not string prev) return;
                using var k = Registry.CurrentUser.CreateSubKey(DxPath);
                if (prev == "<ausente>") k.DeleteValue("DirectXUserGlobalSettings", false);
                else k.SetValue("DirectXUserGlobalSettings", prev);
            },
        },
        new Tweak
        {
            Group = Tweak.GroupGames, Id = "mouse", Title = "Desligar aceleração do mouse",
            Description = "Desmarca \"Aprimorar precisão do ponteiro\": o cursor anda sempre a mesma distância para o mesmo movimento.",
            Effect = "Não muda FPS, mas deixa a mira consistente em jogos de tiro.",
            Read = () => ReadString(Registry.CurrentUser, @"Control Panel\Mouse", "MouseSpeed") == "0",
            Write = (on, s) =>
            {
                foreach (var n in new[] { "MouseSpeed", "MouseThreshold1", "MouseThreshold2" })
                    if (!s.TweakBackup.ContainsKey($"mouse.{n}")) s.TweakBackup[$"mouse.{n}"] = ReadString(Registry.CurrentUser, @"Control Panel\Mouse", n);
                var v = on ? new[] { "0", "0", "0" } : new[] { "1", "6", "10" }; // padrão do Windows
                ApplyMouse(v);
            },
            Restore = s =>
            {
                if (!s.TweakBackup.ContainsKey("mouse.MouseSpeed")) return;
                ApplyMouse(new[] { "MouseSpeed", "MouseThreshold1", "MouseThreshold2" }
                    .Select(n => s.TweakBackup.GetValueOrDefault($"mouse.{n}") ?? "0").ToArray());
            },
        },
    };

    /// <summary>Desfaz tudo que foi alterado pelo app (valores guardados antes da primeira alteração).</summary>
    public static void RestoreAll(IEnumerable<Tweak> tweaks, AppSettings s)
    {
        foreach (var t in tweaks)
            try { t.Restore(s); } catch { }
        s.TweakBackup.Clear();
        s.Save();
    }

    // ------------------------------------------------------------------ registro

    private static Tweak RegTweak(string id, string title, string desc, string effect, RegistryKey hive, string path, string name,
                                  int on, int off, bool absentMeansOn, bool needsRestart = false, string group = Tweak.GroupOffice) => new()
    {
        Group = group, Id = id, Title = title, Description = desc, Effect = effect, NeedsRestart = needsRestart,
        Read = () => (ReadDword(hive, path, name) is int v) ? v == on : absentMeansOn,
        Write = (enable, s) => SetDword(s, id, hive, path, name, enable ? on : off),
        Restore = s => RestoreDword(s, id, hive, path, name),
    };

    private static int? ReadDword(RegistryKey hive, string path, string name)
    {
        using var k = hive.OpenSubKey(path);
        return k?.GetValue(name) is int v ? v : null;
    }

    private static string? ReadString(RegistryKey hive, string path, string name)
    {
        using var k = hive.OpenSubKey(path);
        return k?.GetValue(name)?.ToString();
    }

    private static void SetDword(AppSettings s, string backupKey, RegistryKey hive, string path, string name, int value)
    {
        if (!s.TweakBackup.ContainsKey(backupKey))
            s.TweakBackup[backupKey] = ReadDword(hive, path, name)?.ToString() ?? "<ausente>";
        using var k = hive.CreateSubKey(path);
        k.SetValue(name, value, RegistryValueKind.DWord);
    }

    private static void RestoreDword(AppSettings s, string backupKey, RegistryKey hive, string path, string name)
    {
        if (s.TweakBackup.GetValueOrDefault(backupKey) is not string prev) return;
        using var k = hive.CreateSubKey(path);
        if (prev == "<ausente>") k.DeleteValue(name, false);
        else k.SetValue(name, int.Parse(prev), RegistryValueKind.DWord);
    }

    private const string DxPath = @"Software\Microsoft\DirectX\UserGpuPreferences";

    /// <summary>"Chave=Valor;Chave=Valor;" → dicionário (o valor pode ter outras opções do usuário, que preservamos).</summary>
    private static Dictionary<string, string> DxSettings()
    {
        var d = new Dictionary<string, string>();
        string raw = Registry.CurrentUser.OpenSubKey(DxPath)?.GetValue("DirectXUserGlobalSettings") as string ?? "";
        foreach (var part in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2) d[kv[0].Trim()] = kv[1].Trim();
        }
        return d;
    }

    private static void ApplyMouse(string[] v)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse"))
        {
            k.SetValue("MouseSpeed", v[0]);
            k.SetValue("MouseThreshold1", v[1]);
            k.SetValue("MouseThreshold2", v[2]);
        }
        // Aplica na hora, sem precisar sair da conta.
        var p = v.Select(int.Parse).ToArray();
        SystemParametersInfo(0x0004 /* SPI_SETMOUSE */, 0, p, 0x01 | 0x02);
    }

    // ------------------------------------------------------------------ efeitos visuais e dicas

    private const string CdmPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private static readonly string[] TipNames =
    {
        "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-310093Enabled",
        "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled",
        "SystemPaneSuggestionsEnabled", "SoftLandingEnabled",
    };

    // (get, set) do SystemParametersInfo para cada efeito que é um interruptor simples. O último item do vetor é a animação de min/max.
    private static readonly (uint Get, uint Set)[] FxItems =
    {
        (0x1002, 0x1003), // animação de menus
        (0x1004, 0x1005), // animação de caixas de seleção
        (0x1006, 0x1007), // rolagem suave de listas
        (0x1014, 0x1015), // fade ao selecionar
        (0x1016, 0x1017), // animação de dicas
        (0x101A, 0x101B), // sombra do cursor
        (0x1024, 0x1025), // sombra sob menus
        (0x1042, 0x1043), // animações dentro das janelas
    };

    [StructLayout(LayoutKind.Sequential)] private struct AnimationInfo { public uint cbSize; public int iMinAnimate; }

    /// <summary>1 = efeito ligado, 0 = desligado; o último é a animação ao minimizar/maximizar.</summary>
    private static int[] FxStates()
    {
        var r = new int[FxItems.Length + 1];
        for (int i = 0; i < FxItems.Length; i++)
        {
            int v = 0;
            r[i] = SpiGetInt(FxItems[i].Get, 0, ref v, 0) ? v : 0;
        }
        var ai = new AnimationInfo { cbSize = 8 };
        r[^1] = SpiAnim(0x0048, 8, ref ai, 0) ? ai.iMinAnimate : 0;
        return r;
    }

    private static void ApplyFx(int[] v)
    {
        for (int i = 0; i < FxItems.Length; i++)
            SpiSetBool(FxItems[i].Set, 0, (IntPtr)(v[i] != 0 ? 1 : 0), 0x01 | 0x02); // grava no perfil e avisa as janelas abertas
        var ai = new AnimationInfo { cbSize = 8, iMinAnimate = v[^1] != 0 ? 1 : 0 };
        SpiAnim(0x0049, 8, ref ai, 0x01 | 0x02);
    }

    private static int[]? ParseFx(string? s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        var p = s.Split(',');
        if (p.Length != FxItems.Length + 1 || !p.All(x => int.TryParse(x, out _))) return null;
        return p.Select(int.Parse).ToArray();
    }

    // ------------------------------------------------------------------ plano de energia

    private static string? ActiveScheme()
    {
        var m = System.Text.RegularExpressions.Regex.Match(PowerCfg("/getactivescheme"), @"[0-9a-fA-F\-]{36}");
        return m.Success ? m.Value.ToLowerInvariant() : null;
    }

    private static string PowerCfg(string args)
    {
        var psi = new ProcessStartInfo("powercfg.exe", args)
        {
            RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
        };
        using var p = Process.Start(psi)!;
        string output = p.StandardOutput.ReadToEnd();
        p.WaitForExit(5000);
        return output;
    }

    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, int[] data, uint winIni);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] private static extern bool SpiGetInt(uint action, uint param, ref int value, uint winIni);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] private static extern bool SpiSetBool(uint action, uint param, IntPtr value, uint winIni);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] private static extern bool SpiAnim(uint action, uint param, ref AnimationInfo value, uint winIni);
}
