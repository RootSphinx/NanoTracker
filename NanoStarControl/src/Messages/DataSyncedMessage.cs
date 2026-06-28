using CommunityToolkit.Mvvm.Messaging.Messages;

namespace NanoStarControl.Messages;

// 历史数据同步完成时广播，Value 为新同步的记录条数
public class DataSyncedMessage : ValueChangedMessage<int>
{
    public DataSyncedMessage(int count) : base(count) { }
}
