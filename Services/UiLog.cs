using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Logging;

namespace eFootballProgressionPlanner.Services;

/// <summary>
/// Avalonia log sink: writes UI warnings and errors (broken bindings, layout/visual problems)
/// to <c>logs\ui_yyyyMMdd.log</c> next to the crash logs. Without it they go to Trace, which
/// nobody sees, and a broken binding just shows as a blank field.
/// Each distinct message is written once per run, files are capped in size, and logs older
/// than <see cref="KeepDays"/> days are deleted at startup.
/// </summary>
public sealed class UiLog : ILogSink
{
    /// <summary>Default retention; the Settings window can change it (LogRetentionDays).</summary>
    public const int KeepDays = 14;
    public const long MaxFileBytes = 2 * 1024 * 1024;

    readonly LogEventLevel _minLevel;
    readonly string _dir;
    readonly HashSet<string> _seen = new();
    readonly object _gate = new();
    bool _capped;

    public UiLog(LogEventLevel minLevel = LogEventLevel.Warning, string? directory = null, int keepDays = KeepDays)
    {
        _minLevel = minLevel;
        _dir = directory ?? CrashLog.LogDirectory;
        DeleteOldLogs(_dir, keepDays);
    }

    public string CurrentPath => Path.Combine(_dir, $"ui_{DateTime.Now:yyyyMMdd}.log");

    public bool IsEnabled(LogEventLevel level, string area) => level >= _minLevel;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate) =>
        Log(level, area, source, messageTemplate, Array.Empty<object?>());

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate,
        params object?[] propertyValues)
    {
        if (!IsEnabled(level, area)) return;
        try
        {
            var message = Format(messageTemplate, propertyValues);
            var key = $"{level}|{area}|{message}";
            lock (_gate)
            {
                if (_capped || !_seen.Add(key)) return;
                Directory.CreateDirectory(_dir);
                var path = CurrentPath;
                if (File.Exists(path) && new FileInfo(path).Length > MaxFileBytes)
                {
                    File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss} [Log capped at {MaxFileBytes / 1024 / 1024} MB]{Environment.NewLine}");
                    _capped = true;
                    return;
                }
                var src = source == null ? "" : $" ({source.GetType().Name})";
                File.AppendAllText(path,
                    $"{DateTime.Now:HH:mm:ss} {level} [{area}]{src} {message}{Environment.NewLine}",
                    NoBom);
            }
        }
        catch
        {
            // logging must never break the UI
        }
    }

    static readonly Encoding NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    static readonly Regex Placeholder = new(@"\{[^{}]+\}", RegexOptions.Compiled);

    /// <summary>Fills Avalonia's "{Name}" placeholders with the values in order.</summary>
    public static string Format(string template, object?[] values)
    {
        int i = 0;
        var text = Placeholder.Replace(template, m => i < values.Length ? values[i++]?.ToString() ?? "null" : m.Value);
        // One line per entry; drop NUL padding and other control characters some native messages carry
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c == '\0') continue;
            sb.Append(char.IsControl(c) ? ' ' : c);
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>Deletes crash_* and ui_* logs older than <paramref name="keepDays"/> days; returns how many.</summary>
    public static int DeleteOldLogs(string dir, int keepDays)
    {
        int n = 0;
        try
        {
            if (!Directory.Exists(dir)) return 0;
            var cutoff = DateTime.Now.AddDays(-Math.Clamp(keepDays, 1, 365));
            foreach (var f in Directory.EnumerateFiles(dir, "*.*"))
            {
                var name = Path.GetFileName(f);
                if ((name.StartsWith("ui_") || name.StartsWith("crash_")) && File.GetLastWriteTime(f) < cutoff)
                {
                    File.Delete(f);
                    n++;
                }
            }
        }
        catch
        {
            // ignore
        }
        return n;
    }
}
