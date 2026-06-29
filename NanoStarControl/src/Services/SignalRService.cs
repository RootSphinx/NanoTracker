using Microsoft.AspNetCore.SignalR.Client;
using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Core;
using NanoStarControl.Messages;

namespace NanoStarControl.Services;

public class SignalRService(MessageRouter router, AppConfig appConfig)
{
    private HubConnection? _hubConnection;

    // 暴露当前状态，供页面刚打开时同步读取
    public HubConnectionState CurrentState => _hubConnection?.State ?? HubConnectionState.Disconnected;

    public async Task StartAsync(string serverUrl, string token)
    {
        if (_hubConnection != null) return;

        _hubConnection = new HubConnectionBuilder()
            .WithUrl($"{serverUrl}/ws/app/?token={token}")
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)])
            .Build();

        _hubConnection.KeepAliveInterval = TimeSpan.FromSeconds(15);
        _hubConnection.ServerTimeout = TimeSpan.FromSeconds(30);

        // --- 注册生命周期钩子并广播状态 ---
        _hubConnection.Closed += async (error) =>
        {
            LogService.Warn($"SignalR connection closed{(error != null ? $": {error.Message}" : "")}");
            BroadcastState(HubConnectionState.Disconnected);
            await Task.CompletedTask;
        };

        _hubConnection.Reconnecting += async (error) =>
        {
            LogService.Info($"SignalR reconnecting{(error != null ? $": {error.Message}" : "")}");
            BroadcastState(HubConnectionState.Reconnecting);
            await Task.CompletedTask;
        };

        _hubConnection.Reconnected += async (connectionId) =>
        {
            LogService.Info($"SignalR reconnected, connectionId: {connectionId}");
            BroadcastState(HubConnectionState.Connected);
            await ReportCapabilitiesAsync();
            await RequestConfigSyncAsync();
        };

        // 监听服务端指令
        _hubConnection.On<string>("ReceiveCommand", async (jsonMessage) => 
        {
            var resultPayload = await router.RouteMessageAsync(jsonMessage);
            if (resultPayload != null)
            {
                await _hubConnection.InvokeAsync("RespondToServer", resultPayload);
            }
        });

        try
        {
            await _hubConnection.StartAsync();
            BroadcastState(HubConnectionState.Connected); // 首次连接成功广播
            await ReportCapabilitiesAsync();
            await RequestConfigSyncAsync();
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "SignalR StartAsync failed");
            BroadcastState(HubConnectionState.Disconnected);
        }
    }

    private void BroadcastState(HubConnectionState state)
    {
        // 向整个 App 广播当前连接状态
        WeakReferenceMessenger.Default.Send(new ConnectionStateMessage(state));
    }

    public async Task StopAsync() => await _hubConnection?.StopAsync()!;

    // 公开发送方法，供 ViewModel 或其他服务主动向服务器推送 Payload
    public async Task SendToServerAsync(object payload)
    {
        if (_hubConnection?.State == HubConnectionState.Connected)
        {
            await _hubConnection.InvokeAsync("RespondToServer", payload);
        }
        else
        {
            LogService.Warn($"SendToServerAsync skipped: not connected (state={_hubConnection?.State})");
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
            LogService.Info($"Handshake sent: {actions.Count} modules registered, fcm_token={(string.IsNullOrEmpty(fcmToken) ? "absent" : "present")}");
        }
        catch (Exception ex)
        {
            LogService.Warn($"Handshake failed: {ex.Message}");
        }
    }

    // 握手完成后主动拉取最新配置，服务器异步通过 ReceiveCommand 以 UPDATE_CONFIG（#2）响应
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
            LogService.Warn($"Config sync request failed: {ex.Message}");
        }
    }
}