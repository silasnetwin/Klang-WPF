namespace SonaBar.Core;

public sealed record MeetingMarker(TimeSpan Offset, string Label);
public sealed record MeetingSegment(TimeSpan Start, TimeSpan End, string Speaker, string Text);
public sealed record MeetingNote(string Id,string Title,string Folder,string Tags,string Transcript,string Summary,string KeyPoints,string Decisions,string ActionItems,double Duration,DateTimeOffset Created,DateTimeOffset Updated,bool Shared=false,string AudioPath="",IReadOnlyList<MeetingSegment>? Segments=null,IReadOnlyList<MeetingMarker>? Markers=null)
{
    public override string ToString()=>$"{Title} · {Folder} · {Updated.LocalDateTime:g}";
    public static MeetingNote Create()=>new(Guid.NewGuid().ToString("N"),"Untitled note","","","","","","","",0,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow);
    public IReadOnlyList<MeetingSegment> SafeSegments()=>Segments??[];
    public IReadOnlyList<MeetingMarker> SafeMarkers()=>Markers??[];
    public string Export(bool markdown)=>$"{(markdown?"# ":"")}{Title}\n{Created.LocalDateTime:g} · {TimeSpan.FromSeconds(Duration):g}\n\n{Transcript}\n\nSummary\n{Summary}\n\nKey points\n{KeyPoints}\n\nDecisions\n{Decisions}\n\nAction items\n{ActionItems}";
}
public sealed record NoteSummary(string Summary,string[] KeyPoints,string[] Decisions,string[] ActionItems);
