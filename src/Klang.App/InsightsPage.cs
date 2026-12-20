using System.Globalization;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Effects;
using Klang.Core;
using Klang.Storage;
using ShapeEllipse = System.Windows.Shapes.Ellipse;
using ShapeLine = System.Windows.Shapes.Line;
using ShapePath = System.Windows.Shapes.Path;

using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using Cursors = System.Windows.Input.Cursors;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;

namespace Klang.App;

public sealed partial class MainWindow
{
    /// <summary>Raised when the share button in the Insights header is pressed; the shell can open a share surface.</summary>
    public event Action? ShareRequested;

    // The share event is wired once; the latest profile is kept in a field so a
    // rebuilt Insights page never leaves a stale handler behind.
    private InsightsProfileData? insightShareProfile;
    private bool insightShareWired;

    private sealed record ActivityBucket(DateOnly Start,DateOnly End,long Words,long Dictations,double Seconds,bool HasData,string Label);
    private sealed record HeatmapWindow(DateOnly Start,DateOnly End,DateOnly GridStart,int Weeks);
    private sealed record CategoryChoice(string Label,string Value) { public override string ToString()=>Label; }
    private sealed record TabVisual(Button Button,Border Underline,TextBlock Label);

    private const string EyeGeometry="M1,8 C3.5,4.2 6,2.6 8,2.6 C10,2.6 12.5,4.2 15,8 C12.5,11.8 10,13.4 8,13.4 C6,13.4 3.5,11.8 1,8 Z M8,5.6 A2.4,2.4 0 1 0 8,10.4 A2.4,2.4 0 1 0 8,5.6";
    private const string EyeOffGeometry="M1,8 C3.5,4.2 6,2.6 8,2.6 C10,2.6 12.5,4.2 15,8 C12.5,11.8 10,13.4 8,13.4 C6,13.4 3.5,11.8 1,8 Z M2.5,2.5 L13.5,13.5";

    private static readonly CultureInfo InsightsCulture=CultureInfo.GetCultureInfo("de-DE");

    // The studio palette: graphite surfaces, the single blue accent and light ink that keeps
    // its contrast on the dark cards in both application themes. The defaults come from
    // Palette.cs and are refreshed by ApplyInsightsPalette when the theme changes.
    // WPF brushes have thread affinity; WPF tests create windows on several STA threads.
    // Thread-local instances keep each thread's visuals consistent (production has one
    // UI thread, so it uses exactly one set).
    [ThreadStatic] private static SolidColorBrush? insightsPageBrush;
    [ThreadStatic] private static SolidColorBrush? insightsSurfaceBrush;
    [ThreadStatic] private static SolidColorBrush? insightsSurfaceAltBrush;
    [ThreadStatic] private static SolidColorBrush? insightsAccentSoftBrush;
    [ThreadStatic] private static SolidColorBrush? insightsBorderBrush;
    [ThreadStatic] private static SolidColorBrush? insightsBorderStrongBrush;
    [ThreadStatic] private static SolidColorBrush? insightsCardBorderBrush;
    [ThreadStatic] private static SolidColorBrush? insightsInkBrush;
    [ThreadStatic] private static SolidColorBrush? insightsLabelInkBrush;
    [ThreadStatic] private static SolidColorBrush? insightsNoteInkBrush;
    [ThreadStatic] private static SolidColorBrush? insightsDarkInkBrush;
    [ThreadStatic] private static SolidColorBrush? insightsTealBrush;
    [ThreadStatic] private static SolidColorBrush? insightsTealDeepBrush;
    private static Color insightsAccentColor=(Color)ColorConverter.ConvertFromString(Palette.Dark.Accent);
    [ThreadStatic] private static SolidColorBrush? insightsTrackBrush;
    [ThreadStatic] private static SolidColorBrush? insightsHeatEmptyBrush;
    [ThreadStatic] private static SolidColorBrush[]? insightsHeatLevelsForThread;
    [ThreadStatic] private static LinearGradientBrush? insightsTealGradientForThread;
    private static SolidColorBrush insightsPage=>insightsPageBrush??=From(Palette.Dark.WindowBackground);
    private static SolidColorBrush insightsSurface=>insightsSurfaceBrush??=From(Palette.Dark.Card);
    private static SolidColorBrush insightsSurfaceAlt=>insightsSurfaceAltBrush??=From(Palette.Dark.SurfaceElevated);
    private static SolidColorBrush insightsAccentSoft=>insightsAccentSoftBrush??=From(Palette.Dark.AccentSoft);
    private static SolidColorBrush insightsBorder=>insightsBorderBrush??=From(Palette.Dark.Border);
    private static SolidColorBrush insightsBorderStrong=>insightsBorderStrongBrush??=From(Palette.Dark.BorderStrong);
    private static SolidColorBrush insightsCardBorder=>insightsCardBorderBrush??=From(Palette.Dark.Border);
    private static SolidColorBrush insightsInk=>insightsInkBrush??=From(Palette.Dark.TextPrimary);
    private static SolidColorBrush insightsLabelInk=>insightsLabelInkBrush??=From(Palette.Dark.TextSecondary);
    private static SolidColorBrush insightsNoteInk=>insightsNoteInkBrush??=From(Palette.Dark.TextTertiary);
    private static SolidColorBrush insightsDarkInk=>insightsDarkInkBrush??=From(Palette.Dark.AccentInk);
    private static SolidColorBrush insightsTeal=>insightsTealBrush??=From(Palette.Dark.Accent);
    private static SolidColorBrush insightsTealDeep=>insightsTealDeepBrush??=From(Palette.Dark.Action);
    private static SolidColorBrush insightsTrack=>insightsTrackBrush??=From(Palette.Dark.SurfaceElevated);
    private static SolidColorBrush insightsHeatEmpty=>insightsHeatEmptyBrush??=From(Palette.Dark.SurfaceElevated);
    private static SolidColorBrush[] insightsHeatLevels=>insightsHeatLevelsForThread??=[FrozenTealAlpha(0x33),FrozenTealAlpha(0x59),FrozenTealAlpha(0x80),FrozenTealAlpha(0xA6),FrozenTealAlpha(0xCC)];
    private static LinearGradientBrush insightsTealGradient=>insightsTealGradientForThread??=CreateTealGradient();

    internal static void ApplyInsightsPalette(Palette palette)
    {
        static void Set(SolidColorBrush brush,string value)=>brush.Color=(Color)ColorConverter.ConvertFromString(value);
        Set(insightsPage,palette.WindowBackground);Set(insightsSurface,palette.Card);Set(insightsSurfaceAlt,palette.SurfaceElevated);Set(insightsAccentSoft,palette.AccentSoft);
        Set(insightsBorder,palette.Border);Set(insightsBorderStrong,palette.BorderStrong);Set(insightsInk,palette.TextPrimary);
        Set(insightsCardBorder,palette.Border);
        Set(insightsLabelInk,palette.TextSecondary);Set(insightsNoteInk,palette.TextTertiary);Set(insightsDarkInk,palette.AccentInk);
        Set(insightsTeal,palette.Accent);Set(insightsTealDeep,palette.Action);Set(insightsTrack,palette.SurfaceElevated);Set(insightsHeatEmpty,palette.SurfaceElevated);
        var color=(Color)ColorConverter.ConvertFromString(palette.Accent);
        insightsAccentColor=color;
        for(var index=0;index<insightsHeatLevels.Length;index++)insightsHeatLevels[index].Color=Color.FromArgb(new byte[]{0x33,0x59,0x80,0xA6,0xCC}[index],color.R,color.G,color.B);
        var flat=(Color)ColorConverter.ConvertFromString(palette.Accent);
        foreach(var stop in insightsTealGradient.GradientStops)stop.Color=flat;
    }

    private static readonly (string Label,string Canonical,string German)[] InsightAppCategories=
    [
        ("SONSTIGE AUFGABEN","Other tasks","Sonstige Aufgaben"),
        ("KI-PROMPTS","AI prompts","KI-Prompts"),
        ("PERSÖNLICHE NACHRICHTEN","Personal messages","Persönliche Nachrichten"),
        ("DOKUMENTE","Documents","Dokumente"),
        ("E-MAILS","Emails","E-Mails"),
        ("ARBEITSNACHRICHTEN","Work messages","Arbeitsnachrichten")
    ];

