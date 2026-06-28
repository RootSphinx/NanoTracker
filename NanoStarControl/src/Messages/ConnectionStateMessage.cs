using CommunityToolkit.Mvvm.Messaging.Messages;
using Microsoft.AspNetCore.SignalR.Client;

namespace NanoStarControl.Messages;

// 继承 ValueChangedMessage，将 SignalR 的连接状态作为消息传递
public class ConnectionStateMessage : ValueChangedMessage<HubConnectionState>
{
    public ConnectionStateMessage(HubConnectionState state) : base(state)
    {
    }
}