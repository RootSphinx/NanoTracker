using NanoStarControl.Core;
using NanoStarControl.ViewModels;

namespace NanoStarControl.Views;

// 在上一节我们的 AppShell.xaml.cs 中已经注册过 SettingsPage 的路由
// 这里可选打上 [AppModule] 让它出现在首页网格里，或只作为右上角齿轮跳转的目标
[AppModule("系统配置", "settings_icon.png", nameof(SettingsPage),showOnDashboard:false)]
public partial class SettingsPage : ContentPage
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}