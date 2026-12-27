using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>Programa que abre junto com o Windows (chave Run do registro ou atalho na pasta Inicializar).</summary>
public sealed class StartupEntry
{
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string Source { get; init; } = "";          // ex.: "Registro · usuário"
    public bool Machine { get; init; }                 // HKLM / pasta comum: precisa de administrador
    public bool Enabled { get; set; }
    public string Detail { get; init; } = "";          // descrição · fabricante
    public bool FileMissing { get; init; }
    /// <summary>Abre minimizado: atalho com "Executar: Minimizado" (o Windows respeita ao abrir o programa).</summary>
    public bool Minimized { get; init; }
    /// <summary>Só dá para minimizar entradas do registro (convertidas em atalho) e atalhos .lnk.</summary>
    public bool CanMinimize { get; init; }
    /// <summary>Parâmetro próprio do programa para abrir minimizado (ex.: -silent da Steam), se for um conhecido.</summary>
    public string? MinimizeFlag { get; init; }
    public string MinimizeHint => !CanMinimize ? "Só atalhos (.lnk) e entradas do registro aceitam iniciar minimizado."
        : MinimizeFlag != null ? $"Iniciar minimizado (também usa o parâmetro do próprio programa: {MinimizeFlag})"
        : "Iniciar minimizado, sem aparecer na tela. O LemesTech inicia junto com o Windows e minimiza na hora quem ignorar o pedido.";

    internal string Kind { get; init; } = "";          // Run | Run32 | Folder
    internal string? FilePath { get; init; }           // só para Folder

    public string State => FileMissing ? "ARQUIVO NÃO EXISTE" : (Enabled ? "ATIVADO" : "DESATIVADO") + (Minimized ? " · MINIMIZADO" : "");
}

/// <summary>Programa instalado que não abre com o Windows (ex.: Steam com a opção dela desligada).</summary>
public sealed class StartupSuggestion
{
    public string Name { get; init; } = "";
    public string Exe { get; init; } = "";
    public string Args { get; init; } = "";
    public string Detail { get; init; } = "";
    public string Command => string.IsNullOrEmpty(Args) ? Exe : $"\"{Exe}\" {Args}";
}

/// <summary>Item removido, guardado para "Restaurar removidos".</summary>
public sealed class StartupBackup
{
    public string Kind { get; set; } = "";
    public bool Machine { get; set; }
    public string Name { get; set; } = "";
    public string? Command { get; set; }   // registro
    public string? Backup { get; set; }    // pasta: cópia do atalho em %AppData%\LemesTech\Startup
    public string? Original { get; set; }  // pasta: caminho original
}

/// <summary>O que o LemesTech fez para um programa abrir minimizado, para poder desfazer.</summary>
public sealed class MinimizedRecord
{
    public string Lnk { get; set; } = "";           // atalho (criado ou alterado) na pasta Inicializar
    public bool Created { get; set; }               // true: veio de uma entrada do registro, que foi retirada de lá
    public string? RunKind { get; set; }            // Run | Run32 (só quando Created)
    public bool Machine { get; set; }
    public string? RunName { get; set; }
    public string? RunCommand { get; set; }         // valor original do registro
    public bool WasDisabled { get; set; }           // a entrada original estava desativada
    public string? BackupLnk { get; set; }          // cópia do atalho original (quando só alteramos um atalho existente)
}

