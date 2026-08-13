namespace timetrackerconverter.Core.Domain;

public class TimeTaggerSettings
{
    public string BaseUrl { get; set; }
    public string ApiToken { get; set; }

    public TimeTaggerSettings(string baseUrl, string apiToken)
    {
        BaseUrl = baseUrl;
        ApiToken = apiToken;
    }
}
