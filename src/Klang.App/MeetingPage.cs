using System.Diagnostics;
using System.IO;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Klang.Audio;
using Klang.Meetings;
using Klang.Core;

namespace Klang.App;

public sealed partial class MainWindow
{
    private MeetingNote? currentNote;
    private string notePane="Transcript";
    private TaskCompletionSource? meetingStop;
    private IMeetingCapture? activeMeetingCapture;
    private MeetingIndicator? meetingIndicator;
    private CaptureMode meetingMode=CaptureMode.Microphone;
    private bool meetingConsent,noteSummarizing;
    private TextBox? noteTitle,noteFolder,noteTags,noteTranscript,noteSummary,notePoints,noteDecisions,noteActions;
    private TextBlock? noteStatus,meetingClockLabel,playbackStatus;
    private Button? meetingStartButton,meetingStopButton,meetingPauseButton,meetingCancelButton,markButton;
    private CheckBox? meetingConsentBox;
    private ComboBox? meetingCaptureChoice;
    private DispatcherTimer? noteSaveTimer;
    private readonly System.Windows.Media.MediaPlayer meetingPlayer=new();
    private DispatcherTimer? playbackTimer;
    private ListBox? segmentList, markerList;
    private ComboBox? speakerPicker;
    private List<MeetingSegment> editingSegments=[];
    private List<MeetingMarker> editingMarkers=[];
    internal Func<string,IMeetingCapture> MeetingCaptureFactory {get;set;}=directory=>new MeetingCapture(directory);
    internal Func<string,CancellationToken,Task<TranscriptionResult>>? MeetingTranscriber {get;set;}
    private UIElement Meetings()
    {
        noteSaveTimer?.Stop();
        var recent=new ListBox{MinHeight=160,MaxHeight=360,DisplayMemberPath="Title"};AutomationProperties.SetName(recent,"Recent meeting notes");var emptyTitle=Ui.Text("No meeting notes yet",14);var emptyDescription=Ui.Text("Create a meeting note or import a transcript to get started.",12,true);var emptyState=Ui.Stack(emptyTitle,emptyDescription);emptyState.HorizontalAlignment=HorizontalAlignment.Center;emptyState.VerticalAlignment=VerticalAlignment.Center;emptyState.Margin=new Thickness(16);var search=Ui.Input("");search.Height=32;search.Padding=new Thickness(8,4,8,4);search.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;AutomationProperties.SetName(search,"Search meeting notes");var folderFilter=Ui.Input("");folderFilter.Height=32;folderFilter.Padding=new Thickness(8,4,8,4);folderFilter.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;AutomationProperties.SetName(folderFilter,"Filter meeting folder");
        LoadEditingLists();
        void Reload()
        {
            recent.ItemsSource=c.Notes.Search(search.Text,folderFilter.Text,includeContent:false);
            var noMatches=!string.IsNullOrWhiteSpace(search.Text)||!string.IsNullOrWhiteSpace(folderFilter.Text);
            emptyTitle.Text=noMatches?"No matching meeting notes":"No meeting notes yet";
            emptyDescription.Text=noMatches?"Try a different search or folder filter.":"Create a meeting note or import a transcript to get started.";
            emptyState.Visibility=recent.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
        }
        var reloadTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
        reloadTimer.Tick+=(_,_)=>{reloadTimer.Stop();Reload();};
        void ScheduleReload(){reloadTimer.Stop();reloadTimer.Start();}
        search.TextChanged+=(_,_)=>ScheduleReload();folderFilter.TextChanged+=(_,_)=>ScheduleReload();Reload();
        recent.SelectionChanged+=(_,_)=>{if(c.Busy)return;if(recent.SelectedItem is MeetingNote selected){SaveNoteEdits();currentNote=c.Notes.Get(selected.Id);LoadEditingLists();Navigate("Meetings");}};
        var left=new DockPanel();var searchGroup=Ui.Stack(Ui.Text("Search",12,true),search);var filterFolderGroup=Ui.Stack(Ui.Text("Filter folder",12,true),folderFilter);var filterFields=new UniformGrid{Columns=1};filterFields.Children.Add(searchGroup);filterFields.Children.Add(filterFolderGroup);var filters=Ui.Stack(Ui.Text("Meeting notes",16),filterFields);left.SizeChanged+=(_,_)=>{var twoColumns=left.ActualWidth>=480;filterFields.Columns=twoColumns?2:1;filterFolderGroup.Margin=twoColumns?new Thickness(8,0,0,0):new Thickness(0);};DockPanel.SetDock(filters,Dock.Top);left.Children.Add(filters);var noteActionsRow=Ui.Row(Ui.Button("New meeting note",()=>{if(c.Busy)return;SaveNoteEdits();currentNote=MeetingNote.Create();LoadEditingLists();c.Notes.Save(currentNote);Navigate("Meetings");}),Ui.AsyncButton("Import transcript…",ImportNoteAsync));DockPanel.SetDock(noteActionsRow,Dock.Bottom);left.Children.Add(noteActionsRow);recent.MaxHeight=double.PositiveInfinity;recent.MinHeight=64;var listSurface=new Grid();listSurface.Children.Add(recent);listSurface.Children.Add(emptyState);left.Children.Add(listSurface);
        var editor=new StackPanel();noteStatus=Ui.Text("Meeting notes stay on this PC.",12,true);editor.Children.Add(noteStatus);
        meetingClockLabel=Ui.Text(meetingStop is null?"Ready · recording starts only when you choose Start":activeMeetingCapture?.IsPaused==true?"Paused · microphone stopped":"Recording.",13);editor.Children.Add(meetingClockLabel);
        meetingStartButton=Ui.AsyncButton("Start meeting recording",StartMeetingAsync,true);meetingStopButton=Ui.Button("Stop",()=>meetingStop?.TrySetResult());meetingPauseButton=Ui.AsyncButton("Pause / resume",async()=>{if(activeMeetingCapture is null)return;if(activeMeetingCapture.IsPaused)activeMeetingCapture.Resume();else await activeMeetingCapture.PauseAsync();c.SetMeetingStatus(activeMeetingCapture.IsPaused?"Meeting paused":"Meeting recording");UpdateMeetingClock();});
        meetingCancelButton=Ui.Button("Cancel recording",()=>{meetingStop?.TrySetResult();c.Cancel();});markButton=Ui.Button("Add mark",AddMeetingMark);meetingStartButton.ToolTip="Confirm participant consent in Recording options before starting.";ToolTipService.SetShowOnDisabled(meetingStartButton,true);editor.Children.Add(Ui.Row(meetingStartButton,meetingPauseButton,markButton,meetingStopButton,meetingCancelButton));
        meetingCaptureChoice=Ui.Choice(Enum.GetValues<CaptureMode>(),meetingMode,value=>{if(meetingStop is null)meetingMode=value;});editor.Children.Add(Ui.SettingRow("Capture input","Microphone, system audio or both. Source labels are not the same as verified speaker identities.",meetingCaptureChoice));
        meetingConsentBox=Ui.Check("I have informed participants and have permission to record.",meetingConsent,value=>{meetingConsent=value;RefreshMeetingControls();});var sourceRow=(UIElement)editor.Children[editor.Children.Count-1];editor.Children.RemoveAt(editor.Children.Count-1);var options=new Expander{Header="Recording options · consent & audio source",IsExpanded=currentNote is null&&meetingStop is null,Content=Ui.Stack(sourceRow,meetingConsentBox),Margin=new Thickness(0,0,0,12)};options.SetResourceReference(Control.ForegroundProperty,"TextPrimary");AutomationProperties.SetName(options,"Meeting recording options");editor.Children.Add(options);
        if(currentNote is null)editor.Children.Add(Ui.Card(Ui.Text("Meeting recording and notes",20),Ui.Text("Start a recording with participant consent, or create a meeting note and import a transcript. Live text arrives in roughly five-second batches. Markers and speaker names can be added during or after recording.",13,true)));
        else
        {
            TextBox Field(string label,string value,int height,bool multiline=false,StackPanel? group=null)
            {var input=Ui.Input(value,multiline);input.Height=height;input.MinHeight=height;input.Padding=new Thickness(8,4,8,4);input.VerticalScrollBarVisibility=multiline?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;AutomationProperties.SetName(input,label);var target=group??editor;target.Children.Add(Ui.Text(label,12,true));target.Children.Add(input);return input;}
            noteTitle=Field("Note title",currentNote.Title,36);noteTitle.MaxLength=160;
            var metadata=new Grid{Margin=new Thickness(0,0,0,8)};metadata.ColumnDefinitions.Add(new());metadata.ColumnDefinitions.Add(new());var folderGroup=new StackPanel{Margin=new Thickness(0,0,12,0)};var tagsGroup=new StackPanel();metadata.Children.Add(folderGroup);Grid.SetColumn(tagsGroup,1);metadata.Children.Add(tagsGroup);editor.Children.Add(metadata);
            noteFolder=Field("Folder",currentNote.Folder,32,false,folderGroup);noteFolder.MaxLength=80;noteTags=Field("Tags (comma-separated)",currentNote.Tags,32,false,tagsGroup);noteTags.MaxLength=400;

            var transcriptGroup=new StackPanel();var summaryGroup=new StackPanel();var actionsGroup=new StackPanel();
            noteTranscript=Field("Transcript",currentNote.Transcript,180,true,transcriptGroup);noteTranscript.MaxLength=1_000_000;
            segmentList=new ListBox{MinHeight=120,MaxHeight=220,Margin=new Thickness(0,8,0,8)};AutomationProperties.SetName(segmentList,"Transcript segments");
            RefreshSegmentList();
            segmentList.SelectionChanged+=(_,_)=>{if(segmentList.SelectedIndex is int selected && selected>=0 && selected<editingSegments.Count) SeekToSegment(editingSegments[selected]);};
            transcriptGroup.Children.Add(Ui.Text("Segments (click to play)",12,true));transcriptGroup.Children.Add(segmentList);
            var renameRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
            speakerPicker=new ComboBox{Width=150,Margin=new Thickness(0,0,8,0)};AutomationProperties.SetName(speakerPicker,"Speaker to rename");renameRow.Children.Add(speakerPicker);
            var speakerName=Ui.Input("");speakerName.Width=180;AutomationProperties.SetName(speakerName,"New speaker name");renameRow.Children.Add(speakerName);
            renameRow.Children.Add(Ui.Button("Sprecher umbenennen",()=>RenameSelectedSpeaker(speakerName.Text)));transcriptGroup.Children.Add(renameRow);

            noteSummary=Field("Summary",currentNote.Summary,100,true,summaryGroup);notePoints=Field("Key points",currentNote.KeyPoints,84,true,summaryGroup);noteDecisions=Field("Decisions",currentNote.Decisions,84,true,actionsGroup);noteActions=Field("Action items",currentNote.ActionItems,100,true,actionsGroup);foreach(var box in new[]{noteSummary,notePoints,noteDecisions,noteActions})box.MaxLength=50000;

            var markersGroup=new StackPanel();
            markerList=new ListBox{MinHeight=90,MaxHeight=180};AutomationProperties.SetName(markerList,"Meeting markers");RefreshMarkerList();
            markerList.SelectionChanged+=(_,_)=>{if(markerList.SelectedItem is MeetingMarker m)SeekToMarker(m);};
            markersGroup.Children.Add(Ui.Text("Markers (click to jump)",12,true));markersGroup.Children.Add(markerList);
            markersGroup.Children.Add(Ui.Row(Ui.Button("Remove selected marker",RemoveSelectedMarker)));

            var pane=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};var labels=new List<TextBlock>();
            foreach(var (name,body) in new[]{("Transcript",transcriptGroup),("Summary",summaryGroup),("Decisions & actions",actionsGroup),("Markers",markersGroup)})
            {var label=Ui.Text(name,13);label.Margin=new Thickness(0);if(notePane==name){label.TextDecorations=TextDecorations.Underline;pane.Content=body;}var tab=Ui.Button(name,()=>{notePane=name;foreach(var existing in labels)existing.TextDecorations=null;label.TextDecorations=TextDecorations.Underline;pane.Content=body;});tab.Template=RailTemplate();tab.Content=label;tab.Height=32;tab.Margin=new Thickness(0,0,12,0);tab.Padding=new Thickness(8,4,8,4);labels.Add(label);tabs.Children.Add(tab);}
            editor.Children.Add(tabs);editor.Children.Add(pane);

            playbackStatus=Ui.Text("No audio loaded.",12,true);
            var playbackRow=Ui.Row(Ui.Button("Play",PlayMeetingAudio),Ui.Button("Pause",()=>meetingPlayer.Pause()),Ui.Button("Stop",StopMeetingAudio));
            editor.Children.Add(Ui.Card(Ui.Text("Audio playback",16),playbackStatus,playbackRow,Ui.Text("Click a segment or marker to jump to its timestamp.",12,true)));

            editor.Children.Add(Ui.Text("Local AI summaries are generated only on request. Review factual accuracy; the original transcript remains available.",12,true));
            editor.Children.Add(Ui.Row(Ui.Button("Save note",SaveNoteEdits),Ui.AsyncButton("Summarize locally",SummarizeCurrentNoteAsync),Ui.Button("Export TXT…",()=>ExportNote(false)),Ui.Button("Export Markdown…",()=>ExportNote(true)),Ui.Button("Export PDF…",ExportNotePdf),Ui.DangerButton("Delete note",()=>{if(c.Busy||!Confirm("Delete this local note? This cannot be undone."))return;c.Notes.Delete(currentNote.Id);currentNote=null;LoadEditingLists();Navigate("Meetings");})));
            noteSaveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};noteSaveTimer.Tick+=(_,_)=>{noteSaveTimer.Stop();SaveNoteEdits();};
            foreach(var input in new[]{noteTitle,noteFolder,noteTags,noteTranscript,noteSummary,notePoints,noteDecisions,noteActions})input.TextChanged+=(_,_)=>{if(meetingStop is not null)return;noteStatus.Text="Saving meeting note locally…";noteSaveTimer.Stop();noteSaveTimer.Start();};
            EnsurePlaybackTimer();
        }
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=editor,Margin=new Thickness(16,0,0,0)};AutomationProperties.SetName(scroll,"Meeting editor");
        var layout=new Grid{MaxWidth=1120,Height=Math.Max(480,ActualHeight-220)};
        layout.ColumnDefinitions.Add(new(){Width=new GridLength(224)});layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new());layout.RowDefinitions.Add(new());
        layout.Children.Add(left);layout.Children.Add(scroll);
        void UpdateLayout()
        {
            layout.Height=Math.Max(480,ActualHeight-220);
            var narrow=layout.ActualWidth<820;
            layout.ColumnDefinitions[0].Width=narrow?new GridLength(1,GridUnitType.Star):new GridLength(224);
            layout.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);
            layout.RowDefinitions[0].Height=narrow?new GridLength(256):new GridLength(1,GridUnitType.Star);
            layout.RowDefinitions[1].Height=narrow?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetRow(left,0);Grid.SetColumn(left,0);Grid.SetColumnSpan(left,narrow?2:1);
            Grid.SetRow(scroll,narrow?1:0);Grid.SetColumn(scroll,narrow?0:1);Grid.SetColumnSpan(scroll,narrow?2:1);
            scroll.Margin=narrow?new Thickness(0,12,0,0):new Thickness(16,0,0,0);
        }
        layout.SizeChanged+=(_,_)=>UpdateLayout();UpdateLayout();RefreshMeetingControls();return layout;
    }

    private void LoadEditingLists(){editingSegments=currentNote?.SafeSegments().ToList()??[];editingMarkers=currentNote?.SafeMarkers().OrderBy(x=>x.Offset).ToList()??[];}
    private void RefreshSegmentList()
    {
        if(segmentList is null)return;
        segmentList.ItemsSource=null;
        segmentList.ItemsSource=editingSegments.Select(s=>$"[{s.Start:hh\\:mm\\:ss}] {s.Speaker}: {s.Text}").ToList();
        if(speakerPicker is null)return;
        var previous=speakerPicker.SelectedItem as string;
        var speakers=editingSegments.Select(s=>s.Speaker).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        speakerPicker.ItemsSource=speakers;
        speakerPicker.SelectedItem=previous is not null&&speakers.Contains(previous)?previous:speakers.FirstOrDefault();
    }
    private void RefreshMarkerList(){if(markerList is null)return;markerList.ItemsSource=null;markerList.ItemsSource=editingMarkers.Select(m=>$"[{m.Offset:hh\\:mm\\:ss}] {m.Label}").ToList();}

    internal void SaveNoteEdits()
    {
        noteSaveTimer?.Stop();if(currentNote is null||meetingStop is not null||noteTitle is null)return;
        if(string.IsNullOrWhiteSpace(noteTitle.Text)){if(noteStatus is not null)noteStatus.Text="Enter a note title before saving.";return;}
        currentNote=currentNote with{Title=noteTitle.Text.Trim(),Folder=noteFolder!.Text.Trim(),Tags=noteTags!.Text.Trim(),Transcript=noteTranscript!.Text,Summary=noteSummary!.Text,KeyPoints=notePoints!.Text,Decisions=noteDecisions!.Text,ActionItems=noteActions!.Text,Segments=editingSegments.ToList(),Markers=editingMarkers.ToList()};c.Notes.Save(currentNote);currentNote=c.Notes.Get(currentNote.Id);LoadEditingLists();if(noteStatus is not null)noteStatus.Text="Saved locally";
    }
    private void RefreshMeetingControls(){if(meetingCancelButton is not null)meetingCancelButton.IsEnabled=meetingStop is not null;if(meetingConsentBox is not null)meetingConsentBox.IsEnabled=meetingStop is null;if(meetingCaptureChoice is not null)meetingCaptureChoice.IsEnabled=meetingStop is null;if(meetingStartButton is not null)meetingStartButton.IsEnabled=meetingStop is null&&!c.Busy&&meetingConsent;if(meetingStopButton is not null)meetingStopButton.IsEnabled=meetingStop is not null;if(meetingPauseButton is not null)meetingPauseButton.IsEnabled=activeMeetingCapture is not null;if(markButton is not null)markButton.IsEnabled=meetingStop is not null;foreach(var box in new[]{noteTitle,noteFolder,noteTags,noteTranscript,noteSummary,notePoints,noteDecisions,noteActions})if(box is not null)box.IsReadOnly=meetingStop is not null||noteSummarizing;}
    private void UpdateMeetingClock(){if(activeMeetingCapture is {} capture){meetingIndicator?.Update(capture.Elapsed,capture.IsPaused);if(meetingClockLabel is not null){meetingClockLabel.SetResourceReference(TextBlock.ForegroundProperty,capture.IsPaused?"Muted":"Danger");meetingClockLabel.Text=$"{(capture.IsPaused?"Paused · capture stopped":"● Recording locally")} · {capture.Elapsed:hh\\:mm\\:ss}";}}}

    private void AddMeetingMark()
    {
        if(activeMeetingCapture is null||currentNote is null)return;
        var label="Mark "+(editingMarkers.Count+1);
        editingMarkers.Add(new(activeMeetingCapture.Elapsed,label));
        editingMarkers=editingMarkers.OrderBy(x=>x.Offset).ToList();
        SaveNoteEdits();RefreshMarkerList();if(noteStatus is not null)noteStatus.Text=$"Marker added at {activeMeetingCapture.Elapsed:hh\\:mm\\:ss}.";
    }
    private void RemoveSelectedMarker(){if(markerList?.SelectedIndex is int idx && idx>=0 && idx<editingMarkers.Count){editingMarkers.RemoveAt(idx);SaveNoteEdits();RefreshMarkerList();}}

    private void RenameSelectedSpeaker(string? newName)
    {
        if(string.IsNullOrWhiteSpace(newName))return;
        var oldName=speakerPicker?.SelectedItem as string;
        if(string.IsNullOrWhiteSpace(oldName)&&segmentList?.SelectedIndex is int idx&&idx>=0&&idx<editingSegments.Count)oldName=editingSegments[idx].Speaker;
        if(string.IsNullOrWhiteSpace(oldName))return;
        for(var i=0;i<editingSegments.Count;i++) if(string.Equals(editingSegments[i].Speaker,oldName,StringComparison.Ordinal)) editingSegments[i]=editingSegments[i] with {Speaker=newName.Trim()};
        RebuildTranscriptFromSegments();
        SaveNoteEdits();RefreshSegmentList();if(noteStatus is not null)noteStatus.Text=$"Speaker '{oldName}' renamed.";
    }
    private void RebuildTranscriptFromSegments()
    {
        if(editingSegments.Count==0||noteTranscript is null)return;
        noteTranscript.Text=string.Join("\n\n",editingSegments.Select(s=>$"[{s.Start:hh\\:mm\\:ss}] {s.Speaker}\n{s.Text}"));
    }

    private string? CurrentAudioPath(){if(currentNote is null)return null; if(!string.IsNullOrWhiteSpace(currentNote.AudioPath)&&File.Exists(currentNote.AudioPath))return currentNote.AudioPath; return null;}
    private void PlayMeetingAudio(){var path=CurrentAudioPath(); if(path is null){if(playbackStatus is not null)playbackStatus.Text="No retained meeting audio found for this note.";return;} if(meetingPlayer.Source?.LocalPath!=path){meetingPlayer.Open(new Uri(path));} meetingPlayer.Play(); playbackTimer?.Start(); if(playbackStatus is not null)playbackStatus.Text="Playing…";}
    private void StopMeetingAudio(){meetingPlayer.Stop(); playbackTimer?.Stop(); if(playbackStatus is not null)playbackStatus.Text="Stopped.";}
    private void SeekToSegment(MeetingSegment seg){var path=CurrentAudioPath(); if(path is null)return; if(meetingPlayer.Source?.LocalPath!=path)meetingPlayer.Open(new Uri(path)); meetingPlayer.Position=seg.Start; meetingPlayer.Play(); playbackTimer?.Start(); HighlightSegmentAt(seg.Start); if(playbackStatus is not null)playbackStatus.Text=$"Playing from {seg.Start:hh\\:mm\\:ss} ({seg.Speaker})";}
    private void SeekToMarker(MeetingMarker marker){var path=CurrentAudioPath(); if(path is null)return; if(meetingPlayer.Source?.LocalPath!=path)meetingPlayer.Open(new Uri(path)); meetingPlayer.Position=marker.Offset; meetingPlayer.Play(); playbackTimer?.Start(); HighlightSegmentAt(marker.Offset); if(playbackStatus is not null)playbackStatus.Text=$"Playing from marker {marker.Offset:hh\\:mm\\:ss}";}
    private void EnsurePlaybackTimer(){if(playbackTimer is not null)return; playbackTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)}; playbackTimer.Tick+=(_,_)=>{if(meetingPlayer.Source is null){playbackTimer.Stop();return;} HighlightSegmentAt(meetingPlayer.Position);}; meetingPlayer.MediaEnded+=(_,_)=>playbackTimer?.Stop();}
    private void HighlightSegmentAt(TimeSpan position){if(segmentList is null||editingSegments.Count==0)return; var idx=editingSegments.FindLastIndex(s=>s.Start<=position); if(idx<0)idx=0; if(segmentList.SelectedIndex!=idx)segmentList.SelectedIndex=idx;}

    internal async Task StartMeetingAsync()
    {
        if(c.Busy)throw new InvalidOperationException("Finish the current operation first.");if(!meetingConsent)throw new InvalidOperationException("Inform participants and confirm recording permission first.");
        SaveNoteEdits();currentNote=MeetingNote.Create() with{Title="Meeting "+DateTime.Now.ToString("g")};LoadEditingLists();c.Notes.Save(currentNote);var id=currentNote.Id;
        await c.RunExclusiveAsync(async token=>
        {
            using var capture=MeetingCaptureFactory(Path.Combine(Brand.DataRoot,"Temp"));activeMeetingCapture=capture;meetingStop=new(TaskCreationOptions.RunContinuationsAsynchronously);Navigate("Meetings");
            var retainedDir=Path.Combine(Brand.DataRoot,"Meetings",id);Directory.CreateDirectory(retainedDir);
            RecordingRecovery.Mark($"meeting-{id}", new RecoveryManifest("meeting", retainedDir, id, DateTimeOffset.UtcNow, currentNote?.Title));
            var retainedChunks=new List<(string Path, TimeSpan Offset, string Source)>();
            var speakerModel = c.Models.Catalog.FirstOrDefault(m => m.Id == "wespeaker" && c.Models.IsInstalled(m));
            var speakerModelPath = speakerModel is null ? null : c.Models.PathFor(speakerModel);
            using var diarization = speakerModelPath is not null ? new SpeakerDiarization() : null;
            if (diarization is not null && noteStatus is not null) noteStatus.Text = "Automatic speaker recognition active (WeSpeaker).";
            if (diarization is null && noteStatus is not null) noteStatus.Text = "Speaker model not installed; segments stay unassigned until a speaker model is installed. You can rename speakers manually.";
            capture.Error+=message=>Dispatcher.BeginInvoke(()=>{c.Notify(message);c.Cancel();});var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};timer.Tick+=(_,_)=>UpdateMeetingClock();
            async Task Consume()
            {
                await foreach(var chunk in capture.Chunks.ReadAllAsync())
                {
                    var keptPath=Path.Combine(retainedDir,$"chunk-{retainedChunks.Count:0000}-{SanitizeFileName(chunk.Source)}.wav");
                    try{File.Copy(chunk.Path,keptPath,true); retainedChunks.Add((keptPath,chunk.Offset,chunk.Source));}
                    catch(IOException){keptPath="";}
                    var wave=c.TemporaryWave();try
                    {
                        token.ThrowIfCancellationRequested();await AudioFiles.ConvertCapturedWaveAsync(chunk.Path,wave,token);var result=await (MeetingTranscriber?.Invoke(wave,token)??c.TranscribeAsync(wave,token));token.ThrowIfCancellationRequested();
                        if(!string.IsNullOrWhiteSpace(result.Text))
                        {
                            var note=c.Notes.Get(id)!;
                            var speaker="Sprecher (nicht zugeordnet)";
                            var end=chunk.Offset+result.Duration;
                            if(end<=chunk.Offset) end=chunk.Offset+TimeSpan.FromSeconds(5);
                            if(diarization is not null && speakerModelPath is not null)
                            {
                                try
                                {
                                    var localEnd = result.Duration > TimeSpan.Zero ? result.Duration : (end - chunk.Offset);
                                    if(localEnd <= TimeSpan.Zero) localEnd = TimeSpan.FromSeconds(5);
                                    var labeled = await diarization.LabelAsync(wave, new List<TranscriptSegment>{ new(TimeSpan.Zero, localEnd, result.Text.Trim(), "") }, speakerModelPath, token);
                                    var assigned = labeled.FirstOrDefault()?.Speaker;
                                    if(!string.IsNullOrWhiteSpace(assigned)) speaker = assigned == "Unknown speaker" ? "Sprecher (nicht zugeordnet)" : assigned;
                                }
                                catch(Exception ex) { Klang.Storage.SafeLog.Write("MeetingDiarization", ex); speaker = "Sprecher (nicht zugeordnet)"; }
                            }
                            var segment=new MeetingSegment(chunk.Offset,end,speaker,result.Text.Trim());
                            var segments=note.SafeSegments().ToList();segments.Add(segment);
                            var transcript=string.Join("\n\n",segments.Select(s=>$"[{s.Start:hh\\:mm\\:ss}] {s.Speaker}\n{s.Text}"));
                            note=note with{Transcript=transcript,Duration=capture.Elapsed.TotalSeconds,Segments=segments};
                            await Task.Run(()=>c.Notes.Save(note),token);currentNote=c.Notes.Get(id);LoadEditingLists();if(noteTranscript is not null)noteTranscript.Text=currentNote!.Transcript;RefreshSegmentList();
                        }
                    }
                    catch(OperationCanceledException){}
                    catch(Exception){c.Notify("A meeting transcript section failed. Recording is stopping; completed text stays in notes.");c.Cancel();}
                    finally{try{File.Delete(wave);File.Delete(chunk.Path);}catch(IOException){}}
                }
            }
            Task? consumer=null;
            try{capture.Start(meetingMode,c.Settings.MicrophoneId);c.SetMeetingStatus("Meeting recording");meetingIndicator=new(()=>meetingStop?.TrySetResult());meetingIndicator.Update(capture.Elapsed,false);meetingIndicator.Show();timer.Start();UpdateMeetingClock();consumer=Consume();await meetingStop.Task.WaitAsync(token);}
            finally
            {
                timer.Stop();meetingIndicator?.Close();meetingIndicator=null;try{await capture.StopAsync();if(consumer is not null)await consumer;}finally{
                    var saved=c.Notes.Get(id);if(saved is not null){
                        var audioPath=TryBuildMeetingAudio(retainedDir,retainedChunks);
                        c.Notes.Save(saved with{Duration=capture.Elapsed.TotalSeconds,AudioPath=audioPath??saved.AudioPath,Markers=editingMarkers.ToList(),Segments=editingSegments.Count>0?editingSegments.ToList():saved.SafeSegments().ToList()});
                        currentNote=c.Notes.Get(id);LoadEditingLists();
                    }
                    RecordingRecovery.Clear($"meeting-{id}");
                    meetingStop=null;activeMeetingCapture=null;meetingConsent=false;if(meetingConsentBox is not null)meetingConsentBox.IsChecked=false;c.SetMeetingStatus("Ready");RefreshMeetingControls();if(meetingClockLabel is not null)meetingClockLabel.Text="Stopped · meeting audio retained for playback; transcript saved.";
                }
            }
        });var finished=c.Notes.Get(id);if(finished is not null&&!string.IsNullOrWhiteSpace(finished.Transcript))c.History.Add(new(0,DateTimeOffset.UtcNow,finished.Transcript,"",finished.Duration,c.Settings.Language,"Meeting",c.LastSpeechModel),c.Settings.StoreHistory,c.Settings.HistoryRetentionDays);Navigate("Meetings");
    }

    private static string SanitizeFileName(string name){foreach(var c in Path.GetInvalidFileNameChars()) name=name.Replace(c,'_'); return string.IsNullOrWhiteSpace(name)?"audio":name;}
    private static string? TryBuildMeetingAudio(string directory,List<(string Path, TimeSpan Offset, string Source)> chunks)
    {
        try
        {
            var files=chunks.Select(x=>x.Path).Where(File.Exists).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToList();
            if(files.Count==0)return null;
            if(files.Count==1) return files[0];
            var output=Path.Combine(directory,"meeting-audio.wav");
            if(TryConcatenateWavFiles(files,output)) return output;
            return files[0];
        }
        catch { return chunks.Select(x=>x.Path).FirstOrDefault(File.Exists); }
    }
    private static bool TryConcatenateWavFiles(IReadOnlyList<string> files,string output)
    {
        try
        {
            byte[]? fmt=null; int dataOffset=-1; int dataSize=0; var chunks=new List<byte[]>();
            foreach(var file in files)
            {
                var bytes=File.ReadAllBytes(file);
                if(bytes.Length<44) return false;
                if(System.Text.Encoding.ASCII.GetString(bytes,0,4)!="RIFF"||System.Text.Encoding.ASCII.GetString(bytes,8,4)!="WAVE") return false;
                int pos=12; int fmtPos=-1; int fmtLen=0; int dPos=-1; int dLen=0;
                while(pos+8<=bytes.Length)
                {
                    var id=System.Text.Encoding.ASCII.GetString(bytes,pos,4);
                    var len=BitConverter.ToInt32(bytes,pos+4);
                    if(pos+8+len>bytes.Length) break;
                    if(id=="fmt "){fmtPos=pos+8; fmtLen=len;}
                    if(id=="data"){dPos=pos+8; dLen=len; break;}
                    pos+=8+len+(len%2);
                }
                if(fmtPos<0||dPos<0) return false;
                var thisFmt=bytes.AsSpan(fmtPos,fmtLen).ToArray();
                if(fmt is null) { fmt=thisFmt; dataOffset=dPos; dataSize=dLen; }
                else { if(!fmt.AsSpan().SequenceEqual(thisFmt)) return false; }
                var payload=new byte[dLen];
                Buffer.BlockCopy(bytes,dPos,payload,0,dLen);
                chunks.Add(payload);
            }
            if(fmt is null) return false;
            var total=chunks.Sum(x=>x.Length);
            using var fs=new FileStream(output,FileMode.Create,FileAccess.Write,FileShare.None);
            using var bw=new BinaryWriter(fs);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + fmt.Length + total);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(fmt.Length);
            bw.Write(fmt);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(total);
            foreach(var chunk in chunks) bw.Write(chunk);
            return true;
        }
        catch { return false; }
    }

    private async Task ImportNoteAsync()
    {
        if(c.Busy)return;var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Transcript|*.txt;*.md"};if(dialog.ShowDialog(this)!=true)return;if(new FileInfo(dialog.FileName).Length>2_000_000)throw new InvalidDataException("Import a transcript up to 2 MB.");var text=await File.ReadAllTextAsync(dialog.FileName);if(text.Length>1_000_000)throw new InvalidDataException("Transcript exceeds one million characters.");SaveNoteEdits();currentNote=MeetingNote.Create() with{Title=Path.GetFileNameWithoutExtension(dialog.FileName)[..Math.Min(160,Path.GetFileNameWithoutExtension(dialog.FileName).Length)],Transcript=text};LoadEditingLists();c.Notes.Save(currentNote);Navigate("Meetings");
    }
    private async Task SummarizeCurrentNoteAsync()
    {
        if(currentNote is null||c.Busy)return;SaveNoteEdits();var id=currentNote.Id;noteSummarizing=true;RefreshMeetingControls();try{await c.RunExclusiveAsync(async token=>{var note=c.Notes.Get(id)!;var summary=await c.SummarizeNoteAsync(note.Transcript,token);c.Notes.Save(note with{Summary=summary.Summary,KeyPoints=string.Join("\n",summary.KeyPoints),Decisions=string.Join("\n",summary.Decisions),ActionItems=string.Join("\n",summary.ActionItems)});});currentNote=c.Notes.Get(id);LoadEditingLists();}finally{noteSummarizing=false;RefreshMeetingControls();}Navigate("Meetings");
    }
    private void ExportNote(bool markdown){SaveNoteEdits();if(currentNote is null)return;var dialog=new Microsoft.Win32.SaveFileDialog{Filter=markdown?"Markdown|*.md":"Text|*.txt",FileName="Klang-note."+(markdown?"md":"txt")};if(dialog.ShowDialog(this)==true)File.WriteAllText(dialog.FileName,currentNote.Export(markdown));}
    private void ExportNotePdf(){SaveNoteEdits();if(currentNote is null)return;var dialog=new Microsoft.Win32.SaveFileDialog{Filter="PDF|*.pdf",FileName="Klang-note.pdf"};if(dialog.ShowDialog(this)==true){var document=new MeetingDocument{Title=currentNote.Title,Date=currentNote.Created,Duration=TimeSpan.FromSeconds(currentNote.Duration),Summary=currentNote.Summary+"\n\nKey points\n"+currentNote.KeyPoints+"\n\nDecisions\n"+currentNote.Decisions+"\n\nAction items\n"+currentNote.ActionItems};if(currentNote.SafeSegments().Count>0){foreach(var s in currentNote.SafeSegments()) document.Segments.Add(new(s.Start,s.End,s.Text,s.Speaker));} else {document.Segments.Add(new(TimeSpan.Zero,document.Duration,currentNote.Transcript));} MeetingExport.Pdf(document,dialog.FileName);}}
}