    private static readonly CategoryChoice[] CategoryChoices=
    [
        new("Nicht kategorisiert",""),
        ..InsightsMetrics.Categories.Select(category=>new CategoryChoice(CategoryLabel(category),category))
    ];

    private static SolidColorBrush FrozenBrush(byte red,byte green,byte blue)
    {
        var brush=new SolidColorBrush(Color.FromRgb(red,green,blue));
        return brush;
    }

    /// <summary>A brush for one of the palette's colour strings.</summary>
    private static SolidColorBrush From(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private static SolidColorBrush FrozenTealAlpha(byte alpha)
    {
        var brush=new SolidColorBrush(Color.FromArgb(alpha,insightsAccentColor.R,insightsAccentColor.G,insightsAccentColor.B));
        return brush;
    }

    private static LinearGradientBrush CreateTealGradient()
    {
        var brush=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(Palette.Dark.Accent),(Color)ColorConverter.ConvertFromString(Palette.Dark.AccentHover),new Point(0,0),new Point(1,0));
        return brush;
    }

    private static LinearGradientBrush CreateIllustrationBackground()
    {
        var brush=new LinearGradientBrush(Color.FromArgb(0x38,insightsAccentColor.R,insightsAccentColor.G,insightsAccentColor.B),Color.FromArgb(0x08,insightsAccentColor.R,insightsAccentColor.G,insightsAccentColor.B),new Point(0,0),new Point(1,1));
        return brush;
    }

    private static string GermanCount(long value)=>value.ToString("N0",InsightsCulture);

    private static string Plural(int count,string singular,string plural)=>count==1?singular:plural;

