using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Klang.Audio;
using Klang.Meetings;
using Klang.Storage;

namespace Klang.App;

public sealed partial class MainWindow
{
    private readonly ObservableCollection<string> fileRows=[];
    private readonly List<string?> fileQueueSources=[];
    private readonly Dictionary<string,FileResult> fileResults=new(StringComparer.OrdinalIgnoreCase);
    private bool queuePaused;
    private bool fileQueueIncludeSubfolders = true;
    private bool fileRowsHandlerAttached;
    private TaskCompletionSource? queueResume;
    private CancellationTokenSource? fileQueue;
    private string exportFormat="TXT";
    private Button? pauseQueueButton, resumeQueueButton, cancelQueueButton;
    private TextBlock? queueProgress,queueEmptyState;
    private ProgressBar? queueProgressBar;
    private ListBox? fileQueueList;
    private MenuItem? copyTranscriptMenu,openTranscriptMenu;
    private static readonly string[] SupportedFileExtensions=[".wav",".mp3",".m4a",".aac",".flac",".ogg",".mp4",".mov",".mkv",".webm"];

    private sealed record FileResult(string Transcript,string OutputPath);

    private UIElement Files()
    {
        pauseQueueButton=Ui.Button("Pausieren",()=>{if(fileQueue is not null&&!queuePaused){queuePaused=true;queueResume=new(TaskCreationOptions.RunContinuationsAsynchronously);RefreshQueueControls();}});
        resumeQueueButton=Ui.Button("Fortsetzen",()=>{queuePaused=false;queueResume?.TrySetResult();RefreshQueueControls();});
        cancelQueueButton=Ui.Button("Abbrechen",()=>{queuePaused=false;queueResume?.TrySetResult();fileQueue?.Cancel();RefreshQueueControls();});
        queueProgress=Ui.Text("",12,true);
        queueProgressBar=new ProgressBar{Minimum=0,Maximum=1,Value=0,Height=4,Margin=new Thickness(0,6,0,10)};
        queueEmptyState=Studio.Text("Noch keine Dateien in der Warteschlange. Dateien oder Ordner auswählen oder hierher ziehen.",13,"TextSecondary",lineHeight:18);
        queueEmptyState.Margin=new Thickness(0,12,0,12);
        fileQueueList=CreateFileQueueList();
        var exportChoice=Ui.Choice(new[]{"TXT","SRT","VTT"},exportFormat,x=>exportFormat=x);
        exportChoice.Width=double.NaN;
        var outputSummary=Ui.Text("",12,true);
        void UpdateOutputSummary()=>outputSummary.Text=string.IsNullOrWhiteSpace(c.Settings.FileOutputFolder)
            ?"Ausgabe: „Klang Transcripts“ neben jeder Quelldatei"
            :"Ausgabe: "+c.Settings.FileOutputFolder;
        UpdateOutputSummary();
        var chooseOutput=Ui.Button("Ausgabeordner wählen…",()=>
        {
            var dialog=new Microsoft.Win32.OpenFolderDialog{Title="Ausgabeordner für Transkripte wählen"};
            if(dialog.ShowDialog()!=true)return;
            c.Settings.FileOutputFolder=dialog.FolderName;c.SaveSettings();UpdateOutputSummary();
        });
        var resetOutput=Ui.Button("Standardordner",()=>{c.Settings.FileOutputFolder="";c.SaveSettings();UpdateOutputSummary();});
        var speakerModel=c.Models.Catalog.FirstOrDefault(model=>model.Id=="wespeaker");
        var speakerReady=speakerModel is not null&&c.Models.IsInstalled(speakerModel);
        var diarizeToggle=new CheckBox{Content="Sprecher im Export kennzeichnen",IsChecked=c.Settings.DiarizeFileExports,IsEnabled=speakerReady,Margin=new Thickness(0,8,0,0)};
        diarizeToggle.Checked+=(_,_)=>{c.Settings.DiarizeFileExports=true;c.SaveDesktopPreferences();};
        diarizeToggle.Unchecked+=(_,_)=>{c.Settings.DiarizeFileExports=false;c.SaveDesktopPreferences();};
        var speakerHint=Studio.Text(speakerReady?"WeSpeaker erkennt Sprecher in TXT, SRT und VTT.":"WeSpeaker ist nicht installiert – unter Modelle herunterladen.",12,"TextSecondary",lineHeight:16);
        if(!fileRowsHandlerAttached){fileRowsHandlerAttached=true;fileRows.CollectionChanged+=(_,_)=>UpdateFileQueueEmptyState();}

        // Drop stage: the whole dashed area accepts files and the buttons stay real actions.
        var dropGlyph=new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M8,1 V11 M4,5 L8,1 L12,5 M2,13 H14"),
            StrokeThickness=1.6,
            Width=28,Height=28,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,
            Margin=new Thickness(0,0,0,10),
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round
        };
        dropGlyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Accent");
        var dropTitle=Studio.Title("Audio oder Video hier ablegen");dropTitle.FontSize=20;
        var dropHint=Studio.Text("Auch Ordner werden nach unterstützten Dateien durchsucht. Die Verarbeitung bleibt auf diesem PC.",12.5,"TextSecondary",lineHeight:18);
        dropHint.TextAlignment=TextAlignment.Center;dropHint.MaxWidth=460;
        var formats=Studio.Meta(string.Join("  ·  ",SupportedFileExtensions.Select(extension=>extension.TrimStart('.').ToUpperInvariant())));
        formats.TextAlignment=TextAlignment.Center;formats.Margin=new Thickness(0,12,0,0);
        var chooseFiles=Ui.AsyncButton("Dateien wählen…",async()=>{var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="Audio und Video|"+string.Join(';',SupportedFileExtensions.Select(extension=>"*"+extension))};if(dialog.ShowDialog()==true)await ProcessFilesAsync(dialog.FileNames);},true);
        var chooseFolder=Ui.AsyncButton("Ordner wählen…",async()=>{var dialog=new Microsoft.Win32.OpenFolderDialog();if(dialog.ShowDialog()==true)await ProcessFilesAsync([dialog.FolderName]);});
        var subfolders=new CheckBox{Content="Unterordner durchsuchen",IsChecked=fileQueueIncludeSubfolders,Margin=new Thickness(0,8,0,0)};
        subfolders.Checked+=(_,_)=>fileQueueIncludeSubfolders=true;
        subfolders.Unchecked+=(_,_)=>fileQueueIncludeSubfolders=false;
        var dropStack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        dropStack.Children.Add(dropGlyph);dropStack.Children.Add(dropTitle);dropStack.Children.Add(dropHint);dropStack.Children.Add(Ui.Row(chooseFiles,chooseFolder));dropStack.Children.Add(subfolders);dropStack.Children.Add(formats);
        var dashed=new System.Windows.Shapes.Rectangle{RadiusX=12,RadiusY=12,StrokeThickness=1,StrokeDashArray=new DoubleCollection{4,3},IsHitTestVisible=false};
        dashed.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"BorderStrong");
        var dropInner=new Grid();dropInner.Children.Add(dashed);dropInner.Children.Add(new Border{Child=dropStack,Padding=new Thickness(24,24,24,20)});
        var dropZone=new Border{Child=dropInner,CornerRadius=new CornerRadius(Ui.Tokens.RadiusCard),BorderThickness=new Thickness(0),Margin=new Thickness(0,0,0,12),AllowDrop=true};
        dropZone.SetResourceReference(Border.BackgroundProperty,"Card");
        dropZone.DragEnter+=(_,e)=>{dashed.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Accent");e.Effects=System.Windows.DragDropEffects.Copy;e.Handled=true;};
        dropZone.DragOver+=(_,e)=>{e.Effects=System.Windows.DragDropEffects.Copy;e.Handled=true;};
        dropZone.DragLeave+=(_,_)=>dashed.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"BorderStrong");
        dropZone.Drop+=async(_,e)=>{dashed.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"BorderStrong");if(e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] paths)await ProcessFilesAsync(paths);e.Handled=true;};

        var outputCard=Studio.Card(
            Studio.Label("Ausgabe"),
            Ui.Text("Format",12,true),exportChoice,
            outputSummary,
            Ui.Row(chooseOutput,resetOutput),
            diarizeToggle,speakerHint);

        var top=new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        top.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        top.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        top.Children.Add(dropZone);
        Grid.SetColumn(outputCard,1);top.Children.Add(outputCard);
        void ApplyFilesColumns()
        {
            var narrow=top.ActualWidth>0&&top.ActualWidth<680;
            top.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);
            Grid.SetRow(outputCard,narrow?1:0);Grid.SetColumn(outputCard,narrow?0:1);Grid.SetColumnSpan(outputCard,narrow?2:1);
            dropZone.Margin=narrow?new Thickness(0):new Thickness(0,0,12,0);
            outputCard.Margin=narrow?new Thickness(0,12,0,0):new Thickness(12,0,0,0);
        }
        top.SizeChanged+=(_,_)=>ApplyFilesColumns();top.Loaded+=(_,_)=>ApplyFilesColumns();ApplyFilesColumns();

        var queueTitle=Studio.Title("Warteschlange");
        var queueHeader=new Grid();
        queueHeader.ColumnDefinitions.Add(new ColumnDefinition());
        queueHeader.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        queueHeader.Children.Add(queueTitle);
        Grid.SetColumn(queueProgress,1);queueProgress.VerticalAlignment=VerticalAlignment.Center;queueHeader.Children.Add(queueProgress);
        var queueCard=Studio.Card(queueHeader,queueProgressBar,queueEmptyState,fileQueueList,Ui.Row(pauseQueueButton,resumeQueueButton,cancelQueueButton));
        queueCard.Margin=new Thickness(0);

        var content=Ui.Stack(top,queueCard);
        UpdateFileQueueEmptyState();
        RefreshQueueControls();
        return content;
    }
    private ListBox CreateFileQueueList()
    {
        var text=new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("."));
        text.SetBinding(FrameworkElement.ToolTipProperty,new System.Windows.Data.Binding("."));
        text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        text.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        var template=new DataTemplate{VisualTree=text};
        var list=new ListBox{ItemsSource=fileRows,MinHeight=170,MaxHeight=350,ItemTemplate=template};
        copyTranscriptMenu=new MenuItem{Header="Transkript kopieren",Icon=Ui.Icon(Ui.CopySvgIcon,14),IsEnabled=false};
        openTranscriptMenu=new MenuItem{Header="Transkriptdatei öffnen",Icon=Ui.Icon(Ui.FilesSvgIcon,14),IsEnabled=false};
        copyTranscriptMenu.Click+=(_,_)=>CopySelectedFileTranscript();
        openTranscriptMenu.Click+=(_,_)=>OpenSelectedFileTranscript();
        list.ContextMenu=new ContextMenu{Items={copyTranscriptMenu,openTranscriptMenu}};
        list.ContextMenuOpening+=(_,_)=>UpdateFileResultActions();
        list.SelectionChanged+=(_,_)=>UpdateFileResultActions();
        return list;
    }

    private void UpdateFileQueueEmptyState()
    {
        if(queueEmptyState is null||fileQueueList is null)return;
        var empty=fileRows.Count==0;
        queueEmptyState.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
        fileQueueList.Visibility=empty?Visibility.Collapsed:Visibility.Visible;
    }

    private FileResult? SelectedFileResult()
    {
        var index=fileQueueList?.SelectedIndex??-1;
        if(index<0||index>=fileQueueSources.Count||fileQueueSources[index] is not { } source)return null;
        return fileResults.GetValueOrDefault(source);
    }

    private void UpdateFileResultActions()
    {
        var result=SelectedFileResult();
        if(copyTranscriptMenu is not null)copyTranscriptMenu.IsEnabled=result is not null;
        if(openTranscriptMenu is not null)openTranscriptMenu.IsEnabled=result is not null&&File.Exists(result.OutputPath);
    }

    private void CopySelectedFileTranscript()
    {
        var result=SelectedFileResult();
        if(result is null)return;
        try
        {
            c.Clipboard.SetText(result.Transcript);
            c.Inform("Transcript copied to clipboard.");
        }
        catch(Exception error)when(error is ExternalException or InvalidOperationException or Win32Exception)
        {
            c.Notify("Could not copy transcript: "+error.Message);
        }
    }

    private void OpenSelectedFileTranscript()
    {
        var result=SelectedFileResult();
        if(result is null)return;
        try
        {
            if(!File.Exists(result.OutputPath))throw new FileNotFoundException("The exported transcript is no longer available.",result.OutputPath);
            Process.Start(new ProcessStartInfo(result.OutputPath){UseShellExecute=true});
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or ArgumentException)
        {
            c.Notify("Could not open transcript: "+error.Message);
        }
    }

    private void RefreshQueueControls()
    {
        if(pauseQueueButton is not null)pauseQueueButton.IsEnabled=fileQueue is not null&&!queuePaused;
        if(resumeQueueButton is not null)resumeQueueButton.IsEnabled=fileQueue is not null&&queuePaused;
        if(cancelQueueButton is not null)cancelQueueButton.IsEnabled=fileQueue is not null;
        var visible=fileQueue is not null?Visibility.Visible:Visibility.Collapsed;
        if(pauseQueueButton is not null)pauseQueueButton.Visibility=fileQueue is not null&&!queuePaused?Visibility.Visible:Visibility.Collapsed;
        if(resumeQueueButton is not null)resumeQueueButton.Visibility=fileQueue is not null&&queuePaused?Visibility.Visible:Visibility.Collapsed;
        if(cancelQueueButton is not null)cancelQueueButton.Visibility=visible;
        if(queueProgressBar is not null)queueProgressBar.Visibility=visible;
        if(queueProgress is not null)queueProgress.Visibility=visible;
    }
    internal static IReadOnlyList<string> ExpandFileQueuePaths(IEnumerable<string> paths,ISet<string> extensions,ICollection<string>? issues=null,bool includeSubfolders=true)
    {
        var files=new List<string>();
        foreach(var path in paths)
        {
            if(string.IsNullOrWhiteSpace(path))
            {
                issues?.Add("An empty file path was skipped.");
                continue;
            }
            if(Directory.Exists(path))
            {
                foreach(var file in EnumerateSupportedFiles(path,extensions,issues,includeSubfolders))files.Add(file);
            }
            else if(File.Exists(path))
            {
                if(extensions.Contains(Path.GetExtension(path)))files.Add(path);
                else issues?.Add($"Unsupported file skipped: {Path.GetFileName(path)}");
            }
            else issues?.Add($"Could not access file or folder: {Path.GetFileName(path)}");
        }
        return files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static IEnumerable<string> EnumerateSupportedFiles(string root,ISet<string> extensions,ICollection<string>? issues,bool includeSubfolders=true)
    {
        var pending=new Stack<string>();
        pending.Push(root);
        while(pending.Count>0)
        {
            var directory=pending.Pop();
            string[] children;
            try { children=Directory.GetFileSystemEntries(directory); }
            catch(Exception error) when(error is IOException or UnauthorizedAccessException)
            {
                issues?.Add($"Could not scan folder '{directory}': {error.Message}");
                continue;
            }
            foreach(var child in children)
            {
                FileAttributes attributes;
                try { attributes=File.GetAttributes(child); }
                catch(Exception error)when(error is IOException or UnauthorizedAccessException)
                {
                    issues?.Add($"Could not inspect '{child}': {error.Message}");
                    continue;
                }
                if((attributes&FileAttributes.Directory)!=0)
                {
                    if(!includeSubfolders) continue;
                    if((attributes&FileAttributes.ReparsePoint)!=0)
                    {
                        issues?.Add($"Skipped linked folder '{child}' to avoid recursive loops.");
                        continue;
                    }
                    pending.Push(child);
                    continue;
                }
                if(extensions.Contains(Path.GetExtension(child)))yield return child;
            }
        }
    }

    private async Task ProcessFilesAsync(IEnumerable<string> paths)
    {
        if (fileQueue is not null) { c.Notify("A file queue is already running."); return; }
        try
        {
            if(queueProgressBar is not null){queueProgressBar.Maximum=1;queueProgressBar.Value=0;}
            var extensions=new HashSet<string>(SupportedFileExtensions,StringComparer.OrdinalIgnoreCase);
            var issues=new List<string>();
            var files=ExpandFileQueuePaths(paths,extensions,issues,fileQueueIncludeSubfolders);
            fileRows.Clear();
            fileQueueSources.Clear();
            fileResults.Clear();
            foreach(var file in files)
            {
                fileRows.Add($"Pending (0/{files.Count}) · {Path.GetFileName(file)}");
                fileQueueSources.Add(file);
            }
            foreach(var issue in issues)
            {
                fileRows.Add("Import issue · "+issue);
                fileQueueSources.Add(null);
            }
            if(files.Count==0)
            {
                if(queueProgress is not null)queueProgress.Text="No supported files to process";
                c.Notify("No supported audio or video files found. Review the queue for import issues.");
                return;
            }
            fileQueue = new CancellationTokenSource(); queuePaused=false; queueResume=null;RefreshQueueControls();
            var token = fileQueue.Token;
            var format=exportFormat;
            var speakerModel=c.Settings.DiarizeFileExports?c.Models.Catalog.FirstOrDefault(model=>model.Id=="wespeaker"):null;
            var speakerPath=speakerModel is not null&&c.Models.IsInstalled(speakerModel)?c.Models.PathFor(speakerModel):null;
            if(queueProgress is not null)queueProgress.Text=$"0 of {files.Count} completed";
            if(queueProgressBar is not null){queueProgressBar.Maximum=files.Count;queueProgressBar.Value=0;}
            var completed=0; var failed=0;
            for(var i=0;i<files.Count;i++)
            {
                var file=files[i];
                string? wave=null;
                try
                {
                    if(queuePaused&&queueResume is not null)await queueResume.Task.WaitAsync(token);
                    token.ThrowIfCancellationRequested();
                    wave=c.TemporaryWave();
                    fileRows[i]=$"Decoding ({i+1}/{files.Count}) · "+Path.GetFileName(file);await AudioFiles.ConvertAsync(file,wave,token);
                    fileRows[i]=$"Transcribing ({i+1}/{files.Count}) · "+Path.GetFileName(file);var result=await c.TranscribeBackgroundAsync(wave,token);
                    if(speakerPath is not null&&result.Segments.Count>0)
                    {
                        fileRows[i]=$"Sprecher erkennen ({i+1}/{files.Count}) · "+Path.GetFileName(file);
                        try
                        {
                            using var speakers=new SpeakerDiarization();
                            var labeled=await speakers.LabelAsync(wave,result.Segments,speakerPath,token);
                            var speakerNames=SpeakerLabels.Speakers(labeled);
                            if(speakerNames.Count>0)
                            {
                                // The queue waits while the user names the voices; the mapping
                                // then flows into TXT, SRT and VTT of this file.
                                var owner=Application.Current?.MainWindow;
                                var dialog=new SpeakerNamesWindow(owner,speakerNames){Owner=owner};
                                if(dialog.ShowDialog()==true&&dialog.Result is {Count:>0} mapping)
                                    labeled=SpeakerLabels.Rename(labeled,mapping);
                            }
                            result=result with{Segments=SpeakerLabels.Prefix(labeled),Text=SpeakerLabels.Text(labeled)};
                        }
                        catch(Exception error) when(error is not OperationCanceledException){SafeLog.Write("FileSpeakerLabels",error);}
                    }
                    result=result with {Text=OutputPipeline.Format(result.Text,c.Settings.OutputCasing),Segments=result.Segments.Select(s=>s with {Text=OutputPipeline.Format(s.Text,c.Settings.OutputCasing)}).ToList()};
                    var folder=string.IsNullOrWhiteSpace(c.Settings.FileOutputFolder)
                        ?Path.Combine(Path.GetDirectoryName(file)!,"Klang Transcripts")
                        :c.Settings.FileOutputFolder;
                    Directory.CreateDirectory(folder);
                    var content=format=="TXT"?result.Text:TextProcessing.Subtitle(result.Segments,format=="VTT");
                    var output=await WriteExportAsync(folder,Path.GetFileName(file),format,content,token);
                    c.History.Add(new(0,DateTimeOffset.UtcNow,result.Text,"",AudioFiles.Duration(wave).TotalSeconds,result.Language,"File transcription",c.LastSpeechModel),c.Settings.StoreHistory,c.Settings.HistoryRetentionDays);
                    fileResults[file]=new(result.Text,output);
                    c.SetResult(result.Text);completed++;fileRows[i]=$"Completed ({completed}/{files.Count}) · "+output;
                    UpdateFileResultActions();
                }
                catch(OperationCanceledException)
                {
                    fileRows[i]=$"Abgebrochen ({i+1}/{files.Count}) · "+Path.GetFileName(file);
                    for(var pending=i+1;pending<files.Count;pending++)fileRows[pending]=$"Vor dem Start abgebrochen ({pending+1}/{files.Count}) · "+Path.GetFileName(files[pending]);
                    throw;
                }
                catch(Exception error){failed++;fileRows[i]=$"Failed ({i+1}/{files.Count}) · "+Path.GetFileName(file)+" · "+error.Message;}
                finally
                {
                    if(wave is not null)DeleteTemporaryWave(wave,file);
                    if(queueProgress is not null)queueProgress.Text=$"{completed+failed} of {files.Count} processed · {completed} completed, {failed} failed";
                    if(queueProgressBar is not null)queueProgressBar.Value=completed+failed;
                }
            }
            c.Notify(failed==0?"File queue finished":$"File queue finished with {failed} failed file(s)");
        }
        catch(OperationCanceledException){c.Notify("Datei-Warteschlange abgebrochen");}
        catch(Exception e){c.Notify(e.Message);}
        finally { fileQueue?.Dispose(); fileQueue=null; queuePaused=false; queueResume=null;RefreshQueueControls(); }
    }

    private void DeleteTemporaryWave(string path,string source)
    {
        try { File.Delete(path); }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException)
        {
            c.Notify($"Could not remove temporary audio for {Path.GetFileName(source)}: {error.Message}");
        }
    }

    internal static async Task<string> WriteExportAsync(string folder,string sourceName,string format,string content,CancellationToken token)
    {
        var draft=Path.Combine(folder,"."+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            await File.WriteAllTextAsync(draft,content,token);
            var extension="."+format.ToLowerInvariant();
            for(var suffix=0;;suffix++)
            {
                var name=suffix==0?sourceName+extension:$"{sourceName} ({suffix}){extension}";
                var output=Path.Combine(folder,name);
                try { File.Move(draft,output); return output; }
                catch(IOException) when(File.Exists(output)) { }
            }
        }
        finally { if(File.Exists(draft))File.Delete(draft); }
    }
}
