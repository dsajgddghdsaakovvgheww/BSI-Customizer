namespace ForgeX.Models;

public enum LogLevel { Info, Ok, Warn, Error }

public sealed class LogEntry
{
    public DateTime Time { get; init; } = DateTime.Now;
    public LogLevel Level { get; init; }
    public string Source { get; init; } = "";
    public string Message { get; init; } = "";

    public string TimeLabel => Time.ToString("HH:mm:ss");
    public string LevelLabel => Level switch
    {
        LogLevel.Ok => "OK",
        LogLevel.Warn => "WARN",
        LogLevel.Error => "ERR",
        _ => "INFO",
    };
}
