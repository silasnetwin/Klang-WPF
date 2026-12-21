using Microsoft.Data.Sqlite;
using System.Text.Json;
using System.Text.Json.Serialization;
using Klang.Core;

namespace Klang.Storage;

public sealed class SettingsStore
{
    private readonly string path;
    public string? RecoveryMessage { get; private set; }
    /// <summary>
    /// Enum values are written as readable names. Reading still accepts the plain numbers an
    /// earlier version wrote, so an edited settings file never loses the whole configuration.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
    public SettingsStore(string? directory = null)
    {
        Directory.CreateDirectory(directory ?? Brand.DataRoot);
        path = Path.Combine(directory ?? Brand.DataRoot, "settings.json");
    }
    public AppSettings Load()
    {
        if (!File.Exists(path)) return new();
        try
        {
            var json=File.ReadAllText(path);var value=JsonSerializer.Deserialize<AppSettings>(json,SerializerOptions)??new();
            using var document=JsonDocument.Parse(json);
            if(!document.RootElement.TryGetProperty("HistoryRetentionDays",out _))value.HistoryRetentionDays=0;
            // Older settings files predate the tray-first default. Preserve an
            // explicit choice, but give profiles without this setting the new default.
            if(!document.RootElement.TryGetProperty("LaunchAtLogin",out _))value.LaunchAtLogin=true;
            if(!document.RootElement.TryGetProperty("SchemaVersion",out var version)||version.GetInt32()<2)
            {
                value.Quality=SpeechQuality.Balanced;value.UseCustomSpeechModel=false;value.Sounds="Off";value.KeepSpeechLoaded=true;value.KeepEnhancementLoaded=true;
            }
            // Version 3 removes the second dictation shortcut. PlainHotkey is deliberately
            // preserved so existing users retain their custom shortcut.
            if(!document.RootElement.TryGetProperty("SchemaVersion",out version)||version.GetInt32()<3)value.SchemaVersion=3;
            // Version 4 adds the automatic quality choice. An existing installation already
            // shows a deliberate profile, so that choice is kept instead of being replaced
            // by a hardware guess. New installations start with the automatic choice.
            if(!document.RootElement.TryGetProperty("AutoQuality",out _))value.AutoQuality=false;
            if(!document.RootElement.TryGetProperty("SchemaVersion",out version)||version.GetInt32()<4)value.SchemaVersion=4;
            // Version 5 replaces the free-form backend label with an explicit processing
            // choice. Old files used the same three readable labels, so keep their intent.
            if(!document.RootElement.TryGetProperty("ProcessingDevice",out _)&&document.RootElement.TryGetProperty("Backend",out var legacyBackend))
                value.ProcessingDevice=ProcessingDeviceInfo.Parse(legacyBackend.GetString());
            if(!document.RootElement.TryGetProperty("CpuThreads",out _))value.CpuThreads=0;
            if(!document.RootElement.TryGetProperty("MinHoldMs",out _))value.MinHoldMs=0;
            if(!document.RootElement.TryGetProperty("SchemaVersion",out version)||version.GetInt32()<5)value.SchemaVersion=5;
            if(!document.RootElement.TryGetProperty("PushToTalkHotkey",out _))
                value.PushToTalkHotkey=new[]{new Hotkey(3,32),new Hotkey(7,32),new Hotkey(3,65),new Hotkey(7,65)}.First(key=>key!=value.PlainHotkey&&key!=value.EditHotkey);
            if(!document.RootElement.TryGetProperty("SchemaVersion",out version)||version.GetInt32()<6)value.SchemaVersion=6;
            // Version 7 introduces the updater. The old defaults (checks off, development
            // channel) could never find a stable release, so they become opt-out defaults.
            if(!document.RootElement.TryGetProperty("SchemaVersion",out version)||version.GetInt32()<7)
            {
                value.GithubUpdateChecks=true;
                value.NotifyUpdates=true;
                value.SkippedUpdateVersion="";
                if(string.Equals(value.ReleaseChannel,"development",StringComparison.OrdinalIgnoreCase))value.ReleaseChannel="stable";
                value.SchemaVersion=7;
            }
            // Version 8 turns on spoken punctuation. It stays a visible toggle on the
            // recognition page, so dictating about punctuation can turn it off again.
            if(!document.RootElement.TryGetProperty("SchemaVersion",out version)||version.GetInt32()<8)
            {
                value.SpokenPunctuation=true;
                value.SchemaVersion=8;
            }
            try { value.Validate(); }
            catch (InvalidDataException)
            {
                // A readable file with one bad value must not cost the user their lists.
                value.Repair();
                try
                {
                    value.Validate();
                    RecoveryMessage = "Einige Einstellungen waren ungültig und wurden auf sichere Werte gesetzt. Persönliche Listen sind erhalten.";
                }
                catch (InvalidDataException)
                {
                    RecoveryMessage = "Einstellungen enthielten ungültige Werte. Persönliche Listen wurden übernommen.";
                    return new AppSettings
                    {
                        Onboarded = value.Onboarded,
                        CustomWords = value.CustomWords ?? [],
                        ImportedNames = value.ImportedNames ?? [],
                        VocabularyCorrections = value.VocabularyCorrections ?? [],
                        VocabularyImports = value.VocabularyImports ?? [],
                        Snippets = value.Snippets ?? [],
                        VoiceSnippets = value.VoiceSnippets ?? [],
                        Profiles = value.Profiles ?? [],
                        ApplicationCategories = value.ApplicationCategories ?? new(StringComparer.OrdinalIgnoreCase),
                        SeasonalTuning = value.SeasonalTuning ?? new()
                    };
                }
            }
            return value;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            try { File.Move(path, path + ".recovered-" + DateTime.UtcNow.Ticks); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            RecoveryMessage = "Settings were damaged. Defaults have been restored and the old file has been preserved.";
            return new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A locked or unreadable file must not take the whole app down at startup.
            RecoveryMessage = "Settings could not be read. Defaults are used for this session.";
            return new();
        }
    }
    public string Serialize(AppSettings settings) => JsonSerializer.Serialize(settings, SerializerOptions);
    // Debounced background writes and direct saves may overlap; one gate and one unique
    // temp file per write make that impossible (the app is single-instance).
    private static readonly object WriteGate = new();
    /// <summary>Writes an already serialized snapshot; safe to call from a background thread.</summary>
    public void SaveSerialized(string json)
    {
        lock (WriteGate)
        {
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json);
                File.Move(temporary, path, true);
            }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
    public void Save(AppSettings settings)
    {
        settings.Validate();
        SaveSerialized(Serialize(settings));
    }
    /// <summary>Copies the current settings file aside before a destructive reset.</summary>
    public string Backup()
    {
        lock (WriteGate)
        {
            if (!File.Exists(path)) return "";
            var target = path + ".backup-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", System.Globalization.CultureInfo.InvariantCulture);
            File.Copy(path, target, false);
            return target;
        }
    }
}
public sealed class HistoryRepository
{
    /// <summary>Raised after history or aggregate data changed, so cached pages can be invalidated.</summary>
    public event Action? Changed;
    private readonly string connectionString;
    public HistoryRepository(string? directory = null)
    {
        Directory.CreateDirectory(directory ?? Brand.DataRoot);
        connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(directory ?? Brand.DataRoot, "klang.db"), Mode = SqliteOpenMode.ReadWriteCreate }.ToString();
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS history(id INTEGER PRIMARY KEY, stamp TEXT NOT NULL, original TEXT NOT NULL, enhanced TEXT NOT NULL, duration REAL NOT NULL, language TEXT NOT NULL, application TEXT NOT NULL, model TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS improvement_totals(id INTEGER PRIMARY KEY CHECK(id=1), count INTEGER NOT NULL);
            INSERT OR IGNORE INTO improvement_totals SELECT 1,COUNT(*) FROM history WHERE enhanced<>original AND enhanced<>'';
            CREATE TABLE IF NOT EXISTS daily_activity(day TEXT NOT NULL, application TEXT NOT NULL, dictations INTEGER NOT NULL, duration REAL NOT NULL, words INTEGER NOT NULL, PRIMARY KEY(day,application));
            CREATE TABLE IF NOT EXISTS hourly_activity(day TEXT NOT NULL,hour INTEGER NOT NULL,dictations INTEGER NOT NULL,words INTEGER NOT NULL,PRIMARY KEY(day,hour));
            CREATE TABLE IF NOT EXISTS statistics(language TEXT NOT NULL, application TEXT NOT NULL, model TEXT NOT NULL, dictations INTEGER NOT NULL, duration REAL NOT NULL, words INTEGER NOT NULL, PRIMARY KEY(language,application,model));
            CREATE TABLE IF NOT EXISTS savings_daily(day TEXT PRIMARY KEY, dictations INTEGER NOT NULL, words INTEGER NOT NULL, elapsed REAL NOT NULL);
            CREATE TABLE IF NOT EXISTS delivery_receipts(id TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS voice_daily(day TEXT NOT NULL, language TEXT NOT NULL, dictations INTEGER NOT NULL, words INTEGER NOT NULL, duration REAL NOT NULL, changed INTEGER NOT NULL, recognition_count INTEGER NOT NULL, recognition REAL NOT NULL, insertion_count INTEGER NOT NULL, insertion REAL NOT NULL, PRIMARY KEY(day,language));
            CREATE TABLE IF NOT EXISTS dictation_verified_daily(day TEXT PRIMARY KEY, dictations INTEGER NOT NULL, improved INTEGER NOT NULL, processing_count INTEGER NOT NULL, processing_seconds REAL NOT NULL);
            CREATE INDEX IF NOT EXISTS idx_history_stamp ON history(stamp);
            CREATE INDEX IF NOT EXISTS idx_history_application ON history(application);
            """;
        cmd.ExecuteNonQuery();
        // Additive migrations: metadata is stored beside the text, never inside it.
        foreach (var (name, type) in new[] { ("segments", "TEXT NOT NULL DEFAULT ''"), ("confidence", "REAL"), ("latency_seconds", "REAL") })
        {
            var exists = false;
            using (var check = db.CreateCommand())
            {
                check.CommandText = "PRAGMA table_info(history);";
                using var reader = check.ExecuteReader();
                while (reader.Read()) if (string.Equals(reader.GetString(1), name, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
            }
            if (exists) continue;
            using var alter = db.CreateCommand();
            alter.CommandText = $"ALTER TABLE history ADD COLUMN {name} {type};";
            alter.ExecuteNonQuery();
        }
    }
    private static string SerializeSegments(IReadOnlyList<TranscriptSegment>? segments) =>
        segments is { Count: > 0 } ? JsonSerializer.Serialize(segments) : "";
    private static IReadOnlyList<TranscriptSegment> DeserializeSegments(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<TranscriptSegment>>(json) ?? []; }
        catch (JsonException) { return []; }
    }
    private SqliteConnection Open() { var db = new SqliteConnection(connectionString); db.Open(); return db; }
    public bool AddDeliveredDictation(HistoryEntry entry,DeliveryOutcome outcome,bool storeText,int retentionDays=0)
    {
        if(outcome!=DeliveryOutcome.Confirmed)return false;
        if(string.IsNullOrWhiteSpace(entry.DeliveryId)||!InsightsMetrics.IsDictation(entry.Application))throw new InvalidDataException("Confirmed dictations require a delivery receipt and a dictation application.");
        if(!double.IsFinite(entry.Duration)||entry.Duration<0||string.IsNullOrWhiteSpace(entry.Text))throw new InvalidDataException("Confirmed dictations require valid recording duration and nonempty text.");
        Add(entry,storeText,retentionDays);return true;
    }
    public void Add(HistoryEntry entry, bool storeText,int retentionDays=0)
    {
        using var db = Open(); using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand(); cmd.Transaction = transaction;
        if(entry.DeliveryId is not null)
        {
            cmd.CommandText="INSERT OR IGNORE INTO delivery_receipts(id) VALUES($delivery)";
            cmd.Parameters.AddWithValue("$delivery",entry.DeliveryId);
            if(cmd.ExecuteNonQuery()==0)return;
        }
        cmd.Parameters.AddWithValue("$stamp", entry.Timestamp.ToUniversalTime().ToString("O")); cmd.Parameters.AddWithValue("$original", entry.Original); cmd.Parameters.AddWithValue("$enhanced", entry.Enhanced);
        cmd.Parameters.AddWithValue("$duration", entry.Duration); cmd.Parameters.AddWithValue("$language", entry.Language); cmd.Parameters.AddWithValue("$application", entry.Application); cmd.Parameters.AddWithValue("$model", entry.Model); cmd.Parameters.AddWithValue("$words", entry.WordCount); cmd.Parameters.AddWithValue("$segments", SerializeSegments(entry.Segments)); cmd.Parameters.AddWithValue("$confidence", (object?)entry.Confidence ?? DBNull.Value); cmd.Parameters.AddWithValue("$latency", (object?)entry.LatencySeconds ?? DBNull.Value);
        if (storeText)
        {
            cmd.CommandText = "INSERT INTO history(stamp,original,enhanced,duration,language,application,model,segments,confidence,latency_seconds) VALUES($stamp,$original,$enhanced,$duration,$language,$application,$model,$segments,$confidence,$latency)"; cmd.ExecuteNonQuery();
        }
        cmd.CommandText = "INSERT INTO statistics VALUES($language,$application,$model,1,$duration,$words) ON CONFLICT(language,application,model) DO UPDATE SET dictations=dictations+1,duration=duration+$duration,words=words+$words";
        cmd.ExecuteNonQuery();
        cmd.CommandText="INSERT INTO daily_activity VALUES($day,$application,1,$duration,$words) ON CONFLICT(day,application) DO UPDATE SET dictations=dictations+1,duration=duration+$duration,words=words+$words";
        cmd.Parameters.AddWithValue("$day",entry.Timestamp.LocalDateTime.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();
        if(InsightsMetrics.IsDictation(entry.Application))
        {
            cmd.Parameters.AddWithValue("$hour",entry.Timestamp.LocalDateTime.Hour);
            cmd.CommandText="INSERT INTO hourly_activity VALUES($day,$hour,1,$words) ON CONFLICT(day,hour) DO UPDATE SET dictations=dictations+1,words=words+$words";
            cmd.ExecuteNonQuery();
        }
        if(InsightsMetrics.IsDictation(entry.Application)&&entry.ElapsedSeconds is double elapsed&&double.IsFinite(elapsed)&&elapsed>=entry.Duration&&elapsed>=0)
        {
            cmd.Parameters.AddWithValue("$elapsed",elapsed);
            cmd.CommandText="INSERT INTO savings_daily VALUES($day,1,$words,$elapsed) ON CONFLICT(day) DO UPDATE SET dictations=dictations+1,words=words+$words,elapsed=elapsed+$elapsed";
            cmd.ExecuteNonQuery();
        }
        if(InsightsMetrics.IsDictation(entry.Application))
        {
            var processing=entry.ProcessingSeconds is double p&&double.IsFinite(p)&&p>=0&&entry.ElapsedSeconds is double e&&double.IsFinite(e)&&e>=Math.Max(0,entry.Duration)&&p<=e?p:(double?)null;
            cmd.Parameters.AddWithValue("$improved",!string.IsNullOrWhiteSpace(entry.Enhanced)&&entry.Enhanced!=entry.Original?1:0);
            cmd.Parameters.AddWithValue("$processing_count",processing.HasValue?1:0);cmd.Parameters.AddWithValue("$processing",processing??0);
            cmd.CommandText="INSERT INTO dictation_verified_daily VALUES($day,1,$improved,$processing_count,$processing) ON CONFLICT(day) DO UPDATE SET dictations=dictations+1,improved=improved+$improved,processing_count=processing_count+$processing_count,processing_seconds=processing_seconds+$processing";
            cmd.ExecuteNonQuery();
        }
        if(entry.DeliveryId is not null&&InsightsMetrics.IsDictation(entry.Application))
        {
            double? Valid(double? value)=>value is double v&&double.IsFinite(v)&&v>=0&&entry.ProcessingSeconds is double post&&double.IsFinite(post)&&post>=0&&entry.ElapsedSeconds is double e&&double.IsFinite(e)&&e>=entry.Duration&&post<=e&&v<=post?v:null;
            var recognition=Valid(entry.RecognitionSeconds);var insertion=Valid(entry.InsertionSeconds);
            cmd.Parameters.AddWithValue("$rc",recognition.HasValue?1:0);cmd.Parameters.AddWithValue("$rs",recognition??0);
            cmd.Parameters.AddWithValue("$ic",insertion.HasValue?1:0);cmd.Parameters.AddWithValue("$is",insertion??0);
            cmd.CommandText="INSERT INTO voice_daily VALUES($day,$language,1,$words,$duration,$improved,$rc,$rs,$ic,$is) ON CONFLICT(day,language) DO UPDATE SET dictations=dictations+1,words=words+$words,duration=duration+$duration,changed=changed+$improved,recognition_count=recognition_count+$rc,recognition=recognition+$rs,insertion_count=insertion_count+$ic,insertion=insertion+$is";
            cmd.ExecuteNonQuery();
        }
        if(!string.IsNullOrWhiteSpace(entry.Enhanced)&&entry.Enhanced!=entry.Original)
        { cmd.CommandText="UPDATE improvement_totals SET count=count+1 WHERE id=1";cmd.ExecuteNonQuery(); }
        transaction.Commit();
        if(storeText&&retentionDays>0)Prune(retentionDays);
        Changed?.Invoke();
    }
    public int Prune(int days,DateTimeOffset? now=null)
    {
        if(days<=0)return 0;
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="PRAGMA secure_delete=ON; DELETE FROM history WHERE stamp < $cutoff";
        command.Parameters.AddWithValue("$cutoff",(now??DateTimeOffset.UtcNow).AddDays(-days).ToUniversalTime().ToString("O"));
        var deleted=command.ExecuteNonQuery();
        if(deleted>0)Changed?.Invoke();
        return deleted;
    }
    public IReadOnlyList<HistoryEntry> Search(string query = "", DateTimeOffset? after = null, DateTimeOffset? before = null, string language = "", string application = "")
    {
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT * FROM history WHERE (original LIKE $q ESCAPE '~' OR enhanced LIKE $q ESCAPE '~') AND stamp >= $after AND stamp <= $before AND ($lang='' OR language=$lang) AND ($app='' OR application=$app) ORDER BY id DESC LIMIT 1000";
        cmd.Parameters.AddWithValue("$q", "%" + query.Replace("~", "~~").Replace("%", "~%").Replace("_", "~_") + "%");
        cmd.Parameters.AddWithValue("$after", after?.ToUniversalTime().ToString("O") ?? ""); cmd.Parameters.AddWithValue("$before", before?.ToUniversalTime().ToString("O") ?? "9999"); cmd.Parameters.AddWithValue("$lang", language); cmd.Parameters.AddWithValue("$app", application);
        using var reader = cmd.ExecuteReader(); var result = new List<HistoryEntry>();
        while (reader.Read())
            result.Add(new(reader.GetInt64(0), DateTimeOffset.Parse(reader.GetString(1)), reader.GetString(2), reader.GetString(3), reader.GetDouble(4), reader.GetString(5), reader.GetString(6), reader.GetString(7))
            {
                Segments = reader.FieldCount > 8 ? DeserializeSegments(reader.GetString(8)) : [],
                Confidence = reader.FieldCount > 9 && !reader.IsDBNull(9) ? reader.GetDouble(9) : null,
                LatencySeconds = reader.FieldCount > 10 && !reader.IsDBNull(10) ? reader.GetDouble(10) : null
            });
        return result;
    }
    public void Delete(long id) { using var db = Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "DELETE FROM history WHERE id=$id"; cmd.Parameters.AddWithValue("$id", id); if(cmd.ExecuteNonQuery()>0)Changed?.Invoke(); }
    public bool UpdateRetainedText(long id,string text)
    {
        if(id<=0||string.IsNullOrWhiteSpace(text)||text.Length>50000)throw new ArgumentException("Enter 1–50,000 characters of saved text.");
        using var db=Open();using var command=db.CreateCommand();command.CommandText="UPDATE history SET enhanced=$text WHERE id=$id";command.Parameters.AddWithValue("$id",id);command.Parameters.AddWithValue("$text",text);return command.ExecuteNonQuery()==1;
    }
    /// <summary>Explicit session undo only. Does not replay usage, timing or delivery aggregates.</summary>
    public bool RestoreRetainedEntry(HistoryEntry entry)
    {
        if(entry.Id<=0||!double.IsFinite(entry.Duration)||entry.Duration<0)throw new ArgumentException("Invalid retained history entry.");
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="INSERT OR IGNORE INTO history(id,stamp,original,enhanced,duration,language,application,model,segments,confidence,latency_seconds) VALUES($id,$stamp,$original,$enhanced,$duration,$language,$application,$model,$segments,$confidence,$latency)";
        command.Parameters.AddWithValue("$id",entry.Id);command.Parameters.AddWithValue("$stamp",entry.Timestamp.ToUniversalTime().ToString("O"));command.Parameters.AddWithValue("$original",entry.Original);command.Parameters.AddWithValue("$enhanced",entry.Enhanced);command.Parameters.AddWithValue("$duration",entry.Duration);command.Parameters.AddWithValue("$language",entry.Language);command.Parameters.AddWithValue("$application",entry.Application);command.Parameters.AddWithValue("$model",entry.Model);command.Parameters.AddWithValue("$segments",SerializeSegments(entry.Segments));command.Parameters.AddWithValue("$confidence",(object?)entry.Confidence??DBNull.Value);command.Parameters.AddWithValue("$latency",(object?)entry.LatencySeconds??DBNull.Value);
        return command.ExecuteNonQuery()==1;
    }
    /// <summary>Stores a renamed speaker list without touching the inserted text.</summary>
    public bool UpdateSegments(long id,IReadOnlyList<TranscriptSegment> segments)
    {
        if(id<=0)throw new ArgumentException("Invalid history entry.");
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="UPDATE history SET segments=$segments WHERE id=$id";
        command.Parameters.AddWithValue("$id",id);command.Parameters.AddWithValue("$segments",SerializeSegments(segments));
        var changed=command.ExecuteNonQuery()==1;
        if(changed)Changed?.Invoke();
        return changed;
    }
    public void ClearHistory() { using var db = Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "PRAGMA secure_delete=ON; DELETE FROM history; PRAGMA wal_checkpoint(TRUNCATE); VACUUM;"; cmd.ExecuteNonQuery(); Changed?.Invoke(); }
    public void ResetStatistics()
    {
        using var db=Open();using var transaction=db.BeginTransaction();using var command=db.CreateCommand();
        command.Transaction=transaction;command.CommandText="DELETE FROM statistics; DELETE FROM daily_activity; DELETE FROM hourly_activity; DELETE FROM savings_daily; DELETE FROM delivery_receipts; DELETE FROM dictation_verified_daily; DELETE FROM voice_daily; UPDATE improvement_totals SET count=0";
        command.ExecuteNonQuery();transaction.Commit();
        Changed?.Invoke();
    }
    public long TextImprovements()
    {
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="SELECT count FROM improvement_totals WHERE id=1";
        return Convert.ToInt64(command.ExecuteScalar());
    }
    public IReadOnlyDictionary<DateOnly,long> DailyActivity(bool includeMeetings=true)
    {
        using var db=Open();using var command=db.CreateCommand();
        command.CommandText="SELECT day,SUM(dictations) FROM daily_activity WHERE ($include=1 OR application COLLATE NOCASE NOT IN ('Meeting','File transcription')) GROUP BY day";
        command.Parameters.AddWithValue("$include",includeMeetings?1:0);
        using var reader=command.ExecuteReader();var result=new Dictionary<DateOnly,long>();
        while(reader.Read())result.Add(DateOnly.ParseExact(reader.GetString(0),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),reader.GetInt64(1));
        return result;
    }
    public IReadOnlyList<Statistic> Statistics()
    {
        using var db = Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT language,application,model,dictations,duration,words FROM statistics"; using var r = cmd.ExecuteReader(); var result = new List<Statistic>();
        while (r.Read()) result.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetDouble(4), r.GetInt64(5))); return result;
    }
    public IReadOnlyList<SavingsDay> TimeSavingsDays()
    {
        using var db=Open();using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT a.day,a.total,COALESCE(s.dictations,0),COALESCE(s.words,0),COALESCE(s.elapsed,0) FROM (SELECT day,SUM(dictations) total FROM daily_activity WHERE application COLLATE NOCASE NOT IN ('Meeting','File transcription') GROUP BY day) a LEFT JOIN savings_daily s ON s.day=a.day ORDER BY a.day";
        using var reader=cmd.ExecuteReader();var days=new List<SavingsDay>();
        while(reader.Read())days.Add(new(DateOnly.ParseExact(reader.GetString(0),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),reader.GetInt64(1),reader.GetInt64(2),reader.GetInt64(3),reader.GetDouble(4)));
        return days;
    }
    public IReadOnlyList<VoiceDay> VoiceDays()
    {
        using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT day,language,dictations,words,duration,changed,recognition_count,recognition,insertion_count,insertion FROM voice_daily ORDER BY day";
        using var r=cmd.ExecuteReader();var rows=new List<VoiceDay>();
        while(r.Read())rows.Add(new(DateOnly.ParseExact(r.GetString(0),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),r.GetString(1),r.GetInt64(2),r.GetInt64(3),r.GetDouble(4),r.GetInt64(5),r.GetInt64(6),r.GetDouble(7),r.GetInt64(8),r.GetDouble(9)));
        return rows;
    }
    public InsightsSnapshot Insights()
    {
        using var db=Open();using var transaction=db.BeginTransaction(deferred:true);using var cmd=db.CreateCommand();cmd.Transaction=transaction;
        var lifetime=new List<ApplicationUsage>();var daily=new List<DailyUsage>();var hourly=new List<HourlyUsage>();var verified=new List<VerifiedUsage>();var savings=new List<SavingsDay>();
        cmd.CommandText="SELECT application,SUM(words),SUM(dictations),SUM(duration) FROM statistics WHERE application COLLATE NOCASE NOT IN ('Meeting','File transcription') GROUP BY application";
        using(var r=cmd.ExecuteReader())while(r.Read())lifetime.Add(new(r.GetString(0),r.GetInt64(1),r.GetInt64(2),r.GetDouble(3)));
        cmd.CommandText="SELECT day,application,words,dictations,duration FROM daily_activity WHERE application COLLATE NOCASE NOT IN ('Meeting','File transcription')";
        using(var r=cmd.ExecuteReader())while(r.Read())daily.Add(new(DateOnly.ParseExact(r.GetString(0),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),r.GetString(1),r.GetInt64(2),r.GetInt64(3),r.GetDouble(4)));
        cmd.CommandText="SELECT day,hour,dictations,words FROM hourly_activity";
        using(var r=cmd.ExecuteReader())while(r.Read())hourly.Add(new(DateOnly.ParseExact(r.GetString(0),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),r.GetInt32(1),r.GetInt64(2),r.GetInt64(3)));
        cmd.CommandText="SELECT day,dictations,improved,processing_count,processing_seconds FROM dictation_verified_daily";
        using(var r=cmd.ExecuteReader())while(r.Read())verified.Add(new(DateOnly.ParseExact(r.GetString(0),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),r.GetInt64(1),r.GetInt64(2),r.GetInt64(3),r.GetDouble(4)));
        var countsByDay=daily.GroupBy(x=>x.Day).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Dictations));var measuredDays=new HashSet<DateOnly>();
        cmd.CommandText="SELECT day,dictations,words,elapsed FROM savings_daily";
        using(var r=cmd.ExecuteReader())while(r.Read())
        {
            var day=DateOnly.ParseExact(r.GetString(0),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            savings.Add(new(day,countsByDay.GetValueOrDefault(day),r.GetInt64(1),r.GetInt64(2),r.GetDouble(3)));measuredDays.Add(day);
        }
        foreach(var pair in countsByDay.Where(x=>!measuredDays.Contains(x.Key)))savings.Add(new(pair.Key,pair.Value,0,0,0));
        cmd.CommandText="SELECT count FROM improvement_totals WHERE id=1";var legacy=Convert.ToInt64(cmd.ExecuteScalar());transaction.Commit();
        return new(lifetime,daily,verified,savings,legacy){HourlyActivity=hourly};
    }
}
public sealed record Statistic(string Language, string Application, string Model, long Dictations, double Duration, long Words);
public static class SafeLog
{
    public static void WriteTiming(string values,bool delivered)
    {
        try { Directory.CreateDirectory(Path.Combine(Brand.DataRoot, "Logs")); File.AppendAllText(Path.Combine(Brand.DataRoot, "Logs", "timings.log"), $"{DateTime.UtcNow:O} delivered={delivered} {values}\n"); } catch (IOException) { }
    }
    public static void Write(string operation, Exception exception)
    {
        // Only allow structured identifiers and exception types: native exceptions can embed user content.
        try { Directory.CreateDirectory(Path.Combine(Brand.DataRoot, "Logs")); File.AppendAllText(Path.Combine(Brand.DataRoot, "Logs", "events.log"), $"{DateTime.UtcNow:O} {new string(operation.Where(char.IsLetterOrDigit).ToArray())} {exception.GetType().Name} 0x{exception.HResult:X8}\n"); } catch (IOException) { }
    }
    /// <summary>Writes diagnostic metadata only. Callers must never pass dictated or selected text.</summary>
    public static void WriteDiagnostic(string eventName, params (string Key, object? Value)[] fields)
    {
        try
        {
            var name = new string(eventName.Where(char.IsLetterOrDigit).ToArray());
            var values = string.Join(" ", fields.Select(field =>
            {
                var key = new string(field.Key.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray());
                var value = (field.Value?.ToString() ?? "null").Replace('\r', ' ').Replace('\n', ' ');
                value = new string(value.Where(c => !char.IsControl(c)).ToArray());
                return $"{key}={value[..Math.Min(value.Length, 240)]}";
            }));
            Directory.CreateDirectory(Path.Combine(Brand.DataRoot, "Logs"));
            File.AppendAllText(Path.Combine(Brand.DataRoot, "Logs", "diagnostics.log"), $"{DateTime.UtcNow:O} event={name} {values}\n");
        }
        catch (IOException) { }
    }
}
