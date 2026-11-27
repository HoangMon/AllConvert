using System.Collections.Concurrent;

namespace AllConvert.Core.Services;

public sealed record DiagnosticEntry(DateTime Timestamp, string Level, string Message)
{
    public override string ToString() => $"[{Timestamp:HH:mm:ss.fff}] [{Level}] {Message}";
}

public sealed class DiagnosticsLogger
{
    public static DiagnosticsLogger Instance { get; } = new();

    private readonly ConcurrentQueue<DiagnosticEntry> _entries = new();
    private readonly object _fileLock = new();
    private readonly string _logFilePath;
    private const int MaxEntries = 1000;

    private DiagnosticsLogger()
    {
        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AllConvert",
            "Logs");
        Directory.CreateDirectory(logDir);
        _logFilePath = Path.Combine(logDir, $"AllConvert_{DateTime.Now:yyyyMMdd}.log");
    }

    public string LogFilePath => _logFilePath;

    public IReadOnlyList<DiagnosticEntry> GetEntries() => _entries.ToArray();

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message) => Write("ERROR", message);

    public void Clear()
    {
        while (_entries.TryDequeue(out _)) { }
        Cleared?.Invoke(this, EventArgs.Empty);
    }

    private void Write(string level, string message)
    {
        var entry = new DiagnosticEntry(DateTime.Now, level, message);
        _entries.Enqueue(entry);
        while (_entries.Count > MaxEntries && _entries.TryDequeue(out _)) { }

        lock (_fileLock)
        {
            try
            {
                File.AppendAllText(_logFilePath, entry + Environment.NewLine);
            }
            catch
            {
                // Ignore disk logging failures
            }
        }

        try
        {
            Console.WriteLine(entry.ToString());
        }
        catch
        {
            // Ignore detached stdout
        }

        EntryLogged?.Invoke(this, entry);
    }

    public event EventHandler<DiagnosticEntry>? EntryLogged;
    public event EventHandler? Cleared;
}
