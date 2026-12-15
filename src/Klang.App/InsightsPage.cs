using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using Klang.Core;

namespace Klang.App;

public sealed partial class MainWindow
{
    private sealed record ActivityBucket(DateOnly Start,DateOnly End,long Words,long Dictations,double Seconds,bool HasData,string Label);
    private sealed record HeatmapWindow(DateOnly Start,DateOnly End,DateOnly GridStart,int Weeks);
    private sealed record CategoryChoice(string Label,string Value) { public override string ToString()=>Label; }

    // Studio surfaces for the Insights dashboard: graphite cards, a hairline border and
    // light ink that stays readable on them in both themes.
    private static readonly SolidColorBrush insightsSurface=FrozenBrush(0x24,0x24,0x28);
    private static readonly SolidColorBrush insightsBorder=FrozenBrush(0x32,0x32,0x38);
    private static readonly SolidColorBrush insightsInk=FrozenBrush(0xF5,0xF5,0xF7);
    private static readonly SolidColorBrush insightsLabelInk=FrozenBrush(0xA1,0xA1,0xA6);
    private static readonly SolidColorBrush insightsNoteInk=FrozenBrush(0x8E,0x8E,0x93);
    private static readonly SolidColorBrush insightsAccent=FrozenBrush(0x0A,0x84,0xFF);
    private static readonly SolidColorBrush insightsAccentInk=FrozenBrush(0x8F,0xCB,0xFF);
    private static readonly SolidColorBrush insightsHeatEmpty=FrozenBrush(0x2E,0x2E,0x33);
    private static readonly SolidColorBrush insightsBarTrack=FrozenAlpha(0x26);
    private static readonly SolidColorBrush[] insightsHeatLevels=[FrozenAlpha(0x33),FrozenAlpha(0x59),FrozenAlpha(0x80),FrozenAlpha(0xA6),FrozenAlpha(0xCC)];

    private static readonly CategoryChoice[] CategoryChoices =
    [
        new("Nicht kategorisiert",""),
        ..InsightsMetrics.Categories.Select(category=>new CategoryChoice(CategoryLabel(category),category))
    ];

    private static SolidColorBrush FrozenBrush(byte red,byte green,byte blue)
    {
        var brush=new SolidColorBrush(Color.FromRgb(red,green,blue));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush FrozenAlpha(byte alpha)
    {
        var brush=new SolidColorBrush(Color.FromArgb(alpha,0x0A,0x84,0xFF));
        brush.Freeze();
        return brush;
    }

    /// <summary>The one dark studio card used for the dashboard metrics and activity surfaces.</summary>
    private static Border InsightPanel(UIElement child) => new()
    {
        Background=insightsSurface,
        BorderBrush=insightsBorder,
        BorderThickness=new Thickness(1),
        CornerRadius=new CornerRadius(12),
        Padding=new Thickness(18,16,18,16),
        Child=child
    };

    /// <summary>A quiet, theme-aware card for the supporting sections below the dashboard.</summary>
    private static Border QuietPanel(params UIElement[] elements)
    {
        var panel=new Border
        {
            BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(12),
            Padding=new Thickness(18,16,18,16),
            Margin=new Thickness(0,0,0,12),
            Child=Ui.Stack(elements)
        };
        panel.SetResourceReference(Border.BackgroundProperty,"Card");
        panel.SetResourceReference(Border.BorderBrushProperty,"Border");
        return panel;
    }

    /// <summary>A label/value row for the quiet details card, keeping the established automation names.</summary>
    private static Grid QuietMetricRow(string label,string value,string note)
    {
        var row=new Grid{Margin=new Thickness(0,0,0,10)};
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var copy=new StackPanel{Margin=new Thickness(0,0,16,0),VerticalAlignment=VerticalAlignment.Center};
        var title=new TextBlock{Text=label,FontSize=12,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,2)};
        title.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        var hint=new TextBlock{Text=note,FontSize=11,TextWrapping=TextWrapping.Wrap,LineHeight=15,Margin=new Thickness(0)};
        hint.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        copy.Children.Add(title);
        copy.Children.Add(hint);
        row.Children.Add(copy);
        var amount=new TextBlock{Text=value,FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Right,Margin=new Thickness(0)};
        amount.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        AutomationProperties.SetName(amount,label+" value");
        Grid.SetColumn(amount,1);
        row.Children.Add(amount);
        return row;
    }

