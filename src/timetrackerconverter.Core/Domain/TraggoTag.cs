namespace timetrackerconverter.Core.Domain;

public class TraggoTag
{
    public string Key { get; set; }
    public string Value { get; set; }

    public TraggoTag(string key, string value)
    {
        Key = key;
        Value = value;
    }
}
