using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Translato.Core;

public sealed record UpdateInfo(string Version, string DownloadUrl, string? Sha256, string? Notes);

public static class Updates
{
    public static string RepositoryUrl =>
        Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "RepositoryUrl")?.Value ?? "";

#if TESTBUILD
    private static readonly bool Simulated = Environment.GetCommandLineArgs().Contains("--updated");
#endif

    public static Version CurrentVersion =>
#if TESTBUILD
        Simulated ? new Version(1, 2, 0) :
#endif
        Assembly.GetExecutingAssembly().GetName().Version is { } v
        ? new Version(v.Major, v.Minor, Math.Max(0, v.Build))
        : new Version(1, 0, 0);

    public static bool Supported => !string.IsNullOrWhiteSpace(RepositoryUrl) && IsInstalled;

    private static string ApiUrl => $"https://api.github.com/repos/{new Uri(RepositoryUrl.TrimEnd('/')).AbsolutePath.Trim('/')}/releases";

    public static bool JustUpdated { get; private set; }

    public static void DetectUpdated(bool firstRun)
    {
        if (string.IsNullOrWhiteSpace(RepositoryUrl)) return;
#if TESTBUILD
        JustUpdated = Simulated;
#else
        var current = CurrentVersion.ToString(3);
        var seen = SettingsStore.Current.SeenVersion;
        if (seen == current) return;
        if (firstRun || (Version.TryParse(seen, out var v) && v > CurrentVersion)) MarkSeen(current);
        else JustUpdated = true;
#endif
    }

    public static void MarkSeen(string version)
    {
        JustUpdated = false;
        SettingsStore.Update(s => s.SeenVersion = version);
    }

    public static void PostponeWhatsNew() => JustUpdated = false;

    public static async Task<string?> CurrentNotesAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var resp = await Client.GetAsync($"{ApiUrl}/tags/v{CurrentVersion.ToString(3)}", cts.Token);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();
        return JsonNode.Parse(await resp.Content.ReadAsStringAsync(cts.Token))?["body"]?.GetValue<string>();
    }

    public static bool IsInstalled
    {
        get
        {
#if TESTBUILD
            return true;
#else
            var dir = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd('\\'));
            return dir.Parent != null && dir.Parent.EnumerateFiles("unins*.exe").Any();
#endif
        }
    }

    public static UpdateInfo? Pending { get; private set; }

    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = Translato.Translation.RootCertificates.Validate,
            },
        })
        {
            Timeout = TimeSpan.FromMinutes(5),
        };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Translato", CurrentVersion.ToString(3)));
        c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return c;
    }

    public static async Task<UpdateInfo?> CheckAsync()
    {
        if (!Supported) return null;
        var json = JsonNode.Parse(await Client.GetStringAsync($"{ApiUrl}/latest"));
        var tag = json?["tag_name"]?.GetValue<string>() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V').Split('-')[0], out var parsed)) return Pending = null;
        var latest = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build));
        if (latest <= CurrentVersion) return Pending = null;
        var asset = json?["assets"]?.AsArray()
            .FirstOrDefault(a => a?["name"]?.GetValue<string>().EndsWith("-Setup.exe", StringComparison.OrdinalIgnoreCase) == true);
        var url = asset?["browser_download_url"]?.GetValue<string>();
        if (url == null || !url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)) return Pending = null;
        var digest = asset?["digest"]?.GetValue<string>();
        var sha = digest?.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) == true ? digest[7..] : null;
        if (string.IsNullOrEmpty(sha)) return Pending = null;
        return Pending = new UpdateInfo(latest.ToString(3), url, sha, json?["body"]?.GetValue<string>());
    }

    public static async Task DownloadAndRestartAsync(UpdateInfo info, Action<int> progress, CancellationToken ct)
    {
        string path;
        if (await ReadyFileAsync(info) is { } ready)
        {
            path = ready;
        }
        else
        {
            _progress = progress;
            try
            {
                path = await SharedDownload(info).WaitAsync(ct);
            }
            finally
            {
                _progress = null;
            }
        }
        ct.ThrowIfCancellationRequested();
        if (File.Exists(MarkerPath)) File.Delete(MarkerPath);
        InstallAndExit(info, path);
    }

    private static readonly object DownloadGate = new();
    private static Task<string>? _download;
    private static string? _downloadVersion;
    private static Action<int>? _progress;

    private static Task<string> SharedDownload(UpdateInfo info)
    {
        lock (DownloadGate)
        {
            if (_download != null && _downloadVersion == info.Version && !_download.IsFaulted && !_download.IsCanceled &&
                !(_download.IsCompletedSuccessfully && !File.Exists(_download.Result)))
                return _download;
            _downloadVersion = info.Version;
            return _download = Task.Run(() => DownloadAsync(info, p => _progress?.Invoke(p)));
        }
    }

    private static async Task<string?> ReadyFileAsync(UpdateInfo info)
    {
        var path = Path.Combine(UpdateDir, $"Translato-{info.Version}-Setup.exe");
        if (info.Sha256 == null || !File.Exists(path)) return null;
        lock (DownloadGate)
            if (_download is { IsCompleted: false } && _downloadVersion == info.Version) return null;
        try
        {
            await using var f = File.OpenRead(path);
            return Convert.ToHexString(await SHA256.HashDataAsync(f)).Equals(info.Sha256, StringComparison.OrdinalIgnoreCase) ? path : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static string UpdateDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Edition.Id + ".Update");
    private static string MarkerPath => Path.Combine(UpdateDir, "pending.json");

    public static string? DownloadedVersion { get; private set; } = ReadMarkerVersion();

    private static string? ReadMarkerVersion()
    {
        try
        {
            return File.Exists(MarkerPath) ? JsonNode.Parse(File.ReadAllText(MarkerPath))?["version"]?.GetValue<string>() : null;
        }
        catch
        {
            return null;
        }
    }

    public static bool TryInstallDownloaded()
    {
        try
        {
            if (!File.Exists(MarkerPath))
            {
                if (Directory.Exists(UpdateDir)) Directory.Delete(UpdateDir, recursive: true);
                return false;
            }
            if (IsPerMachine) return false;
            var marker = JsonNode.Parse(File.ReadAllText(MarkerPath));
            var version = marker?["version"]?.GetValue<string>();
            var path = marker?["path"]?.GetValue<string>();
            var sha = marker?["sha256"]?.GetValue<string>();
            bool newer = Version.TryParse(version, out var v) && v > CurrentVersion;
            if (!newer || path == null || sha == null || !File.Exists(path) || !IsInstalled)
            {
                Directory.Delete(UpdateDir, recursive: true);
                return false;
            }
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!Convert.ToHexString(SHA256.HashData(locked)).Equals(sha, StringComparison.OrdinalIgnoreCase))
                {
                    locked.Dispose();
                    Directory.Delete(UpdateDir, recursive: true);
                    return false;
                }
                File.Delete(MarkerPath);
                bool tray = Environment.GetCommandLineArgs().Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
                StartInstaller(path, tray ? "/VERYSILENT /TRAY" : "/SILENT");
            }
            return true;
        }
        catch (Exception e)
        {
            Log.Error("Установка обновления", e);
            return false;
        }
    }

    public static async Task DownloadForNextStartAsync(UpdateInfo info)
    {
        if (DownloadedVersion == info.Version) return;
        var path = await SharedDownload(info);
        File.WriteAllText(MarkerPath, new JsonObject
        {
            ["version"] = info.Version,
            ["path"] = path,
            ["sha256"] = info.Sha256,
        }.ToJsonString());
        DownloadedVersion = info.Version;
    }

    private static void StartInstaller(string path, string mode)
    {
#if TESTBUILD
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping -n 4 127.0.0.1 >nul & start \"\" \"{Environment.ProcessPath}\" --updated") { CreateNoWindow = true });
#else
        var exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Translato.exe");
        Process.Start(new ProcessStartInfo(path, $"{mode} /SUPPRESSMSGBOXES /NORESTART /UPDATE \"/APPEXE={exe}\"") { UseShellExecute = true });
