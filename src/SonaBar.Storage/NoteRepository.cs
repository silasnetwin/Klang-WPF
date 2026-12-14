using System.Text.Json;
using Microsoft.Data.Sqlite;
using SonaBar.Core;

namespace SonaBar.Storage;

/// <summary>Meeting notes live separately from optional dictation history.</summary>
public sealed class NoteRepository
{
    private readonly string connection;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public NoteRepository(string? directory=null)
    {
        Directory.CreateDirectory(directory??Brand.DataRoot);connection=new SqliteConnectionStringBuilder{DataSource=Path.Combine(directory??Brand.DataRoot,"sonabar.db")}.ToString();
        using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="CREATE TABLE IF NOT EXISTS meeting_notes(id TEXT PRIMARY KEY,title TEXT NOT NULL,folder TEXT NOT NULL,tags TEXT NOT NULL,transcript TEXT NOT NULL,summary TEXT NOT NULL,keypoints TEXT NOT NULL,decisions TEXT NOT NULL,actions TEXT NOT NULL,duration REAL NOT NULL,created TEXT NOT NULL,updated TEXT NOT NULL,shared INTEGER NOT NULL DEFAULT 0);";cmd.ExecuteNonQuery();
        EnsureColumn(db,"audio_path","TEXT NOT NULL DEFAULT ''");
        EnsureColumn(db,"segments_json","TEXT NOT NULL DEFAULT '[]'");
        EnsureColumn(db,"markers_json","TEXT NOT NULL DEFAULT '[]'");
    }
    private static void EnsureColumn(SqliteConnection db,string name,string type)
    {
        using var check=db.CreateCommand();check.CommandText="PRAGMA table_info(meeting_notes);";using var r=check.ExecuteReader();
        while(r.Read()) if(string.Equals(r.GetString(1),name,StringComparison.OrdinalIgnoreCase)) return;
        using var alter=db.CreateCommand();alter.CommandText=$"ALTER TABLE meeting_notes ADD COLUMN {name} {type};";alter.ExecuteNonQuery();
    }
    private SqliteConnection Open(){var db=new SqliteConnection(connection);db.Open();return db;}
    private static MeetingNote Read(SqliteDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetString(7),r.GetString(8),r.GetDouble(9),DateTimeOffset.Parse(r.GetString(10)),DateTimeOffset.Parse(r.GetString(11)),r.GetInt32(12)!=0,SafeString(r,13),Deserialize<MeetingSegment>(SafeString(r,14)),Deserialize<MeetingMarker>(SafeString(r,15)));
    private static string SafeString(SqliteDataReader r,int ordinal){try{return r.IsDBNull(ordinal)?"":r.GetString(ordinal);}catch{return "";}}
    private static IReadOnlyList<T> Deserialize<T>(string json){if(string.IsNullOrWhiteSpace(json))return []; try{return JsonSerializer.Deserialize<List<T>>(json,JsonOptions)??[];}catch{return [];}}
    private static string Serialize<T>(IReadOnlyList<T>? items)=>JsonSerializer.Serialize(items??[],JsonOptions);
    public IReadOnlyList<MeetingNote> Search(string query="",string folder="",bool sharedOnly=false,bool includeContent=true)
    {
        using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT "+(includeContent?"*":"id,title,folder,tags,'','','','','',duration,created,updated,shared,'','[]','[]'")+" FROM meeting_notes WHERE ($shared=0 OR shared=1) AND ($folder='' OR folder=$folder) AND (title LIKE $q ESCAPE '~' OR transcript LIKE $q ESCAPE '~' OR tags LIKE $q ESCAPE '~') ORDER BY updated DESC LIMIT 100";
        cmd.Parameters.AddWithValue("$shared",sharedOnly?1:0);cmd.Parameters.AddWithValue("$folder",folder);cmd.Parameters.AddWithValue("$q","%"+query.Replace("~","~~").Replace("%","~%").Replace("_","~_")+"%");using var r=cmd.ExecuteReader();var rows=new List<MeetingNote>();while(r.Read())rows.Add(Read(r));return rows;
    }
    public MeetingNote? Get(string id,bool sharedOnly=false)
    {using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT * FROM meeting_notes WHERE id=$id AND ($shared=0 OR shared=1)";cmd.Parameters.AddWithValue("$id",id);cmd.Parameters.AddWithValue("$shared",sharedOnly?1:0);using var r=cmd.ExecuteReader();return r.Read()?Read(r):null;}
    public void Save(MeetingNote note)
    {
        var segmentsJson=Serialize(note.Segments);
        var markersJson=Serialize(note.Markers);
        if(!Guid.TryParse(note.Id,out _)||string.IsNullOrWhiteSpace(note.Title)||note.Title.Length>160||note.Folder.Length>80||note.Tags.Length>400||note.Transcript.Length>1_000_000||note.AudioPath.Length>1024||segmentsJson.Length>2_000_000||markersJson.Length>200_000||new[]{note.Summary,note.KeyPoints,note.Decisions,note.ActionItems}.Any(x=>x.Length>50000)||!double.IsFinite(note.Duration)||note.Duration<0)throw new InvalidDataException("Note fields exceed the allowed limits.");
        using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="INSERT INTO meeting_notes VALUES($id,$title,$folder,$tags,$text,$summary,$points,$decisions,$actions,$duration,$created,$updated,0,$audio,$segments,$markers) ON CONFLICT(id) DO UPDATE SET title=$title,folder=$folder,tags=$tags,transcript=$text,summary=$summary,keypoints=$points,decisions=$decisions,actions=$actions,duration=$duration,updated=$updated,shared=CASE WHEN title=$title AND folder=$folder AND tags=$tags AND transcript=$text AND summary=$summary AND keypoints=$points AND decisions=$decisions AND actions=$actions AND audio_path=$audio AND segments_json=$segments AND markers_json=$markers THEN shared ELSE 0 END,audio_path=$audio,segments_json=$segments,markers_json=$markers";
        foreach(var pair in new Dictionary<string,object>{{"$id",note.Id},{"$title",note.Title},{"$folder",note.Folder},{"$tags",note.Tags},{"$text",note.Transcript},{"$summary",note.Summary},{"$points",note.KeyPoints},{"$decisions",note.Decisions},{"$actions",note.ActionItems},{"$duration",note.Duration},{"$created",note.Created.ToUniversalTime().ToString("O")},{"$updated",DateTimeOffset.UtcNow.ToString("O")},{"$audio",note.AudioPath},{"$segments",segmentsJson},{"$markers",markersJson}})cmd.Parameters.AddWithValue(pair.Key,pair.Value);cmd.ExecuteNonQuery();
    }
    public void Delete(string id){using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="PRAGMA secure_delete=ON; DELETE FROM meeting_notes WHERE id=$id";cmd.Parameters.AddWithValue("$id",id);cmd.ExecuteNonQuery();}
}
