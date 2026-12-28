using System;
using System.Collections.Generic;

namespace Nindoryu.Core.Logging
{
    public enum LogLevel
    {
        Debug = 0,
        Info = 1,
        Warning = 2,
        Error = 3
    }

    public readonly struct LogEntry
    {
        public LogLevel Level { get; }
        public string Category { get; }
        public string Message { get; }

        public LogEntry(LogLevel level, string category, string message)
        {
            Level = level;
            Category = category ?? "General";
            Message = message ?? string.Empty;
        }

        public override string ToString()
        {
            return "[" + Level + "][" + Category + "] " + Message;
        }
    }

    public interface IGameLogger
    {
        void Log(LogLevel level, string category, string message);
    }

    public static class GameLoggerExtensions
    {
        public static void Debug(this IGameLogger logger, string category, string message) => logger.Log(LogLevel.Debug, category, message);
        public static void Info(this IGameLogger logger, string category, string message) => logger.Log(LogLevel.Info, category, message);
        public static void Warn(this IGameLogger logger, string category, string message) => logger.Log(LogLevel.Warning, category, message);
        public static void Error(this IGameLogger logger, string category, string message) => logger.Log(LogLevel.Error, category, message);
    }

    public sealed class NullGameLogger : IGameLogger
    {
        public static readonly NullGameLogger Instance = new NullGameLogger();
        public void Log(LogLevel level, string category, string message) { }
    }

    public sealed class InMemoryGameLogger : IGameLogger
    {
        private readonly List<LogEntry> _entries = new List<LogEntry>();
        public IReadOnlyList<LogEntry> Entries => _entries;

        public void Log(LogLevel level, string category, string message)
        {
            _entries.Add(new LogEntry(level, category, message));
        }

        public void Clear() => _entries.Clear();
    }
}
