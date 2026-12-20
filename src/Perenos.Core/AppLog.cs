using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Perenos.Core;

public enum LogLevelKind
{
    Debug,
    Info,
    Warning,
    Error,
}

public sealed record LogEntry(DateTimeOffset Time, LogLevelKind Level, string Message)
{
    public override string ToString() => $"{Time:HH:mm:ss} [{Level}] {Message}";
}

/// <summary>
/// Small file logger. Writes one file per day to the logs folder and keeps the last two weeks.
/// Callers must never pass secrets (passwords, codes, passphrases) to it.
/// </summary>
public static class AppLog
{
    private const int RetainDays = 14;
    private static readonly Lock Gate = new();
    private static readonly Regex Address = new(
        @"[\p{L}\d._%+'-]+@[\p{L}\d.-]+\.[\p{L}]{2,}", RegexOptions.NonBacktracking);
    private static readonly Regex SensitiveLine = new(
        """(?:--(?:password|auth-code|keychain-passphrase)\s+|["']?\b(?:password|passphrase|authorization|auth[-_]?code|verification[-_]?code|token|access_token|refresh_token|cookie|set-cookie|dsid)["']?\s*[:=])[^\r\n]*""",
        RegexOptions.NonBacktracking | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static string? _directory;

    public static event Action<LogEntry>? EntryWritten;

    public static string? Directory => _directory;

    public static void Initialize(string directory)
    {
        _directory = directory;
        System.IO.Directory.CreateDirectory(directory);
        try
        {
            foreach (var file in new DirectoryInfo(directory).EnumerateFiles("Perenos-*.log"))
            {
                if (file.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-RetainDays))
                    file.Delete();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void Debug(string message) => Write(LogLevelKind.Debug, message);

    public static void Info(string message) => Write(LogLevelKind.Info, message);

    public static void Warn(string message, Exception? ex = null) => Write(LogLevelKind.Warning, Append(message, ex));

    public static void Error(string message, Exception? ex = null) => Write(LogLevelKind.Error, Append(message, ex));

    public static ILogger CreateLibraryLogger(string category) => new LibraryLogger(category);

    private static string Append(string message, Exception? ex) => ex switch
    {
        null => message,
        Ipatool.IpatoolException engine => $"{message} ({engine.Kind})",
        _ => $"{message}{Environment.NewLine}{ex}",
    };

    // Defense in depth for third-party diagnostic text. Callers must still omit secrets.
    internal static string Redact(string message) =>
        Address.Replace(SensitiveLine.Replace(message, "[redacted]"), "[email]");

    private static void Write(LogLevelKind level, string message)
    {
        message = Redact(message);
        var entry = new LogEntry(DateTimeOffset.Now, level, message);
        if (_directory is not null)
        {
            lock (Gate)
            {
                try
                {
                    var file = Path.Combine(_directory, $"Perenos-{entry.Time:yyyyMMdd}.log");
                    File.AppendAllText(file, $"{entry.Time:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}", Encoding.UTF8);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        EntryWritten?.Invoke(entry);
    }

    /// <summary>Routes Netimobiledevice diagnostics into the app log (warnings and above only).</summary>
    private sealed class LibraryLogger(string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var text = $"{category}: {formatter(state, exception)}";
            if (logLevel >= LogLevel.Error)
                Error(text, exception);
            else
                Warn(text, exception);
        }
    }
}
