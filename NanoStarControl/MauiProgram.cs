using CommunityToolkit.Maui;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using NanoStarControl.Core;
using NanoStarControl.Interfaces;
using NanoStarControl.Modules;
using NanoStarControl.Services;
using NanoStarControl.Views;
using NanoStarControl.ViewModels;

namespace NanoStarControl;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkit()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		// 1. 注册核心设施
		builder.Services.AddSingleton<AppConfig>();
		builder.Services.AddSingleton<SignalRService>();
		builder.Services.AddSingleton<MessageRouter>();
		builder.Services.AddSingleton<DatabaseService>();
		builder.Services.AddSingleton<DataSyncService>();
		builder.Services.AddSingleton<PermissionService>();
		builder.Services.AddSingleton<LogService>();
		builder.Services.AddSingleton<VisitorRecordSubscriber>();
			builder.Services.AddSingleton<LocalNotificationService>();
		// 在 MauiProgram.cs 中添加：
		builder.Services.AddTransient<DashboardPage>();
		builder.Services.AddTransient<DashboardViewModel>();
		builder.Services.AddTransient<SettingsPage>();
		builder.Services.AddTransient<SettingsViewModel>();
		builder.Services.AddTransient<LogPage>();
		builder.Services.AddTransient<LogViewModel>();
		builder.Services.AddTransient<TrackingPage>();
		builder.Services.AddTransient<TrackingViewModel>();
		builder.Services.AddTransient<RecordDetailPage>();
		builder.Services.AddTransient<RecordDetailViewModel>();

		// 2. 注册 HttpClientFactory（供 PushReceiverService 等使用）
		builder.Services.AddHttpClient("NanoStarServer", client =>
		{
			client.Timeout = TimeSpan.FromSeconds(15);
		});

		// 3. 注册业务插件（以后加新功能，只需在这里加一行）
		builder.Services.AddSingleton<IActionHandler, LocationHandler>();
		builder.Services.AddSingleton<IActionHandler, ConfigSyncHandler>();
		builder.Services.AddSingleton<IActionHandler, NotificationHandler>();
			builder.Services.AddSingleton<IActionHandler, PullDataHandler>();
		// builder.Services.AddSingleton<IActionHandler, BatteryHandler>();
#if DEBUG
		builder.Logging.AddDebug();
#endif
		var app = builder.Build();
		// 挂载全局 IoC 访问器（供 Android Service 调用）
		Ioc.Initialize(app.Services);
		LogService.Initialize(app.Services.GetRequiredService<LogService>());
		GlobalExceptionHandler.Initialize();
		return app;
	}
}

public static class Ioc
{
	public static IServiceProvider? Default { get; private set; }
	public static void Initialize(IServiceProvider serviceProvider) => Default = serviceProvider;
}
