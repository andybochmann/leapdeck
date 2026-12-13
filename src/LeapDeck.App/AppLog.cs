using System.Globalization;
using System.IO;

namespace LeapDeck.App;

/// <summary>A plain text log, replaced at each start. Safe to write from any thread.</summary>
public sealed class AppLog : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly Lock _gate = new();

    public AppLog(string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        _writer = new StreamWriter(filePath, append: false) { AutoFlush = true };
    }

    public void Write(string message)
    {
        lock (_gate)
            _writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}"));
    }

    public void Dispose()
    {
        lock (_gate)
            _writer.Dispose();
    }
}