    private static TextBlock InsightText(string text,double size,SolidColorBrush ink,FontWeight? weight=null)
        => new()
        {
            Text=text,
            FontSize=size,
            FontWeight=weight??FontWeights.Normal,
            Foreground=ink,
            TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0)
        };

    /// <summary>A text-only action that stays a real, keyboard reachable button.</summary>
    private static Button InsightLink(string text,Action action,string? automationName=null)
    {
        var button=new Button
        {
            Content=text,
            Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),
            Padding=new Thickness(0),
            Margin=new Thickness(0),
            MinWidth=0,
            MinHeight=0,
            FontSize=11,
            FontWeight=FontWeights.SemiBold,
            Foreground=insightsAccentInk,
            HorizontalAlignment=HorizontalAlignment.Left,
            HorizontalContentAlignment=HorizontalAlignment.Left
        };
        AutomationProperties.SetName(button,automationName??text);
        button.Click+=(_,_)=>action();
        return button;
    }

    private static Button InsightArrow(string glyph,string automationName)
    {
        var button=new Button
        {
            Content=glyph,
            Width=26,
            Height=26,
            MinWidth=26,
            MinHeight=26,
            Padding=new Thickness(0),
            Margin=new Thickness(4,0,0,0),
            FontSize=15,
            FontWeight=FontWeights.SemiBold,
            Background=Brushes.Transparent,
            BorderBrush=insightsBorder,
            BorderThickness=new Thickness(1),
            Foreground=insightsLabelInk,
            HorizontalContentAlignment=HorizontalAlignment.Center,
            VerticalContentAlignment=VerticalAlignment.Center
        };
        AutomationProperties.SetName(button,automationName);
        return button;
    }

    /// <summary>A slim proportional bar in the Klang accent blue.</summary>
    private static Grid InsightBar(int percent)
    {
        percent=Math.Clamp(percent,0,100);
        var bar=new Grid{Height=6,Margin=new Thickness(0,6,0,0)};
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(percent,GridUnitType.Star)});
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-percent,GridUnitType.Star)});
        var track=new Border{CornerRadius=new CornerRadius(3),Background=insightsBarTrack};
        Grid.SetColumnSpan(track,2);
        bar.Children.Add(track);
        if(percent>0)bar.Children.Add(new Border{CornerRadius=new CornerRadius(3),Background=insightsAccent});
        return bar;
    }

    private static StackPanel InsightStat(string label,string value,string? automationName=null)
    {
        var valueBlock=new TextBlock{Text=value,FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=insightsInk,Margin=new Thickness(0)};
        if(automationName is not null)AutomationProperties.SetName(valueBlock,automationName);
        var labelBlock=new TextBlock{Text=label,FontSize=10.5,Foreground=insightsNoteInk,Margin=new Thickness(0,1,0,0)};
        var panel=new StackPanel{Margin=new Thickness(0,0,20,8)};
        panel.Children.Add(valueBlock);
        panel.Children.Add(labelBlock);
        return panel;
    }

    private static string SavingsHeadline(SavingsEstimate estimate) => estimate.MeasuredDictations==0?"Nicht verfügbar"
        :InsightsMetrics.HasEnoughSavingsData(estimate)?FormatSignedDuration(estimate.SavedSeconds)
        :"Vorläufige Schätzung";

    private static string SavingsDetail(SavingsEstimate estimate) => estimate.MeasuredDictations==0
        ?"Noch keine vollständigen Zeitdaten verfügbar"
        :InsightsMetrics.HasEnoughSavingsData(estimate)
            ?"Verglichen mit deiner gespeicherten Tippgeschwindigkeit"
            :$"Nur {estimate.MeasuredDictations:N0} vollständige Diktate ({estimate.MeasuredWords:N0} Wörter); diese Schätzung ist vorläufig";

    private UIElement Insights()
    {
        var snapshot=c.History.Insights();
        var count=snapshot.Lifetime.Sum(x=>Math.Max(0,x.Dictations));
        if(count==0)
        {
            var empty=Ui.Stack(
                InsightHeader(null),
                Ui.Hero(Ui.Text("Insights starten mit deinem ersten Diktat",26),Ui.Text("Aktivität und Zeitersparnis werden aus gespeicherten Aggregatdaten berechnet. Keine Beispielwerte.",14,true)),
                QuietPanel(Ui.Text("Deine Daten",17),Ui.Text("Insights brauchen keinen Textverlauf. Meetings und Datei-Transkriptionen sind ausgenommen; gespeicherte Transkripte bleiben in den Datenschutz-Einstellungen optional.",12,true)),
                InsightFooter());
            return InsightPageRoot(empty);
        }

        var words=snapshot.Lifetime.Sum(x=>Math.Max(0,x.Words));
        var seconds=snapshot.Lifetime.Sum(x=>ValidSeconds(x.RecordingSeconds));
        var avgWords=count>0?(double)words/count:0;
        var avgSeconds=count>0?seconds/count:0;
        var overallRate=seconds>0?words*60d/seconds:(double?)null;
        var today=DateOnly.FromDateTime(DateTime.Today);
        var estimate=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
        var dailyByDate=snapshot.Daily
            .GroupBy(x=>x.Day)
            .ToDictionary(group=>group.Key,group=>(
                Words:group.Sum(x=>Math.Max(0,x.Words)),
                Dictations:group.Sum(x=>Math.Max(0,x.Dictations)),
                Seconds:group.Sum(x=>ValidSeconds(x.RecordingSeconds))));
        var streaks=InsightsMetrics.Streaks(snapshot.Daily.Where(day=>day.Dictations>0).Select(day=>day.Day),today);
        var hourlyTotals=snapshot.HourlyActivity
            .Where(item=>item.Hour is >=0 and <24&&item.Dictations>0)
            .GroupBy(item=>item.Hour)
            .Select(group=>(Hour:group.Key,Dictations:group.Sum(item=>item.Dictations)))
            .OrderByDescending(item=>item.Dictations)
            .ThenBy(item=>item.Hour)
            .ToArray();
        var activeHour=hourlyTotals.FirstOrDefault();
        var hourCoverage=hourlyTotals.Sum(item=>item.Dictations);

        var voice=VoiceMetrics.Summarize(c.History.VoiceDays(),new SavingsRange(DateOnly.MinValue,today));
        var verifiedDictations=snapshot.Verified.Sum(x=>Math.Max(0,x.Dictations));
        var improvedOutputs=snapshot.Verified.Sum(x=>Math.Max(0,x.Improved));
        var processingCount=snapshot.Verified.Sum(x=>Math.Max(0,x.ProcessingCount));
        var processingSeconds=snapshot.Verified.Sum(x=>ValidSeconds(x.ProcessingSeconds));
        var insertionAverage=voice.InsertionCount>0?voice.InsertionSeconds/voice.InsertionCount:(double?)null;
        var timingTotal=snapshot.Savings.Sum(x=>Math.Max(0,x.TotalDictations));
        var timingMeasured=snapshot.Savings.Sum(x=>Math.Max(0,x.MeasuredDictations));

        var period=Ui.Choice(new[]{"Letzte 7 Tage","Letzte 30 Tage"},"Letzte 7 Tage",static _=>{});
        period.MinWidth=142;
        period.Height=30;
        period.FontSize=12;
        period.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(period,"Zeitraum");

        FrameworkElement? savingsTarget=null;
        var detailsLink=InsightLink("Details",()=>savingsTarget?.BringIntoView(),"Details zur Zeitersparnis");
        var (wordsCard,_)=InsightKpi("Diktierte Wörter",words.ToString("N0",CultureInfo.CurrentCulture),"Erfolgreich eingefügte Diktate","Diktierte Wörter value");
        var (rateCard,_)=InsightKpi("Sprechtempo",overallRate is double rate?$"{rate:N0} WPM":"—",overallRate.HasValue?"Wörter pro Minute aus Aufnahmezeit":"Aufnahmezeit nicht verfügbar","Sprechtempo value");
        var (dictationsCard,_)=InsightKpi("Diktate",count.ToString("N0",CultureInfo.CurrentCulture),$"Ø {avgWords:N1} Wörter pro Diktat · ohne Meetings","Diktate value");
        var (savingsCard,savingsMetric)=InsightKpi("Geschätzte Zeitersparnis",SavingsHeadline(estimate),
            estimate.MeasuredDictations==0?"Noch keine vollständigen Zeitdaten":"Gegenüber deiner Tippgeschwindigkeit","Geschätzte Zeitersparnis value",detailsLink);

        var savingsHeadline=new TextBlock{Text=SavingsHeadline(estimate),FontSize=22,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap,LineHeight=28,Margin=new Thickness(0,0,0,2)};
        savingsHeadline.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        AutomationProperties.SetName(savingsHeadline,"Estimated time saved value");
        var savingsDetailText=new TextBlock{Text=SavingsDetail(estimate),FontSize=11,TextWrapping=TextWrapping.Wrap,LineHeight=15,Margin=new Thickness(0)};
        savingsDetailText.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        var savingsSection=BuildSavingsCard(snapshot,savingsHeadline,savingsDetailText,savingsMetric);
        savingsTarget=savingsSection;

        var detailsCard=QuietPanel(
            Ui.Text("Weitere Messwerte",15),
            QuietMetricRow("Durchschnittliches Sprechtempo",overallRate is double averageRate?$"{averageRate:N0} WPM":"—",overallRate.HasValue?"Gewichtet über Wörter und Aufnahmezeit":"Aufnahmedauer nicht verfügbar"),
            QuietMetricRow("Aufnahmezeit",seconds>0?FormatLongDuration(seconds):"—",avgSeconds>0?$"Durchschnitt {FormatShortDuration(avgSeconds)} pro Diktat":"Aufnahmedauer nicht verfügbar"),
            QuietMetricRow("Aktuelle Serie",$"{streaks.Current:N0} Tage","Aufeinanderfolgende Diktat-Tage bis heute oder gestern"),
            QuietMetricRow("Längste Serie",$"{streaks.Longest:N0} Tage","Längste zusammenhängende Serie in den gespeicherten Daten"),
            QuietMetricRow("Aktivste Stunde",hourlyTotals.Length==0?"Nicht verfügbar":$"{activeHour.Hour:00}:00–{(activeHour.Hour+1)%24:00}:00",
                hourlyTotals.Length==0?"Ältere Aktivität enthält keine Stunden-Daten":$"Basierend auf {hourCoverage:N0} Diktaten mit erfasster Stunde; ältere Daten können fehlen"));

        var privacyCard=QuietPanel(
            Ui.Text("Daten & Datenschutz",15),
            Ui.Text($"Basierend auf erfolgreich eingefügten Diktaten auf diesem PC. Der Transkript-Verlauf ist {(c.Settings.StoreHistory?"an":"aus")} und wird getrennt von diesen Aggregatwerten gespeichert. Tage ohne gespeicherte Aktivität haben keinen Balken; fehlende Aufnahmezeit ergibt kein Sprechtempo.",12,true));

        var root=Ui.Stack(
            InsightHeader(period),
            InsightKpiGrid(wordsCard,rateCard,dictationsCard,savingsCard),
            InsightColumns(InsightDesktopUsage(snapshot),InsightActivityCard(dailyByDate,streaks,period,today)),
            InsightBottomStrip(count,verifiedDictations,processingCount,processingSeconds,insertionAverage,timingMeasured,timingTotal,improvedOutputs,dailyByDate,today),
            savingsSection,
            detailsCard,
            privacyCard,
            InsightFooter());
        return InsightPageRoot(root);
    }

    /// <summary>Owns the page headline: the shared page header is hidden while Insights is open.</summary>
    private FrameworkElement InsightPageRoot(FrameworkElement root)
    {
        // The currentPage guard keeps a background prefetch of Insights from collapsing the
        // header while the user is reading another page.
        void CollapseHeader(){ if(pageHeader is not null&&currentPage=="Insights")pageHeader.Visibility=Visibility.Collapsed; }
        CollapseHeader();
        root.Loaded+=(_,_)=>CollapseHeader();
        return root;
    }

    private static FrameworkElement InsightHeader(ComboBox? period)
    {
        var title=new TextBlock{Text="Insights",FontSize=30,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,2),TextWrapping=TextWrapping.Wrap};
        title.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        var subtitle=new TextBlock{Text="Deine Diktat-Aktivität, Sprechtempo und Zeitersparnis – lokal auf diesem PC.",FontSize=12.5,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0)};
        subtitle.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        var copy=new StackPanel{Margin=new Thickness(0,0,12,0)};
        copy.Children.Add(title);
        copy.Children.Add(subtitle);
        var row=new Grid{Margin=new Thickness(0,0,0,16)};
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.Children.Add(copy);
        if(period is not null)
        {
            var label=new TextBlock{Text="Zeitraum",FontSize=10.5,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,3),HorizontalAlignment=HorizontalAlignment.Right};
            label.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
            var picker=new StackPanel{VerticalAlignment=VerticalAlignment.Top};
            picker.Children.Add(label);
            picker.Children.Add(period);
            Grid.SetColumn(picker,1);
            row.Children.Add(picker);
        }
        return row;
    }

    private static double KpiFontSize(string value)=>value.Length switch
    {
        <=6=>32,
        <=9=>27,
        <=12=>23,
        _=>19
    };

    private static (Border Card,TextBlock Value) InsightKpi(string label,string value,string hint,string automationName,FrameworkElement? extra=null)
    {
        var fontSize=KpiFontSize(value);
        var number=new TextBlock
        {
            Text=value,
            FontSize=fontSize,
            FontWeight=FontWeights.SemiBold,
            Foreground=insightsInk,
            TextWrapping=TextWrapping.Wrap,
            LineHeight=fontSize*1.15,
            Margin=new Thickness(0,0,0,6)
        };
        AutomationProperties.SetName(number,automationName);
        var heading=new TextBlock{Text=label,FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=insightsLabelInk,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,3)};
        var note=new TextBlock{Text=hint,FontSize=10.5,Foreground=insightsNoteInk,TextWrapping=TextWrapping.Wrap,LineHeight=14,Margin=new Thickness(0)};
        var stack=new StackPanel();
        stack.Children.Add(number);
        stack.Children.Add(heading);
        if(hint.Length>0)stack.Children.Add(note);
        if(extra is not null)
        {
            extra.Margin=new Thickness(0,6,0,0);
            stack.Children.Add(extra);
        }
        var card=InsightPanel(stack);
        card.MinHeight=120;
        return (card,number);
    }

    /// <summary>Four equal KPI cards, collapsing to 2×2 and then a single column.</summary>
    private static UniformGrid InsightKpiGrid(params FrameworkElement[] cards)
    {
        var grid=new UniformGrid{Columns=4,Margin=new Thickness(0,0,0,4)};
        foreach(var card in cards)grid.Children.Add(card);
        void Apply()
        {
            var width=grid.ActualWidth;
            grid.Columns=width is >0 and <300?1:width is >0 and <720?2:4;
            for(var index=0;index<grid.Children.Count;index++)
            {
                var lastColumn=(index+1)%grid.Columns==0;
                ((FrameworkElement)grid.Children[index]).Margin=new Thickness(0,0,lastColumn?0:10,10);
            }
        }
        grid.SizeChanged+=(_,_)=>Apply();
        grid.Loaded+=(_,_)=>Apply();
        return grid;
    }

    /// <summary>Two dashboard columns that stack into one at narrow widths.</summary>
    private static Grid InsightColumns(FrameworkElement left,FrameworkElement right)
    {
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        left.VerticalAlignment=VerticalAlignment.Top;
        right.VerticalAlignment=VerticalAlignment.Top;
        grid.Children.Add(left);
        grid.Children.Add(right);
        void Apply()
        {
            var narrow=grid.ActualWidth is >0 and <760;
            Grid.SetRow(left,0);Grid.SetColumn(left,0);Grid.SetColumnSpan(left,narrow?2:1);
            Grid.SetRow(right,narrow?1:0);Grid.SetColumn(right,narrow?0:1);Grid.SetColumnSpan(right,narrow?2:1);
            left.Margin=narrow?new Thickness(0,0,0,12):new Thickness(0,0,6,0);
            right.Margin=narrow?new Thickness(0):new Thickness(6,0,0,0);
            grid.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);
        }
        grid.SizeChanged+=(_,_)=>Apply();
        grid.Loaded+=(_,_)=>Apply();
        return grid;
    }

    /// <summary>Top applications or categories, aggregated from the stored usage totals.</summary>
    private Border InsightDesktopUsage(InsightsSnapshot snapshot)
    {
        var dimension=Ui.Choice(new[]{"Anwendungen","Kategorien"},"Anwendungen",static _=>{});
        dimension.Width=128;
        dimension.Height=28;
        dimension.FontSize=11.5;
        dimension.Margin=new Thickness(0,0,8,6);
        dimension.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(dimension,"Desktop-Nutzung Gruppierung");
        var measure=Ui.Choice(new[]{"Wörter","Diktate"},"Wörter",static _=>{});
        measure.Width=106;
        measure.Height=28;
        measure.FontSize=11.5;
        measure.Margin=new Thickness(0,0,8,6);
        measure.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(measure,"Desktop-Nutzung Messwert");
        var listHost=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var editorHost=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,0)};

        static string AppLabel(string application)=>string.IsNullOrWhiteSpace(application)?"Unbekannt":application;
        string CategoryFor(string application)=>c.Settings.ApplicationCategories.TryGetValue(application,out var category)&&!string.IsNullOrWhiteSpace(category)
            ?CategoryLabel(category)
            :"Nicht kategorisiert";

        void RefreshList()
        {
            var byCategory=dimension.SelectedItem is "Kategorien";
            var byDictations=measure.SelectedItem is "Diktate";
            var rows=snapshot.Lifetime
                .GroupBy(item=>byCategory?CategoryFor(item.Application):AppLabel(item.Application))
                .Select(group=>(
                    Name:group.Key,
                    Amount:byDictations?(double)group.Sum(item=>Math.Max(0,item.Dictations)):group.Sum(item=>Math.Max(0,item.Words))))
                .ToArray();
            var top=InsightsMetrics.Percentages(rows).Take(5).ToArray();
            var list=new StackPanel();
            if(top.Length==0)list.Children.Add(InsightText("Noch keine Anwendungsdaten gespeichert.",11.5,insightsNoteInk));
            for(var index=0;index<top.Length;index++)list.Children.Add(InsightUsageRow(top[index],index,byDictations?"Diktate":"Wörter"));
            listHost.Content=list;
        }

        void RefreshEditor()
        {
            editorHost.Children.Clear();
            var apps=snapshot.Lifetime
                .GroupBy(item=>item.Application)
                .OrderByDescending(group=>group.Sum(item=>Math.Max(0,item.Words)))
                .Take(5)
                .ToArray();
            if(apps.Length==0)
            {
                editorHost.Children.Add(InsightText("Keine Anwendungen zum Zuordnen.",11,insightsNoteInk));
                return;
            }
            foreach(var app in apps)
            {
                var application=app.Key;
                var current=c.Settings.ApplicationCategories.TryGetValue(application,out var category)?category:"";
                var selected=CategoryChoices.FirstOrDefault(choice=>choice.Value==current)??CategoryChoices[0];
                var picker=Ui.Choice(CategoryChoices,selected,choice=>
                {
                    if(choice.Value.Length==0)c.Settings.ApplicationCategories.Remove(application);
                    else c.Settings.ApplicationCategories[application]=choice.Value;
                    // Only a preference: persist it without re-registering hotkeys or re-applying the theme.
                    c.SaveDesktopPreferences();
                    RefreshList();
                });
                picker.Width=150;
                picker.Height=28;
                picker.FontSize=11.5;
                AutomationProperties.SetName(picker,"Kategorie für "+AppLabel(application));
                var label=new TextBlock{Text=AppLabel(application),FontSize=11.5,Foreground=insightsInk,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
                var row=new Grid{Margin=new Thickness(0,0,0,6)};
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                row.Children.Add(label);
                Grid.SetColumn(picker,1);
                row.Children.Add(picker);
                editorHost.Children.Add(row);
            }
        }

        dimension.SelectionChanged+=(_,_)=>{RefreshList();RefreshEditor();};
        measure.SelectionChanged+=(_,_)=>{RefreshList();RefreshEditor();};

        var title=new TextBlock{Text="Desktop-Nutzung",FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=insightsInk,Margin=new Thickness(0,0,0,2)};
        var subtitle=new TextBlock{Text="Nach Anwendung oder deiner Kategorie, gemessen in Wörtern oder Diktaten.",FontSize=11,Foreground=insightsNoteInk,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0)};
        var combos=new WrapPanel{Margin=new Thickness(0,10,0,10)};
        combos.Children.Add(dimension);
        combos.Children.Add(measure);
        var note=new TextBlock{Text="Anwendungsnamen kommen aus dem lokalen Verlauf; Kategorien nur aus deinen eigenen Zuordnungen – keine Browser- oder Fenstererkennung.",FontSize=10.5,Foreground=insightsNoteInk,TextWrapping=TextWrapping.Wrap,LineHeight=14,Margin=new Thickness(0,4,0,6)};
        var edit=InsightLink("Kategorien bearbeiten…",()=>editorHost.Visibility=editorHost.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);
        RefreshList();
        RefreshEditor();
        return InsightPanel(Ui.Stack(title,subtitle,combos,listHost,note,edit,editorHost));
    }

    private static UIElement InsightUsageRow(UsageShare share,int index,string measure)
    {
        var dot=new Border{Width=8,Height=8,CornerRadius=new CornerRadius(4),Background=insightsAccent,Opacity=Math.Max(.35,1-index*.15),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
        var name=new TextBlock{Text=share.Name,FontSize=12,Foreground=insightsInk,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        var percent=new TextBlock{Text=$"{share.Percent}%",FontSize=11,Foreground=insightsLabelInk,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
        var head=new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        head.Children.Add(dot);
        Grid.SetColumn(name,1);
        head.Children.Add(name);
        Grid.SetColumn(percent,2);
        head.Children.Add(percent);
        var bar=InsightBar(share.Percent);
        bar.Margin=new Thickness(16,5,0,0);
        var row=new StackPanel{Margin=new Thickness(0,0,0,10),ToolTip=$"{share.Name}: {share.Amount:N0} {measure} · {share.Percent} %"};
        row.Children.Add(head);
        row.Children.Add(bar);
        return row;
    }

    /// <summary>Streaks, a paged calendar heatmap and the period bar chart in one card.</summary>
    private Border InsightActivityCard(
        IReadOnlyDictionary<DateOnly,(long Words,long Dictations,double Seconds)> dailyByDate,
        (int Current,int Longest) streaks,
        ComboBox period,
        DateOnly today)
    {
        var title=new TextBlock{Text="Deine Aktivität",FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=insightsInk,Margin=new Thickness(0)};
        var anchor=new DateOnly(today.Year,today.Month,1);
        var currentMonth=anchor;
        var earliest=dailyByDate.Count>0?dailyByDate.Keys.Min():today;
        var earliestMonth=new DateOnly(earliest.Year,earliest.Month,1);
        var rangeText=new TextBlock{FontSize=11,Foreground=insightsNoteInk,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,0)};
        var heatmapHost=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Left};
        var previous=InsightArrow("‹","Vorheriger Monat");
        var next=InsightArrow("›","Nächster Monat");
        void RefreshHeatmap()
        {
            var window=HeatmapWindowFor(anchor,today);
            heatmapHost.Content=BuildCalendarHeatmap(dailyByDate,window);
            rangeText.Text=$"{window.Start:dd.MM.yyyy} – {window.End:dd.MM.yyyy} · {window.Weeks} Wochen";
            previous.IsEnabled=anchor>earliestMonth;
            next.IsEnabled=anchor<currentMonth;
        }
        previous.Click+=(_,_)=>{anchor=anchor.AddMonths(-1);RefreshHeatmap();};
        next.Click+=(_,_)=>{anchor=anchor.AddMonths(1);RefreshHeatmap();};
        RefreshHeatmap();
        var arrows=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        arrows.Children.Add(previous);
        arrows.Children.Add(next);
        var titleRow=new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition());
        titleRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        titleRow.Children.Add(title);
        Grid.SetColumn(arrows,1);
        titleRow.Children.Add(arrows);
        var streakLine=new TextBlock
        {
            Text=$"{streaks.Current:N0} Tag{(streaks.Current==1?"":"e")} Serie · Längste Serie {streaks.Longest:N0}",
            FontSize=13,
            FontWeight=FontWeights.SemiBold,
            Foreground=insightsInk,
            TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,6,0,0)
        };

        var activitySummary=new TextBlock{FontSize=11,Foreground=insightsNoteInk,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,4)};
        var activityChartHost=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        void RefreshActivity()
        {
            var days=period.SelectedItem is "Letzte 30 Tage"?30:7;
            var first=today.AddDays(1-days);
            var dates=Enumerable.Range(0,days).Select(offset=>first.AddDays(offset));
            var buckets=dates.GroupBy(day=>days==7?day:WeekStart(day)).Select(group=>
            {
                var daysInBucket=group.ToArray();
                var savedDays=daysInBucket.Where(dailyByDate.ContainsKey).Select(day=>dailyByDate[day]).ToArray();
                return new ActivityBucket(
                    daysInBucket.Min(),
                    daysInBucket.Max(),
                    savedDays.Sum(day=>day.Words),
                    savedDays.Sum(day=>day.Dictations),
                    savedDays.Sum(day=>day.Seconds),
                    savedDays.Length>0,
                    days==7?daysInBucket[0].ToString("ddd",CultureInfo.CurrentCulture)
                        :daysInBucket[0].ToString("d MMM",CultureInfo.CurrentCulture));
            }).ToArray();
            activityChartHost.Content=BuildActivityChart(buckets);
            var savedDays=Enumerable.Range(0,days).Select(offset=>first.AddDays(offset)).Where(dailyByDate.ContainsKey).Select(day=>dailyByDate[day]).ToArray();
            activitySummary.Text=$"Im Zeitraum: {savedDays.Sum(day=>day.Words):N0} Wörter · {savedDays.Sum(day=>day.Dictations):N0} Diktate · {savedDays.Length} Tage mit gespeicherter Aktivität";
        }
        period.SelectionChanged+=(_,_)=>RefreshActivity();
        RefreshActivity();

        var divider=new Border{Height=1,Background=insightsBorder,Margin=new Thickness(0,14,0,10)};
        var chartTitle=new TextBlock{Text="Diktate im Zeitraum",FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=insightsLabelInk,Margin=new Thickness(0,0,0,2)};
        var disclosure=new TextBlock
        {
            Text="Balken zeigen Wörter pro Tag oder Woche; Zähler zeigen Diktate. Sprechtempo nur bei verfügbarer Aufnahmezeit. Vorläufige Schätzung: nur vollständige Diktate mit Zeitmessung zählen, fehlende Zeitdaten werden ausgeschlossen.",
            FontSize=10.5,
            Foreground=insightsNoteInk,
            TextWrapping=TextWrapping.Wrap,
            LineHeight=14,
            Margin=new Thickness(0,10,0,0)
        };
        return InsightPanel(Ui.Stack(titleRow,streakLine,rangeText,heatmapHost,divider,chartTitle,activitySummary,activityChartHost,disclosure));
    }

    private UIElement BuildActivityChart(IReadOnlyList<ActivityBucket> buckets)
    {
        var chart=new Grid{Margin=new Thickness(0,4,0,2)};
        var maxWords=Math.Max(1,buckets.Where(bucket=>bucket.HasData).Select(bucket=>bucket.Words).DefaultIfEmpty(1).Max());
        foreach(var _ in buckets)chart.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=30});
        for(var index=0;index<buckets.Count;index++)
        {
            var bucket=buckets[index];
            var wordsPerMinute=bucket.HasData&&bucket.Seconds>0?bucket.Words*60d/bucket.Seconds:(double?)null;
            var summary=bucket.HasData
                ?$"{bucket.Start:d MMM}–{bucket.End:d MMM}: {bucket.Words:N0} Wörter, {bucket.Dictations:N0} Diktate"+(wordsPerMinute is double rate?$", {rate:N0} WPM":", Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt")
                :"Keine gespeicherte Aktivität.";
            var column=new Grid{Margin=new Thickness(2,0,2,0),ToolTip=summary};
            for(var row=0;row<5;row++)column.RowDefinitions.Add(new RowDefinition{Height=row==0?new GridLength(64):GridLength.Auto});
            var plot=new Grid{Margin=new Thickness(2,0,2,0),ClipToBounds=true};
            var baseline=new Border{Height=1,VerticalAlignment=VerticalAlignment.Bottom,Background=insightsBorder};
            plot.Children.Add(baseline);
            var track=new Border{Width=16,Height=60,CornerRadius=new CornerRadius(4),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Background=insightsHeatEmpty,Opacity=.6};
            plot.Children.Add(track);
            if(bucket.HasData&&bucket.Words>0)
            {
                var bar=new Border
                {
                    Width=16,
                    Height=Math.Max(5,Math.Min(60,bucket.Words/(double)maxWords*60)),
                    CornerRadius=new CornerRadius(4,4,1,1),
                    HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Bottom,
                    Background=insightsAccent,
                    ToolTip=summary
                };
                plot.Children.Add(bar);
            }
            Grid.SetRow(plot,0);
            column.Children.Add(plot);
            var amount=new TextBlock{Text=bucket.HasData?CompactCount(bucket.Words):"—",FontSize=11.5,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,5,0,0),ToolTip=summary,Foreground=insightsInk};
            Grid.SetRow(amount,1);
            column.Children.Add(amount);
            var dictations=new TextBlock{Text=bucket.HasData?$"{bucket.Dictations:N0}×":"–",FontSize=9.5,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,1,0,0),ToolTip=summary,Foreground=insightsNoteInk};
            Grid.SetRow(dictations,2);
            column.Children.Add(dictations);
            var label=new TextBlock{Text=bucket.Label,FontSize=10,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,3,0,0),ToolTip=bucket.Start==bucket.End?bucket.Start.ToString("D",CultureInfo.CurrentCulture):$"{bucket.Start:D} – {bucket.End:D}",Foreground=insightsLabelInk};
            Grid.SetRow(label,3);
            column.Children.Add(label);
            var rateText=new TextBlock{Text=wordsPerMinute is double shown?$"{shown:N0} WPM":"–",FontSize=9,MaxWidth=44,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0),ToolTip=bucket.HasData&&bucket.Seconds<=0?"Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt.":summary,Foreground=insightsAccentInk};
            var badge=new Border{CornerRadius=new CornerRadius(4),Padding=new Thickness(3,1,3,1),Margin=new Thickness(0,3,0,0),MaxWidth=52,HorizontalAlignment=HorizontalAlignment.Center,Background=insightsBarTrack,Child=rateText,Visibility=wordsPerMinute is null?Visibility.Hidden:Visibility.Visible};
            Grid.SetRow(badge,4);
            column.Children.Add(badge);
            AutomationProperties.SetName(column,summary);
            Grid.SetColumn(column,index);
            chart.Children.Add(column);
        }
        AutomationProperties.SetName(chart,"Saved dictation words by day or week with measured average speaking speed");
        return chart;
    }

    private static HeatmapWindow HeatmapWindowFor(DateOnly anchor,DateOnly today)
    {
        var monthStart=new DateOnly(anchor.Year,anchor.Month,1);
        var start=monthStart.AddMonths(-4);
        var end=monthStart.AddMonths(1).AddDays(-1);
        if(end>today)end=today;
        if(end<start)end=start;
        var gridStart=WeekStart(start);
        var weeks=(end.DayNumber-gridStart.DayNumber)/7+1;
        return new(start,end,gridStart,weeks);
    }

    private static SolidColorBrush HeatBrush(int level)=>level<=0?insightsHeatEmpty:insightsHeatLevels[Math.Clamp(level,1,5)-1];

    private static UIElement BuildCalendarHeatmap(
        IReadOnlyDictionary<DateOnly,(long Words,long Dictations,double Seconds)> dailyByDate,
        HeatmapWindow window)
    {
        var grid=new Grid{Margin=new Thickness(0,6,0,6),HorizontalAlignment=HorizontalAlignment.Left,UseLayoutRounding=true};
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(20)});
        for(var week=0;week<window.Weeks;week++)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        for(var row=0;row<8;row++)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var month=new DateOnly(window.Start.Year,window.Start.Month,1);
        while(month<=window.End)
        {
            var start=month<window.Start?window.Start:month;
            var weekIndex=(WeekStart(start).DayNumber-window.GridStart.DayNumber)/7;
            if(weekIndex>=0&&weekIndex<window.Weeks)
            {
                var nextMonth=month.AddMonths(1);
                var endWeek=nextMonth>window.End?window.Weeks:(WeekStart(nextMonth).DayNumber-window.GridStart.DayNumber)/7;
                var span=Math.Max(1,Math.Min(window.Weeks,endWeek)-weekIndex);
                var label=new TextBlock{Text=month.ToString("MMM",CultureInfo.CurrentCulture),FontSize=9,Foreground=insightsLabelInk,Margin=new Thickness(1,0,0,3),TextTrimming=TextTrimming.CharacterEllipsis};
                Grid.SetRow(label,0);
                Grid.SetColumn(label,weekIndex+1);
                Grid.SetColumnSpan(label,span);
                grid.Children.Add(label);
            }
            month=month.AddMonths(1);
        }
        var weekdays=CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        for(var row=0;row<7;row++)
        {
            var day=window.GridStart.AddDays(row);
            var raw=weekdays[(int)day.DayOfWeek].TrimEnd('.');
            var text=raw.Length>2?raw[..2]:raw;
            var label=new TextBlock{Text=text,FontSize=8.5,Foreground=insightsLabelInk,Margin=new Thickness(0,0,4,0),TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
            Grid.SetRow(label,row+1);
            Grid.SetColumn(label,0);
            grid.Children.Add(label);
        }
        long maximum=0;
        foreach(var item in dailyByDate)
            if(item.Key>=window.Start&&item.Key<=window.End)maximum=Math.Max(maximum,Math.Max(0,item.Value.Dictations));
        for(var week=0;week<window.Weeks;week++)
        for(var weekday=0;weekday<7;weekday++)
        {
            var day=window.GridStart.AddDays(week*7+weekday);
            if(day<window.Start||day>window.End)continue;
            var hasData=dailyByDate.TryGetValue(day,out var usage);
            var dictations=hasData?Math.Max(0,usage.Dictations):0;
            var words=hasData?Math.Max(0,usage.Words):0;
            var level=maximum==0||dictations==0?0:Math.Clamp((int)Math.Ceiling(dictations/(double)maximum*5),1,5);
            var tooltip=hasData?$"{day:D} · {dictations:N0} Diktate · {words:N0} Wörter":$"{day:D} · Keine gespeicherte Aktivität";
            var cell=new Border{Width=11,Height=11,Margin=new Thickness(1),CornerRadius=new CornerRadius(2.5),Background=HeatBrush(level),ToolTip=tooltip};
            AutomationProperties.SetName(cell,tooltip);
            Grid.SetRow(cell,weekday+1);
            Grid.SetColumn(cell,week+1);
            grid.Children.Add(cell);
        }
        var legend=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(20,0,0,0)};
        legend.Children.Add(new TextBlock{Text="Weniger",FontSize=9.5,Foreground=insightsNoteInk,VerticalAlignment=VerticalAlignment.Center});
        for(var level=1;level<=5;level++)
            legend.Children.Add(new Border{Width=9,Height=9,Margin=new Thickness(3,0,0,0),CornerRadius=new CornerRadius(2),Background=HeatBrush(level),VerticalAlignment=VerticalAlignment.Center});
        legend.Children.Add(new TextBlock{Text="Mehr",FontSize=9.5,Foreground=insightsNoteInk,Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center});
        return new StackPanel{Children={grid,legend}};
    }

    /// <summary>Thin totals, a six month coverage timeline and the coverage footnote.</summary>
    private static Border InsightBottomStrip(
        long dictations,
        long verified,
        long processingCount,
        double processingSeconds,
        double? insertionAverage,
        long timingMeasured,
        long timingTotal,
        long improved,
        IReadOnlyDictionary<DateOnly,(long Words,long Dictations,double Seconds)> dailyByDate,
        DateOnly today)
    {
        var summary=new WrapPanel{Margin=new Thickness(0,0,0,6)};
        summary.Children.Add(InsightStat("Diktate",dictations.ToString("N0",CultureInfo.CurrentCulture)));
        summary.Children.Add(InsightStat("Verifiziert",$"{verified:N0} von {dictations:N0}"));
        summary.Children.Add(InsightStat("Verarbeitung Ø",processingCount>0?FormatShortDuration(processingSeconds/processingCount):"—"));
        summary.Children.Add(InsightStat("Einfügen Ø",insertionAverage is double insertion?FormatShortDuration(insertion):"—"));
        var timingCoverage=timingTotal>0?Math.Min(100,timingMeasured*100d/timingTotal):0;
        summary.Children.Add(InsightStat("Zeitmessung",$"{timingCoverage:N0} %"));

        var timelineStart=new DateOnly(today.Year,today.Month,1).AddMonths(-5);
        var totalDays=today.DayNumber-timelineStart.DayNumber+1;
        var activeDays=dailyByDate.Keys.Count(day=>day>=timelineStart&&day<=today);
        var coverage=totalDays>0?activeDays*100d/totalDays:0;
        var months=new UniformGrid{Columns=6,Margin=new Thickness(0,4,0,0)};
        for(var index=0;index<6;index++)
        {
            var month=timelineStart.AddMonths(index);
            months.Children.Add(new TextBlock{Text=month.ToString("MMM",CultureInfo.CurrentCulture),FontSize=9.5,Foreground=insightsNoteInk,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
        }
        var timeline=new StackPanel{Margin=new Thickness(0,10,0,0)};
        timeline.Children.Add(new TextBlock{Text=$"Aktivität der letzten 6 Monate · {activeDays:N0} von {totalDays:N0} Tagen ({coverage:N0} %)",FontSize=10.5,Foreground=insightsNoteInk,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,2)});
        timeline.Children.Add(InsightBar((int)Math.Round(coverage)));
        timeline.Children.Add(months);

        var improvementCoverage=verified>0?Math.Min(100,improved*100d/verified):0;
        var footnote=new TextBlock
        {
            Text=$"* Verbesserungsquote {improved:N0} von {verified:N0} Diktaten mit gespeicherter Ausgabe ({improvementCoverage:N0} %). Meetings und Datei-Transkriptionen sind ausgeschlossen; fehlende Aufnahme- oder Zeitmessungen werden weder geschätzt noch in Durchschnitte aufgenommen.",
            FontSize=10.5,
            Foreground=insightsNoteInk,
            TextWrapping=TextWrapping.Wrap,
            LineHeight=14,
            Margin=new Thickness(0,10,0,0)
        };
        return InsightPanel(Ui.Stack(summary,timeline,footnote));
    }

    private Border BuildSavingsCard(InsightsSnapshot snapshot,TextBlock headline,TextBlock headlineDetail,TextBlock metricValue)
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var estimate=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
        var comparison=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,LineHeight=17,Margin=new Thickness(0,0,0,6)};
        comparison.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        var coverage=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,LineHeight=17,Margin=new Thickness(0,0,0,10)};
        coverage.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        var baseline=Ui.Input(c.Settings.TypingWordsPerMinute.ToString(CultureInfo.InvariantCulture));
        baseline.Width=84;
        baseline.MaxLength=3;
        baseline.VerticalContentAlignment=VerticalAlignment.Center;
        baseline.ToolTip="Manuelle Tippgeschwindigkeit in Wörtern pro Minute";
        AutomationProperties.SetName(baseline,"Manuelle Tippgeschwindigkeit in Wörtern pro Minute");
        var status=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,4)};
        status.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        void Refresh()
        {
            estimate=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
            headline.Text=SavingsHeadline(estimate);
            headlineDetail.Text=SavingsDetail(estimate);
            metricValue.Text=headline.Text;
            if(estimate.MeasuredDictations==0)
            {
                comparison.Text="Noch keine erfolgreich eingefügten Diktate mit vollständiger Messung von Start bis Einfügen.";
            }
            else
            {
                var measured=FormatLongDuration(estimate.ElapsedSeconds);
                var manual=FormatLongDuration(estimate.TypingSeconds);
                comparison.Text=$"{estimate.MeasuredWords:N0} gemessene Wörter bei {c.Settings.TypingWordsPerMinute:N0} WPM: {manual} geschätzte Tippzeit gegenüber {measured} gemessene Diktat-bis-Einfügen-Zeit. Vorläufige Differenz: {FormatSignedDuration(estimate.SavedSeconds)}.";
            }
            coverage.Text=$"Gemessen: {estimate.MeasuredDictations:N0} Diktate und {estimate.MeasuredWords:N0} Wörter. {estimate.MissingDictations:N0} Diktate ohne vollständige Zeitmessung sind ausgeschlossen.";
        }
        var save=Ui.Button("Speichern",()=>
        {
            if(!int.TryParse(baseline.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var wordsPerMinute)||wordsPerMinute is <10 or >300)
            {
                status.Text="Bitte eine manuelle Tippgeschwindigkeit zwischen 10 und 300 Wörtern pro Minute eingeben.";
                return;
            }
            var previous=c.Settings.TypingWordsPerMinute;
            try
            {
                c.Settings.TypingWordsPerMinute=wordsPerMinute;
                c.SaveSettings();
                status.Text="Manuelle Tippgeschwindigkeit gespeichert.";
                Refresh();
            }
            catch
            {
                c.Settings.TypingWordsPerMinute=previous;
                throw;
            }
        });
        save.MinWidth=64;
        baseline.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;save.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));}};
        Refresh();
        var settings=Ui.Row(
            Ui.Text("Manuelle Tippgeschwindigkeit",13),
            baseline,
            Ui.Text("Wörter pro Minute",12,true),
            save);
        var details=new TextBlock
        {
            Text="Formel: gemessene eingefügte Wörter ÷ manuelle Tippgeschwindigkeit − gemessene Zeit von Aufnahmestart bis bestätigtem Einfügen. Überlappende Verarbeitung zählt einmal. Negative Werte bedeuten, dass das Diktat länger dauerte als die angegebene Tippschätzung. Es werden nur vollständige Messungen verwendet.",
            FontSize=11,
            TextWrapping=TextWrapping.Wrap,
            LineHeight=15,
            Margin=new Thickness(0,4,0,0)
        };
        details.SetResourceReference(TextBlock.ForegroundProperty,"TextTertiary");
        return QuietPanel(
            Ui.Text("Zeitersparnis im Detail",15),
            comparison,
            coverage,
            settings,
            status,
            details);
    }

    /// <summary>A quiet page footer: readiness on the left, the active engine on the right.</summary>
    private UIElement InsightFooter()
    {
        var dot=new Border{Width=8,Height=8,CornerRadius=new CornerRadius(4),Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
        dot.SetResourceReference(Border.BackgroundProperty,c.Readiness.Stage switch
        {
            ReadinessStage.Ready=>"Success",
            ReadinessStage.NeedsModel=>"Warning",
            ReadinessStage.Error=>"Danger",
            _=>"Accent"
        });
        var presence=new TextBlock{FontSize=11,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        presence.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        presence.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.PresenceLabel)){Source=c});
        var left=new Grid();
        left.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        left.ColumnDefinitions.Add(new ColumnDefinition());
        left.Children.Add(dot);
        Grid.SetColumn(presence,1);
        left.Children.Add(presence);
        var engine=new TextBlock{FontSize=11,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        engine.SetResourceReference(TextBlock.ForegroundProperty,"TextTertiary");
        engine.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.SpeechEngineName)){Source=c});
        var row=new Grid{Margin=new Thickness(2,14,2,4)};
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.Children.Add(left);
        Grid.SetColumn(engine,1);
        row.Children.Add(engine);
        return row;
    }

    private static string CategoryLabel(string category)=>category switch
    {
        "AI prompts"=>"KI-Aufforderungen",
        "Documents"=>"Dokumente",
        "Personal messages"=>"Persönliche Nachrichten",
        "Work messages"=>"Berufliche Nachrichten",
        "Emails"=>"E-Mails",
        "Other tasks"=>"Andere Aufgaben",
        "Unclassified"=>"Unklassifiziert",
        _=>category
    };

    /// <summary>Short enough for a chart column; the exact value stays in the tooltip.</summary>
    private static string CompactCount(long value)=>value switch
    {
        >= 1_000_000=>$"{value/1_000_000d:N1}M",
        >= 10_000=>$"{value/1000d:N0}k",
        >= 1_000=>$"{value/1000d:N1}k",
        _=>value.ToString("N0",CultureInfo.CurrentCulture)
    };

    private static double ValidSeconds(double value)=>double.IsFinite(value)&&value>0&&value<TimeSpan.MaxValue.TotalSeconds?value:0;
    private static DateOnly WeekStart(DateOnly day)=>day.AddDays(-(((int)day.DayOfWeek+6)%7));

    private static string FormatLongDuration(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<=0||seconds>=TimeSpan.MaxValue.TotalSeconds)return "—";
        var duration=TimeSpan.FromSeconds(seconds);
        if(duration.TotalHours>=1)return $"{(long)duration.TotalHours:N0} hr {duration.Minutes:D2} min";
        return duration.TotalMinutes>=1?$"{duration.TotalMinutes:N1} min":$"{Math.Ceiling(duration.TotalSeconds):N0} sec";
    }

    private static string FormatShortDuration(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<=0||seconds>=TimeSpan.MaxValue.TotalSeconds)return "—";
        var duration=TimeSpan.FromSeconds(seconds);
        if(duration.TotalSeconds<1)return $"{Math.Max(1,Math.Round(duration.TotalMilliseconds)):N0} ms";
        return duration.TotalMinutes>=1
            ?$"{(int)duration.TotalMinutes} min {duration.Seconds:D2} sec"
            :$"{duration.Seconds} sec";
    }

    private static string FormatSignedDuration(double seconds)
    {
        if(!double.IsFinite(seconds)||Math.Abs(seconds)>=TimeSpan.MaxValue.TotalSeconds)return "—";
        var sign=seconds<0?"−":"+";
        var absolute=Math.Abs(seconds);
        if(absolute>=3600)return $"{sign}{FormatLongDuration(absolute)}";
        if(absolute>=60)return $"{sign}{absolute/60d:N1} min";
        return $"{sign}{absolute:N0} sec";
    }
}
