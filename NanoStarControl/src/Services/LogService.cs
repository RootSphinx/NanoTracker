namespace NanoStarControl.Services;

/// <summary>
/// 统一日志服务 —— 封装 DatabaseService.InsertLogAsync，提供静态 Default 快速调用。
/// </summary>
public class LogService
{
    private readonly DatabaseService _db;

    public LogService(DatabaseService db) => _db = db;

    // ========== 静态入口 ==========

    public static LogService? Default { get; private set; }

    public static void Initialize(LogService instance) => Default = instance;

    // ========== 便捷静态方法 ==========

    public static void Info(string message, string stackTrace = "")
        => Default?._db.InsertLogAsync("Info", message, stackTrace);

    public static void Warn(string message, string stackTrace = "")
        => Default?._db.InsertLogAsync("Warning", message, stackTrace);

    public static void Error(string message, string stackTrace = "")
        => Default?._db.InsertLogAsync("Error", message, stackTrace);

    public static void Fatal(string message, string stackTrace = "")
        => Default?._db.InsertLogAsync("Fatal", message, stackTrace);

    // 异常直接传入
    public static void Error(Exception ex, string? prefix = null)
    {
        var msg = prefix != null ? $"{prefix}: {ex.Message}" : ex.Message;
        Default?._db.InsertLogAsync("Error", msg, ex.StackTrace ?? "");
    }

    public static void Fatal(Exception ex, string? prefix = null)
    {
        var msg = prefix != null ? $"{prefix}: {ex.Message}" : ex.Message;
        Default?._db.InsertLogAsync("Fatal", msg, ex.StackTrace ?? "");
    }
}
