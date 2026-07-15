using System.Diagnostics;
using System.Threading;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;
using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Core;
using NanoStarControl.Messages;

namespace NanoStarControl.Services;

public class SignalRService(MessageRouter router, AppConfig appConfig)
{
    private HubConnection? _hubConnection;
    private int _reconnectAttempt;
    private Stopwatch _connectTimer = new();
    private bool _skipWarningLogged;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1); // 防止 Start/Stop/Reconnect 并发
    private bool _disposeRequested;
    private CancellationTokenSource? _reconnectCts;
    private bool _reconnectLoopRunning;
    private string _lastServerUrl = string.Empty;
    private string _lastToken = string.Empty;

    // 暴露当前状态，供页面刚打开时同步读取
    public HubConnectionState CurrentState => _hubConnection?.State ?? HubConnectionState.Disconnected;

    public async Task StartAsync(string serverUrl, string token)
    {
        _disposeRequested = false;
        _lastServerUrl = serverUrl;
        _lastToken = token;

        await _lifecycleLock.WaitAsync();
        try
        {
            if (_hubConnection != null)
            {
                LogService.Warn($"StartAsync skipped: already connected or connecting (state={_hubConnection.State})");
                return;
            }

            // ============ 连接前诊断日志 ============
            var fullUrl = $"{serverUrl}/ws/app/?token={token}";
            LogService.Info($"⏳ SignalR connecting to: {serverUrl}/ws/app/");
            LogService.Info($"   DeviceId: {appConfig.DeviceId}");
            LogService.Info($"   Token present: {!string.IsNullOrEmpty(token)}, Token preview: {(token.Length > 6 ? token[..6] + "..." : "(empty)")}");
            LogService.Info($"   FcmToken present: {!string.IsNullOrEmpty(appConfig.FcmToken)}");
            LogService.Info($"   Registered modules: [{string.Join(", ", router.GetRegisteredActions())}]");
            LogService.Info($"   Transport: WebSockets (SkipNegotiation=true)");

            // ============ 构建连接 ============
            // SkipNegotiation=true: 跳过 HTTP POST /negotiate，直接 WebSocket
            // 因为 Django Channels 没有 SignalR negotiate 端点
            _hubConnection = new HubConnectionBuilder()
                .WithUrl(fullUrl, options =>
                {
                    options.SkipNegotiation = true;
                    options.Transports = HttpTransportType.WebSockets;
                })
                .WithAutomaticReconnect([
                    TimeSpan.Zero,
                    TimeSpan.FromSeconds(2),
                    TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(30)
                ])
                .ConfigureLogging(logging =>
                {
                    // 将 SignalR 内部日志路由到 LogService
                    logging.SetMinimumLevel(LogLevel.Debug);
                    logging.AddProvider(new SignalRLogProvider());
                })
                .Build();

            _hubConnection.KeepAliveInterval = TimeSpan.FromSeconds(15);
            _hubConnection.ServerTimeout = TimeSpan.FromSeconds(30);

            // ============ 生命周期钩子 ============

            _hubConnection.Closed += async (error) =>
            {
                _reconnectAttempt = 0;
                if (error != null)
                {
                    var detail = UnwrapException(error);
                    LogService.Warn($"SignalR 连接关闭: {detail.type}: {detail.message}", detail.stack);
                }
                else
                {
                    LogService.Info("SignalR 连接正常关闭 (无错误)");
                }

                // 清理已失效的连接对象，释放 _hubConnection 引用
                await TryDisposeConnection();
                _hubConnection = null;

                BroadcastState(HubConnectionState.Disconnected);

                // 非显式关闭时启动后台无限重连
                if (!_disposeRequested)
                    _ = BackgroundReconnectLoop();
            };

            _hubConnection.Reconnecting += async (error) =>
            {
                _reconnectAttempt++;
                if (error != null)
                {
                    var detail = UnwrapException(error);
                    LogService.Warn($"SignalR 重连中 (第{_reconnectAttempt}次): {detail.type}: {detail.message}");
                }
                else
                {
                    LogService.Info($"SignalR 重连中 (第{_reconnectAttempt}次)...");
                }
                BroadcastState(HubConnectionState.Reconnecting);
                await Task.CompletedTask;
            };

            _hubConnection.Reconnected += async (connectionId) =>
            {
                LogService.Info($"SignalR 重连成功 ✅ (第{_reconnectAttempt}次), connectionId={connectionId ?? "?"}");
                _reconnectAttempt = 0;
                BroadcastState(HubConnectionState.Connected);
                await ReportCapabilitiesAsync();
                await RequestConfigSyncAsync();
            };

            // 监听服务端指令
            _hubConnection.On<string>("ReceiveCommand", async (jsonMessage) =>
            {
                LogService.Info($"📩 ReceiveCommand: {Truncate(jsonMessage, 200)}");
                try
                {
                    var resultPayload = await router.RouteMessageAsync(jsonMessage);
                    if (resultPayload != null)
                    {
                        var resultJson = System.Text.Json.JsonSerializer.Serialize(resultPayload);
                        LogService.Info($"📤 RespondToServer: {Truncate(resultJson, 200)}");
                        await _hubConnection.SendAsync("RespondToServer", resultPayload);
                    }
                }
                catch (Exception ex)
                {
                    LogService.Error(ex, "ReceiveCommand handler failed");
                }
            });

            // ============ 发起连接 ============
            try
            {
                _connectTimer.Restart();
                await _hubConnection.StartAsync();
                _connectTimer.Stop();

                LogService.Info($"SignalR 连接成功 ✅ (耗时 {_connectTimer.ElapsedMilliseconds}ms, "
                              + $"connectionId={_hubConnection.ConnectionId})");
                BroadcastState(HubConnectionState.Connected);
                await ReportCapabilitiesAsync();
                await RequestConfigSyncAsync();
            }
            catch (Exception ex)
            {
                _connectTimer.Stop();
                var detail = UnwrapException(ex);
                LogService.Error($"SignalR 连接失败 ❌ (耗时 {_connectTimer.ElapsedMilliseconds}ms): "
                               + $"{detail.type}: {detail.message}", detail.stack);

                BroadcastState(HubConnectionState.Disconnected);

                // 连接失败时清理，允许重试
                await TryDisposeConnection();
                _hubConnection = null;

                // 非显式关闭时启动后台重连
                if (!_disposeRequested)
                    _ = BackgroundReconnectLoop();
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    private void BroadcastState(HubConnectionState state)
    {
        LogService.Info($"SignalR 状态变更: {state}");
        if (state == HubConnectionState.Connected)
            _skipWarningLogged = false; // 重连成功后恢复跳过日志
        WeakReferenceMessenger.Default.Send(new ConnectionStateMessage(state));
    }

    public async Task StopAsync()
    {
        _disposeRequested = true;
        _reconnectCts?.Cancel();

        await _lifecycleLock.WaitAsync();
        try
        {
            LogService.Info("SignalR 正在断开...");
            if (_hubConnection != null)
            {
                await _hubConnection.StopAsync();
                await _hubConnection.DisposeAsync();
                _hubConnection = null;
            }
            LogService.Info("SignalR 已断开");
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    // 公开发送方法，供 ViewModel 或其他服务主动向服务器推送 Payload
    public async Task SendToServerAsync(object payload)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            var json = System.Text.Json.JsonSerializer.Serialize(payload);
            // 只记录 action 名，避免高频日志刷屏
            var action = ExtractAction(json);
            LogService.Info($"📤 Send: {action}");
            await _hubConnection.SendAsync("RespondToServer", payload);
        }
        else
        {
            if (!_skipWarningLogged)
            {
                LogService.Warn($"SendToServerAsync 跳过: 未连接 (state={_hubConnection?.State})");
                _skipWarningLogged = true;
            }
        }
    }

    // 连接/重连成功后向服务器报告当前设备加载的模块清单
    private async Task ReportCapabilitiesAsync()
    {
        try
        {
            var actions = router.GetRegisteredActions();
            var fcmToken = appConfig.FcmToken;
            await SendToServerAsync(new
            {
                action = "DEVICE_HANDSHAKE",
                device_id = appConfig.DeviceId,
                active_modules = actions,
                fcm_token = string.IsNullOrEmpty(fcmToken) ? null : fcmToken,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
            LogService.Info($"Handshake sent: {actions.Count} modules registered, "
                          + $"fcm_token={(string.IsNullOrEmpty(fcmToken) ? "absent" : "present")}");
        }
        catch (Exception ex)
        {
            var detail = UnwrapException(ex);
            LogService.Warn($"Handshake failed: {detail.type}: {detail.message}", detail.stack);
        }
    }

    // 握手完成后主动拉取最新配置
    private async Task RequestConfigSyncAsync()
    {
        try
        {
            await SendToServerAsync(new
            {
                action = "REQUEST_SYNC_CONFIG",
                request_id = $"req_sync_{Guid.NewGuid():N}"[..16],
                last_modified = appConfig.ConfigLastModified,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
            LogService.Info($"Config sync requested, last_modified={appConfig.ConfigLastModified}");
        }
        catch (Exception ex)
        {
            var detail = UnwrapException(ex);
            LogService.Warn($"Config sync request failed: {detail.type}: {detail.message}", detail.stack);
        }
    }

    // ===================== 工具方法 =====================

    /// <summary>
    /// 递归展开 AggregateException，提取最内层错误信息
    /// </summary>
    private static (string type, string message, string stack) UnwrapException(Exception ex)
    {
        var sb = new System.Text.StringBuilder();
        var current = ex;
        while (current is AggregateException agg && agg.InnerExceptions.Count == 1)
            current = agg.InnerExceptions[0]!;

        // 收集完整异常链
        var chain = current;
        while (chain != null)
        {
            sb.AppendLine($"[{chain.GetType().Name}] {chain.Message}");
            if (chain.StackTrace != null)
                sb.AppendLine(chain.StackTrace);
            chain = chain.InnerException;
        }

        return (current.GetType().Name, current.Message, sb.ToString());
    }

    private static string ExtractAction(string json)
    {
        // 轻量提取 "action" 字段，避免完整反序列化
        const string key = "\"action\":\"";
        var idx = json.IndexOf(key, StringComparison.Ordinal);
        if (idx < 0) return Truncate(json, 60);
        var start = idx + key.Length;
        var end = json.IndexOf('"', start);
        return end > start ? json[start..end] : "?";
    }

    private static string Truncate(string value, int maxLen)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return value.Length <= maxLen ? value : value[..maxLen] + "...";
    }

    private async Task TryDisposeConnection()
    {
        try
        {
            if (_hubConnection != null)
            {
                await _hubConnection.DisposeAsync();
            }
        }
        catch (Exception ex)
        {
            LogService.Warn($"Dispose connection failed: {ex.Message}");
        }
    }

    /// <summary>
    /// 后台无限重连循环：指数退避 5s→10s→20s→40s→80s→160s→300s（封顶）
    /// 成功连接后自动退出；显式 StopAsync 时取消。
    /// </summary>
    private async Task BackgroundReconnectLoop()
    {
        if (_reconnectLoopRunning) return;
        _reconnectLoopRunning = true;

        try
        {
            _reconnectCts?.Cancel();
            _reconnectCts = new CancellationTokenSource();
            var token = _reconnectCts.Token;

            int attempt = 0;
            while (!token.IsCancellationRequested && !_disposeRequested)
            {
                attempt++;
                int delaySeconds = Math.Min(5 * (int)Math.Pow(2, Math.Min(attempt - 1, 6)), 300);

                LogService.Info($"后台重连: 第 {attempt} 次，{delaySeconds}s 后尝试...");

                try { await Task.Delay(TimeSpan.FromSeconds(delaySeconds), token); }
                catch (OperationCanceledException) { break; }

                try
                {
                    await StartAsync(_lastServerUrl, _lastToken);
                    LogService.Info($"后台重连成功 ✅ (第 {attempt} 次)");
                    return; // StartAsync 成功后会设置 _hubConnection 并广播 Connected
                }
                catch (Exception ex)
                {
                    LogService.Warn($"后台重连第 {attempt} 次失败: {ex.Message}");
                }
            }
        }
        finally
        {
            _reconnectLoopRunning = false;
        }
    }
}


/// <summary>
/// 将 SignalR 内部日志桥接到 LogService
/// </summary>
internal class SignalRLogProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName)
        => new SignalRInternalLogger(categoryName);

    public void Dispose() { }
}

internal class SignalRInternalLogger(string category) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        var msg = $"[SignalR:{category}] {formatter(state, exception)}";
        if (exception != null)
            msg += $" | Exception: {exception.GetType().Name}: {exception.Message}";

        switch (logLevel)
        {
            case LogLevel.Trace:
            case LogLevel.Debug:
            case LogLevel.Information:
                LogService.Info(msg);
                break;
            case LogLevel.Warning:
                LogService.Warn(msg);
                break;
            case LogLevel.Error:
            case LogLevel.Critical:
                LogService.Error(msg, exception?.StackTrace ?? "");
                break;
        }
    }
}