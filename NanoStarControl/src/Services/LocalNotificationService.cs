using Microsoft.Maui.Controls;

namespace NanoStarControl.Services;

/// <summary>
/// 跨平台本地系统通知服务。
/// Android: 通知栏推送 (NotificationManager)
/// Windows: 回退为应用内 DisplayAlert
/// </summary>
public class LocalNotificationService
{
    public void Show(string title, string body)
    {
#if ANDROID
        ShowAndroidNotification(title, body);
#elif WINDOWS
        ShowInAppDialog(title, body);
#else
        ShowInAppDialog(title, body);
#endif
    }

    private static void ShowInAppDialog(string title, string body)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Application.Current?.Windows.FirstOrDefault()?.Page is Page page)
                await page.DisplayAlert(title, body, "确定");
        });
    }

#if ANDROID
    private static int _notificationId;

    private static void ShowAndroidNotification(string title, string body)
    {
        try
        {
            var context = global::Android.App.Application.Context;

            var manager = (global::Android.App.NotificationManager?)
                context.GetSystemService(global::Android.Content.Context.NotificationService);
            if (manager == null) return;

            // 通知渠道 (Android 8.0+)
            const string channelId = "nanostar_visitor";
            if (global::Android.OS.Build.VERSION.SdkInt >= global::Android.OS.BuildVersionCodes.O)
            {
                var channel = new global::Android.App.NotificationChannel(
                    channelId, "访客验证",
                    global::Android.App.NotificationImportance.High)
                {
                    Description = "访客身份验证结果通知"
                };
                manager.CreateNotificationChannel(channel);
            }

            // 点击通知 → 打开 App
            var intent = context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!)!;
            var flags = global::Android.App.PendingIntentFlags.UpdateCurrent
                      | global::Android.App.PendingIntentFlags.Immutable;
            var pendingIntent = global::Android.App.PendingIntent.GetActivity(
                context, 0, intent, flags);

            var builder = new global::AndroidX.Core.App.NotificationCompat.Builder(context, channelId)
                .SetContentTitle(title)
                .SetContentText(body)
                .SetSmallIcon(global::Android.Resource.Drawable.IcDialogInfo)
                .SetAutoCancel(true)
                .SetContentIntent(pendingIntent)
                .SetPriority(global::AndroidX.Core.App.NotificationCompat.PriorityHigh)
                .SetStyle(new global::AndroidX.Core.App.NotificationCompat.BigTextStyle()
                    .BigText(body));

            // 递增通知 ID，防止覆盖
            int id = Interlocked.Increment(ref _notificationId);
            manager.Notify(id, builder.Build());
        }
        catch (Exception ex)
        {
            LogService.Warn($"Android notification failed: {ex.Message}");
            ShowInAppDialog(title, body);
        }
    }
#endif
}
