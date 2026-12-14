using System.Text.Json;
using System.Windows.Automation;

namespace SonaBar.App;

public sealed class VocabularyPackWindow : ThemedWindow
{
    public VocabularyPackWindow(AppController controller)
    {
        Title="Vocabulary packs";Width=Math.Min(900,SystemParameters.WorkArea.Width-32);Height=Math.Min(700,SystemParameters.WorkArea.Height-32);MinWidth=Math.Min(760,Width);MinHeight=Math.Min(560,Height);UseNativeChrome();
        var pack=VocabularyPack.BuiltIn();
        var search=Ui.Input();search.Width=250;search.MinHeight=34;search.Height=34;AutomationProperties.SetName(search,"Search pack entries");
        var list=new ListBox{Height=280};AutomationProperties.SetName(list,"Vocabulary pack preview");
        var choices=new[]{new CategoryChoice("all","All categories")}.Concat(pack.Categories.Select(x=>new CategoryChoice(x.Id,x.Name))).ToArray();
        var category=new ComboBox{ItemsSource=choices,SelectedIndex=0,Width=250};AutomationProperties.SetName(category,"Vocabulary category");
        var status=Ui.Text("Preview first. Importing never overwrites existing personal spellings.",13,true);
        Button undo=null!,remove=null!,import=null!;
        undo=Ui.Button("Undo last import",()=>
        {
            var receipt=controller.Settings.VocabularyImports.LastOrDefault(x=>x.PackId==pack.Id);
            if(receipt is not null){VocabularyPacks.Undo(controller.Settings,receipt.Id);controller.SaveSettings();Refresh();}
        });
        remove=Ui.DangerButton("Remove category",()=>
        {
            if(category.SelectedItem is CategoryChoice selected&&selected.Id!="all")
            {VocabularyPacks.RemoveCategory(controller.Settings,pack,selected.Id);controller.SaveSettings();Refresh();}
        });
        import=Ui.Button("Import category",()=>Import(((CategoryChoice)category.SelectedItem).Id));
        void Import(string? categoryId)
        {
            var receipt=VocabularyPacks.Import(controller.Settings,pack,categoryId);
            if(receipt is not null)controller.SaveSettings();
            Refresh();status.Text=receipt is null?"All selected terms already exist. Personal spellings were kept.":$"Added {receipt.AddedWords.Length} terms. Existing personal words were kept.";
        }
        void Refresh()
        {
            var selected=(CategoryChoice)category.SelectedItem;
            var entries=pack.Categories.Where(x=>selected.Id=="all"||x.Id==selected.Id)
                .SelectMany(x=>x.Words.Select(word=>new{word,x.Kind})).Where(x=>x.word.Contains(search.Text,StringComparison.OrdinalIgnoreCase)).ToArray();
            list.ItemsSource=entries.Select(x=>x.word+"  ·  "+(x.Kind=="hint"?"hint":"preferred spelling")).ToArray();
            import.IsEnabled=selected.Id!="all";
            var owned=controller.Settings.VocabularyImports.Where(x=>x.PackId==pack.Id).SelectMany(x=>x.AddedWords).ToHashSet(StringComparer.Ordinal);
            remove.IsEnabled=selected.Id!="all"&&pack.Categories.Single(x=>x.Id==selected.Id).Words.Any(owned.Contains);
            undo.IsEnabled=controller.Settings.VocabularyImports.Any(x=>x.PackId==pack.Id);
            status.Text=$"{entries.Length} preview entries · {owned.Count} imported terms still owned by this pack.";
        }
        category.SelectionChanged+=(_,_)=>Refresh();search.TextChanged+=(_,_)=>Refresh();Refresh();
        var export=Ui.Button("Export pack…",()=>
        {
            var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Vocabulary pack|*.json",FileName="sonabar-essential-v1.json"};
            if(dialog.ShowDialog()==true)File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(pack,new JsonSerializerOptions{WriteIndented=true}));
        });
        Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new StackPanel{Margin=new Thickness(24),Children=
        {Ui.Text(pack.Name,22),Ui.Text($"{pack.Categories.Sum(x=>x.Words.Length)} curated terms in {pack.Categories.Length} categories. Optional and stored locally.",13,true),
        Ui.Text("Hints are not replacements. Preferred spellings change capitalization only when writing cleanup is enabled. Parakeet TDT does not support vocabulary boosting in the current runtime. Engine prompts use bounded vocabulary.",13,true),
        Ui.Row(Ui.Stack(Ui.Text("Category",12,true),category),Ui.Stack(Ui.Text("Search entries",12,true),search)),list,status,Ui.Row(import,Ui.Button("Import all",()=>Import(null)),remove,undo,export),
        Ui.Text("Removal and undo affect only terms added by a pack. Saving edits in the main dictionary keeps its entries as personal words.",12,true)}}};
    }
    private sealed record CategoryChoice(string Id,string Name){public override string ToString()=>Name;}
}
