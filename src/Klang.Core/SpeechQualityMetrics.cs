using System.Text.RegularExpressions;

namespace Klang.Core;

public sealed record WordErrorResult(int ReferenceWords,int Errors,double WordErrorRate);
public static class SpeechQualityMetrics
{
    /// <summary>Unicode word tokens, case/punctuation ignored. Numbers are not rewritten. WER may exceed 1.</summary>
    public static WordErrorResult Compare(string reference,string actual)
    {
        static string[] Words(string text)=>Regex.Matches(text.Normalize().ToLowerInvariant(),@"[\p{L}\p{N}]+").Select(x=>x.Value).ToArray();
        var expected=Words(reference);var found=Words(actual);
        if(expected.Length==0)throw new ArgumentException("A nonempty verified reference is required.",nameof(reference));
        var previous=Enumerable.Range(0,found.Length+1).ToArray();var current=new int[found.Length+1];
        for(var row=1;row<=expected.Length;row++)
        {
            current[0]=row;
            for(var column=1;column<=found.Length;column++)current[column]=Math.Min(Math.Min(previous[column]+1,current[column-1]+1),previous[column-1]+(expected[row-1]==found[column-1]?0:1));
            (previous,current)=(current,previous);
        }
        return new(expected.Length,previous[^1],(double)previous[^1]/expected.Length);
    }
}
