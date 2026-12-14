using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using Klang.Core;

namespace Klang.App;

public sealed partial class MainWindow
{
    private sealed record ActivityBucket(DateOnly Start,DateOnly End,long Words,long Dictations,double Seconds,bool HasData,string Label);

    private UIElement Insights()
    {
        var snapshot=c.History.Insights();
        var count=snapshot.Lifetime.Sum(x=>Math.Max(0,x.Dictations));
        if(count==0)
        {
            return Ui.Stack(
                Ui.Hero(Ui.Text("Insights starten mit deinem ersten Diktat",26),Ui.Text("Aktivität und Zeitersparnis werden aus gespeicherten Aggregatdaten berechnet. Keine Beispielwerte.",14,true)),
                Ui.Card(Ui.Text("Deine Daten",18),Ui.Text("Insights brauchen keinen Textverlauf. Meetings und Datei-Transkriptionen sind ausgenommen; gespeicherte Transkripte bleiben in den Datenschutz-Einstellungen optional.",13,true)));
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

        var primaryMetrics=new UniformGrid{Columns=4,Margin=new Thickness(0,0,0,8)};
        var secondaryMetrics=new UniformGrid{Columns=3,Margin=new Thickness(0,0,0,8)};
        void Metric(UniformGrid host,string label,string value,string detail)
        {
            var number=Ui.Text(value,28);
            number.Margin=new Thickness(0,0,0,4);
            number.LineHeight=36;
            number.FontWeight=FontWeights.Bold;
            AutomationProperties.SetName(number,label+" value");
            var heading=Ui.Text(label,13,true);
            heading.Margin=new Thickness(0,0,0,4);
            var note=Ui.Text(detail,12,true);
            note.Margin=new Thickness(0);
            var accent = new System.Windows.Shapes.Ellipse{Width=8,Height=8,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,2,0,0),Fill=new SolidColorBrush(Color.FromRgb(0x0A,0x84,0xFF))};
            var top = new Grid(); top.Children.Add(heading); top.Children.Add(accent);
            var card=Ui.Card(number,top,note);
            card.MinHeight=112;
            card.Margin=new Thickness(0,0,8,8);
            host.Children.Add(card);
        }
        Metric(primaryMetrics,"Diktierte Wörter",words.ToString("N0",CultureInfo.CurrentCulture),"Erfolgreich eingefügte Diktate");
        Metric(secondaryMetrics,"Durchschnittliches Sprechtempo",overallRate is double rate?$"{rate:N0} WPM":"—",overallRate.HasValue?"Gewichtet über Wörter und Aufnahmezeit":"Aufnahmedauer nicht verfügbar");
        var savingsHeadline=estimate.MeasuredDictations==0?"Nicht verfügbar"
            :InsightsMetrics.HasEnoughSavingsData(estimate)?FormatSignedDuration(estimate.SavedSeconds)
            :"Vorläufige Schätzung";
        var savingsDetail=estimate.MeasuredDictations==0
            ?"Noch keine vollständigen Zeitdaten verfügbar"
            :InsightsMetrics.HasEnoughSavingsData(estimate)
                ?"Verglichen mit deiner gespeicherten Tippgeschwindigkeit"
                :$"Nur {estimate.MeasuredDictations:N0} vollständige Diktate ({estimate.MeasuredWords:N0} Wörter); diese Schätzung ist vorläufig";
        Metric(primaryMetrics,"Geschätzte Zeitersparnis",savingsHeadline,savingsDetail);
        Metric(secondaryMetrics,"Aufnahmezeit",seconds>0?FormatLongDuration(seconds):"—",avgSeconds>0?$"Durchschnitt {FormatShortDuration(avgSeconds)} pro Diktat":"Aufnahmedauer nicht verfügbar");
        Metric(primaryMetrics,"Diktate",count.ToString("N0",CultureInfo.CurrentCulture),"Erfolgreich eingefügt; Meetings und Dateien ausgenommen");
        Metric(primaryMetrics,"Durchschnittliche Diktatlänge",avgWords.ToString("N1",CultureInfo.CurrentCulture)+" Wörter","Durchschnittlich eingefügte Wörter pro Diktat");
        Metric(secondaryMetrics,"Aktuelle Serie",$"{streaks.Current:N0} Tage","Aufeinanderfolgende Diktat-Tage bis heute oder gestern");
        Metric(secondaryMetrics,"Längste Serie",$"{streaks.Longest:N0} Tage","Längste zusammenhängende Serie in den gespeicherten Daten");
        Metric(secondaryMetrics,"Aktivste Stunde",hourlyTotals.Length==0?"Nicht verfügbar":$"{activeHour.Hour:00}:00–{(activeHour.Hour+1)%24:00}:00",
            hourlyTotals.Length==0?"Ältere Aktivität enthält keine Stunden-Daten":$"Basierend auf {hourCoverage:N0} Diktaten mit erfasster Stunde; ältere Daten können fehlen");
        void ConfigureMetrics(UniformGrid grid,int wideColumns)
        {
            grid.SizeChanged+=(_,_) =>
            {
                grid.Columns=grid.ActualWidth<620?2:wideColumns;
                for(var index=0;index<grid.Children.Count;index++)
                {
                    var lastColumn=(index+1)%grid.Columns==0;
                    ((FrameworkElement)grid.Children[index]).Margin=new Thickness(0,0,lastColumn?0:8,8);
                }
            };
        }
        ConfigureMetrics(primaryMetrics,4);
        ConfigureMetrics(secondaryMetrics,3);

        var savingsCard=BuildSavingsCard(snapshot);
        var period=Ui.Choice(new[]{"Letzte 7 Tage","Letzte 30 Tage"},"Letzte 7 Tage",static _=>{});
        period.MinWidth=148;
        AutomationProperties.SetName(period,"Zeitraum");
        var rowsContainer=new ContentControl();
        var activitySummary=Ui.Text("",12,true);
        var activityChartHost=new ContentControl();
        var activityRows=Ui.Stack(activitySummary,activityChartHost);
        rowsContainer.Content=activityRows;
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
            var chart=BuildActivityChart(buckets);
            var savedDays=Enumerable.Range(0,days).Select(offset=>first.AddDays(offset)).Where(dailyByDate.ContainsKey).Select(day=>dailyByDate[day]).ToArray();
            activitySummary.Text=$"{savedDays.Sum(day=>day.Words):N0} Wörter · {savedDays.Sum(day=>day.Dictations):N0} Diktate · {savedDays.Length} Tage mit gespeicherter Aktivität";
            activityChartHost.Content=chart;
        }
        period.SelectionChanged+=(_,_)=>RefreshActivity();
        var activityHeader=new Grid{Margin=new Thickness(0,0,0,8)};
        activityHeader.ColumnDefinitions.Add(new ColumnDefinition());
        activityHeader.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        activityHeader.Children.Add(Ui.Text("Diktat-Aktivität",18));
        Grid.SetColumn(period,1);activityHeader.Children.Add(period);
        RefreshActivity();
        var activityCard=Ui.Card(activityHeader,rowsContainer,
            Ui.Text("Balken zeigen Wörter pro Tag/Woche; Zähler zeigen Diktate. Sprechtempo nur bei verfügbarer Aufnahmezeit.",12,true));
        var heatmapCard=Ui.Card(
            Ui.Text("Aktivitäts-Heatmap",18),
            BuildActivityHeatmap(dailyByDate),
            Ui.Text("Letzte 30 Kalendertage. Farbintensität = relative Diktate pro Tag; leere Felder = keine gespeicherte Aktivität.",12,true));
        return Ui.Stack(
            Ui.Text("Gesamtstatistik",18),
            primaryMetrics,
            activityCard,
            savingsCard,
            Ui.Text("Details",18),
            secondaryMetrics,
            heatmapCard,
            Ui.Card(Ui.Text("Daten & Datenschutz",16),Ui.Text($"Basierend auf erfolgreich eingefügten Diktaten auf diesem PC. Der Transkript-Verlauf ist {(c.Settings.StoreHistory?"an":"aus")} und wird getrennt von diesen Aggregatwerten gespeichert. Tage ohne gespeicherte Aktivität haben keinen Balken; fehlende Aufnahmezeit ergibt kein Sprechtempo.",12,true)));
    }

    private UIElement BuildActivityChart(IReadOnlyList<ActivityBucket> buckets)
    {
        var chart=new Grid{Margin=new Thickness(0,4,0,8)};
        var maxWords=Math.Max(1,buckets.Where(bucket=>bucket.HasData).Select(bucket=>bucket.Words).DefaultIfEmpty(1).Max());
        foreach(var _ in buckets)chart.ColumnDefinitions.Add(new ColumnDefinition());
        for(var index=0;index<buckets.Count;index++)
        {
            var bucket=buckets[index];
            var summary=bucket.HasData
                ?$"{bucket.Start:d MMM}–{bucket.End:d MMM}: {bucket.Words:N0} Wörter, {bucket.Dictations:N0} Diktate"+(bucket.Seconds>0?$", {bucket.Words*60d/bucket.Seconds:N0} WPM":", Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt")
                :"Keine gespeicherte Aktivität.";
            var column=new Grid{Margin=new Thickness(2,0,2,0),ToolTip=summary};
            column.RowDefinitions.Add(new RowDefinition{Height=new GridLength(72)});
            column.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            column.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            column.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            column.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var plot=new Grid{Margin=new Thickness(2,0,2,0),ClipToBounds=true};
            foreach(var alignment in new[]{VerticalAlignment.Top,VerticalAlignment.Center,VerticalAlignment.Bottom})
            {
                var line=new Border{Height=1,VerticalAlignment=alignment,Opacity=.65};
                line.SetResourceReference(Border.BackgroundProperty,"Line");
                plot.Children.Add(line);
            }
            if(bucket.HasData&&bucket.Words>0)
            {
                var bar=new Border
                {
                    Width=20,
                    Height=Math.Max(4,Math.Min(64,bucket.Words/(double)maxWords*64)),
                    CornerRadius=new CornerRadius(4,4,0,0),
                    HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Bottom,
                    ToolTip=summary,
                    Background=new LinearGradientBrush(Color.FromRgb(0x5A,0xB8,0xFF), Color.FromRgb(0x0A,0x84,0xFF), 90)
                };
                bar.SetResourceReference(Border.BackgroundProperty,"Accent");
                plot.Children.Add(bar);
            }
            Grid.SetRow(plot,0);column.Children.Add(plot);
            var amount=Ui.Text(bucket.HasData?bucket.Words.ToString("N0",CultureInfo.CurrentCulture):"—",12);
            amount.Margin=new Thickness(0);
            amount.TextAlignment=TextAlignment.Center;
            amount.HorizontalAlignment=HorizontalAlignment.Center;
            amount.TextTrimming=TextTrimming.CharacterEllipsis;
            amount.ToolTip=summary;
            Grid.SetRow(amount,1);column.Children.Add(amount);
            var dictations=Ui.Text(bucket.HasData?$"{bucket.Dictations:N0} Diktat{(bucket.Dictations==1?"":"e")}":"—",11,true);
            dictations.Margin=new Thickness(0);
            dictations.TextAlignment=TextAlignment.Center;
            dictations.HorizontalAlignment=HorizontalAlignment.Center;
            dictations.TextTrimming=TextTrimming.CharacterEllipsis;
            dictations.ToolTip=summary;
            Grid.SetRow(dictations,2);column.Children.Add(dictations);
            var label=Ui.Text(bucket.Label,12,true);
            label.Margin=new Thickness(0);
            label.TextAlignment=TextAlignment.Center;
            label.HorizontalAlignment=HorizontalAlignment.Center;
            label.TextTrimming=TextTrimming.CharacterEllipsis;
            label.ToolTip=bucket.Start==bucket.End?bucket.Start.ToString("D",CultureInfo.CurrentCulture):$"{bucket.Start:D} – {bucket.End:D}";
            Grid.SetRow(label,3);column.Children.Add(label);
            var speed=bucket.HasData&&bucket.Seconds>0?$"{bucket.Words*60d/bucket.Seconds:N0} WPM":"—";
            var rate=Ui.Text(speed,12,true);
            rate.Margin=new Thickness(0);
            rate.TextAlignment=TextAlignment.Center;
            rate.HorizontalAlignment=HorizontalAlignment.Center;
            rate.TextTrimming=TextTrimming.CharacterEllipsis;
            rate.ToolTip=bucket.HasData&&bucket.Seconds<=0?"Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt.":summary;
            Grid.SetRow(rate,4);column.Children.Add(rate);
            AutomationProperties.SetName(column,summary);
            Grid.SetColumn(column,index);chart.Children.Add(column);
        }
        AutomationProperties.SetName(chart,"Saved dictation words by day or week with measured average speaking speed");
        return chart;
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
            Grid.SetRow(label,row);Grid.SetColumn(label,0);grid.Children.Add(label);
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

    private UIElement BuildSavingsCard(InsightsSnapshot snapshot)
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var estimate=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
        var headline=Ui.Text("",26);
        headline.Margin=new Thickness(0,0,0,4);
        AutomationProperties.SetName(headline,"Estimated time saved value");
        var comparison=Ui.Text("",13,true);
        var coverage=Ui.Text("",12,true);
        var baseline=Ui.Input(c.Settings.TypingWordsPerMinute.ToString(CultureInfo.InvariantCulture));
        baseline.Width=84;
        baseline.MaxLength=3;
        baseline.VerticalContentAlignment=VerticalAlignment.Center;
        baseline.ToolTip="Manuelle Tippgeschwindigkeit in Wörtern pro Minute";
        AutomationProperties.SetName(baseline,"Manuelle Tippgeschwindigkeit in Wörtern pro Minute");
        var status=Ui.Text("",12,true);
        status.Margin=new Thickness(0);
        void Refresh()
        {
            estimate=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
            if(estimate.MeasuredDictations==0)
            {
                headline.Text="Zeitdaten werden gesammelt";
                comparison.Text="Noch keine erfolgreich eingefügten Diktate mit vollständiger Messung von Start bis Einfügen.";
            }
            else
            {
                var measured=FormatLongDuration(estimate.ElapsedSeconds);
                var manual=FormatLongDuration(estimate.TypingSeconds);
                headline.Text=InsightsMetrics.HasEnoughSavingsData(estimate)?FormatSignedDuration(estimate.SavedSeconds):"Vorläufige Schätzung";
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
        var settings=Ui.Row(Ui.Text("Manuelle Tippgeschwindigkeit",13),baseline,Ui.Text("Wörter pro Minute",12,true),save);
        return Ui.Card(
            Ui.Text("Geschätzte Zeitersparnis",18),
            headline,
            comparison,
            coverage,
            settings,
            status,
            Ui.Text("Formel: gemessene eingefügte Wörter ÷ manuelle Tippgeschwindigkeit − gemessene Zeit von Aufnahmestart bis bestätigtem Einfügen. Überlappende Verarbeitung zählt einmal. Negative Werte bedeuten, dass das Diktat länger dauerte als die angegebene Tippschätzung. Es werden nur vollständige Messungen verwendet.",12,true));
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
