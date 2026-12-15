using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using Klang.Core;

namespace Klang.App;

public sealed partial class MainWindow
{
    private sealed record ActivityBucket(DateOnly Start,DateOnly End,long Words,long Dictations,double Seconds,bool HasData,string Label);

    // Studio surfaces for the Insights dashboard: one graphite card, a hairline border and
    // light ink that stays readable on it in both themes.
    private static readonly SolidColorBrush insightsSurface=FrozenBrush(0x24,0x24,0x28);
    private static readonly SolidColorBrush insightsBorder=FrozenBrush(0x32,0x32,0x38);
    private static readonly SolidColorBrush insightsInk=FrozenBrush(0xF5,0xF5,0xF7);
    private static readonly SolidColorBrush insightsLabelInk=FrozenBrush(0xC8,0xC8,0xCE);
    private static readonly SolidColorBrush insightsNoteInk=FrozenBrush(0x98,0x98,0x9D);
    private static readonly SolidColorBrush insightsAccentInk=FrozenBrush(0x8F,0xCB,0xFF);

    private static SolidColorBrush FrozenBrush(byte red,byte green,byte blue)
    {
        var brush=new SolidColorBrush(Color.FromRgb(red,green,blue));
        brush.Freeze();
        return brush;
    }

    /// <summary>The one dark studio card used for metrics and the activity chart.</summary>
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
            return Ui.Stack(
                Ui.Hero(Ui.Text("Insights starten mit deinem ersten Diktat",26),Ui.Text("Aktivität und Zeitersparnis werden aus gespeicherten Aggregatdaten berechnet. Keine Beispielwerte.",14,true)),
                QuietPanel(Ui.Text("Deine Daten",17),Ui.Text("Insights brauchen keinen Textverlauf. Meetings und Datei-Transkriptionen sind ausgenommen; gespeicherte Transkripte bleiben in den Datenschutz-Einstellungen optional.",12,true)));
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

