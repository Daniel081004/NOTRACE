using System;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Sockets;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace NØTRACE.ViewModels;

public enum TorConnectionStatus
{
    Conectado,
    Conectando,
    Error
}

public class TorService : IAsyncDisposable
{
    private const string TorVersion = "16.0.3";
    private const int SocksPort = 9050;

    private readonly HttpClient _httpClient = new()
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    private readonly SemaphoreSlim _lock = new(1, 1);

    private Process? _process;

    public TorConnectionStatus ConnectionStatus { get; private set; }
        = TorConnectionStatus.Error;

    private string BaseDirectory =>
        Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "NOTRACE",
            "Tor");

    private string DataDirectory =>
        Path.Combine(BaseDirectory, "Data");

    // Inicializar Tor.
    public async Task InitializeAsync()
    {
        await _lock.WaitAsync();

        try
        {
            ConnectionStatus = TorConnectionStatus.Conectando;

            // Comprobar si nuestra instancia ya está funcionando.
            if (_process != null && !_process.HasExited)
            {
                if (await IsListeningAsync())
                {
                    ConnectionStatus = TorConnectionStatus.Conectado;
                    return;
                }
            }

            // Comprobar si existe otra instancia de Tor.
            if (await IsListeningAsync())
            {
                ConnectionStatus = TorConnectionStatus.Conectado;
                return;
            }

            // Obtener ejecutable.
            string executable = await GetTorExecutableAsync();

            Directory.CreateDirectory(DataDirectory);

            // Permisos de ejecución en Linux.
            if (OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(
                    executable,
                    UnixFileMode.UserRead |
                    UnixFileMode.UserWrite |
                    UnixFileMode.UserExecute |
                    UnixFileMode.GroupRead |
                    UnixFileMode.GroupExecute |
                    UnixFileMode.OtherRead |
                    UnixFileMode.OtherExecute);
            }

            // Configurar proceso.
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                WorkingDirectory =
                    Path.GetDirectoryName(executable)!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            startInfo.ArgumentList.Add("--SocksPort");
            startInfo.ArgumentList.Add($"127.0.0.1:{SocksPort}");

            startInfo.ArgumentList.Add("--DataDirectory");
            startInfo.ArgumentList.Add(DataDirectory);

            _process = Process.Start(startInfo)
                ?? throw new InvalidOperationException(
                    "No se pudo iniciar Tor.");

            // Evitar bloqueo de buffers.
            _ = _process.StandardOutput.ReadToEndAsync();
            _ = _process.StandardError.ReadToEndAsync();

            // Esperar disponibilidad.
            for (int i = 0; i < 60; i++)
            {
                if (_process.HasExited)
                {
                    throw new InvalidOperationException(
                        "El proceso Tor terminó inesperadamente.");
                }

                if (await IsListeningAsync())
                {
                    ConnectionStatus = TorConnectionStatus.Conectado;
                    return;
                }

                await Task.Delay(1000);
            }

            throw new TimeoutException(
                "Tor no respondió dentro del tiempo esperado.");
        }
        catch
        {
            ConnectionStatus = TorConnectionStatus.Error;

            if (_process != null)
            {
                try
                {
                    if (!_process.HasExited)
                    {
                        _process.Kill();
                        await _process.WaitForExitAsync();
                    }

                    _process.Dispose();
                }
                catch { }

                _process = null;
            }

            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Obtener ejecutable. Descargar si no existe.
    private async Task<string> GetTorExecutableAsync()
    {
        string executableName =
            OperatingSystem.IsWindows() ? "tor.exe" : "tor";

        string installDirectory =
            Path.Combine(BaseDirectory, TorVersion);

        string? existing = FindTorExecutable(installDirectory, executableName);

        if (existing != null)
            return existing;

        string package = GetPackageName();

        string url =
            $"https://dist.torproject.org/torbrowser/{TorVersion}/{package}";

        Directory.CreateDirectory(BaseDirectory);

        string archive = Path.Combine(
            BaseDirectory,
            Guid.NewGuid() + ".tar.gz");

        string staging = Path.Combine(
            BaseDirectory,
            Guid.NewGuid().ToString("N"));

        try
        {
            using (var response = await _httpClient.GetAsync(
                url,
                HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();

                await using var output = File.Create(archive);

                await response.Content.CopyToAsync(output);
            }

            Directory.CreateDirectory(staging);

            await using (var file = File.OpenRead(archive))
            using (var gzip = new GZipStream(
                file,
                CompressionMode.Decompress))
            {
                TarFile.ExtractToDirectory(
                    gzip,
                    staging,
                    overwriteFiles: true);
            }

            string? executable = FindTorExecutable(staging, executableName);

            if (executable == null)
            {
                throw new FileNotFoundException(
                    "No se encontró el ejecutable de Tor.");
            }

            string relativePath =
                Path.GetRelativePath(staging, executable);

            if (Directory.Exists(installDirectory))
                Directory.Delete(installDirectory, true);

            Directory.Move(staging, installDirectory);

            return Path.Combine(installDirectory, relativePath);
        }
        finally
        {
            if (File.Exists(archive))
                File.Delete(archive);

            if (Directory.Exists(staging))
                Directory.Delete(staging, true);
        }
    }

    // Buscar el ejecutable real de Tor.
    // El tor-expert-bundle trae también una carpeta "debug/" con un archivo
    // llamado igual ("tor") que solo contiene símbolos de depuración y NO es
    // ejecutable (provoca "Exec format error"). El binario real está en "tor/".
    private static string? FindTorExecutable(
        string directory,
        string executableName)
    {
        if (!Directory.Exists(directory))
            return null;

        return Directory.EnumerateFiles(
                directory,
                executableName,
                SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(directory, path)
                .Split(Path.DirectorySeparatorChar)
                .Any(part => part.Equals(
                    "debug",
                    StringComparison.OrdinalIgnoreCase)))
            .OrderBy(path => string.Equals(
                Path.GetFileName(Path.GetDirectoryName(path)),
                "tor",
                StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .FirstOrDefault();
    }

    // Seleccionar paquete según sistema operativo.
    private static string GetPackageName()
    {
        string platform;

        if (OperatingSystem.IsWindows())
        {
            platform = "windows-x86_64";
        }
        else if (OperatingSystem.IsLinux())
        {
            platform = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X64 => "linux-x86_64",
                Architecture.Arm64 => "linux-aarch64",

                _ => throw new PlatformNotSupportedException(
                    "Arquitectura Linux no soportada.")
            };
        }
        else
        {
            throw new PlatformNotSupportedException(
                "Sistema operativo no soportado.");
        }

        return $"tor-expert-bundle-{platform}-{TorVersion}.tar.gz";
    }

    // Comprobar disponibilidad del puerto SOCKS.
    private static async Task<bool> IsListeningAsync()
    {
        try
        {
            using var client = new TcpClient();

            await client.ConnectAsync(
                "127.0.0.1",
                SocksPort).WaitAsync(
                    TimeSpan.FromSeconds(2));

            return true;
        }
        catch
        {
            return false;
        }
    }

    // Consultar estado de conexión.
    public async Task<TorConnectionStatus> GetConnectionStatusAsync()
    {
        await _lock.WaitAsync();

        try
        {
            if (_process == null || _process.HasExited)
            {
                ConnectionStatus = TorConnectionStatus.Error;
                return ConnectionStatus;
            }

            if (await IsListeningAsync())
            {
                ConnectionStatus = TorConnectionStatus.Conectado;
                return ConnectionStatus;
            }

            ConnectionStatus = TorConnectionStatus.Conectando;
            return ConnectionStatus;
        }
        catch
        {
            ConnectionStatus = TorConnectionStatus.Error;
            return ConnectionStatus;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Detener Tor.
    public async Task StopAsync()
    {
        await _lock.WaitAsync();

        try
        {
            if (_process != null)
            {
                if (!_process.HasExited)
                {
                    _process.Kill();
                    await _process.WaitForExitAsync();
                }

                _process.Dispose();
                _process = null;
            }

            ConnectionStatus = TorConnectionStatus.Error;
        }
        finally
        {
            _lock.Release();
        }
    }

    // Liberar recursos.
    public async ValueTask DisposeAsync()
    {
        await StopAsync();

        _httpClient.Dispose();
        _lock.Dispose();
    }
}