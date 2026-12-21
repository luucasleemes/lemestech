using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace ResetExplode;

/// <summary>
/// Atualização automática pelas Releases do GitHub.
/// Lê a release mais nova (https://api.github.com/repos/{Owner}/{Repo}/releases/latest), compara a tag (ex.: v1.3.0)
/// com a versão deste .exe e, se for mais nova, baixa o LemesTech.exe, confere o SHA-256 (arquivo LemesTech.exe.sha256
/// da mesma release) e troca o .exe: renomeia o atual para .old (o Windows deixa renomear um .exe em uso),
/// coloca o novo no lugar e reabre. O .old é apagado na próxima abertura.
/// </summary>
public static class Updater
{
    // >>> Repositório PÚBLICO onde o GitHub Actions publica as versões (veja ATUALIZACOES.md). <<<
    public const string Owner = "luucasleemes";
    public const string Repo = "lemestech";

    private const string ExeAsset = "LemesTech.exe";
    private const string HashAsset = "LemesTech.exe.sha256";

    public sealed record Release(Version Version, string Tag, string Notes, string ExeUrl, string? HashUrl, long Size);

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0);
    public static string CurrentText => $"v{Current.Major}.{Current.Minor}.{Math.Max(0, Current.Build)}";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("LemesTech-Updater");
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    /// <summary>Devolve a release se for mais nova que este .exe; null se já está na última (ou sem internet).</summary>
    public static async Task<Release?> CheckAsync(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync($"https://api.github.com/repos/{Owner}/{Repo}/releases/latest", ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"GitHub respondeu {(int)resp.StatusCode}");
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!TryParse(tag, out var v)) return null;
        string? exe = null, hash = null; long size = 0;
        foreach (var a in root.GetProperty("assets").EnumerateArray())
        {
            string name = a.GetProperty("name").GetString() ?? "";
            string url = a.GetProperty("browser_download_url").GetString() ?? "";
            if (name.Equals(ExeAsset, StringComparison.OrdinalIgnoreCase)) { exe = url; size = a.GetProperty("size").GetInt64(); }
            else if (name.Equals(HashAsset, StringComparison.OrdinalIgnoreCase)) hash = url;
        }
        if (exe == null || v <= Normalize(Current)) return null;
        string notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
        return new Release(v, tag, notes, exe, hash, size);
    }

    /// <summary>Baixa, confere e troca o .exe. Depois disso, chame <see cref="Restart"/>.</summary>
    public static async Task DownloadAndSwapAsync(Release r, Action<double>? progress, CancellationToken ct = default)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Caminho do .exe desconhecido");
        string dir = Path.GetDirectoryName(exe)!;
        string tmp = Path.Combine(dir, Path.GetFileName(exe) + ".new");

        if (r.HashUrl == null) throw new InvalidOperationException("a versão não tem o arquivo de conferência (.sha256)");
        string expected = (await Http.GetStringAsync(r.HashUrl, ct)).Trim().Split(' ', '\t', '\r', '\n')[0].ToLowerInvariant();

        using (var resp = await Http.GetAsync(r.ExeUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? r.Size;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(tmp);
            var buf = new byte[81920];
            long done = 0; int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress?.Invoke(done / (double)total);
            }
        }

        string actual;
        await using (var f = File.OpenRead(tmp)) actual = Convert.ToHexString(await SHA256.HashDataAsync(f, ct)).ToLowerInvariant();
        if (actual != expected)
        {
            try { File.Delete(tmp); } catch { }
            throw new InvalidOperationException("o arquivo baixado não confere (SHA-256 diferente); nada foi trocado");
        }

        string old = exe + ".old";
        try { if (File.Exists(old)) File.Delete(old); } catch { old = exe + $".{DateTime.Now:yyyyMMddHHmmss}.old"; }
        File.Move(exe, old);
        try { File.Move(tmp, exe); }
        catch { File.Move(old, exe); throw; } // volta o original se não conseguir colocar o novo
    }

    /// <summary>Abre o .exe novo (ele espera este fechar) e fecha este.</summary>
    public static void Restart(bool minimized)
    {
        string exe = Environment.ProcessPath!;
        Process.Start(new ProcessStartInfo(exe, "--updated" + (minimized ? " --startup" : "")) { UseShellExecute = true });
        System.Windows.Application.Current.Shutdown();
    }

    /// <summary>Apaga sobras da atualização anterior (.old / .new). Roda alguns segundos depois de abrir.</summary>
    public static void CleanupLeftovers()
    {
        try
        {
            string exe = Environment.ProcessPath!;
            string dir = Path.GetDirectoryName(exe)!, name = Path.GetFileName(exe);
            foreach (var f in Directory.GetFiles(dir, name + ".*"))
                if (f.EndsWith(".old", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".new", StringComparison.OrdinalIgnoreCase))
                    try { File.Delete(f); } catch { }
        }
        catch { }
    }

    public static bool JustUpdated => Environment.GetCommandLineArgs().Skip(1)
        .Any(a => string.Equals(a, "--updated", StringComparison.OrdinalIgnoreCase));

    private static bool TryParse(string tag, out Version v)
    {
        string s = tag.Trim().TrimStart('v', 'V');
        int cut = s.IndexOfAny(new[] { '-', '+' });
        if (cut >= 0) s = s[..cut];
        if (Version.TryParse(s.Contains('.') ? s : s + ".0", out var parsed)) { v = Normalize(parsed); return true; }
        v = new Version(0, 0);
        return false;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