/// <summary>
/// Lista, ativa/desativa e remove programas de inicialização. Desativar usa as mesmas chaves StartupApproved do
/// Gerenciador de Tarefas (a entrada continua lá e pode ser religada); remover apaga a entrada, com cópia para desfazer.
/// </summary>
public static class StartupManager
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    public static string BackupFolder => Path.Combine(AppSettings.Folder, "Startup");

    public static List<StartupEntry> List(IEnumerable<MinimizedRecord>? records = null)
    {
        _records = records?.ToList() ?? new List<MinimizedRecord>();
        var list = new List<StartupEntry>();
        ReadRun(list, RegistryHive.CurrentUser, RegistryView.Default, "Run", false, "Registro · usuário");
        ReadRun(list, RegistryHive.LocalMachine, RegistryView.Registry64, "Run", true, "Registro · todos os usuários");
        ReadRun(list, RegistryHive.LocalMachine, RegistryView.Registry32, "Run32", true, "Registro · todos os usuários (32 bits)");
        ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.Startup), false, "Pasta Inicializar · usuário");
        ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), true, "Pasta Inicializar · todos os usuários");
        return list.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static List<MinimizedRecord> _records = new();

    private static void ReadRun(List<StartupEntry> list, RegistryHive hive, RegistryView view, string kind, bool machine, string source)
    {
        try
        {
            using var key = RegistryKey.OpenBaseKey(hive, view).OpenSubKey(RunPath);
            if (key == null) return;
            foreach (var name in key.GetValueNames())
            try // uma entrada estranha não pode esconder as outras da mesma chave
            {
                if (string.IsNullOrEmpty(name)) continue;
                string cmd = key.GetValue(name)?.ToString() ?? "";
                string? exe = ExeFromCommand(cmd);
                var split = SplitCommand(cmd);
                bool missing = exe != null && !File.Exists(exe);
                list.Add(new StartupEntry
                {
                    Name = name, Command = cmd, Source = source, Machine = machine, Kind = kind,
                    Enabled = IsApproved(machine, kind, name),
                    Detail = Describe(exe), FileMissing = missing,
                    CanMinimize = split != null && !missing,
                    MinimizeFlag = split is var (e0, a0) ? FlagFor(e0, a0) : null,
                });
            }
            catch { }
        }
        catch { }
    }

    private static void ReadFolder(List<StartupEntry> list, string folder, bool machine, string source)
    {
        try
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (var file in Directory.GetFiles(folder))
            try
            {
                string fn = Path.GetFileName(file);
                if (fn.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                bool isLnk = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
                var sc = isLnk ? ReadShortcut(file) : null;
                string? target = sc == null || string.IsNullOrEmpty(sc.Value.Target) ? null
                               : string.IsNullOrEmpty(sc.Value.Args) ? sc.Value.Target : $"\"{sc.Value.Target}\" {sc.Value.Args}";
                string? exe = target != null ? ExeFromCommand(target) : file;
                bool created = _records.Any(r => r.Created && r.Lnk.Equals(file, StringComparison.OrdinalIgnoreCase));
                list.Add(new StartupEntry
                {
                    Name = Path.GetFileNameWithoutExtension(fn), Command = target ?? file,
                    Source = created ? source + " · criado pelo LemesTech" : source, Machine = machine,
                    Kind = "Folder", FilePath = file,
                    Enabled = IsApproved(machine, "StartupFolder", fn),
                    Detail = Describe(exe), FileMissing = target != null && exe != null && !File.Exists(exe),
                    Minimized = sc?.Style == 7, CanMinimize = isLnk && sc != null,
                    MinimizeFlag = sc != null ? FlagFor(sc.Value.Target, sc.Value.Args) : null,
                });
            }
            catch { }
        }
        catch { }
    }

    // ----- programas instalados que NÃO estão na inicialização -----

    /// <summary>
    /// Programas conhecidos que costumam abrir com o Windows. Steam, Medal, Discord etc. só se colocam na inicialização
    /// quando a opção deles ("Abrir com o Windows") está ligada; desligada, não existe nada no Windows para listar.
    /// Match: trecho do comando de uma entrada que já cuida desse programa.
    /// </summary>
    private static readonly (string Name, string Match, Func<string?> Exe, string Args)[] Known =
    {
        ("Steam", "steam.exe", SteamExe, "-silent"),
        ("Medal", "medal.exe", () => InLocal(@"Medal\Update.exe"), "--processStart \"Medal.exe\""),
        ("Discord", "discord.exe", () => InLocal(@"Discord\Update.exe"), "--processStart Discord.exe"),
        ("Spotify", "spotify.exe", () => InRoaming(@"Spotify\Spotify.exe"), ""),
        ("Telegram", "telegram.exe", () => InRoaming(@"Telegram Desktop\Telegram.exe"), ""),
        ("Epic Games", "epicgameslauncher.exe",
            () => Existing(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                                        @"Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe")), "-silent"),
    };

    private static string? Existing(string p) => File.Exists(p) ? p : null;
    private static string? InLocal(string rel) => Existing(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), rel));
    private static string? InRoaming(string rel) => Existing(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), rel));

    private static string? SteamExe()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (k?.GetValue("SteamExe") is string reg)
            {
                string p = reg.Replace('/', '\\');
                if (File.Exists(p)) return Path.GetFullPath(p);
            }
        }
        catch { }
        return Existing(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steam.exe"));
    }

    /// <summary>Programas conhecidos instalados neste PC que não têm nenhuma entrada na inicialização.</summary>
    public static List<StartupSuggestion> Suggestions(IEnumerable<StartupEntry> current)
    {
        var cmds = current.Select(e => e.Command.ToLowerInvariant()).ToList();
        var list = new List<StartupSuggestion>();
        foreach (var k in Known)
        {
            try
            {
                if (cmds.Any(c => c.Contains(k.Match))) continue;
                string? exe = k.Exe();
                if (exe == null) continue;
                list.Add(new StartupSuggestion { Name = k.Name, Exe = exe, Args = k.Args, Detail = Describe(exe) });
            }
            catch { }
        }
        return list;
    }

    /// <summary>
    /// Coloca um programa na inicialização: atalho na pasta Inicializar do usuário. Minimizado: "Executar: Minimizado"
    /// + o parâmetro do próprio programa, se for conhecido; o vigia do logon minimiza quem ignorar o pedido.
    /// </summary>
    public static string AddProgram(string name, string exe, string args, bool minimized)
    {
        if (!File.Exists(exe)) throw new FileNotFoundException("O programa não foi encontrado.", exe);
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        Directory.CreateDirectory(folder);
        string lnk = Path.Combine(folder, SafeFileName(name) + ".lnk");
        if (File.Exists(lnk)) lnk = Path.Combine(folder, SafeFileName(name) + " (LemesTech).lnk");

        string? flag = minimized ? FlagFor(exe, args) : null;
        dynamic sc = Shell().CreateShortcut(lnk);
        sc.TargetPath = exe;
        sc.Arguments = (args + " " + flag).Trim();
        sc.WorkingDirectory = Path.GetDirectoryName(exe) ?? "";
        sc.WindowStyle = minimized ? 7 : 1;                // 7 = Executar: Minimizado
        sc.IconLocation = exe + ",0";
        sc.Description = "Colocado na inicialização pelo LemesTech";
        sc.Save();
        if (!File.Exists(lnk)) throw new InvalidOperationException("O Windows não criou o atalho.");
        return lnk;
    }

    // ----- ativar / desativar (StartupApproved, como o Gerenciador de Tarefas) -----

    private static string ApprovedKind(StartupEntry e) => e.Kind == "Folder" ? "StartupFolder" : e.Kind;
    private static string ApprovedName(StartupEntry e) => e.Kind == "Folder" ? Path.GetFileName(e.FilePath!) : e.Name;

    private static bool IsApproved(bool machine, string kind, string name)
    {
        try
        {
            using var key = (machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(ApprovedPath + kind);
            // 02/06 = ativado, 03/07 = desativado; sem valor = ativado
            return key?.GetValue(name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0;
        }
        catch { return true; }
    }

    public static void SetEnabled(StartupEntry e, bool enabled)
    {
        var data = new byte[12];
        data[0] = enabled ? (byte)2 : (byte)3;
        if (!enabled) BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
        using var key = (e.Machine ? Registry.LocalMachine : Registry.CurrentUser).CreateSubKey(ApprovedPath + ApprovedKind(e));
        key.SetValue(ApprovedName(e), data, RegistryValueKind.Binary);
        e.Enabled = enabled;
    }

    // ----- remover / restaurar -----

    public static StartupBackup Remove(StartupEntry e)
    {
        StartupBackup b;
        if (e.Kind == "Folder")
        {
            Directory.CreateDirectory(BackupFolder);
            string copy = Path.Combine(BackupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Path.GetFileName(e.FilePath!)}");
            File.Move(e.FilePath!, copy);
            b = new StartupBackup { Kind = e.Kind, Machine = e.Machine, Name = e.Name, Backup = copy, Original = e.FilePath };
        }
        else
        {
            using var key = RegistryKey.OpenBaseKey(e.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                                                    e.Kind == "Run32" ? RegistryView.Registry32 : e.Machine ? RegistryView.Registry64 : RegistryView.Default)
                                       .OpenSubKey(RunPath, writable: true)
                            ?? throw new InvalidOperationException("Chave Run não encontrada.");
            key.DeleteValue(e.Name);
            b = new StartupBackup { Kind = e.Kind, Machine = e.Machine, Name = e.Name, Command = e.Command };
        }
        try
        {
            using var ap = (e.Machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(ApprovedPath + ApprovedKind(e), writable: true);
            ap?.DeleteValue(ApprovedName(e), throwOnMissingValue: false);
        }
        catch { }
        return b;
    }

    public static void Restore(StartupBackup b)
    {
        if (b.Kind == "Folder")
        {
            if (b.Backup == null || b.Original == null || !File.Exists(b.Backup)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(b.Original)!);
            File.Move(b.Backup, b.Original, overwrite: true);
            return;
        }
        using var key = RegistryKey.OpenBaseKey(b.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                                                b.Kind == "Run32" ? RegistryView.Registry32 : b.Machine ? RegistryView.Registry64 : RegistryView.Default)
                                   .CreateSubKey(RunPath);
        key.SetValue(b.Name, b.Command ?? "", RegistryValueKind.String);
    }

    // ----- utilidades -----

    /// <summary>Extrai o executável da linha de comando ("C:\x\a.exe" -min  →  C:\x\a.exe).</summary>
    public static string? ExeFromCommand(string cmd)
    {
        cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
        if (cmd.Length == 0) return null;
        string path;
        if (cmd[0] == '"')
        {
            int end = cmd.IndexOf('"', 1);
            if (end <= 1) return null;
            path = cmd[1..end];
        }
        else
        {
            int exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            int sp = cmd.IndexOf(' ');
            path = exe > 0 ? cmd[..(exe + 4)] : sp > 0 ? cmd[..sp] : cmd;
        }
        if (Path.IsPathRooted(path)) return path;
        // "rundll32.exe ..." e afins: procura no System32; se não achar, não dá para saber onde está
        string sys = Path.Combine(Environment.SystemDirectory, path);
        return File.Exists(sys) ? sys : null;
    }

    private static string Describe(string? exe)
    {
        try
        {
            if (exe == null || !File.Exists(exe)) return "";
            var v = FileVersionInfo.GetVersionInfo(exe);
            return string.Join(" · ", new[] { v.FileDescription, v.CompanyName }
                .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).Distinct());
        }
        catch { return ""; }
    }

    // ----- iniciar minimizado -----

    private static dynamic Shell() => Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")
                                                              ?? throw new InvalidOperationException("WScript.Shell indisponível."))!;

    internal static (string Target, string Args, int Style)? ReadShortcut(string lnk)
    {
        try
        {
            dynamic sc = Shell().CreateShortcut(lnk);
            return ((string)sc.TargetPath, (string)sc.Arguments, (int)sc.WindowStyle);
        }
        catch { return null; }
    }

    /// <summary>Separa "C:\x\a.exe" --arg em (C:\x\a.exe, --arg). Null se não achar um executável.</summary>
    internal static (string Exe, string Args)? SplitCommand(string cmd)
    {
        cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
        string? exe = ExeFromCommand(cmd);
        if (exe == null) return null;
        string rest;
        if (cmd.StartsWith('"'))
        {
            int end = cmd.IndexOf('"', 1);
            rest = end > 0 ? cmd[(end + 1)..] : "";
        }
        else
        {
            int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (i > 0) rest = cmd[(i + 4)..];
            else { int sp = cmd.IndexOf(' '); rest = sp > 0 ? cmd[sp..] : ""; }
        }
        return (exe, rest.Trim());
    }

    /// <summary>
    /// Parâmetro que o próprio programa entende para abrir minimizado. Só inclui os que conheço bem; programas que ignoram
    /// o pedido do Windows (a maioria baseada em Electron) precisam dele. Null = nenhum conhecido, ou o argumento já está lá.
    /// </summary>
    internal static string? FlagFor(string exe, string args)
    {
        bool Has(string s) => args.Contains(s, StringComparison.OrdinalIgnoreCase);
        return Path.GetFileName(exe).ToLowerInvariant() switch
        {
            "steam.exe" => Has("-silent") ? null : "-silent",
            "spotify.exe" => Has("minimized") ? null : "--minimized",
            "telegram.exe" => Has("startminimized") ? null : "-startminimized",
            "update.exe" when Has("Discord.exe") => Has("start-minimized") ? null : "--process-start-args \"--start-minimized\"",
            _ => null,
        };
    }

    private static string SafeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name.Trim().TrimEnd('.');
    }

    /// <summary>Liga "iniciar minimizado". Devolve o que foi feito, para guardar e poder desfazer.</summary>
    public static MinimizedRecord EnableMinimized(StartupEntry e)
    {
        if (!e.CanMinimize) throw new InvalidOperationException("Este tipo de entrada não aceita iniciar minimizado.");
        return e.Kind == "Folder" ? MinimizeShortcut(e) : ConvertRunToShortcut(e);
    }

    private static MinimizedRecord MinimizeShortcut(StartupEntry e)
    {
        string lnk = e.FilePath!;
        Directory.CreateDirectory(BackupFolder);
        string backup = Path.Combine(BackupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss}-min-{Path.GetFileName(lnk)}");
        File.Copy(lnk, backup, overwrite: true);          // cópia exata do atalho original

        var (target, args, _) = ReadShortcut(lnk) ?? throw new InvalidOperationException("Não consegui ler o atalho.");
        string? flag = FlagFor(target, args);
        dynamic sc = Shell().CreateShortcut(lnk);
        sc.WindowStyle = 7;                                // Executar: Minimizado
        if (flag != null) sc.Arguments = (args + " " + flag).Trim();
        sc.Save();
        return new MinimizedRecord { Lnk = lnk, Created = false, Machine = e.Machine, BackupLnk = backup };
    }

    private static MinimizedRecord ConvertRunToShortcut(StartupEntry e)
    {
        var (exe, args) = SplitCommand(e.Command) ?? throw new InvalidOperationException("Não achei o executável desta entrada.");
        string folder = e.Machine ? Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
                                  : Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        Directory.CreateDirectory(folder);
        string lnk = Path.Combine(folder, SafeFileName(e.Name) + ".lnk");
        if (File.Exists(lnk)) lnk = Path.Combine(folder, SafeFileName(e.Name) + " (LemesTech).lnk");

        string? flag = FlagFor(exe, args);
        dynamic sc = Shell().CreateShortcut(lnk);
        sc.TargetPath = exe;
        sc.Arguments = (args + " " + flag).Trim();
        sc.WorkingDirectory = Path.GetDirectoryName(exe) ?? "";
        sc.WindowStyle = 7;                                // Executar: Minimizado
        sc.IconLocation = exe + ",0";
        sc.Description = "Criado pelo LemesTech: abre minimizado";
        sc.Save();
        if (!File.Exists(lnk)) throw new InvalidOperationException("O Windows não criou o atalho.");

        var rec = new MinimizedRecord
        {
            Lnk = lnk, Created = true, RunKind = e.Kind, Machine = e.Machine, RunName = e.Name,
            RunCommand = e.Command, WasDisabled = !e.Enabled,
        };
        try
        {
            RemoveRunValue(e);                             // só depois do atalho existir: nunca fica sem nenhum dos dois
            var lnkEntry = new StartupEntry { Name = e.Name, Kind = "Folder", FilePath = lnk, Machine = e.Machine };
            if (rec.WasDisabled) SetEnabled(lnkEntry, false);   // mantém desativado o que já estava desativado
        }
        catch
        {
            try { File.Delete(lnk); } catch { }
            throw;
        }
        return rec;
    }

    /// <summary>Desliga "iniciar minimizado". Sem registro (atalho que já era minimizado), só volta a janela ao normal.</summary>
    public static void DisableMinimized(StartupEntry e, MinimizedRecord? rec)
    {
        if (rec == null)
        {
            if (e.Kind != "Folder" || e.FilePath == null) throw new InvalidOperationException("Nada a desfazer.");
            dynamic sc0 = Shell().CreateShortcut(e.FilePath);
            sc0.WindowStyle = 1;
            sc0.Save();
            return;
        }
        if (rec.Created)
        {
            Restore(new StartupBackup { Kind = rec.RunKind ?? "Run", Machine = rec.Machine, Name = rec.RunName ?? "", Command = rec.RunCommand });
            bool disabledNow = !IsApproved(rec.Machine, "StartupFolder", Path.GetFileName(rec.Lnk));
            if (rec.WasDisabled || disabledNow)
                SetEnabled(new StartupEntry { Name = rec.RunName ?? "", Kind = rec.RunKind ?? "Run", Machine = rec.Machine }, false);
            try { File.Delete(rec.Lnk); } catch { }
            try
            {
                using var ap = (rec.Machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(ApprovedPath + "StartupFolder", writable: true);
                ap?.DeleteValue(Path.GetFileName(rec.Lnk), throwOnMissingValue: false);
            }
            catch { }
        }
        else if (rec.BackupLnk != null && File.Exists(rec.BackupLnk))
            File.Copy(rec.BackupLnk, rec.Lnk, overwrite: true);      // devolve o atalho exatamente como era
        else
        {
            dynamic sc = Shell().CreateShortcut(rec.Lnk);
            sc.WindowStyle = 1;
            sc.Save();
        }
    }

    private static void RemoveRunValue(StartupEntry e)
    {
        using var key = RegistryKey.OpenBaseKey(e.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                                                e.Kind == "Run32" ? RegistryView.Registry32 : e.Machine ? RegistryView.Registry64 : RegistryView.Default)
                                   .OpenSubKey(RunPath, writable: true)
                        ?? throw new InvalidOperationException("Chave Run não encontrada.");
        key.DeleteValue(e.Name);
        try
        {
            using var ap = (e.Machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(ApprovedPath + ApprovedKind(e), writable: true);
            ap?.DeleteValue(ApprovedName(e), throwOnMissingValue: false);
        }
        catch { }
    }
}
