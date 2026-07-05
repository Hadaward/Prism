namespace Prism.Logger;

/// <summary>
/// Provides convenience formatting helpers for <see cref="ILogger"/>.
/// </summary>
public static class LoggerExtensions
{
    /// <summary>Formats and writes a trace-level message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Trace(this ILogger logger, string message, params object?[] args) =>
        logger.Trace(Format(message, args));

    /// <summary>Formats and writes a debug-level message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Debug(this ILogger logger, string message, params object?[] args) =>
        logger.Debug(Format(message, args));

    /// <summary>Formats and writes an informational message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Info(this ILogger logger, string message, params object?[] args) =>
        logger.Info(Format(message, args));

    /// <summary>Formats and writes a warning message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Warn(this ILogger logger, string message, params object?[] args) =>
        logger.Warn(Format(message, args));

    /// <summary>Formats and writes an error message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Error(this ILogger logger, string message, params object?[] args) =>
        logger.Error(Format(message, args));

    /// <summary>Formats and writes a fatal message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Fatal(this ILogger logger, string message, params object?[] args) =>
        logger.Fatal(Format(message, args));

    /// <summary>Formats and writes a trace-level exception message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="exception">The exception to append to the log message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Trace(this ILogger logger, Exception exception, string message, params object?[] args) =>
        logger.Trace(FormatException(exception, message, args));

    /// <summary>Formats and writes a warning exception message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="exception">The exception to append to the log message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Warn(this ILogger logger, Exception exception, string message, params object?[] args) =>
        logger.Warn(FormatException(exception, message, args));

    /// <summary>Formats and writes an error exception message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="exception">The exception to append to the log message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Error(this ILogger logger, Exception exception, string message, params object?[] args) =>
        logger.Error(FormatException(exception, message, args));

    /// <summary>Formats and writes a fatal exception message.</summary>
    /// <param name="logger">The logger that receives the message.</param>
    /// <param name="exception">The exception to append to the log message.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">Values used to format <paramref name="message"/>.</param>
    public static void Fatal(this ILogger logger, Exception exception, string message, params object?[] args) =>
        logger.Fatal(FormatException(exception, message, args));

    /// <summary>Formats a message using invariant culture.</summary>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">The format arguments.</param>
    /// <returns>The formatted message.</returns>
    private static string Format(string message, object?[] args) =>
        args.Length == 0 ? message : string.Format(System.Globalization.CultureInfo.InvariantCulture, message, args);

    /// <summary>Formats a message and appends exception details.</summary>
    /// <param name="exception">The exception to append.</param>
    /// <param name="message">The composite format string.</param>
    /// <param name="args">The format arguments.</param>
    /// <returns>The formatted message followed by the exception.</returns>
    private static string FormatException(Exception exception, string message, object?[] args) =>
        $"{Format(message, args)}{Environment.NewLine}{exception}";
}
