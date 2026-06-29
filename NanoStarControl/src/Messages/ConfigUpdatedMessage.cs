using CommunityToolkit.Mvvm.Messaging.Messages;

namespace NanoStarControl.Messages;

// 服务器配置下发后广播，通知 UI 刷新显示
public class ConfigUpdatedMessage : ValueChangedMessage<bool>
{
    public ConfigUpdatedMessage() : base(true) { }
}
