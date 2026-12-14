using System.Windows.Automation;

namespace Klang.App;

/// <summary>In-memory inspection only: no model invocation, file output or automatic clipboard use.</summary>
public sealed class RecognitionComparisonWindow:ThemedWindow
{
    public RecognitionComparisonWindow(AppController controller)
    {
        Title="Recognition comparison";Width=Math.Min(820,SystemParameters.WorkArea.Width-32);Height=Math.Min(700,SystemParameters.WorkArea.Height-32);
        MinWidth=Math.Min(640,Width);MinHeight=Math.Min(500,Height);UseNativeChrome();
        var raw=Ui.Input(controller.LastOriginal,true);raw.IsReadOnly=true;raw.MinHeight=120;
        var processed=Ui.Input(controller.LastText,true);processed.IsReadOnly=true;processed.MinHeight=120;
        AutomationProperties.SetName(raw,"Raw ASR output before text cleanup");AutomationProperties.SetName(processed,"Processed dictation output");
        var hasRaw=!string.IsNullOrWhiteSpace(raw.Text);
        var status=!hasRaw?"Dictate once, then reopen this comparison.":controller.LastSpeechModel.Length==0?"This result has no recorded ASR metadata. It may have been loaded or edited manually.":raw.Text==processed.Text?"Cleanup did not change this text. Any wrong words are already in the ASR output.":"Text processing changed this result. Compare both versions before drawing conclusions.";
        var copyRaw=Ui.Button("Copy raw",()=>controller.Clipboard.SetText(raw.Text));copyRaw.IsEnabled=hasRaw;
        var copyProcessed=Ui.Button("Copy processed",()=>controller.Clipboard.SetText(processed.Text));copyProcessed.IsEnabled=processed.Text.Length>0;
        var language=controller.LastReportedSpeechLanguage is "" or "auto"?"not reported by the engine":controller.LastReportedSpeechLanguage;
        Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=Ui.Stack(
            Ui.Text("Where did the words change?",22),Ui.Text(status,13,true),
            Ui.Text($"Model: {(controller.LastSpeechModel.Length>0?controller.LastSpeechModel:"not recorded")} · Requested language: {(controller.LastRequestedSpeechLanguage.Length>0?controller.LastRequestedSpeechLanguage:"not recorded")} · Language evidence: {language}",12,true),
            Ui.Card(Ui.Text("Raw recognition",16),raw),Ui.Card(Ui.Text("Processed output",16),processed),Ui.Row(copyRaw,copyProcessed),
            Ui.Text("Only the latest in-memory result is shown. This view does not retain audio, enable history, call a writing model or insert text.",12,true))};
        ((FrameworkElement)((ScrollViewer)Content).Content).Margin=new Thickness(24);
    }
}