#endif
    }

    public static bool IsPerMachine
    {
        get
        {
            var dir = AppContext.BaseDirectory;
            if (dir.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), StringComparison.OrdinalIgnoreCase) ||
                dir.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), StringComparison.OrdinalIgnoreCase))
                return true;
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F1C7E2A-4B9D-4E8A-9C3F-2D7B1A5E8C40}_is1");
                var location = key?.GetValue("InstallLocation") as string;
                return !string.IsNullOrEmpty(location) &&
                       Path.GetFullPath(dir).StartsWith(Path.GetFullPath(location), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    private static void InstallAndExit(UpdateInfo info, string path)
    {
        StartInstaller(path, "/SILENT");
#if !TESTBUILD
        MarkSeen(info.Version);
#endif
        App.Current.Quit();
    }

    private static async Task<string> DownloadAsync(UpdateInfo info, Action<int> progress)
    {
        var dir = UpdateDir;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"Translato-{info.Version}-Setup.exe");

        using (var resp = await Client.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? 0;
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(path);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await src.ReadAsync(buffer)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, read));
                done += read;
                if (total > 0) progress((int)(done * 100 / total));
            }
        }

        if (info.Sha256 != null)
        {
            await using var f = File.OpenRead(path);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(f));
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(path);
                throw new InvalidOperationException(Loc.T("upd.badHash"));
            }
        }
        return path;
    }
}
