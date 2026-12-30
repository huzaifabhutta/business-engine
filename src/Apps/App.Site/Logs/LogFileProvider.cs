using Microsoft.Extensions.Logging;

namespace App.Site.Logs;

/// <summary>Writes one line of JSON for each thing that happened, so that support can search them.</summary>
/// <param name="folder">Where the files are.</param>
/// <param name="time">The clock.</param>
/// <param name="errors">Counts the errors.</param>
internal sealed class LogFileProvider(string folder, TimeProvider time, ErrorCounter errors) : ILoggerProvider, ISupportExternalScope
{
    private readonly LogFiles _files = new(folder, time);
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose() => _files.Dispose();

    private sealed class FileLogger(LogFileProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => owner._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var fields = new Dictionary<string, object?>();
            owner._scopes.ForEachScope((scope, all) => Add(scope, all), fields);
            Add(state, fields);
            if (logLevel >= LogLevel.Error) owner.CountError();
            owner._files.Add(LogLine.Create(time: owner.Now, logLevel, category, formatter(state, exception), fields, exception));
        }

        private static void Add(object? source, Dictionary<string, object?> fields)
        {
            if (source is not IEnumerable<KeyValuePair<string, object?>> pairs) return;
            foreach (var (name, value) in pairs.Where(p => p.Key != "{OriginalFormat}")) fields[name] = value;
        }
    }

    private DateTimeOffset Now => time.GetUtcNow();

    private void CountError() => errors.Add();
}
