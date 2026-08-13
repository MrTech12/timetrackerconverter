namespace timetrackerconverter.Core.Domain;

public class TraggoUser
{
    public string Id { get; set; }
    public string Name { get; set; }

    public TraggoUser(string id, string name)
    {
        Id = id;
        Name = name;
    }
}
