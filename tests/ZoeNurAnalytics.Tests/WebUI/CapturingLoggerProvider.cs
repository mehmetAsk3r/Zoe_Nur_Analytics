using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace ZoeNurAnalytics.Tests.WebUI;

/// <summary>
/// F8.2-B · Testte üretilen bütün günlük kayıtlarını (kategori, düzey, biçimlenmiş mesaj ve istisnanın TAM metni) toplar.
/// Hassas bilgi sızıntısı testleri bu metinlerde arama yapar. Mock kütüphanesi yok.
/// </summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _entries = new();

    public IReadOnlyList<string> Entries => _entries.ToArray();

    /// <summary>Bütün kayıtlar tek metin (istisna yığınları dahil).</summary>
    public string AllText => string.Join(Environment.NewLine, _entries);

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _entries);

    public void Dispose() { }

    private sealed class Logger(string category, ConcurrentQueue<string> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            entries.Enqueue($"{logLevel} {category}: {formatter(state, exception)}{(exception is null ? "" : Environment.NewLine + exception)}");
    }
}
