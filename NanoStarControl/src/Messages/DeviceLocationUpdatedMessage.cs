using CommunityToolkit.Mvvm.Messaging.Messages;

namespace NanoStarControl.Messages;

/// <summary>
/// 设备位置更新广播（LocationHandler 获取位置后发送，供 TrackingViewModel 刷新 UI）
/// Value 为位置获取来源: "gps" / "cached" / "ip_fallback"
/// </summary>
public class DeviceLocationUpdatedMessage : ValueChangedMessage<string>
{
    public double Latitude { get; }
    public double Longitude { get; }
    public double Accuracy { get; }

    public DeviceLocationUpdatedMessage(string source, double lat, double lng, double accuracy)
        : base(source)
    {
        Latitude = lat;
        Longitude = lng;
        Accuracy = accuracy;
    }
}
