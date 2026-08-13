namespace timetrackerconverter.Core.Domain;

public class TagMapping
{
    public string TraggoKey { get; set; }
    public string TraggoValue { get; set; }
    public string Hashtag { get; set; }

    public TagMapping(string traggoKey, string traggoValue, string hashtag)
    {
        TraggoKey = traggoKey;
        TraggoValue = traggoValue;
        Hashtag = hashtag;
    }
}
