using CommunityToolkit.Mvvm.Messaging;
using NanoStarControl.Messages;
using NanoStarControl.Services;

namespace NanoStarControl.Modules;

// 订阅 NewVisitorArrivedMessage，将通知触发的访客记录静默写入 SQLite
// 作为 Singleton 注册，无论当前显示哪个页面都能可靠落库
public class VisitorRecordSubscriber
{
    public VisitorRecordSubscriber(DatabaseService databaseService)
    {
        WeakReferenceMessenger.Default.Register<NewVisitorArrivedMessage>(this, async (r, m) =>
        {
            try
            {
                await databaseService.InsertRecordAsync(m.Value);
            }
            catch
            {
                // 静默失败，不影响通知展示
            }
        });
    }
}
