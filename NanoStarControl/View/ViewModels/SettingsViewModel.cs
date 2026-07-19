using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NanoStarControl.Core;
using NanoStarControl.Services;

namespace NanoStarControl.ViewModels;

// 1. 单条设置的包装类
public partial class ConfigItemViewModel : ObservableObject
{
    private readonly PropertyInfo _property;
    private readonly AppConfig _configInstance;

    public string Title { get; }
    public string Description { get; }
    public bool IsSecret { get; }

    [ObservableProperty]
    private string currentValue;

    [ObservableProperty]
    private bool isPasswordMasked;

    [ObservableProperty]
    private string passwordToggleIcon = "eye.png";

    public ConfigItemViewModel(PropertyInfo property, AppConfig config, ConfigItemAttribute attribute)
    {
        _property = property;
        _configInstance = config;
        Title = attribute.Title;
        Description = attribute.Description;
        IsSecret = attribute.IsSecret;

        // 密码字段默认掩码
        IsPasswordMasked = IsSecret;

        // 利用反射获取当前值，转为字符串显示
        var rawValue = _property.GetValue(_configInstance);
        CurrentValue = rawValue?.ToString() ?? string.Empty;
    }

    [RelayCommand]
    private void TogglePasswordVisibility()
    {
        IsPasswordMasked = !IsPasswordMasked;
        PasswordToggleIcon = IsPasswordMasked ? "eye.png" : "eye_slash.png";
    }

    // 将用户输入的新值写回 AppConfig
    public void SaveToConfig()
    {
        var targetType = _property.PropertyType;
        object? convertedValue = CurrentValue;
        if (targetType != typeof(string))
        {
            convertedValue = Convert.ChangeType(CurrentValue, targetType);
        }
        _property.SetValue(_configInstance, convertedValue);
    }
}

// 2. 设置页主 ViewModel
public partial class SettingsViewModel : ObservableObject
{
    private readonly AppConfig _appConfig;

    public ObservableCollection<ConfigItemViewModel> SettingsList { get; } = new();

    public SettingsViewModel(AppConfig appConfig)
    {
        _appConfig = appConfig;
        LoadSettingsViaReflection();
    }

    private void LoadSettingsViaReflection()
    {
        // 扫描 AppConfig 中所有带有 [ConfigItem] 标签的属性
        var properties = typeof(AppConfig).GetProperties()
            .Where(p => p.GetCustomAttribute<ConfigItemAttribute>() != null);

        foreach (var prop in properties)
        {
            var attr = prop.GetCustomAttribute<ConfigItemAttribute>()!;
            SettingsList.Add(new ConfigItemViewModel(prop, _appConfig, attr));
        }
    }

    [RelayCommand]
    private async Task SaveAllAsync()
    {
        var changedItems = new List<string>();

        foreach (var item in SettingsList)
        {
            item.SaveToConfig();
            var displayValue = item.IsSecret ? "***" : item.CurrentValue;
            changedItems.Add($"{item.Title}={displayValue}");
        }

        LogService.Info($"用户保存了 {changedItems.Count} 项设置: {string.Join("; ", changedItems)}");

        await Shell.Current.DisplayAlert("成功", "系统配置已保存，部分设置将在下次网络重连时生效。", "确定");
        await Shell.Current.GoToAsync("..");
    }
}