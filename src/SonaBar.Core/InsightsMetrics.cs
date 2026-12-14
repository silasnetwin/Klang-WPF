namespace SonaBar.Core;

public enum DeliveryOutcome { Confirmed, Unverified, Failed, Cancelled }
public sealed record ApplicationUsage(string Application,long Words,long Dictations,double RecordingSeconds);
public sealed record DailyUsage(DateOnly Day,string Application,long Words,long Dictations,double RecordingSeconds);
public sealed record HourlyUsage(DateOnly Day,int Hour,long Dictations,long Words);
public sealed record VerifiedUsage(DateOnly Day,long Dictations,long Improved,long ProcessingCount,double ProcessingSeconds);
public sealed record InsightsSnapshot(IReadOnlyList<ApplicationUsage> Lifetime,IReadOnlyList<DailyUsage> Daily,IReadOnlyList<VerifiedUsage> Verified,IReadOnlyList<SavingsDay> Savings,long LegacyImprovements)
{
    public IReadOnlyList<HourlyUsage> HourlyActivity {get;init;}=[];
}
public sealed record UsageShare(string Name,double Amount,int Percent);
public static class InsightsMetrics
{
    public static readonly string[] Categories=["AI prompts","Documents","Personal messages","Work messages","Emails","Other tasks","Unclassified"];
    public static bool IsDictation(string application)=>!application.Equals("Meeting",StringComparison.OrdinalIgnoreCase)&&!application.Equals("File transcription",StringComparison.OrdinalIgnoreCase);
    public static int WordCount(string text)=>System.Text.RegularExpressions.Regex.Matches(text,@"\S+").Count(x=>x.Value.Any(char.IsLetterOrDigit));
    public static bool HasEnoughSavingsData(SavingsEstimate estimate)=>estimate.MeasuredDictations>=10&&estimate.MeasuredWords>=100;
    public static IReadOnlyList<UsageShare> Percentages(IEnumerable<(string Name,double Amount)> items)
    {
        var rows=items.Where(x=>double.IsFinite(x.Amount)&&x.Amount>0).OrderByDescending(x=>x.Amount).ThenBy(x=>x.Name,StringComparer.Ordinal).ToArray();
        var total=rows.Sum(x=>x.Amount);if(total<=0)return [];
        var exact=rows.Select(x=>100*x.Amount/total).ToArray();var rounded=exact.Select(x=>(int)Math.Floor(x)).ToArray();
        foreach(var index in Enumerable.Range(0,rows.Length).OrderByDescending(i=>exact[i]-rounded[i]).ThenBy(i=>i).Take(100-rounded.Sum()))rounded[index]++;
        return rows.Select((x,i)=>new UsageShare(x.Name,x.Amount,rounded[i])).ToArray();
    }
    public static (int Current,int Longest) Streaks(IEnumerable<DateOnly> activity,DateOnly today)
    {
        var days=activity.Where(x=>x<=today).Distinct().Order().ToArray();var set=days.ToHashSet();
        var longest=0;var run=0;DateOnly? last=null;
        foreach(var day in days){run=last.HasValue&&day.DayNumber==last.Value.DayNumber+1?run+1:1;longest=Math.Max(longest,run);last=day;}
        var current=0;var cursor=set.Contains(today)?today:today.AddDays(-1);
        while(set.Contains(cursor)){current++;if(cursor==DateOnly.MinValue)break;cursor=cursor.AddDays(-1);}
        return(current,longest);
    }
}
