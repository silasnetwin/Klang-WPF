namespace Klang.Core;

public sealed record SavingsDay(DateOnly Day,long TotalDictations,long MeasuredDictations,long MeasuredWords,double ElapsedSeconds);
public sealed record SavingsEstimate(long TotalDictations,long MeasuredDictations,long MeasuredWords,double TypingSeconds,double ElapsedSeconds)
{
    public double SavedSeconds=>TypingSeconds-ElapsedSeconds;
    public long MissingDictations=>Math.Max(0,TotalDictations-MeasuredDictations);
}
public readonly record struct SavingsRange(DateOnly Start,DateOnly End)
{
    public static SavingsRange For(string period,DateOnly today)=>period switch
    {
        "Today"=>new(today,today),
        "This week"=>new(today.AddDays(-((int)today.DayOfWeek+6)%7),today),
        "This month"=>new(new(today.Year,today.Month,1),today),
        "This year"=>new(new(today.Year,1,1),today),
        "All time"=>new(DateOnly.MinValue,today),
        _=>throw new ArgumentException("Choose a supported period.",nameof(period))
    };
}
public static class TimeSavings
{
    public static SavingsEstimate Calculate(IEnumerable<SavingsDay> days,SavingsRange range,int typingWordsPerMinute)
    {
        if(typingWordsPerMinute is <10 or >300)throw new ArgumentOutOfRangeException(nameof(typingWordsPerMinute));
        if(range.Start>range.End)throw new ArgumentException("The start date must precede the end date.");
        var rows=days.Where(x=>x.Day>=range.Start&&x.Day<=range.End).ToArray();
        var words=rows.Sum(x=>x.MeasuredWords);
        return new(rows.Sum(x=>x.TotalDictations),rows.Sum(x=>x.MeasuredDictations),words,words*60d/typingWordsPerMinute,rows.Sum(x=>x.ElapsedSeconds));
    }
}
