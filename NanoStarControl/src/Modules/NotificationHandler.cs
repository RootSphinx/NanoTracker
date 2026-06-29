using System.Text.Json;
using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Interfaces;
using NanoStarControl.Messages;
using NanoStarControl.Models;
using NanoStarControl.Services;

namespace NanoStarControl.Modules;

// 处理服务器下发的 SHOW_NOTIFICATION 指令
// 单一职责：渲染本地通知 + 广播 NewVisitorArrivedMessage，绝不碰 SQLite
public class NotificationHandler : IActionHandler
{
    public string ActionName => "SHOW_NOTIFICATION";

    public Task<object?> ExecuteAsync(string requestId, JsonElement requestData)
    {
        try
        {
            string title = "提醒";
            string body = string.Empty;
            string visitorIp = string.Empty;
            double distance = 0;
            var comment = string.Empty;

            if (requestData.TryGetProperty("title", out var titleElement))
                title = titleElement.GetString() ?? title;

            if (requestData.TryGetProperty("body", out var bodyElement))
                body = bodyElement.GetString() ?? body;

            if (requestData.TryGetProperty("visitor_ip", out var ipElement))
                visitorIp = ipElement.GetString() ?? visitorIp;

            if (requestData.TryGetProperty("distance", out var distElement) &&
                distElement.ValueKind == JsonValueKind.Number)
                distance = distElement.GetDouble();

            if (requestData.TryGetProperty("comment", out var commentElement))
                comment = commentElement.GetString() ?? string.Empty;

            // 优先使用服务器下发的 timestamp，缺失时退回到本地时间
            long timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (requestData.TryGetProperty("timestamp", out var tsElement) &&
                tsElement.ValueKind == JsonValueKind.Number)
                timestamp = tsElement.GetInt64();

            var record = new VisitorRecord
            {
                RequestId = requestId,
                IpAddress = visitorIp,
                Distance = distance,
                Timestamp = timestamp,
                IsSuccess = true,
                Comment = comment
            };

            // 1. 弹出本地通知（跨平台：MAUI DisplayAlert 兜底）
            MainThread.BeginInvokeOnMainThread(async () =>
            {
                if (Application.Current?.Windows.FirstOrDefault()?.Page is Page page)
                {
                    await page.DisplayAlert(title, $"{body}\n评论:{comment}", "确定");
                }
            });

            // 2. 广播消息，由 VisitorRecordSubscriber 静默写入 SQLite
            WeakReferenceMessenger.Default.Send(new NewVisitorArrivedMessage(record));

            return Task.FromResult<object?>(new
            {
                action = "NOTIFICATION_ACK",
                request_id = requestId,
                status = "delivered",
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
        catch (Exception ex)
        {
            LogService.Error(ex, "NotificationHandler failed");
            return Task.FromResult<object?>(new
            {
                action = "NOTIFICATION_ACK",
                request_id = requestId,
                status = "error",
                error = ex.Message,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            });
        }
    }
}
