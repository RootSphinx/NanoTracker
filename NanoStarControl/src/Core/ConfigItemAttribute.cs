namespace NanoStarControl.Core;

[AttributeUsage(AttributeTargets.Property)]
public class ConfigItemAttribute : Attribute
{
    public string Title { get; }
    public string Description { get; }
    public bool IsSecret { get; }

    public ConfigItemAttribute(string title, string description, bool isSecret = false)
    {
        Title = title;
        Description = description;
        IsSecret = isSecret;
    }
}