    private static TextBlock StudioText(string text,double size,Brush ink,FontWeight? weight=null,double lineHeight=0)
    {
        var block=new TextBlock
        {
            Text=text,
            FontSize=size,
            FontWeight=weight??FontWeights.Normal,
            Foreground=ink,
            TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0)
        };
        if(lineHeight>0)block.LineHeight=lineHeight;
        return block;
    }

    private static TextBlock StudioLabel(string text)
        => new()
        {
            Text=text,
            FontSize=10,
            FontWeight=FontWeights.SemiBold,
            Foreground=insightsLabelInk,
            TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0)
        };

    private static Border StudioCard(UIElement child,Thickness? padding=null,SolidColorBrush? background=null)
        => new()
        {
            Background=background??insightsSurface,
            BorderBrush=insightsCardBorder,
            BorderThickness=new Thickness(0),
            CornerRadius=new CornerRadius(Ui.Tokens.RadiusCard),
            Padding=padding??new Thickness(18),
            Margin=new Thickness(0,0,0,12),
            Child=child
        };

    private static Border StudioPanel(params UIElement[] elements)=>StudioCard(Ui.Stack(elements));

    /// <summary>Equal cards that collapse to one column below the given width.</summary>
    private static Grid InsightCardRow(double stackWidth,int wideColumns,double gap,params FrameworkElement[] items)
    {
        var grid=new Grid{Margin=new Thickness(0,0,0,14)};
        void Apply()
        {
            var width=grid.ActualWidth;
            var columns=width>0&&width<stackWidth?1:wideColumns;
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            var rows=(items.Length+columns-1)/columns;
            for(var column=0;column<columns;column++)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            for(var row=0;row<rows;row++)grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            for(var index=0;index<items.Length;index++)
            {
                var row=index/columns;
                var column=index%columns;
                Grid.SetRow(items[index],row);
                Grid.SetColumn(items[index],column);
                var lastColumn=column==columns-1||index==items.Length-1;
                var lastRow=row==rows-1;
                items[index].Margin=new Thickness(column==0?0:gap/2,0,lastColumn?0:gap/2,lastRow?0:gap);
            }
        }
        foreach(var item in items)grid.Children.Add(item);
        grid.SizeChanged+=(_,_)=>Apply();
        grid.Loaded+=(_,_)=>Apply();
        Apply();
        return grid;
    }

    /// <summary>Two flexible panes that stack into one column below the given width.</summary>
    private static Grid InsightPair(double stackWidth,FrameworkElement left,FrameworkElement right)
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
            var width=grid.ActualWidth;
            var narrow=width>0&&width<stackWidth;
            Grid.SetRow(left,0);Grid.SetColumn(left,0);Grid.SetColumnSpan(left,narrow?2:1);
            Grid.SetRow(right,narrow?1:0);Grid.SetColumn(right,narrow?0:1);Grid.SetColumnSpan(right,narrow?2:1);
            left.Margin=narrow?new Thickness(0,0,0,12):new Thickness(0,0,6,0);
            right.Margin=narrow?new Thickness(0):new Thickness(6,0,0,0);
            grid.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);
        }
        grid.SizeChanged+=(_,_)=>Apply();
        grid.Loaded+=(_,_)=>Apply();
        Apply();
        return grid;
    }

    private static Grid StudioBar(double percent,string? insideText,double height)
    {
        percent=double.IsFinite(percent)?Math.Clamp(percent,0,100):0;
        var grid=new Grid{Height=height};
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(percent,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100-percent,GridUnitType.Star)});
        var track=new Border{CornerRadius=new CornerRadius(height/2),Background=insightsTrack};
        Grid.SetColumnSpan(track,2);
        grid.Children.Add(track);
        if(percent>0)
        {
            var fill=new Border{CornerRadius=new CornerRadius(height/2),Background=insightsTealGradient};
            Grid.SetColumn(fill,0);
            grid.Children.Add(fill);
        }
        if(insideText is not null)
        {
            var label=new TextBlock
            {
                Text=insideText,
                FontSize=8.5,
                FontWeight=FontWeights.SemiBold,
                Foreground=percent>=35?insightsDarkInk:insightsLabelInk,
                VerticalAlignment=VerticalAlignment.Center,
                Margin=new Thickness(7,0,4,0),
                TextTrimming=TextTrimming.CharacterEllipsis
            };
            Grid.SetColumnSpan(label,2);
            grid.Children.Add(label);
        }
        return grid;
    }

    private static ShapePath SemicircleArc(Brush stroke,double thickness,double radius,bool partial)
    {
        static Point OnArc(double r,double degrees)
        {
            var radians=degrees*Math.PI/180;
            return new Point(r+r*Math.Cos(radians),r-r*Math.Sin(radians));
        }
        var figure=new PathFigure{StartPoint=partial?OnArc(radius,160):new Point(0,radius),IsClosed=false};
        figure.Segments.Add(new ArcSegment
        {
            Point=partial?OnArc(radius,20):new Point(radius*2,radius),
            Size=new Size(radius,radius),
            SweepDirection=SweepDirection.Clockwise,
            IsLargeArc=false
        });
        var geometry=new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return new ShapePath
        {
            Data=geometry,
            Stroke=stroke,
            StrokeThickness=thickness,
            StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round,
            Width=radius*2+thickness,
            Height=radius+thickness,
            Stretch=Stretch.None,
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Bottom
        };
    }

    private static Border InsightInfo(string message,string automationName)
    {
        var glyph=new TextBlock{Text="i",FontSize=9,FontWeight=FontWeights.Bold,Foreground=insightsLabelInk,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var ring=new Border
        {
            Width=14,
            Height=14,
            CornerRadius=new CornerRadius(7),
            BorderBrush=insightsBorderStrong,
            BorderThickness=new Thickness(1),
            Child=glyph,
            ToolTip=message,
            Margin=new Thickness(5,0,0,0),
            VerticalAlignment=VerticalAlignment.Center
        };
        AutomationProperties.SetName(ring,automationName);
        AutomationProperties.SetHelpText(ring,message);
        return ring;
    }

    private static ShapePath CategoryIcon(int index)
    {
        var data=index switch
        {
            0=>"M1,2 L11,2 M1,6 L11,6 M1,10 L7,10",
            1=>"M6,0.5 L7.4,4.6 L11.5,6 L7.4,7.4 L6,11.5 L4.6,7.4 L0.5,6 L4.6,4.6 Z",
            2=>"M1,1 L11,1 L11,8 L5,8 L1,11 Z",
            3=>"M2,1 L8,1 L10,3 L10,11 L2,11 Z M8,1 L8,3 L10,3",
            4=>"M0.5,2 L11.5,2 L11.5,9.5 L0.5,9.5 Z M0.5,2 L6,6 L11.5,2",
            _=>"M1,3.5 L11,3.5 L11,10.5 L1,10.5 Z M4,3.5 L4,1.5 L8,1.5 L8,3.5"
        };
        return new ShapePath
        {
            Data=Geometry.Parse(data),
            Width=13,
            Height=13,
            Stretch=Stretch.Uniform,
            Stroke=insightsTeal,
            StrokeThickness=1.2,
            Fill=Brushes.Transparent,
            StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round,
            VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,0,8,0)
        };
    }

    private static ShapePath MonitorIcon()
        => new()
        {
            Data=Geometry.Parse("M1,2 L13,2 L13,9 L1,9 Z M5,12 L9,12 M7,9 L7,12"),
            Width=14,
            Height=13,
            Stretch=Stretch.Uniform,
            Stroke=insightsLabelInk,
            StrokeThickness=1.2,
            Fill=Brushes.Transparent,
            VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,0,7,0)
        };

    private static string SavingsHeadline(SavingsEstimate estimate)=>estimate.MeasuredDictations==0?"Nicht verfügbar"
        :InsightsMetrics.HasEnoughSavingsData(estimate)?FormatSignedDuration(estimate.SavedSeconds)
        :"Vorläufige Schätzung";

    private static string SavingsDetail(SavingsEstimate estimate)=>estimate.MeasuredDictations==0
        ?"Noch keine vollständigen Zeitdaten verfügbar"
        :InsightsMetrics.HasEnoughSavingsData(estimate)
            ?"Verglichen mit deiner gespeicherten Tippgeschwindigkeit"
            :$"Nur {GermanCount(estimate.MeasuredDictations)} vollständige Diktate ({GermanCount(estimate.MeasuredWords)} Wörter); diese Schätzung ist vorläufig";

    private UIElement Insights()
    {
        var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        System.Windows.Automation.AutomationProperties.SetName(host,"Insights content");
        var generation=0;
        async void Load()
        {
            var current=++generation;
            // A failed load must not leave the share button wired to the previous profile.
            insightShareProfile=null;
            host.Content=InsightsLoading();
            InsightsSnapshot snapshot;
            IReadOnlyList<HistoryEntry> entries;
            try
            {
                // SQLite reads and the profile math run off the UI thread; only the
                // WPF tree is built through the dispatcher (a test STA thread has no
                // SynchronizationContext to resume on).
                (snapshot,entries)=await Task.Run(()=> (c.History.Insights(),(IReadOnlyList<HistoryEntry>)c.History.Search())).ConfigureAwait(false);
            }
            catch(Exception error)
            {
                SafeLog.Write("Insights",error);
                await host.Dispatcher.InvokeAsync(()=> { if(current==generation)host.Content=InsightsError(); });
                return;
            }
            if(current!=generation)return;
            if(snapshot.Lifetime.Sum(x=>Math.Max(0,x.Dictations))==0)
            {
                await host.Dispatcher.InvokeAsync(()=> { if(current==generation)host.Content=InsightsEmpty(); });
                return;
            }
            InsightsProfileData profile;
            try { profile=await Task.Run(()=>InsightsProfileBuilder.Build(snapshot,c.Settings,entries,DateTime.Now)).ConfigureAwait(false); }
            catch(Exception error)
            {
                SafeLog.Write("InsightsProfile",error);
                await host.Dispatcher.InvokeAsync(()=> { if(current==generation)host.Content=InsightsError(); });
                return;
            }
            if(current!=generation)return;
            await host.Dispatcher.InvokeAsync(()=> { if(current==generation)host.Content=BuildInsights(snapshot,profile); });
        }
        // Start even before Loaded (tests and hidden windows have no loaded tree); the
        // first Loaded is the same instance, later ones refresh the cached page.
        Load();
        var firstShow=true;
        host.Loaded+=(_,_)=>{ if(firstShow){firstShow=false;return;} Load(); };
        // A cached page that is put away must not overwrite newer content when it returns.
        host.Unloaded+=(_,_)=>generation++;
        return host;
    }

    private UIElement InsightsLoading()
    {
        insightShareProfile=null;
        var bar=new ProgressBar{IsIndeterminate=true,Height=3,Margin=new Thickness(0,10,0,0)};
        return InsightPageRoot(Ui.Stack(InsightHeader(),StudioPanel(
            StudioText("Insights werden geladen…",16,insightsInk,FontWeights.SemiBold),
            bar)));
    }

    private UIElement InsightsError()
    {
        insightShareProfile=null;
        return InsightPageRoot(Ui.Stack(InsightHeader(),StudioPanel(
            StudioText("Insights konnten nicht geladen werden.",18,insightsInk,FontWeights.SemiBold),
            StudioText("Die gespeicherten Aggregatdaten sind gerade nicht lesbar. Öffne die Diagnose oder versuche es später erneut.",12.5,insightsLabelInk,null,18))));
    }

    private UIElement InsightsEmpty()
    {
        var empty=Ui.Stack(
            InsightHeader(),
            StudioHero(
                StudioText("Insights starten mit deinem ersten Diktat",26,insightsInk,FontWeights.SemiBold,32),
                StudioText("Aktivität und Zeitersparnis werden aus gespeicherten Aggregatdaten berechnet. Keine Beispielwerte, keine Schätzungen ohne Messung.",12.5,insightsLabelInk,null,18)),
            StudioPanel(
                StudioText("Deine Daten",16,insightsInk,FontWeights.SemiBold),
                StudioText("Insights brauchen keinen Textverlauf. Meetings und Datei-Transkriptionen sind ausgenommen; gespeicherte Transkripte bleiben in den Datenschutz-Einstellungen optional.",12,insightsLabelInk,null,17)));
        return InsightPageRoot(empty);
    }

    private UIElement BuildInsights(InsightsSnapshot snapshot, InsightsProfileData profile)
    {
        insightShareProfile=profile;
        if(!insightShareWired)
        {
            insightShareWired=true;
            ShareRequested+=ShareInsights;
        }
        var usage=InsightUsagePanel(snapshot,profile);
        var voice=InsightVoicePanel(profile);
        var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
        var tabs=InsightTabs(host,usage,voice);
        var root=Ui.Stack(InsightHeader(),tabs,host);
        return InsightPageRoot(root);
    }

    /// <summary>The page uses the shared header; Insights adds no second frame or title.</summary>
    private FrameworkElement InsightPageRoot(FrameworkElement root) => root;

    private static Border StudioHero(params UIElement[] elements)
        => new()
        {
            CornerRadius=new CornerRadius(Ui.Tokens.RadiusCard),
            BorderBrush=insightsCardBorder,
            BorderThickness=new Thickness(1),
            Padding=new Thickness(18),
            Margin=new Thickness(0,0,0,12),
            Background=insightsSurface,
            Child=Ui.Stack(elements)
        };

    private FrameworkElement InsightHeader()
    {
        var share=InsightShareButton(()=>ShareRequested?.Invoke());
        if(insightShareProfile is null)share.Visibility=Visibility.Collapsed;
        var row=new Grid{Margin=new Thickness(0,0,0,10)};
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Grid.SetColumn(share,1);
        row.Children.Add(share);
        return row;
    }

    /// <summary>Opens the share carousel for the most recently built Insights profile.</summary>
    private void ShareInsights()
    {
        if(insightShareProfile is not { } profile||Window.GetWindow(this) is not { } owner)return;
        new ShareCarouselWindow(profile){Owner=owner}.ShowDialog();
    }

    private static Button InsightShareButton(Action share)
    {
        var button=new Button{Content="Teilen",Padding=new Thickness(16,8,16,8),MinWidth=92,Height=36,ToolTip="Insights teilen",Style=(Style)Application.Current.FindResource("PrimaryButton")};
        AutomationProperties.SetName(button,"Insights teilen");
        button.Click+=(_,_)=>share();
        return button;
    }

    private static TabVisual InsightTab(string text)
    {
        var label=StudioText(text,13,insightsLabelInk,FontWeights.SemiBold);
        label.Margin=new Thickness(0);
        // The "underline" slot now carries the pill background of a segmented control.
        var pill=new Border
        {
            CornerRadius=new CornerRadius(8),
            Padding=new Thickness(14,6,14,6),
            Background=Brushes.Transparent,
            Child=label
        };
        var button=new Button
        {
            Content=pill,
            Padding=new Thickness(0),
            Margin=new Thickness(0,0,8,0),
            MinHeight=0,
            Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),
            HorizontalContentAlignment=HorizontalAlignment.Left,
            Cursor=Cursors.Hand
        };
        AutomationProperties.SetName(button,text);
        return new TabVisual(button,pill,label);
    }

    private static FrameworkElement InsightTabs(ContentControl host,FrameworkElement usage,FrameworkElement voice)
    {
        var usageTab=InsightTab("Deine Nutzung");
        var voiceTab=InsightTab("Deine Stimme");
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,18)};
        row.Children.Add(usageTab.Button);
        row.Children.Add(voiceTab.Button);
        void Select(bool showUsage)
        {
            host.Content=showUsage?usage:voice;
            usageTab.Underline.Background=showUsage?insightsAccentSoft:Brushes.Transparent;
            voiceTab.Underline.Background=showUsage?Brushes.Transparent:insightsAccentSoft;
            usageTab.Label.Foreground=showUsage?insightsTeal:insightsLabelInk;
            voiceTab.Label.Foreground=showUsage?insightsLabelInk:insightsTeal;
        }
        usageTab.Button.Click+=(_,_)=>Select(true);
        voiceTab.Button.Click+=(_,_)=>Select(false);
        Select(true);
        return row;
    }

    private FrameworkElement InsightUsagePanel(InsightsSnapshot snapshot,InsightsProfileData profile)
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var dailyByDate=snapshot.Daily
            .GroupBy(x=>x.Day)
            .ToDictionary(group=>group.Key,group=>(
                Words:group.Sum(x=>Math.Max(0,x.Words)),
                Dictations:group.Sum(x=>Math.Max(0,x.Dictations)),
                Seconds:group.Sum(x=>ValidSeconds(x.RecordingSeconds))));
        var topRow=InsightCardRow(680,4,12,InsightWpmCard(profile),InsightSpeakingCard(profile),InsightCorrectionsCard(profile),InsightWordsCard(profile));
        var bottomRow=InsightCardRow(760,2,14,InsightAppsCard(profile),InsightActivityCard(dailyByDate,profile,today));
        return Ui.Stack(topRow,bottomRow);
    }

    private static Border InsightSpeakingCard(InsightsProfileData profile)
    {
        var number=StudioText(profile.ActiveTimeLabel,32,insightsInk,FontWeights.SemiBold,36);
        var caption=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,0,0)};
        var label=StudioLabel("SPRECHZEIT");
        label.VerticalAlignment=VerticalAlignment.Center;
        caption.Children.Add(label);
        caption.Children.Add(InsightInfo("Gemessene Aufnahmezeit deiner Diktate. Fehlende Messungen bleiben außen vor.","Info zur Sprechzeit"));
        var description=StudioText(profile.ActiveTimeDescription,11.5,insightsLabelInk,null,16);
        description.Margin=new Thickness(0,8,0,0);
        return StudioCard(Ui.Stack(number,caption,description));
    }

    private static Border InsightWpmCard(InsightsProfileData profile)
    {
        var number=StudioText(GermanCount(profile.Wpm),32,insightsInk,FontWeights.SemiBold,36);
        var caption=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,0,0)};
        var label=StudioLabel("WÖRTER PRO MINUTE");
        label.VerticalAlignment=VerticalAlignment.Center;
        caption.Children.Add(label);
        caption.Children.Add(InsightInfo("Durchschnittliches Sprechtempo aus deinen Diktaten mit gemessener Aufnahmezeit.","Info zu Wörtern pro Minute"));
        var gauge=new Grid{Height=82,Margin=new Thickness(0,8,0,0)};
        gauge.Children.Add(SemicircleArc(insightsTrack,6,66,false));
        if(profile.Wpm>0)gauge.Children.Add(SemicircleArc(insightsTealGradient,6,66,true));
        var percentile=StudioText(string.IsNullOrWhiteSpace(profile.PercentileLabel)?"Noch keine Einordnung":profile.PercentileLabel,14,insightsInk,FontWeights.SemiBold);
        percentile.HorizontalAlignment=HorizontalAlignment.Center;
        percentile.VerticalAlignment=VerticalAlignment.Bottom;
        percentile.TextAlignment=TextAlignment.Center;
        percentile.MaxWidth=190;
        percentile.Margin=new Thickness(0,0,0,6);
        gauge.Children.Add(percentile);
        return StudioCard(Ui.Stack(number,caption,gauge));
    }

    private static Grid CorrectionRow(string label,int value,string automationName)
    {
        var dot=new ShapeEllipse{Width=6,Height=6,Fill=insightsTeal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
        var text=StudioText(label,11.5,insightsLabelInk);
        text.VerticalAlignment=VerticalAlignment.Center;
        var amount=StudioText(GermanCount(value),12,insightsInk,FontWeights.SemiBold);
        amount.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(amount,automationName);
        var row=new Grid{Margin=new Thickness(0,0,0,6)};
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.Children.Add(dot);
        Grid.SetColumn(text,1);
        row.Children.Add(text);
        Grid.SetColumn(amount,2);
        row.Children.Add(amount);
        return row;
    }

    private static Border InsightCorrectionsCard(InsightsProfileData profile)
    {
        var number=StudioText(GermanCount(profile.Corrections),32,insightsInk,FontWeights.SemiBold,36);
        var label=StudioLabel("KORREKTUREN DURCH KLANG");
        var rows=Ui.Stack(
            CorrectionRow("Wörter korrigiert",profile.CleanupCorrections,"Wörter korrigiert value"),
            CorrectionRow("Wörterbuch-Korrekturen",profile.DictionaryCorrections,"Wörterbuch-Korrekturen value"));
        rows.Margin=new Thickness(0,12,0,0);
        return StudioCard(Ui.Stack(number,label,rows));
    }

    private static Border InsightWordsCard(InsightsProfileData profile)
    {
        var number=StudioText(GermanCount(profile.TotalWords),32,insightsInk,FontWeights.SemiBold,36);
        var monthly=double.IsFinite(profile.MonthlyPercent)?profile.MonthlyPercent:0;
        var sign=monthly>=0?"+":"−";
        var pillText=StudioText($"{sign}{Math.Abs(monthly).ToString("N1",InsightsCulture)} % diesen Monat",10.5,insightsTeal,FontWeights.SemiBold);
        var pill=new Border
        {
            CornerRadius=new CornerRadius(999),
            Padding=new Thickness(8,3,8,3),
            Background=FrozenTealAlpha(0x24),
            BorderBrush=FrozenTealAlpha(0x55),
            BorderThickness=new Thickness(1),
            HorizontalAlignment=HorizontalAlignment.Left,
            Margin=new Thickness(0,8,0,6),
            Child=pillText
        };
        var label=StudioLabel("DIKTIERTE WÖRTER GESAMT");
        var platform=new Grid{Margin=new Thickness(0,10,0,0)};
        platform.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        platform.ColumnDefinitions.Add(new ColumnDefinition());
        platform.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        platform.Children.Add(MonitorIcon());
        var desktop=StudioText("Desktop",11.5,insightsLabelInk);
        desktop.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(desktop,1);
        platform.Children.Add(desktop);
        var platformWords=StudioText($"{GermanCount(profile.TotalWords)} Wörter",11.5,insightsInk,FontWeights.SemiBold);
        platformWords.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(platformWords,2);
        platform.Children.Add(platformWords);
        var divider=new Border{Height=1,Background=insightsBorder,Margin=new Thickness(0,12,0,0)};
        return StudioCard(Ui.Stack(number,label,pill,divider,platform));
    }

    private static bool InsightCategoryMatches(string category,string canonical,string german)
        => string.Equals(category,canonical,StringComparison.OrdinalIgnoreCase)
        || string.Equals(category,german,StringComparison.OrdinalIgnoreCase)
        || string.Equals(category,CategoryLabel(canonical),StringComparison.OrdinalIgnoreCase);

    private static Border InsightAppsCard(InsightsProfileData profile)
    {
        var title=StudioText("Desktop-Nutzung",15,insightsInk,FontWeights.SemiBold);
        var total=StudioLabel($"GENUTZTE APPS GESAMT | {GermanCount(profile.AppsUsed)}");
        total.VerticalAlignment=VerticalAlignment.Center;
        total.HorizontalAlignment=HorizontalAlignment.Right;
        var head=new Grid{Margin=new Thickness(0,0,0,4)};
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        head.Children.Add(title);
        Grid.SetColumn(total,1);
        head.Children.Add(total);
        var stack=Ui.Stack(head);
        var apps=profile.Apps ?? Array.Empty<InsightsAppUsage>();
        for(var index=0;index<InsightAppCategories.Length;index++)
        {
            var category=InsightAppCategories[index];
            var entries=apps.Where(app=>
                InsightCategoryMatches(app.Category,category.Canonical,category.German)
                ||(category.Canonical=="Other tasks"&&(string.IsNullOrWhiteSpace(app.Category)||string.Equals(app.Category,"Unclassified",StringComparison.OrdinalIgnoreCase)))).ToArray();
            var words=entries.Sum(app=>Math.Max(0,app.Words));
            var dictations=entries.Sum(app=>Math.Max(0,app.Dictations));
            var totalWords=apps.Sum(app=>(long)Math.Max(0,app.Words));
            var percent=totalWords>0?Math.Clamp(words*100d/totalWords,0,100):0;
            var line=new Grid{Margin=new Thickness(0,10,0,5)};
            line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            line.Children.Add(CategoryIcon(index));
            var label=StudioText(category.Label,11,insightsLabelInk,FontWeights.SemiBold);
            label.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumn(label,1);
            line.Children.Add(label);
            var percentText=StudioText(percent.ToString("N0",InsightsCulture)+" %",10.5,insightsNoteInk);
            percentText.VerticalAlignment=VerticalAlignment.Center;
            percentText.Margin=new Thickness(0,0,10,0);
            var amount=StudioText(GermanCount(words),11.5,insightsInk,FontWeights.SemiBold);
            amount.VerticalAlignment=VerticalAlignment.Center;
            var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            right.Children.Add(percentText);right.Children.Add(amount);
            Grid.SetColumn(right,2);
            line.Children.Add(right);
            var summary=$"{category.Label}: {GermanCount(words)} Wörter · {GermanCount(dictations)} Diktate · {percent.ToString("N0",InsightsCulture)} %";
            line.ToolTip=summary;
            AutomationProperties.SetName(line,summary);
            var bar=StudioBar(percent,null,5);
            bar.Margin=new Thickness(21,0,0,6);
            bar.ToolTip=summary;
            stack.Children.Add(line);
            stack.Children.Add(bar);
        }
        return StudioCard(stack);
    }

    private Border InsightActivityCard(IReadOnlyDictionary<DateOnly,(long Words,long Dictations,double Seconds)> dailyByDate,InsightsProfileData profile,DateOnly today)
    {
        var title=StudioText("Aktivität & Streak",15,insightsInk,FontWeights.SemiBold);
        var spark=BuildSevenDaySpark(profile.SevenDayWords);
        var titleRow=new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition());
        titleRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        titleRow.Children.Add(title);
        if(spark is not null)
        {
            // The 7-day spark already lives in the heatmap; keep the streak header readable.
            spark.Visibility=Visibility.Collapsed;
        }

        var streakLeft=StudioText($"{GermanCount(profile.CurrentStreak)} {Plural(profile.CurrentStreak,"Tag","Tage")} Serie",13,insightsInk,FontWeights.SemiBold);
        var longest=$"LÄNGSTE SERIE | {GermanCount(profile.LongestStreak)} {(profile.LongestStreak==1?"TAG":"TAGE")}";
        var streakRight=StudioText(longest,10,insightsLabelInk,FontWeights.SemiBold);
        streakRight.HorizontalAlignment=HorizontalAlignment.Right;
        streakRight.VerticalAlignment=VerticalAlignment.Center;
        var streakRow=new Grid{Margin=new Thickness(0,6,0,0)};
        streakRow.ColumnDefinitions.Add(new ColumnDefinition());
        streakRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        streakRow.Children.Add(streakLeft);
        Grid.SetColumn(streakRight,1);
        streakRow.Children.Add(streakRight);

        var window=HeatmapWindowFor(new DateOnly(today.Year,today.Month,1),today);
        var heatmap=BuildCalendarHeatmap(dailyByDate,window);
        var range=StudioText($"{window.Start.ToString("dd.MM.yyyy",InsightsCulture)} – {window.End.ToString("dd.MM.yyyy",InsightsCulture)}",10,insightsNoteInk);
        range.Margin=new Thickness(0,2,0,0);

        return StudioCard(Ui.Stack(titleRow,streakRow,range,heatmap));
    }

    private static FrameworkElement? BuildSevenDaySpark(IReadOnlyList<int> days)
    {
        if(days is null||days.Count==0)return null;
        var maximum=Math.Max(1,days.Max());
        var spark=new Grid{Height=24,Width=days.Count*10,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        for(var index=0;index<days.Count;index++)spark.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        for(var index=0;index<days.Count;index++)
        {
            var daysAgo=days.Count-1-index;
            var tooltip=daysAgo==0?$"Heute: {GermanCount(days[index])} Wörter":$"Vor {daysAgo} {Plural(daysAgo,"Tag","Tagen")}: {GermanCount(days[index])} Wörter";
            var bar=new Border
            {
                Width=5,
                Height=5+Math.Min(19,Math.Max(0,days[index])/(double)maximum*19),
                CornerRadius=new CornerRadius(2.5),
                Background=days[index]>0?insightsTeal:FrozenTealAlpha(0x33),
                HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Bottom,
                ToolTip=tooltip
            };
            AutomationProperties.SetName(bar,tooltip);
            var cell=new Grid();
            cell.Children.Add(bar);
            Grid.SetColumn(cell,index);
            spark.Children.Add(cell);
        }
        return spark;
    }

    private static UIElement BuildActivityChart(IReadOnlyList<ActivityBucket> buckets)
    {
        var chart=new Grid{Margin=new Thickness(0,4,0,2)};
        var maxWords=Math.Max(1,buckets.Where(bucket=>bucket.HasData).Select(bucket=>bucket.Words).DefaultIfEmpty(1).Max());
        foreach(var _ in buckets)chart.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=30});
        for(var index=0;index<buckets.Count;index++)
        {
            var bucket=buckets[index];
            var wordsPerMinute=bucket.HasData&&bucket.Seconds>0?bucket.Words*60d/bucket.Seconds:(double?)null;
            var summary=bucket.HasData
                ?$"{bucket.Start.ToString("d MMM",InsightsCulture)}–{bucket.End.ToString("d MMM",InsightsCulture)}: {GermanCount(bucket.Words)} Wörter, {GermanCount(bucket.Dictations)} Diktate"+(wordsPerMinute is double rate?$", {rate.ToString("N0",InsightsCulture)} WPM":", Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt")
                :"Keine gespeicherte Aktivität.";
            var column=new Grid{Margin=new Thickness(2,0,2,0),ToolTip=summary};
            for(var row=0;row<5;row++)column.RowDefinitions.Add(new RowDefinition{Height=row==0?new GridLength(64):GridLength.Auto});
            var plot=new Grid{Margin=new Thickness(2,0,2,0),ClipToBounds=true};
            plot.Children.Add(new Border{Height=1,VerticalAlignment=VerticalAlignment.Bottom,Background=insightsBorder});
            plot.Children.Add(new Border{Width=16,Height=60,CornerRadius=new CornerRadius(4),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Background=insightsHeatEmpty,Opacity=.6});
            if(bucket.HasData&&bucket.Words>0)
            {
                plot.Children.Add(new Border
                {
                    Width=16,
                    Height=Math.Max(5,Math.Min(60,bucket.Words/(double)maxWords*60)),
                    CornerRadius=new CornerRadius(4,4,1,1),
                    HorizontalAlignment=HorizontalAlignment.Center,
                    VerticalAlignment=VerticalAlignment.Bottom,
                    Background=insightsTealGradient,
                    ToolTip=summary
                });
            }
            Grid.SetRow(plot,0);
            column.Children.Add(plot);
            var amount=StudioText(bucket.HasData?CompactCount(bucket.Words):"—",11.5,insightsInk,FontWeights.SemiBold);
            amount.TextAlignment=TextAlignment.Center;
            amount.HorizontalAlignment=HorizontalAlignment.Center;
            amount.TextTrimming=TextTrimming.CharacterEllipsis;
            amount.Margin=new Thickness(0,5,0,0);
            amount.ToolTip=summary;
            Grid.SetRow(amount,1);
            column.Children.Add(amount);
            var dictations=StudioText(bucket.HasData?$"{GermanCount(bucket.Dictations)}×":"–",9.5,insightsNoteInk);
            dictations.TextAlignment=TextAlignment.Center;
            dictations.HorizontalAlignment=HorizontalAlignment.Center;
            dictations.TextTrimming=TextTrimming.CharacterEllipsis;
            dictations.Margin=new Thickness(0,1,0,0);
            dictations.ToolTip=summary;
            Grid.SetRow(dictations,2);
            column.Children.Add(dictations);
            var label=StudioText(bucket.Label,10,insightsLabelInk,FontWeights.SemiBold);
            label.TextAlignment=TextAlignment.Center;
            label.HorizontalAlignment=HorizontalAlignment.Center;
            label.TextTrimming=TextTrimming.CharacterEllipsis;
            label.Margin=new Thickness(0,3,0,0);
            label.ToolTip=bucket.Start==bucket.End?bucket.Start.ToString("D",InsightsCulture):$"{bucket.Start:D} – {bucket.End:D}";
            Grid.SetRow(label,3);
            column.Children.Add(label);
            var rateText=StudioText(wordsPerMinute is double shown?$"{shown.ToString("N0",InsightsCulture)} WPM":"–",9,insightsTeal);
            rateText.MaxWidth=44;
            rateText.TextAlignment=TextAlignment.Center;
            rateText.HorizontalAlignment=HorizontalAlignment.Center;
            rateText.TextTrimming=TextTrimming.CharacterEllipsis;
            rateText.ToolTip=bucket.HasData&&bucket.Seconds<=0?"Sprechtempo nicht verfügbar, weil die Aufnahmezeit fehlt.":summary;
            var badge=new Border{CornerRadius=new CornerRadius(4),Padding=new Thickness(3,1,3,1),Margin=new Thickness(0,3,0,0),MaxWidth=52,HorizontalAlignment=HorizontalAlignment.Center,Background=insightsTrack,Child=rateText,Visibility=wordsPerMinute is null?Visibility.Hidden:Visibility.Visible};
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
        var gridStart=SundayStart(start);
        var weeks=(end.DayNumber-gridStart.DayNumber)/7+1;
        return new(start,end,gridStart,weeks);
    }

    private static DateOnly SundayStart(DateOnly day)=>day.AddDays(-(int)day.DayOfWeek);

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
            var weekIndex=(SundayStart(start).DayNumber-window.GridStart.DayNumber)/7;
            if(weekIndex>=0&&weekIndex<window.Weeks)
            {
                var nextMonth=month.AddMonths(1);
                var endWeek=nextMonth>window.End?window.Weeks:(SundayStart(nextMonth).DayNumber-window.GridStart.DayNumber)/7;
                var span=Math.Max(1,Math.Min(window.Weeks,endWeek)-weekIndex);
                var label=new TextBlock{Text=month.ToString("MMM",InsightsCulture),FontSize=9,Foreground=insightsLabelInk,Margin=new Thickness(1,0,0,3),TextTrimming=TextTrimming.CharacterEllipsis};
                Grid.SetRow(label,0);
                Grid.SetColumn(label,weekIndex+1);
                Grid.SetColumnSpan(label,span);
                grid.Children.Add(label);
            }
            month=month.AddMonths(1);
        }
        var weekdays=new[]{"So","Mo","Di","Mi","Do","Fr","Sa"};
        for(var row=0;row<7;row++)
        {
            var label=new TextBlock{Text=weekdays[row],FontSize=8.5,Foreground=insightsLabelInk,Margin=new Thickness(0,0,4,0),TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
            Grid.SetRow(label,row+1);
            Grid.SetColumn(label,0);
            grid.Children.Add(label);
        }
        long maximum=0;
        foreach(var item in dailyByDate)
            if(item.Key>=window.Start&&item.Key<=window.End)maximum=Math.Max(maximum,Math.Max(0,item.Value.Words));
        for(var week=0;week<window.Weeks;week++)
        for(var weekday=0;weekday<7;weekday++)
        {
            var day=window.GridStart.AddDays(week*7+weekday);
            if(day<window.Start||day>window.End)continue;
            var hasData=dailyByDate.TryGetValue(day,out var usage);
            var words=hasData?Math.Max(0,usage.Words):0;
            var level=maximum==0||words==0?0:Math.Clamp((int)Math.Ceiling(words/(double)maximum*5),1,5);
            var tooltip=$"{day.ToString("dd.MM.yyyy",InsightsCulture)} · {GermanCount(words)} Wörter";
            var cell=new Border{Width=11,Height=11,Margin=new Thickness(1),CornerRadius=new CornerRadius(2.5),Background=HeatBrush(level),ToolTip=tooltip};
            AutomationProperties.SetName(cell,tooltip);
            Grid.SetRow(cell,weekday+1);
            Grid.SetColumn(cell,week+1);
            grid.Children.Add(cell);
        }
        var legend=BuildHeatmapLegend();
        return new StackPanel{Children={grid,legend}};
    }
    /// <summary>Heatmap key: the dark tile means fewer words, the light teal tile more.</summary>
    internal static StackPanel BuildHeatmapLegend()
    {
        var legend=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(20,0,0,0)};
        legend.Children.Add(StudioText("Weniger",9,insightsNoteInk));
        for(var level=1;level<=5;level++)
            legend.Children.Add(new Border{Width=9,Height=9,Margin=new Thickness(3,0,0,0),CornerRadius=new CornerRadius(2),Background=HeatBrush(level),VerticalAlignment=VerticalAlignment.Center});
        var more=StudioText("Mehr",9,insightsNoteInk);
        more.Margin=new Thickness(5,0,0,0);
        legend.Children.Add(more);
        return legend;
    }

    private Border InsightDetailsCard(InsightsSnapshot snapshot)
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var estimate=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
        var words=snapshot.Lifetime.Sum(x=>Math.Max(0,x.Words));
        var seconds=snapshot.Lifetime.Sum(x=>ValidSeconds(x.RecordingSeconds));
        var count=snapshot.Lifetime.Sum(x=>Math.Max(0,x.Dictations));
        var averageWords=count>0?(double)words/count:0;

        var headline=StudioText(SavingsHeadline(estimate),22,insightsInk,FontWeights.Bold,28);
        headline.Margin=new Thickness(0,2,0,4);
        AutomationProperties.SetName(headline,"Estimated time saved value");
        var headlineDetail=StudioText(SavingsDetail(estimate),11.5,insightsNoteInk,null,16);
        var estimateValue=StudioText(SavingsHeadline(estimate),12.5,insightsTeal,FontWeights.SemiBold);
        AutomationProperties.SetName(estimateValue,"Geschätzte Zeitersparnis value");

        var comparison=StudioText("",11,insightsNoteInk,null,15);
        comparison.Margin=new Thickness(0,6,0,8);
        void RefreshSavings()
        {
            estimate=TimeSavings.Calculate(snapshot.Savings,SavingsRange.For("All time",today),c.Settings.TypingWordsPerMinute);
            headline.Text=SavingsHeadline(estimate);
            headlineDetail.Text=SavingsDetail(estimate);
            estimateValue.Text=headline.Text;
            comparison.Text=estimate.MeasuredDictations==0
                ?"Noch keine erfolgreich eingefügten Diktate mit vollständiger Messung von Start bis Einfügen."
                :$"{GermanCount(estimate.MeasuredWords)} gemessene Wörter bei {GermanCount(c.Settings.TypingWordsPerMinute)} WPM: {FormatLongDuration(estimate.TypingSeconds)} geschätzte Tippzeit gegenüber {FormatLongDuration(estimate.ElapsedSeconds)} gemessene Diktat-bis-Einfügen-Zeit. Vorläufige Differenz: {FormatSignedDuration(estimate.SavedSeconds)}.";
        }
        RefreshSavings();

        var wordsRow=DetailRow("Diktierte Wörter",GermanCount(words),"Diktierte Wörter value","Erfolgreich eingefügte Diktate");
        var timeRow=DetailRow("Aufnahmezeit",FormatLongDuration(seconds),"Aufnahmezeit value",averageWords>0?$"Ø {averageWords.ToString("N1",InsightsCulture)} Wörter · {FormatShortDuration(seconds/count)} pro Diktat":"Aufnahmedauer nicht verfügbar");

        var editorHost=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(0,10,0,0)};
        editorHost.Children.Add(InsightCategoryEditor(snapshot));
        editorHost.Children.Add(InsightTypingSpeedEditor(RefreshSavings));
        var toggle=InsightTextButton("Kategorien und Tippgeschwindigkeit bearbeiten…",()=>editorHost.Visibility=editorHost.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);

        var historyState=StudioText($"Der Transkript-Verlauf ist {(c.Settings.StoreHistory?"an":"aus")} und wird getrennt von diesen Aggregatwerten gespeichert.",10.5,insightsNoteInk,null,14);
        historyState.Margin=new Thickness(0,8,0,0);

        return StudioCard(Ui.Stack(
            StudioLabel("WEITERE MESSWERTE"),
            headline,
            headlineDetail,
            estimateValue,
            comparison,
            wordsRow,
            timeRow,
            toggle,
            editorHost,
            historyState));
    }

    private static Grid DetailRow(string label,string value,string automationName,string note)
    {
        var row=new Grid{Margin=new Thickness(0,0,0,10)};
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var copy=new StackPanel{Margin=new Thickness(0,0,16,0),VerticalAlignment=VerticalAlignment.Center};
        copy.Children.Add(StudioText(label,12,insightsInk,FontWeights.SemiBold));
        var hint=StudioText(note,10.5,insightsNoteInk);
        hint.Margin=new Thickness(0,2,0,0);
        copy.Children.Add(hint);
        row.Children.Add(copy);
        var amount=StudioText(value,14,insightsInk,FontWeights.SemiBold);
        amount.TextAlignment=TextAlignment.Right;
        amount.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(amount,automationName);
        Grid.SetColumn(amount,1);
        row.Children.Add(amount);
        return row;
    }

    private static Button InsightTextButton(string text,Action action)
    {
        var button=new Button
        {
            Content=text,
            Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),
            Padding=new Thickness(0),
            Margin=new Thickness(0,4,0,4),
            MinWidth=0,
            MinHeight=0,
            FontSize=11,
            FontWeight=FontWeights.SemiBold,
            Foreground=insightsTeal,
            HorizontalAlignment=HorizontalAlignment.Left,
            HorizontalContentAlignment=HorizontalAlignment.Left,
            Cursor=Cursors.Hand
        };
        AutomationProperties.SetName(button,text);
        button.Click+=(_,_)=>action();
        return button;
    }

    private Border InsightCategoryEditor(InsightsSnapshot snapshot)
    {
        var host=new StackPanel();
        void Refresh()
        {
            host.Children.Clear();
            var apps=snapshot.Lifetime
                .GroupBy(item=>item.Application)
                .OrderByDescending(group=>group.Sum(item=>Math.Max(0,item.Words)))
                .Take(5)
                .ToArray();
            if(apps.Length==0)
            {
                host.Children.Add(StudioText("Keine Anwendungen zum Zuordnen.",11,insightsNoteInk));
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
                });
                picker.Width=160;
                picker.Height=28;
                picker.FontSize=11;
                picker.Background=insightsSurfaceAlt;
                picker.Foreground=insightsInk;
                picker.BorderBrush=insightsBorder;
                AutomationProperties.SetName(picker,"Kategorie für "+(string.IsNullOrWhiteSpace(application)?"Unbekannt":application));
                var label=StudioText(string.IsNullOrWhiteSpace(application)?"Unbekannt":application,11.5,insightsInk);
                label.VerticalAlignment=VerticalAlignment.Center;
                label.Margin=new Thickness(0,0,10,0);
                var row=new Grid{Margin=new Thickness(0,0,0,6)};
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                row.Children.Add(label);
                Grid.SetColumn(picker,1);
                row.Children.Add(picker);
                host.Children.Add(row);
            }
        }
        Refresh();
        return StudioCard(Ui.Stack(
            StudioLabel("KATEGORIEN ZUORDNEN"),
            StudioText("Anwendungsnamen kommen aus dem lokalen Verlauf; Kategorien nur aus deinen eigenen Zuordnungen – keine Browser- oder Fenstererkennung.",10.5,insightsNoteInk,null,14),
            host));
    }

    private Border InsightTypingSpeedEditor(Action refresh)
    {
        var baseline=Ui.Input(c.Settings.TypingWordsPerMinute.ToString(CultureInfo.InvariantCulture));
        baseline.Width=84;
        baseline.MaxLength=3;
        baseline.Background=insightsSurfaceAlt;
        baseline.Foreground=insightsInk;
        baseline.BorderBrush=insightsBorder;
        baseline.VerticalContentAlignment=VerticalAlignment.Center;
        baseline.ToolTip="Manuelle Tippgeschwindigkeit in Wörtern pro Minute";
        AutomationProperties.SetName(baseline,"Manuelle Tippgeschwindigkeit in Wörtern pro Minute");
        var status=StudioText("",11,insightsNoteInk);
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
                refresh();
            }
            catch
            {
                c.Settings.TypingWordsPerMinute=previous;
                throw;
            }
        });
        save.MinWidth=64;
        save.Background=insightsTealDeep;
        save.Foreground=FrozenBrush(0xFF,0xFF,0xFF);
        save.BorderThickness=new Thickness(0);
        baseline.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.Enter)
            {
                e.Handled=true;
                save.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            }
        };
        var row=Ui.Row(
            StudioText("Manuelle Tippgeschwindigkeit",12,insightsInk),
            baseline,
            StudioText("Wörter pro Minute",11,insightsLabelInk),
            save);
        return StudioCard(Ui.Stack(StudioLabel("TIPPGESCHWINDIGKEIT"),row,status));
    }

    private static FrameworkElement InsightVoicePanel(InsightsProfileData profile)
    {
        var progress=InsightProgressCard(profile);
        var voiceTitle=string.IsNullOrWhiteSpace(profile.VoiceTitle)||profile.VoiceTitle=="–"?"Dein Stimmprofil":profile.VoiceTitle;
        var voiceSummary=string.IsNullOrWhiteSpace(profile.VoiceSummary)?"Sobald du diktierst, lernt dein Stimmprofil aus deinen lokalen Daten.":profile.VoiceSummary;
        var copy=Ui.Stack(
            StudioLabel("STIMMPROFIL"),
            StudioText(voiceTitle,24,insightsInk,FontWeights.SemiBold,30),
            StudioText(voiceSummary,12.5,insightsLabelInk,null,18));
        copy.MaxWidth=520;
        var profileCard=StudioCard(InsightPair(640,copy,InsightVoiceIllustration()));
        var secrets=Ui.Stack(
            InsightSecretCard("LIEBLINGSPHRASE",profile.TopPhrase),
            InsightSecretCard("HÄUFIGSTES WORT",profile.TopWord),
            InsightSecretCard("AM HÄUFIGSTEN KORRIGIERTES WORT",profile.MostCorrectedWord));
        var active=InsightActiveTimeCard(profile);
        var columns=InsightPair(760,secrets,active);
        var privacy=StudioText(
            "Deine Diktate sind privat und werden ausschließlich lokal gespeichert – niemals auf externen Servern. Dein Bericht basiert rein auf deinen lokalen Daten.",
            11.5,insightsLabelInk,null,17);
        privacy.TextAlignment=TextAlignment.Center;
        privacy.HorizontalAlignment=HorizontalAlignment.Center;
        privacy.MaxWidth=560;
        privacy.Margin=new Thickness(0,20,0,4);
        return Ui.Stack(progress,profileCard,columns,privacy);
    }

    private static Border InsightProgressCard(InsightsProfileData profile)
    {
        var created=StudioText($"Erstellt am {profile.CreatedAt.ToString("d. MMMM yyyy",InsightsCulture)}",11.5,insightsLabelInk);
        var milestone=profile.TotalWords+Math.Max(0,profile.WordsToNextMilestone);
        var progress=milestone>0?Math.Clamp(profile.TotalWords*100d/milestone,0,100):0;
        var next=StudioText(
            profile.WordsToNextMilestone>0?$"Nächstes Update in {GermanCount(profile.WordsToNextMilestone)} weiteren Wörtern":"Nächstes Update steht an",
            11.5,insightsLabelInk);
        next.VerticalAlignment=VerticalAlignment.Center;
        var row=new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        row.Children.Add(created);
        row.Children.Add(next);
        void ApplyRow()
        {
            var narrow=row.ActualWidth>0&&row.ActualWidth<420;
            Grid.SetRow(next,narrow?1:0);
            Grid.SetColumn(next,narrow?0:1);
            next.TextAlignment=narrow?TextAlignment.Left:TextAlignment.Right;
            next.HorizontalAlignment=narrow?HorizontalAlignment.Left:HorizontalAlignment.Right;
            next.Margin=narrow?new Thickness(0,3,0,0):new Thickness(12,0,0,0);
        }
        row.SizeChanged+=(_,_)=>ApplyRow();
        row.Loaded+=(_,_)=>ApplyRow();
        ApplyRow();
        var bar=new ProgressBar{Value=progress,Maximum=100,Height=6,Margin=new Thickness(0,10,0,0),Foreground=insightsTeal,Background=insightsTrack,BorderThickness=new Thickness(0)};
        AutomationProperties.SetName(bar,"Fortschritt zum nächsten Stimmprofil-Update");
        return StudioCard(Ui.Stack(row,bar));
    }

    private static Border InsightSecretCard(string label,string value)
    {
        var shown=string.IsNullOrWhiteSpace(value)?"Noch keine Daten":value;
        var text=StudioText(shown,16,insightsInk,FontWeights.SemiBold);
        text.Margin=new Thickness(0,7,0,0);
        var icon=new ShapePath
        {
            Data=Geometry.Parse(EyeGeometry),
            Width=16,
            Height=16,
            Stretch=Stretch.Uniform,
            Stroke=insightsLabelInk,
            StrokeThickness=1.3,
            Fill=Brushes.Transparent,
            HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Center
        };
        var toggle=new Button
        {
            Content=icon,
            Width=28,
            Height=28,
            MinWidth=28,
            MinHeight=28,
            Padding=new Thickness(0),
            Margin=new Thickness(0),
            Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),
            HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Top,
            Cursor=Cursors.Hand,
            ToolTip="Wert anzeigen oder verbergen"
        };
        var hidden=false;
        void Apply()
        {
            if(hidden)text.Effect=new BlurEffect{Radius=7};
            else text.ClearValue(UIElement.EffectProperty);
            text.Opacity=hidden?0.55:1;
            icon.Data=Geometry.Parse(hidden?EyeOffGeometry:EyeGeometry);
            AutomationProperties.SetName(toggle,label+": "+(hidden?"Wert anzeigen":"Wert verbergen"));
            AutomationProperties.SetHelpText(toggle,hidden?"Der Wert ist verborgen.":"Der Wert ist sichtbar.");
        }
        toggle.Click+=(_,_)=>{hidden=!hidden;Apply();};
        Apply();
        var caption=StudioLabel(label);
        caption.VerticalAlignment=VerticalAlignment.Center;
        var head=new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        head.Children.Add(caption);
        Grid.SetColumn(toggle,1);
        head.Children.Add(toggle);
        var card=StudioCard(Ui.Stack(head,text));
        card.Margin=new Thickness(0,0,0,10);
        return card;
    }

    private static Border InsightActiveTimeCard(InsightsProfileData profile)
    {
        var logo=Ui.Logo(42);
        logo.HorizontalAlignment=HorizontalAlignment.Left;
        var title=StudioText(string.IsNullOrWhiteSpace(profile.ActiveTimeLabel)||profile.ActiveTimeLabel=="–"?"Noch keine Aktivität":profile.ActiveTimeLabel,24,insightsInk,FontWeights.SemiBold,30);
        title.Margin=new Thickness(0,12,0,2);
        var appPill=new Border
        {
            CornerRadius=new CornerRadius(999),
            Padding=new Thickness(9,3,9,3),
            Background=FrozenTealAlpha(0x1F),
            BorderBrush=FrozenTealAlpha(0x55),
            BorderThickness=new Thickness(1),
            HorizontalAlignment=HorizontalAlignment.Left,
            Margin=new Thickness(0,8,0,10),
            Child=StudioText(profile.ActiveApp,10.5,insightsTeal,FontWeights.SemiBold)
        };
        if(string.IsNullOrWhiteSpace(profile.ActiveApp)||profile.ActiveApp=="–")appPill.Visibility=Visibility.Collapsed;
        var description=StudioText(string.IsNullOrWhiteSpace(profile.ActiveTimeDescription)?"Sobald du diktierst, erscheint hier deine aktivste Zeit und App.":profile.ActiveTimeDescription,12,insightsLabelInk,null,18);
        return StudioCard(Ui.Stack(logo,title,StudioLabel("DEINE AKTIVSTE ZEIT & APP"),appPill,description));
    }

    private static FrameworkElement InsightVoiceIllustration()
    {
        var canvas=new Canvas{Width=190,Height=130};
        var center=new Point(95,66);
        foreach(var (radius,alpha) in new[]{(26,0x5A),(42,0x40),(58,0x28)})
        {
            var ring=new ShapeEllipse{Width=radius*2,Height=radius*2,Stroke=FrozenTealAlpha((byte)alpha),StrokeThickness=1};
            Canvas.SetLeft(ring,center.X-radius);
            Canvas.SetTop(ring,center.Y-radius);
            canvas.Children.Add(ring);
        }
        var heights=new[]{10,20,34,48,58,48,34,20,10};
        for(var index=0;index<heights.Length;index++)
        {
            var bar=new Border
            {
                Width=4,
                Height=heights[index],
                CornerRadius=new CornerRadius(2),
                Background=index==heights.Length/2?insightsTeal:FrozenTealAlpha(0xB0)
            };
            Canvas.SetLeft(bar,center.X-2+(index-(heights.Length-1)/2d)*9);
            Canvas.SetTop(bar,center.Y-heights[index]/2d);
            canvas.Children.Add(bar);
        }
        for(var index=0;index<6;index++)
        {
            var angle=index*60*Math.PI/180;
            var dot=new ShapeEllipse{Width=4,Height=4,Fill=FrozenTealAlpha(0xCC)};
            Canvas.SetLeft(dot,center.X+58*Math.Cos(angle)-2);
            Canvas.SetTop(dot,center.Y+58*Math.Sin(angle)-2);
            canvas.Children.Add(dot);
        }
        canvas.Children.Add(new ShapePath
        {
            Data=Geometry.Parse("M20,118 C50,100 140,100 170,118"),
            Stroke=FrozenTealAlpha(0x66),
            StrokeThickness=1.4,
            StrokeStartLineCap=PenLineCap.Round,
            StrokeEndLineCap=PenLineCap.Round
        });
        return new Border
        {
            Width=210,
            Height=150,
            CornerRadius=new CornerRadius(20),
            Background=CreateIllustrationBackground(),
            BorderBrush=FrozenTealAlpha(0x33),
            BorderThickness=new Thickness(1),
            HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Top,
            Margin=new Thickness(18,0,0,0),
            Child=canvas
        };
    }

    private static ComboBox StudioChoice<T>(IEnumerable<T> values,T selected,double width)
    {
        var combo=Ui.Choice(values,selected,static _=>{});
        combo.Width=width;
        combo.Height=30;
        combo.FontSize=11.5;
        combo.Background=insightsSurfaceAlt;
        combo.Foreground=insightsInk;
        combo.BorderBrush=insightsBorder;
        combo.VerticalAlignment=VerticalAlignment.Center;
        return combo;
    }

    /// <summary>A quiet page footer: readiness on the left, the active engine on the right.</summary>
    private UIElement InsightFooter()
    {
        var dot=new Border{Width=8,Height=8,CornerRadius=new CornerRadius(4),Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
        dot.Background=c.Readiness.Stage switch
        {
            ReadinessStage.Ready=>FrozenBrush(0x30,0xD1,0x58),
            ReadinessStage.NeedsModel=>FrozenBrush(0xFF,0x9F,0x0A),
            ReadinessStage.Error=>FrozenBrush(0xFF,0x62,0x59),
            _=>insightsTeal
        };
        var presence=StudioText("",11,insightsLabelInk);
        presence.VerticalAlignment=VerticalAlignment.Center;
        presence.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.PresenceLabel)){Source=c});
        var left=new Grid();
        left.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        left.ColumnDefinitions.Add(new ColumnDefinition());
        left.Children.Add(dot);
        Grid.SetColumn(presence,1);
        left.Children.Add(presence);
        var engine=StudioText("",11,insightsNoteInk);
        engine.HorizontalAlignment=HorizontalAlignment.Right;
        engine.VerticalAlignment=VerticalAlignment.Center;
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
        _=>value.ToString("N0",InsightsCulture)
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
