using NanoStarControl.Services;

namespace NanoStarControl.Core;

public static class GlobalExceptionHandler
{
    // 初始化防线
    public static void Initialize()
    {
        // 1. 拦截普通线程引发的全局未捕获异常
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            var ex = e.ExceptionObject as Exception;
            HandleException("AppDomain_Unhandled", ex);
        };

        // 2. 拦截 Task 异步任务引发的未观察到的异常 (最常见的闪退元凶)
        TaskScheduler.UnobservedTaskException += (sender, e) =>
        {
            HandleException("Task_Unobserved", e.Exception);
            e.SetObserved(); // 标记为已观察，阻止 App 闪退！
        };
    }

    private static void HandleException(string source, Exception? ex)
    {
        if (ex == null) return;

        var message = ex.Message;
        var stackTrace = ex.StackTrace ?? "No Stack Trace";

        // 异步写入 SQLite 数据库
        LogService.Fatal($"[{source}] {message}", stackTrace);

        // 在主线程弹出错误提示框
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Application.Current?.MainPage != null)
            {
                await Application.Current.MainPage.DisplayAlert(
                    "系统发生异常 ⚠️",
                    $"错误原因：\n{message}\n\n详细信息已写入系统日志，请前往日志模块查看。",
                    "尝试继续运行"
                );
            }
        });
    }
}