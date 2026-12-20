using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace ResetExplode;

/// <summary>Categoria de arquivos descartáveis que a limpeza de disco sabe analisar e apagar.</summary>
public sealed class CleanCategory : INotifyPropertyChanged
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    /// <summary>Só apaga arquivos parados há mais que isso (protege o que um programa aberto acabou de criar).</summary>
    public TimeSpan MinAge { get; init; } = TimeSpan.Zero;
    /// <summary>Pastas onde procurar (calculadas na hora: variam por usuário, navegador e perfil).</summary>
    internal Func<IEnumerable<string>> Roots { get; init; } = () => Array.Empty<string>();
    /// <summary>Filtro de nome dentro das pastas ("*" = tudo).</summary>
    public string Pattern { get; init; } = "*";
    /// <summary>Marcada por padrão: nada que o usuário reconheça como "meu arquivo" e tudo se recria sozinho.</summary>
    public bool Recommended { get; init; }
    /// <summary>Lixeira não é pasta comum: tem API própria do Windows.</summary>
    public bool IsRecycleBin { get; init; }

    private long _size = -1;
    public long SizeBytes { get => _size; set { _size = value; Changed(nameof(SizeBytes)); Changed(nameof(SizeText)); } }
    public string SizeText => _size < 0 ? "—" : DiskCleaner.FormatSize(_size);

    private bool _selected;
    public bool Selected { get => _selected; set { _selected = value; Changed(nameof(Selected)); } }

    private void Changed(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed record CleanResult(long FreedBytes, int FilesDeleted, int FilesSkipped);

/// <summary>
/// Limpeza de disco: temporários, caches, relatórios de erro etc. Só mexe em pastas de lixo conhecidas, nunca
/// segue atalhos de pasta (junctions/symlinks), pula o que está em uso e nunca toca em documentos do usuário.
/// </summary>
public static class DiskCleaner
{
    private static readonly EnumerationOptions Recurse = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint, // não atravessa junctions/symlinks
        ReturnSpecialDirectories = false,
    };

    public static List<CleanCategory> All()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        // Cache de navegadores baseados no Chromium: uma pasta por perfil ("Default", "Profile 1"...). Só cache; nada de senhas, histórico ou cookies.
        IEnumerable<string> Chromium(string vendorRelative)
        {
            string data = Path.Combine(local, vendorRelative, "User Data");
            if (!Directory.Exists(data)) yield break;
            foreach (var profile in SafeDirs(data))
            {
                string n = Path.GetFileName(profile);
                if (n != "Default" && !n.StartsWith("Profile ", StringComparison.Ordinal)) continue;
                foreach (var sub in new[] { @"Cache\Cache_Data", "Code Cache", "GPUCache" })
                    yield return Path.Combine(profile, sub);
            }
        }

        IEnumerable<string> Firefox()
        {
            string profiles = Path.Combine(local, @"Mozilla\Firefox\Profiles");
            if (!Directory.Exists(profiles)) yield break;
            foreach (var p in SafeDirs(profiles)) yield return Path.Combine(p, "cache2");
        }

        return new List<CleanCategory>
        {
            new()
            {
                Id = "temp_user", Title = "Arquivos temporários do usuário",
                Detail = "Sobras de instaladores e programas (pasta Temp). Só o que está parado há mais de 1 hora.",
                MinAge = TimeSpan.FromHours(1), Recommended = true,
                Roots = () =>
                {
                    // Trava de segurança: se TEMP apontar para algo que não parece pasta temporária, não apaga nada.
                    string t = Path.GetTempPath().TrimEnd('\\', '/');
                    string n = Path.GetFileName(t);
                    bool looksTemp = n.Contains("temp", StringComparison.OrdinalIgnoreCase) || n.Contains("tmp", StringComparison.OrdinalIgnoreCase);
                    return looksTemp ? new[] { t } : Array.Empty<string>();
                },
            },
            new()
            {
                Id = "temp_win", Title = "Arquivos temporários do Windows",
                Detail = @"Pasta C:\Windows\Temp. Só o que está parado há mais de 1 hora.",
                MinAge = TimeSpan.FromHours(1), Recommended = true,
                Roots = () => new[] { Path.Combine(win, "Temp") },
            },
            new()
            {
                Id = "wer", Title = "Relatórios de erro do Windows",
                Detail = "Relatórios de travamento que ficam guardados e podem ocupar centenas de MB.",
                Recommended = true,
                Roots = () => new[]
                {
                    Path.Combine(common, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(common, @"Microsoft\Windows\WER\ReportQueue"),
                    Path.Combine(common, @"Microsoft\Windows\WER\Temp"), Path.Combine(local, @"Microsoft\Windows\WER"),
                },
            },
            new()
            {
                Id = "dumps", Title = "Despejos de memória (dumps de falha)",
                Detail = "Arquivos .dmp gerados quando o Windows ou um programa trava. Servem só para suporte técnico.",
                Recommended = true,
                Roots = () => new[]
                {
                    Path.Combine(local, "CrashDumps"), Path.Combine(win, "Minidump"), Path.Combine(win, "LiveKernelReports"),
                    Path.Combine(win, "MEMORY.DMP"),
                },
            },
            new()
            {
                Id = "thumbs", Title = "Cache de miniaturas",
                Detail = "Miniaturas de imagens e vídeos do Explorador. O Windows recria conforme você abre as pastas.",
                Recommended = true, Pattern = "thumbcache_*.db",
                Roots = () => new[] { Path.Combine(local, @"Microsoft\Windows\Explorer") },
            },
            new()
            {
                Id = "delivery", Title = "Cache de otimização de entrega",
                Detail = "Atualizações do Windows que o PC guarda para repassar a outros computadores.",
                Recommended = true,
                Roots = () => new[] { Path.Combine(win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache") },
            },
            new()
            {
                Id = "browsers", Title = "Cache dos navegadores (Chrome, Edge, Brave, Firefox)",
                Detail = "Só o cache de páginas. Senhas, histórico e logins ficam. Feche o navegador antes, senão parte dos arquivos é pulada.",
                Recommended = true,
                Roots = () => Chromium(@"Google\Chrome").Concat(Chromium(@"Microsoft\Edge")).Concat(Chromium(@"BraveSoftware\Brave-Browser")).Concat(Firefox()),
            },
            new()
            {
                Id = "logs", Title = "Registros do Windows (CBS)",
                Detail = "Logs de manutenção do Windows, que chegam a ocupar GB em PCs antigos.",
                MinAge = TimeSpan.FromDays(2), Recommended = true, Pattern = "*.*",
                Roots = () => new[] { Path.Combine(win, @"Logs\CBS") },
            },
            new()
            {
                Id = "wu", Title = "Downloads do Windows Update já instalados",
                Detail = "Cache de atualizações. Se faltar alguma, o Windows baixa de novo. Pode liberar vários GB.",
                Roots = () => new[] { Path.Combine(win, @"SoftwareDistribution\Download") },
            },
            new()
            {
                Id = "shaders", Title = "Cache de shaders de vídeo (DirectX, NVIDIA, AMD)",
                Detail = "Recriado quando um programa gráfico abre; a primeira abertura pode ficar um pouco mais lenta.",
                Roots = () => new[]
                {
                    Path.Combine(local, "D3DSCache"), Path.Combine(local, @"NVIDIA\DXCache"), Path.Combine(local, @"NVIDIA\GLCache"),
                    Path.Combine(local, @"AMD\DxCache"), Path.Combine(local, @"AMD\GLCache"),
                },
            },
            new()
            {
                Id = "recycle", Title = "Lixeira",
                Detail = "Apaga de vez o que está na Lixeira. Confira antes: não dá para recuperar.",
                IsRecycleBin = true,
            },
        };
    }

    // ------------------------------------------------------------------ análise e limpeza

    /// <summary>Calcula o tamanho de cada categoria (não apaga nada).</summary>
    public static void Analyze(IEnumerable<CleanCategory> cats)
    {
        foreach (var c in cats)
        {
            try { c.SizeBytes = c.IsRecycleBin ? RecycleBinSize() : Walk(c, delete: false).Bytes; }
            catch { c.SizeBytes = 0; }
        }
    }

    /// <summary>Apaga o que está nas categorias passadas. Arquivos em uso ou sem permissão são pulados.</summary>
    public static CleanResult Clean(IEnumerable<CleanCategory> cats)
    {
        long freed = 0; int deleted = 0, skipped = 0;
        foreach (var c in cats)
        {
            try
            {
                if (c.IsRecycleBin)
                {
                    long before = RecycleBinSize();
                    // SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND
                    SHEmptyRecycleBin(IntPtr.Zero, null, 0x1 | 0x2 | 0x4);
                    freed += Math.Max(0, before - RecycleBinSize());
                    continue;
                }
                var r = Walk(c, delete: true);
                freed += r.Bytes; deleted += r.Deleted; skipped += r.Skipped;
            }
            catch { /* uma categoria com problema não derruba as outras */ }
        }
        return new CleanResult(freed, deleted, skipped);
    }

    private static (long Bytes, int Deleted, int Skipped) Walk(CleanCategory c, bool delete)
    {
        long bytes = 0; int deleted = 0, skipped = 0;
        var cutoff = DateTime.Now - c.MinAge;

        foreach (var root in c.Roots().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            // A raiz pode ser um arquivo único (ex.: MEMORY.DMP).
            if (File.Exists(root))
            {
                Handle(new FileInfo(root));
                continue;
            }
            if (!Directory.Exists(root)) continue;

            IEnumerable<FileInfo> files;
            try { files = new DirectoryInfo(root).EnumerateFiles(c.Pattern, Recurse); }
            catch { continue; }

            // Enumerar e apagar ao mesmo tempo é permitido; o try protege contra arquivos que somem no meio.
            foreach (var f in SafeFiles(files)) Handle(f);

            if (delete && c.Pattern == "*" ) RemoveEmptyDirs(root);
        }
        return (bytes, deleted, skipped);

        void Handle(FileInfo f)
        {
            try
            {
                if (f.LastWriteTime > cutoff) return;       // recente demais: provavelmente em uso
                long len = f.Length;
                if (!delete) { bytes += len; return; }
                if ((f.Attributes & FileAttributes.ReadOnly) != 0) f.Attributes = FileAttributes.Normal;
                f.Delete();
                bytes += len; deleted++;
            }
            catch { if (delete) skipped++; } // em uso, sem permissão ou já apagado
        }
    }

    /// <summary>Apaga subpastas que ficaram vazias (a pasta raiz nunca é apagada).</summary>
    private static void RemoveEmptyDirs(string root)
    {
        try
        {
            var dirs = new DirectoryInfo(root).EnumerateDirectories("*", Recurse).Select(d => d.FullName)
                .OrderByDescending(p => p.Length); // as mais fundas primeiro
            foreach (var d in dirs)
                try { Directory.Delete(d, recursive: false); } catch { } // falha se ainda tem algo: é o esperado
        }
        catch { }
    }

    private static IEnumerable<FileInfo> SafeFiles(IEnumerable<FileInfo> source)
    {
        using var e = source.GetEnumerator();
        while (true)
        {
            try { if (!e.MoveNext()) yield break; }
            catch { yield break; }
            yield return e.Current;
        }
    }

    private static IEnumerable<string> SafeDirs(string path)
    {
        try { return Directory.EnumerateDirectories(path).ToList(); } catch { return Array.Empty<string>(); }
    }

    public static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / 1073741824.0:0.0} GB",
        >= 1L << 20 => $"{bytes / 1048576.0:0} MB",
        >= 1L << 10 => $"{bytes / 1024.0:0} KB",
        _ => $"{bytes} B",
    };

    /// <summary>Espaço livre e total da unidade do Windows (normalmente C:).</summary>
    public static (long Free, long Total, string Drive) SystemDrive()
    {
        try
        {
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            return (d.AvailableFreeSpace, d.TotalSize, d.Name.TrimEnd('\\'));
        }
        catch { return (0, 0, "C:"); }
    }

    // ------------------------------------------------------------------ lixeira

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

    private static long RecycleBinSize()
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        return SHQueryRecycleBin(null, ref info) == 0 ? info.i64Size : 0;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHQueryRecycleBin(string? root, ref SHQUERYRBINFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? root, uint flags);
}
