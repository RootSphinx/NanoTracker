using CommunityToolkit.Mvvm.Messaging.Messages;

namespace NanoStarControl.Messages;

// 由 MainGuardService 在 OnStartCommand / OnDestroy 时广播，供 UI 绑定真实服务状态
public class GuardServiceStateMessage : ValueChangedMessage<bool>
{
    public GuardServiceStateMessage(bool isRunning) : base(isRunning) { }
}