        var sectionHeader=new StackPanel{Margin=new Thickness(2,0,0,10)};
        var sectionTitle=new TextBlock{Text="Gesamtstatistik",FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,2)};
        sectionTitle.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        var sectionSubtitle=new TextBlock{Text="Aggregatwerte aus erfolgreich eingefügten Diktaten – lokal auf diesem PC.",FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0)};
        sectionSubtitle.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        sectionHeader.Children.Add(sectionTitle);
        sectionHeader.Children.Add(sectionSubtitle);

        var primaryMetrics=new UniformGrid{Columns=4};
        TextBlock Metric(UniformGrid host,string label,string value,string detail)
        {
            var number=new TextBlock{Text=value,FontSize=25,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap,LineHeight=30,Margin=new Thickness(0,0,0,6),Foreground=insightsInk};
            AutomationProperties.SetName(number,label+" value");
            var heading=new TextBlock{Text=label,FontSize=12.5,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,3),Foreground=insightsLabelInk};
            var note=new TextBlock{Text=detail,FontSize=11,TextWrapping=TextWrapping.Wrap,LineHeight=14,Margin=new Thickness(0),Foreground=insightsNoteInk};
            var card=InsightPanel(new StackPanel{Children={number,heading,note}});
            card.MinHeight=112;
            host.Children.Add(card);
            return number;
        }
        Metric(primaryMetrics,"Diktierte Wörter",words.ToString("N0",CultureInfo.CurrentCulture),"Erfolgreich eingefügte Diktate");
        var savingsMetric=Metric(primaryMetrics,"Geschätzte Zeitersparnis",SavingsHeadline(estimate),
            estimate.MeasuredDictations==0?"Noch keine vollständigen Zeitdaten":"Gegenüber deiner Tippgeschwindigkeit");
        Metric(primaryMetrics,"Diktate",count.ToString("N0",CultureInfo.CurrentCulture),"Ohne Meetings und Dateien");
        Metric(primaryMetrics,"Durchschnittliche Diktatlänge",avgWords.ToString("N1",CultureInfo.CurrentCulture)+" Wörter","Eingefügte Wörter pro Diktat");
        void ConfigureMetricColumns(UniformGrid grid,int wideColumns)
        {
            void Apply()
            {
                var width=grid.ActualWidth;
                grid.Columns=width<430?1:width<720?2:wideColumns;
                for(var index=0;index<grid.Children.Count;index++)
                {
                    var lastColumn=(index+1)%grid.Columns==0;
                    ((FrameworkElement)grid.Children[index]).Margin=new Thickness(0,0,lastColumn?0:10,10);
                }
            }
            grid.SizeChanged+=(_,_)=>Apply();
            grid.Loaded+=(_,_)=>Apply();
        }
        ConfigureMetricColumns(primaryMetrics,4);

        var period=Ui.Choice(new[]{"Letzte 7 Tage","Letzte 30 Tage"},"Letzte 7 Tage",static _=>{});
        period.MinWidth=142;
        period.Height=30;
        period.FontSize=12;
        period.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(period,"Zeitraum");
        var activitySummary=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,6),Foreground=insightsNoteInk};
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
            activitySummary.Text=$"{savedDays.Sum(day=>day.Words):N0} Wörter · {savedDays.Sum(day=>day.Dictations):N0} Diktate · {savedDays.Length} Tage mit gespeicherter Aktivität";
        }
        period.SelectionChanged+=(_,_)=>RefreshActivity();

        var activityHeader=new Grid{Margin=new Thickness(0,0,0,8)};
        activityHeader.ColumnDefinitions.Add(new ColumnDefinition());
        activityHeader.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        activityHeader.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        activityHeader.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var activityTitle=new TextBlock{Text="Diktat-Aktivität",FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=insightsInk,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0)};
        activityHeader.Children.Add(activityTitle);
        Grid.SetColumn(period,1);
        activityHeader.Children.Add(period);
        activityHeader.SizeChanged+=(_,_)=>
        {
            var narrow=activityHeader.ActualWidth<340;
            Grid.SetRow(period,narrow?1:0);
            Grid.SetColumn(period,narrow?0:1);
            Grid.SetColumnSpan(period,narrow?2:1);
            period.Margin=narrow?new Thickness(0,8,0,0):new Thickness(12,0,0,0);
            period.HorizontalAlignment=narrow?HorizontalAlignment.Left:HorizontalAlignment.Right;
        };

        var savingsLabel=new TextBlock{Text="ZEITERSPARNIS",FontSize=10,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,4),Foreground=insightsLabelInk};
        var savingsHeadline=new TextBlock{Text=SavingsHeadline(estimate),FontSize=22,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap,LineHeight=28,Margin=new Thickness(0,0,0,2),Foreground=insightsInk};
        AutomationProperties.SetName(savingsHeadline,"Estimated time saved value");
        var savingsDetailText=new TextBlock{Text=SavingsDetail(estimate),FontSize=11,TextWrapping=TextWrapping.Wrap,LineHeight=15,Margin=new Thickness(0),Foreground=insightsNoteInk};
        var savingsHighlight=new Border
        {
            CornerRadius=new CornerRadius(10),
            BorderThickness=new Thickness(1),
            Padding=new Thickness(14,12,14,12),
            Margin=new Thickness(0,10,0,0),
            Child=Ui.Stack(savingsLabel,savingsHeadline,savingsDetailText)
        };
        savingsHighlight.SetResourceReference(Border.BackgroundProperty,"AccentSoft");
        savingsHighlight.SetResourceReference(Border.BorderBrushProperty,"Border");

        var activityDisclosure=new TextBlock
        {
            Text="Balken zeigen Wörter pro Tag oder Woche; Zähler zeigen Diktate. Sprechtempo nur bei verfügbarer Aufnahmezeit. Vorläufige Schätzung: nur vollständige Diktate mit Zeitmessung zählen, fehlende Zeitdaten werden ausgeschlossen.",
            FontSize=11,
            TextWrapping=TextWrapping.Wrap,
            LineHeight=15,
            Margin=new Thickness(0,10,0,0),
            Foreground=insightsNoteInk
        };
        var activityCard=InsightPanel(Ui.Stack(activityHeader,activitySummary,activityChartHost,savingsHighlight,activityDisclosure));
        activityCard.Margin=new Thickness(0,0,0,12);
        RefreshActivity();

        var savingsCard=BuildSavingsCard(snapshot,savingsHeadline,savingsDetailText,savingsMetric);
        savingsCard.Margin=new Thickness(0,0,0,12);

        var detailsCard=QuietPanel(
            Ui.Text("Details",15),
            QuietMetricRow("Durchschnittliches Sprechtempo",overallRate is double averageRate?$"{averageRate:N0} WPM":"—",overallRate.HasValue?"Gewichtet über Wörter und Aufnahmezeit":"Aufnahmedauer nicht verfügbar"),
            QuietMetricRow("Aufnahmezeit",seconds>0?FormatLongDuration(seconds):"—",avgSeconds>0?$"Durchschnitt {FormatShortDuration(avgSeconds)} pro Diktat":"Aufnahmedauer nicht verfügbar"),
            QuietMetricRow("Aktuelle Serie",$"{streaks.Current:N0} Tage","Aufeinanderfolgende Diktat-Tage bis heute oder gestern"),
            QuietMetricRow("Längste Serie",$"{streaks.Longest:N0} Tage","Längste zusammenhängende Serie in den gespeicherten Daten"),
            QuietMetricRow("Aktivste Stunde",hourlyTotals.Length==0?"Nicht verfügbar":$"{activeHour.Hour:00}:00–{(activeHour.Hour+1)%24:00}:00",
                hourlyTotals.Length==0?"Ältere Aktivität enthält keine Stunden-Daten":$"Basierend auf {hourCoverage:N0} Diktaten mit erfasster Stunde; ältere Daten können fehlen"));

        var heatmapCard=QuietPanel(
            Ui.Text("Aktivitäts-Heatmap",15),
            BuildActivityHeatmap(dailyByDate),
            Ui.Text("Letzte 30 Kalendertage. Farbintensität = relative Diktate pro Tag; leere Felder = keine gespeicherte Aktivität.",12,true));
        var privacyCard=QuietPanel(
            Ui.Text("Daten & Datenschutz",15),
            Ui.Text($"Basierend auf erfolgreich eingefügten Diktaten auf diesem PC. Der Transkript-Verlauf ist {(c.Settings.StoreHistory?"an":"aus")} und wird getrennt von diesen Aggregatwerten gespeichert. Tage ohne gespeicherte Aktivität haben keinen Balken; fehlende Aufnahmezeit ergibt kein Sprechtempo.",12,true));

        return Ui.Stack(
            sectionHeader,
            primaryMetrics,
            activityCard,
            savingsCard,
            detailsCard,
            heatmapCard,
            privacyCard);
    }

    private UIElement BuildActivityChart(IReadOnlyList<ActivityBucket> buckets)
    {
        var chart=new Grid{Margin=new Thickness(0,4,0,2)};
        var maxWords=Math.Max(1,buckets.Where(bucket=>bucket.HasData).Select(bucket=>bucket.Words).DefaultIfEmpty(1).Max());
        foreach(var _ in buckets)chart.ColumnDefinitions.Add(new ColumnDefinition{MinWidth=54});
        for(var index=0;index<buckets.Count;index++)
        {
            var bucket=buckets[index];
            var wordsPerMinute=bucket.HasData&&bucket.Seconds>0?bucket.Words*60d/bucket.Seconds:(double?)null;
            var summary=bucket.HasData
                ?$"{bucket.Start:d MMM}–{bucket.End:d MMM}: {bucket.Words:N0} Wörter, {bucket.Dictations:N0} Diktate"+(wordsPerMinute is double rate?$", {rate:N0} WPM":", Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt")
                :"Keine gespeicherte Aktivität.";
            var column=new Grid{Margin=new Thickness(3,0,3,0),ToolTip=summary};
            for(var row=0;row<5;row++)column.RowDefinitions.Add(new RowDefinition{Height=row==0?new GridLength(84):GridLength.Auto});
            var plot=new Grid{Margin=new Thickness(2,0,2,0),ClipToBounds=true};
            var baseline=new Border{Height=1,VerticalAlignment=VerticalAlignment.Bottom,Opacity=.8};
            baseline.SetResourceReference(Border.BackgroundProperty,"Line");
            plot.Children.Add(baseline);
            var track=new Border{Width=24,CornerRadius=new CornerRadius(5),HorizontalAlignment=HorizontalAlignment.Center,Opacity=.4};
            track.SetResourceReference(Border.BackgroundProperty,"Line");
            plot.Children.Add(track);
            if(bucket.HasData&&bucket.Words>0)
            {
                var bar=new Border
                {
                    Width=24,
                    Height=Math.Max(5,Math.Min(78,bucket.Words/(double)maxWords*78)),
                    CornerRadius=new CornerRadius(5,5,1,1),
                    HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Bottom,
                    ToolTip=summary
                };
                bar.SetResourceReference(Border.BackgroundProperty,"Accent");
                plot.Children.Add(bar);
            }
            Grid.SetRow(plot,0);
            column.Children.Add(plot);
            var amount=new TextBlock{Text=bucket.HasData?bucket.Words.ToString("N0",CultureInfo.CurrentCulture):"—",FontSize=12,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,6,0,0),ToolTip=summary,Foreground=insightsInk};
            Grid.SetRow(amount,1);
            column.Children.Add(amount);
            var dictations=new TextBlock{Text=bucket.HasData?$"{bucket.Dictations:N0} Diktat{(bucket.Dictations==1?"":"e")}":"Keine Daten",FontSize=10,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,1,0,0),ToolTip=summary,Foreground=insightsNoteInk};
            Grid.SetRow(dictations,2);
            column.Children.Add(dictations);
            var label=new TextBlock{Text=bucket.Label,FontSize=11,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,3,0,0),ToolTip=bucket.Start==bucket.End?bucket.Start.ToString("D",CultureInfo.CurrentCulture):$"{bucket.Start:D} – {bucket.End:D}",Foreground=insightsLabelInk};
            Grid.SetRow(label,3);
            column.Children.Add(label);
            var rateText=new TextBlock{Text=wordsPerMinute is double shown?$"{shown:N0} WPM":"–",FontSize=9.5,MaxWidth=42,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0),ToolTip=bucket.HasData&&bucket.Seconds<=0?"Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt.":summary};
            rateText.Foreground=insightsAccentInk;
            var badge=new Border{CornerRadius=new CornerRadius(4),Padding=new Thickness(4,1,4,1),Margin=new Thickness(0,3,0,0),MaxWidth=50,HorizontalAlignment=HorizontalAlignment.Center,Child=rateText,Visibility=wordsPerMinute is null?Visibility.Hidden:Visibility.Visible};
            badge.SetResourceReference(Border.BackgroundProperty,"AccentSoft");
            Grid.SetRow(badge,4);
            column.Children.Add(badge);
            AutomationProperties.SetName(column,summary);
            Grid.SetColumn(column,index);
            chart.Children.Add(column);
        }
        AutomationProperties.SetName(chart,"Saved dictation words by day or week with measured average speaking speed");
        return new ScrollViewer
        {
            Content=chart,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,
            Focusable=false,
            Padding=new Thickness(0)
        };
    }

    private UIElement BuildActivityHeatmap(IReadOnlyDictionary<DateOnly,(long Words,long Dictations,double Seconds)> dailyByDate)
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var first=today.AddDays(-29);
        var gridStart=WeekStart(first);
        var weekCount=(today.DayNumber-gridStart.DayNumber)/7+1;
        var grid=new Grid{Margin=new Thickness(0,4,0,8),HorizontalAlignment=HorizontalAlignment.Left};
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});
        for(var week=0;week<weekCount;week++)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        for(var day=0;day<7;day++)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var maximum=dailyByDate.Where(item=>item.Key>=first&&item.Key<=today).Select(item=>Math.Max(0,item.Value.Dictations)).DefaultIfEmpty(0).Max();
        var weekdays=CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        for(var row=0;row<7;row++)
        {
            var date=gridStart.AddDays(row);
            var weekday=weekdays[(int)date.DayOfWeek].TrimEnd('.');
            var label=Ui.Text(weekday.Length>2?weekday[..2]:weekday,10,true);
            label.Margin=new Thickness(2,1,4,1);
            label.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetRow(label,row);
            Grid.SetColumn(label,0);
            grid.Children.Add(label);
        }
        for(var week=0;week<weekCount;week++)
        for(var weekday=0;weekday<7;weekday++)
        {
            var day=gridStart.AddDays(week*7+weekday);
            if(day<first||day>today)continue;
            var hasData=dailyByDate.TryGetValue(day,out var usage);
            var dictations=hasData?Math.Max(0,usage.Dictations):0;
            var words=hasData?Math.Max(0,usage.Words):0;
            var level=maximum==0||dictations==0?0:Math.Clamp((int)Math.Ceiling(dictations/(double)maximum*4),1,4);
            var cell=new Border
            {
                Width=16,
                Height=16,
                Margin=new Thickness(2),
                CornerRadius=new CornerRadius(3),
                BorderThickness=new Thickness(1),
                ToolTip=hasData?$"{day:D} · {dictations:N0} Diktate · {words:N0} Wörter":$"{day:D} · Keine gespeicherte Aktivität"
            };
            cell.SetResourceReference(Border.BackgroundProperty,level==0?"Surface":level<=2?"AccentSoft":"Accent");
            cell.SetResourceReference(Border.BorderBrushProperty,level==0?"Line":"Accent");
            cell.Opacity=level switch{0=>1,1=>.5,2=>.7,3=>.85,_=>1};
            AutomationProperties.SetName(cell,cell.ToolTip?.ToString()??day.ToString("D",CultureInfo.CurrentCulture));
            Grid.SetRow(cell,weekday);
            Grid.SetColumn(cell,week+1);
            grid.Children.Add(cell);
        }
        var legend=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,4,0,0)};
        legend.Children.Add(Ui.Text("Weniger",10,true));
        for(var level=1;level<=4;level++)
        {
            var sample=new Border{Width=12,Height=12,Margin=new Thickness(3,0,0,0),CornerRadius=new CornerRadius(2)};
            sample.SetResourceReference(Border.BackgroundProperty,level<=2?"AccentSoft":"Accent");
            sample.Opacity=level switch{1=>.5,2=>.7,3=>.85,_=>1};
            legend.Children.Add(sample);
        }
        legend.Children.Add(Ui.Text("Mehr",10,true));
        return Ui.Stack(grid,legend);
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
