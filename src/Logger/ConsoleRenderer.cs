using Spectre.Console;

namespace Prism.Logger;

/// <summary>
/// Serializes console writes used by Prism's logger.
/// </summary>
public static class ConsoleRenderer
{
    private static readonly Lock Gate = new();

    /// <summary>
    /// Writes escaped Spectre.Console markup as one synchronized line.
    /// </summary>
    /// <param name="markup">The markup string to write.</param>
    public static void WriteMarkup(string markup)
    {
        lock (Gate)
        {
            AnsiConsole.Markup(markup);
            AnsiConsole.WriteLine();
        }
    }

    /// <summary>
    /// Writes a plain text line to the console.
    /// </summary>
    /// <param name="text">The text to write.</param>
    public static void WriteLine(string text) => WriteMarkup(Markup.Escape(text));
}
