using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using Klang.Core;

namespace Klang.App;

/// <summary>Themed WPF menu over the existing tray icon; builds only when opened.</summary>
internal sealed class DesktopTrayMenu
{
    private readonly AppController c;
    private readonly Action show,exit,checkUpdates;
    internal ContextMenu? Current {get;private set;}
    internal DesktopTrayMenu(AppController controller,Action show,Action exit,Action checkUpdates)
    {c=controller;this.show=show;this.exit=exit;this.checkUpdates=checkUpdates;}
    internal ContextMenu Build()
    {
        var menu=new ContextMenu{MinWidth=260,MaxWidth=340,MaxHeight=Math.Max(180,SystemParameters.WorkArea.Height-40)};
        AutomationProperties.SetName(menu,"Klang menu");
        MenuItem Item(string label,Action action,bool enabled=true,string? shortcut=null)
        {
            var item=new MenuItem{Header=label,IsEnabled=enabled,InputGestureText=shortcut??""};
            AutomationProperties.SetName(item,label);item.Click+=(_,_)=>action();menu.Items.Add(item);return item;
        }
        menu.Items.Add(new Separator());Item("Klang öffnen",show);
        Item(c.Machine.State is OperationState.Recording or OperationState.Paused?"Finish dictation":"Start dictation",c.ToggleDictation,!c.Paused&&(!c.Busy||c.Machine.State is OperationState.Recording or OperationState.Paused),c.Settings.PlainHotkey.ToString());
        Item("Meeting",()=>c.OpenWorkspace("Meetings"));
        Item("Transkription: "+c.ProviderSummary,()=>c.OpenWorkspace("Cloud"));
        Item("Paste last transcript",async()=>{try{await c.PasteLastTranscriptAsync();}catch(Exception error){c.Notify(error.Message);}},!c.Busy&&!string.IsNullOrWhiteSpace(c.LastText));
        Item("Edit selected text",c.EditSelection,!c.Busy,c.Settings.EditHotkey.ToString());
        menu.Items.Add(new Separator());
        var mic=Item("Microphone",()=>{});mic.Items.Add(Choice("Windows default",c.Settings.MicrophoneId is null,()=>SetMicrophone(null)));
        foreach(var device in c.Audio.Microphones())mic.Items.Add(Choice(device.Name,c.Settings.MicrophoneId==device.Id,()=>SetMicrophone(device.Id)));
        mic.Items.Add(new Separator());mic.Items.Add(Command("Microphone settings",()=>c.OpenWorkspace("Audio")));mic.IsEnabled=!c.Busy;
        var languages=Item("Languages",()=>{});languages.ToolTip=c.SpeechLanguageSummary;
        foreach(var language in c.SupportedLanguages())languages.Items.Add(Choice(language.Name,c.Settings.Language==language.Code,()=>{c.Settings.Language=language.Code;c.SaveDesktopPreferences();}));
        languages.IsEnabled=!c.Busy&&c.SpeechSupportsLanguageSelection;
        if(!c.SpeechSupportsLanguageSelection)languages.Header="Language · automatic (model)";
        var profiles=Item("Processing profile",()=>{});profiles.IsEnabled=!c.Busy;
        foreach(var profile in Enum.GetValues<DesktopProcessingProfile>())
        {
            var option=Choice(profile.ToString(),DesktopProcessingProfiles.Current(c.Settings)==profile,()=>{DesktopProcessingProfiles.Apply(c.Settings,profile);c.ApplyEngineSettings();c.SaveDesktopPreferences();});
            option.ToolTip=profile switch{DesktopProcessingProfile.Eco=>"CPU only, Quiet worker cap and post-dictation model release. Slower recognition.",DesktopProcessingProfile.Maximum=>"Up to eight Parakeet CPU workers; optional GPU writing. Does not select or download a new model.",_=>"Four Parakeet workers; CPU processing. Keeps your selected model."};profiles.Items.Add(option);
        }
        menu.Items.Add(new Separator());Item(c.Paused?"Resume Klang":"Pause Klang",()=>c.Paused=!c.Paused,!c.Busy);
        Item("Settings",()=>c.OpenWorkspace("General"));Item("Check for updates",checkUpdates,!c.Busy);
        menu.Items.Add(new Separator());Item("Exit",exit);
        return menu;
    }
    private void SetMicrophone(string? id){c.Settings.MicrophoneId=id;c.SaveDesktopPreferences();}
    private static MenuItem Command(string text,Action action){var item=new MenuItem{Header=text};item.Click+=(_,_)=>action();return item;}
    private static MenuItem Choice(string text,bool selected,Action action)
    {var item=Command(text,action);item.IsCheckable=true;item.IsChecked=selected;return item;}
    internal void Open()
    {
        c.RememberForegroundWindow();Current?.SetCurrentValue(ContextMenu.IsOpenProperty,false);
        Current=Build();Current.Placement=PlacementMode.MousePoint;Current.IsOpen=true;
    }
}
