namespace timetrackerconverter.Core.Domain;

public class TimeTaggerRecord
{
    public string Key { get; set; }
    public long T1 { get; set; }
    public long T2 { get; set; }
    public string Ds { get; set; }
    public long Mt { get; set; }
    public double St { get; set; }

    public TimeTaggerRecord(string key, long t1, long t2, string ds, long mt, double st)
    {
        Key = key;
        T1 = t1;
        T2 = t2;
        Ds = ds;
        Mt = mt;
        St = st;
    }
}
