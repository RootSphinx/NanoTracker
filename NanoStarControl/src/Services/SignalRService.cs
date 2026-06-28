using System.Diagnostics;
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
            BroadcastState(HubConnectionState.Disconnected);
            await Task.CompletedTask;
        };

        _hubConnection.Reconnecting += async (error) =>
        {
            BroadcastState(HubConnectionState.Reconnecting);
            await Task.CompletedTask;
        };

        _hubConnection.Reconnected += async (connectionId) =>
        {
            BroadcastState(HubConnectionState.Connected);
            await ReportCapabilitiesAsync();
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
        }
        catch (Exception)
        {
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
            await _hubConnection.InvokeAsync("RespondToServer", payload);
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
            Debug.WriteLine($"[SignalRService] Handshake sent: {actions.Count} modules registered, fcm_token={(string.IsNullOrEmpty(fcmToken) ? "absent" : "present")}");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[SignalRService] Handshake failed: {ex.Message}");
        }
    }
}