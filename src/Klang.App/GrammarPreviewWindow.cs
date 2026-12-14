using System.Windows.Automation;

namespace Klang.App;

public sealed class GrammarPreviewWindow : ThemedWindow
{
    private readonly Func<Task> check;
    internal Task CheckAsync()=>check();
    public GrammarPreviewWindow(AppController controller,string? initialText=null)
    {
        Title="Local grammar review";Width=Math.Min(820,SystemParameters.WorkArea.Width-32);Height=Math.Min(700,SystemParameters.WorkArea.Height-32);MinWidth=Math.Min(640,Width);MinHeight=Math.Min(500,Height);UseNativeChrome();
        var source=Ui.Input(initialText??controller.LastText,true);source.MinHeight=120;
        var result=Ui.Input("",true);result.IsReadOnly=true;result.MinHeight=120;
        AutomationProperties.SetName(source,"Original text");AutomationProperties.SetName(result,"Corrected text");
        var status=Ui.Text("Uses your installed local Ollama model. Nothing is inserted or submitted automatically.",13,true);
        var copy=Ui.Button("Copy corrected text",()=>controller.Clipboard.SetText(result.Text));copy.IsEnabled=false;
        var cancellation=new CancellationTokenSource();
        check=async()=>
        {
            if(string.IsNullOrWhiteSpace(source.Text))throw new InvalidOperationException("Enter text to review first.");
            cancellation.Dispose();cancellation=new CancellationTokenSource();
            copy.IsEnabled=false;source.IsEnabled=false;status.Text="Checking locally…";
            try
            {
                await controller.RunExclusiveAsync(async operation=>
                {
                    using var linked=CancellationTokenSource.CreateLinkedTokenSource(operation,cancellation.Token);
                    var correction=await controller.PreviewLocalGrammarAsync(source.Text,linked.Token);
                    result.Text=correction.Candidate;status.Text=correction.Status;copy.IsEnabled=result.Text.Length>0;
                });
            }
            catch(OperationCanceledException){status.Text="Cancelled. Original kept.";}
            finally{source.IsEnabled=true;}
        };
        var run=Ui.AsyncButton("Correct locally",CheckAsync,true);
        Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new StackPanel{Margin=new Thickness(24),Children=
        {Ui.Text("Keep your meaning. Review the changes.",22),Ui.Text("Dictation uses lightweight rules. This explicit local model review can change spelling and wording; inspect the result before copying.",13,true),
        Ui.Card(Ui.Text("Original",16),source),Ui.Row(run,Ui.Button("Cancel",()=>cancellation.Cancel())),status,
        Ui.Card(Ui.Text("Corrected",16),result,copy)}}};
        Closed+=(_,_)=>{cancellation.Cancel();cancellation.Dispose();};
    }
}
