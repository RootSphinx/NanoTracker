using Android.App;
using Firebase.Messaging;
using System.Net.Http.Headers;
using System.Text.Json;
using NanoStarControl.Core;
using NanoStarControl.Services;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;

namespace NanoStarControl.Platforms.Android;

[Service(Exported = true)]
[IntentFilter(["com.google.firebase.MESSAGING_EVENT"])]
public class PushReceiverService : FirebaseMessagingService
{
    public override async void OnMessageReceived(RemoteMessage message)
    {
        base.OnMessageReceived(message);

        // 验证是否是 Data Message (不能包含 notification)
        if (message.Data.Count > 0)
        {
            // 将 FCM 的 Dictionary 转换为 JSON 交给路由器
            var jsonPayload = JsonSerializer.Serialize(message.Data);

            var router = Ioc.Default.GetService<MessageRouter>();
            if (router == null)
            {
                LogService.Error("PushReceiver: MessageRouter not available");
                return;
            }

            var resultPayload = await router.RouteMessageAsync(jsonPayload);

            if (resultPayload != null)
            {
                var config = Ioc.Default.GetService<AppConfig>();
                var httpClientFactory = Ioc.Default.GetService<IHttpClientFactory>();

                if (config == null || httpClientFactory == null || string.IsNullOrEmpty(config.Token))
                {
                    LogService.Warn("PushReceiver: callback skipped, config/token missing");
                    return;
                }

                var httpClient = httpClientFactory.CreateClient("NanoStarServer");
                httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", config.Token);

                try
                {
                    await httpClient.PostAsJsonAsync(config.FullActionCallbackUrl, resultPayload);
                }
                catch (Exception ex)
                {
                    LogService.Warn($"PushReceiver callback POST failed: {ex.Message}");
                }
            }
        }
    }

    public override void OnNewToken(string token)
    {
        base.OnNewToken(token);

        // 仅持久化到本地 AppConfig，不做网络请求
        // 握手时由 SignalRService 携带上报，彻底规避鉴权未就绪的时序冲突
        var appConfig = MauiApplication.Current.Services.GetService<AppConfig>();
        if (appConfig != null)
        {
            appConfig.FcmToken = token;
        }
    }
}