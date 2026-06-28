using CommunityToolkit.Mvvm.Messaging.Messages;
using NanoStarControl.Models;

namespace NanoStarControl.Messages;

// 由 NotificationHandler 在弹出通知后广播，供数据服务订阅并写入 SQLite
public class NewVisitorArrivedMessage : ValueChangedMessage<VisitorRecord>
{
    public NewVisitorArrivedMessage(VisitorRecord record) : base(record) { }
}
