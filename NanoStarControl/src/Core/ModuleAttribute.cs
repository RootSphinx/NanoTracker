namespace NanoStarControl.Core;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public class AppModuleAttribute : Attribute
{
    public string Name { get; }
    public string Icon { get; }
    public string Route { get; }
    public bool IsHome { get; }
    public bool ShowInDrawer { get; }
    public bool ShowOnDashboard { get; } // 新增：控制是否在主页网格生成按钮
    public int Order { get; }            // 新增：控制排序的权重

    public AppModuleAttribute(
        string name, 
        string icon, 
        string route, 
        bool isHome = false, 
        bool showInDrawer = false, 
        bool showOnDashboard = true, 
        int order = 99) // 默认 99，不填排序的排在最后
    {
        Name = name;
        Icon = icon;
        Route = route;
        IsHome = isHome;
        ShowInDrawer = showInDrawer;
        ShowOnDashboard = showOnDashboard;
        Order = order;
    }
}

public record ModuleItem(string Name, string Icon, string Route);