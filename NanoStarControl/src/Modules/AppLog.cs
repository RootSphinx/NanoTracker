using SQLite;

namespace NanoStarControl.Models;

[Table("AppLogs")]
public class AppLog
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public long Timestamp { get; set; }

    // 日志级别：Info, Warning, Error, Fatal
    public string Level { get; set; } = "Info";

    public string Message { get; set; } = string.Empty;

    // 存储完整的异常调用栈
    public string StackTrace { get; set; } = string.Empty;

    // 供 UI 绑定的只读属性
    [Ignore]
    public string TimeString => DateTimeOffset.FromUnixTimeMilliseconds(Timestamp).ToLocalTime().ToString("MM-dd HH:mm:ss");
    
    [Ignore]
    public Color LevelColor => Level switch
    {
        "Error" or "Fatal" => Color.FromArgb("#CC6666"), // 红色
        "Warning" => Color.FromArgb("#E6C07B"), // 黄色
        _ => Color.FromArgb("#A9B7C6") // 默认灰色
    };
}