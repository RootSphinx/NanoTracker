using System.Reflection;
using NanoStarControl.Core;

namespace NanoStarControl;

public partial class AppShell : Shell
{
    private string _homeRoute = string.Empty;

    public AppShell()
    {
        InitializeComponent();
        BuildDynamicShellAndRoutes();
        Routing.RegisterRoute("recordDetail", typeof(Views.RecordDetailPage));
    }

    private void BuildDynamicShellAndRoutes()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var moduleTypes = assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<AppModuleAttribute>() != null && t.IsSubclassOf(typeof(Page)))
            .OrderBy(t => t.GetCustomAttribute<AppModuleAttribute>()!.Order) // ⭐️ 重点：在此排序
            .ToList();

        // 1. 寻找唯一的主页 (IsHome = true)，将其设为系统绝对根节点
        var homeType = moduleTypes.FirstOrDefault(t => t.GetCustomAttribute<AppModuleAttribute>()!.IsHome);
        if (homeType != null)
        {
            var homeAttr = homeType.GetCustomAttribute<AppModuleAttribute>()!;
            _homeRoute = homeAttr.Route;

            var flyoutItem = new FlyoutItem { Title = homeAttr.Name, Icon = homeAttr.Icon };
            var tab = new Tab();
            tab.Items.Add(new ShellContent { Route = homeAttr.Route, ContentTemplate = new DataTemplate(homeType) });
            flyoutItem.Items.Add(tab);

            // 主页成为系统唯一的 Root 元素
            this.Items.Add(flyoutItem);
        }

        foreach (var type in moduleTypes)
        {
            var attr = type.GetCustomAttribute<AppModuleAttribute>()!;
            if (attr.IsHome) continue;

            // 注册路由
            Routing.RegisterRoute(attr.Route, type);

            // 3. 解决抽屉逻辑 (因为之前已经 OrderBy 过，这里的 foreach 顺序就是正确的)
            if (attr.ShowInDrawer)
            {
                var menuItem = new MenuItem
                {
                    Text = attr.Name,
                    IconImageSource = attr.Icon,
                    Command = new Command(async () =>
                    {
                        Current.FlyoutIsPresented = false;
                        await Current.GoToAsync($"///{_homeRoute}/{attr.Route}");
                    })
                };
                this.Items.Add(menuItem);
            }
        }
    }
}