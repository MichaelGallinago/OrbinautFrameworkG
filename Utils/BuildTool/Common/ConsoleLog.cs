namespace BuildTool.Common;

public static class ConsoleLog
{
    private static readonly Lock ConsoleLock = new();

    public static void Error(string prefix, string message)
    {
        lock (ConsoleLock)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Error.WriteLine($"[{prefix}] Error: {message}");
            Console.ResetColor();
        }
    }

    public static void Warning(string message)
    {
        lock (ConsoleLock)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(message);
            Console.ResetColor();
        }
    }

    public static void Step(string message)
    {
        lock (ConsoleLock)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(message);
            Console.ResetColor();
        }
    }

    public static void Success(string message)
    {
        lock (ConsoleLock)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine(message);
            Console.ResetColor();
        }
    }

    public static void Banner(string title, IReadOnlyList<(string Key, string Value)> rows)
    {
        lock (ConsoleLock)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("==========================================================");
            Console.WriteLine($" {title}");
            foreach ((string key, string value) in rows) Console.WriteLine($" {key,-10} {value}");

            Console.WriteLine("==========================================================");
            Console.ResetColor();
        }
    }
}
