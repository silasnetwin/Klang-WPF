using System.Diagnostics;

namespace Klang.App;

/// <summary>Compact audio meter used by the recording pill and the footer.</summary>
public sealed class Waveform : FrameworkElement
{
    internal const double BarWidth=2.5,BarGap=3,MinBarHeight=3,IdleBarOpacity=.35;
    private const float OpacityFloor=(float)IdleBarOpacity,OpacityRange=1f-OpacityFloor;
    private const int HistorySize=16,HistoryMask=HistorySize-1,MaxBars=256,InitialCapacity=16;
    private const float NoiseFloor=.012f,FullScale=.65f,Power=.68f;
    private const double AttackSeconds=.045,ReleaseSeconds=.18;
    private const double FrameSeconds=1d/60d,MinFrameSeconds=FrameSeconds*.9,MaxDeltaSeconds=.05;
    private const double ProcessingPassSeconds=1.2;
    private enum Mode{Idle,Listening,Demo,Processing}
    private static readonly System.Windows.Media.Brush InkBrush=CreateInkBrush();
    private static readonly System.Windows.Media.Brush PausedBrush=CreatePausedBrush();
    private readonly float[] history=new float[HistorySize];
    private readonly EventHandler rendering;
    private float[] heights=new float[InitialCapacity];
    private float[] opacities=new float[InitialCapacity];
    private float level,input,dim=1;
    private int historyCursor;
    private long lastAdd,lastFrame;
    private double frameTime,demoPhrase,demoSyllable,processingPhase;
    private Mode mode;
    private bool paused,active;

    public Waveform(){Width=76;Height=22;rendering=(_,_)=>Tick();Unloaded+=(_,_)=>Stop();}

    internal bool IsAnimating=>active;

    internal static int BarCountFor(double width)
    {
        if(double.IsNaN(width)||double.IsInfinity(width)||width<=0)return 0;
        // n bars occupy n*2.5+(n-1)*3 DIP, so n is the largest count that still fits.
        var estimate=(width+BarGap)/(BarWidth+BarGap);
        if(estimate>=int.MaxValue)return int.MaxValue;
        var count=(int)estimate;
        if(count>0&&count*BarWidth+(count-1)*BarGap>width)count--;
        return count;
    }

    public void BeginListening()=>Restart(Mode.Listening);
    public void BeginDemo()=>Restart(Mode.Demo);
    public void EndDemo(){if(mode==Mode.Demo)Stop();}
    public void BeginProcessing()
    {
        if(mode==Mode.Processing&&active&&!paused)return;
        Restart(Mode.Processing);
    }
    public void BeginPaused()
    {
        // A paused meter is a calm, equal baseline: every bar stays visible at its
        // minimum height in muted grey, never a frozen or empty row.
        paused=true;dim=1f;
        for(var i=0;i<heights.Length;i++){heights[i]=0f;opacities[i]=OpacityFloor;}
        SetActive(false);
        InvalidateVisual();
    }
    public void ShowIdle()=>Stop();
    public void Stop()
    {
        mode=Mode.Idle;paused=false;dim=1f;
        ResetBars();
        SetActive(false);
        InvalidateVisual();
    }
    public void Add(float sample)
    {
        if(paused||mode!=Mode.Listening)return;
        var mapped=MapAudio(sample);
        input=mapped;
        lastAdd=Stopwatch.GetTimestamp();
        history[historyCursor]=mapped;
        historyCursor=(historyCursor+1)&HistoryMask;
    }

    private static System.Windows.Media.Brush CreateInkBrush()
    {
        var brush=new LinearGradientBrush{StartPoint=new System.Windows.Point(0,0),EndPoint=new System.Windows.Point(1,0)};
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(Palette.Dark.AccentHover),0));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(Palette.Dark.Accent),.55));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(Palette.Dark.AccentPressed),1));
        brush.Freeze();
        return brush;
    }
    private static System.Windows.Media.Brush CreatePausedBrush()
    {
        var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(Palette.Dark.TextSecondary));
        brush.Freeze();
        return brush;
    }
    private static float MapAudio(float sample)
    {
        if(float.IsNaN(sample)||float.IsInfinity(sample))return 0f;
        if(sample<0f)sample=0f;
        var normalized=Math.Clamp((sample-NoiseFloor)/(FullScale-NoiseFloor),0f,1f);
        // RMS is already stable; the gentle power curve makes ordinary speech visible while
        // reserving the final headroom for genuinely loud speech.
        return MathF.Pow(normalized,Power);
    }
    // Frame-rate independent exponential approach.
    private static float SmoothToward(float current,float target,double delta,double tau)
    {
        var amount=1d-Math.Exp(-delta/tau);
        return current+(target-current)*(float)amount;
    }
    private static float SmoothStep(float edge0,float edge1,float value)
    {
        var t=Math.Clamp((value-edge0)/(edge1-edge0),0f,1f);
        return t*t*(3f-2f*t);
    }
    private static float CenterPosition(int index,int count)
    {
        if(count<=1)return 0f;
        var half=(count-1)*.5f;
        return (index-half)/half;
    }
    private static double Usable(double value)=>double.IsNaN(value)||double.IsInfinity(value)||value<=0?0:value;
    private double VisualWidth
    {
        get
        {
            var width=Usable(RenderSize.Width);
            return width>0?width:Usable(Width);
        }
    }
    private double VisualHeight
    {
        get
        {
            var height=Usable(RenderSize.Height);
            return height>0?height:Usable(Height);
        }
    }
    private int BarCount=>Math.Min(BarCountFor(VisualWidth),MaxBars);
    private void EnsureCapacity(int count)
    {
        if(count<=heights.Length)return;
        var capacity=heights.Length;
        while(capacity<count)capacity*=2;
        var previous=heights.Length;
        Array.Resize(ref heights,capacity);
        Array.Resize(ref opacities,capacity);
        for(var i=previous;i<capacity;i++)opacities[i]=OpacityFloor;
    }
    private void ResetBars()
    {
        Array.Clear(heights,0,heights.Length);
        for(var i=0;i<opacities.Length;i++)opacities[i]=OpacityFloor;
        level=0f;input=0f;
        Array.Clear(history,0,HistorySize);
        historyCursor=0;
    }
    private void Restart(Mode value)
    {
        mode=value;paused=false;dim=1f;
        ResetBars();
        demoPhrase=0;demoSyllable=0;processingPhase=0;
        frameTime=0;lastFrame=Stopwatch.GetTimestamp();lastAdd=0;
        SetActive(true);
        InvalidateVisual();
    }
    private void SetActive(bool value)
    {
        if(active==value)return;
        active=value;
        if(value)CompositionTarget.Rendering+=rendering;
        else CompositionTarget.Rendering-=rendering;
    }
    private void Tick()
    {
        var now=Stopwatch.GetTimestamp();
        var raw=lastFrame==0?FrameSeconds:(now-lastFrame)/(double)Stopwatch.Frequency;
        lastFrame=now;
        // Accumulate and keep the remainder so a 120/144 Hz compositor still advances at real time.
        frameTime+=raw;
        if(frameTime>MaxDeltaSeconds)frameTime=MaxDeltaSeconds;
        if(frameTime<MinFrameSeconds)return;
        var delta=frameTime;
        frameTime-=FrameSeconds;
        // Keep only a sub-frame remainder; a bigger backlog comes from a stall and must not replay.
        if(frameTime<0||frameTime>FrameSeconds)frameTime=0;
        switch(mode)
        {
            case Mode.Listening:TickListening(now,delta);break;
            case Mode.Demo:TickDemo(delta);break;
            case Mode.Processing:TickProcessing(delta);break;
            default:return;
        }
        InvalidateVisual();
    }
    private void TickListening(long now,double delta)
    {
        var stale=lastAdd==0||(now-lastAdd)/(double)Stopwatch.Frequency>.15;
        var target=stale?0f:input;
        level=SmoothToward(level,target,delta,target>level?AttackSeconds:ReleaseSeconds);
        var count=BarCount;
        EnsureCapacity(count);
        for(var i=0;i<count;i++)
        {
            var position=CenterPosition(i,count);
            var center=1f-position*position;
            // Centre-weighted: the middle bars swing widest, the edges stay gentle.
            var envelope=.38f+.62f*center;
            // Edge bars read older samples, so the row ripples instead of pumping in unison.
            var delay=2+(int)((1f-center)*7f);
            var texture=history[(historyCursor-1-delay)&HistoryMask];
            var desired=envelope*level*(.5f+.5f*texture);
            if(desired>1f)desired=1f;
            heights[i]=SmoothToward(heights[i],desired,delta,heights[i]<desired?AttackSeconds:ReleaseSeconds);
            opacities[i]=OpacityFloor+OpacityRange*heights[i];
        }
    }
    private void TickDemo(double delta)
    {
        demoPhrase+=delta*1.7;
        demoSyllable+=delta*39;
        var phrase=(float)(.5+.5*Math.Sin(demoPhrase));
        // Breaths appear whenever the slow phrase envelope dips, like pauses between words.
        var breath=SmoothStep(.14f,.5f,phrase);
        var count=BarCount;
        EnsureCapacity(count);
        for(var i=0;i<count;i++)
        {
            var position=CenterPosition(i,count);
            var syllable=(float)(.5+.5*Math.Sin(demoSyllable+position*.55+i*.13));
            var flutter=(float)(.5+.5*Math.Sin(demoSyllable*1.63-i*.27));
            var envelope=.6f+.4f*(1f-position*position);
            var desired=breath*envelope*(.16f+.58f*syllable)*(.78f+.22f*flutter);
            heights[i]=SmoothToward(heights[i],desired,delta,desired>heights[i]?.035:.08);
            opacities[i]=OpacityFloor+OpacityRange*heights[i];
        }
    }
    private void TickProcessing(double delta)
    {
        processingPhase+=delta/ProcessingPassSeconds;
        if(processingPhase>=1)processingPhase-=Math.Floor(processingPhase);
        var count=BarCount;
        EnsureCapacity(count);
        var phase=(float)processingPhase;
        for(var i=0;i<count;i++)
        {
            var position=count<=1?.5f:i/(count-1f);
            var distance=position-phase;
            if(distance>.5f)distance-=1f;
            else if(distance<-.5f)distance+=1f;
            // Soft gaussian light point; the circular distance keeps the wrap seamless.
            var bump=(float)Math.Exp(-(distance*distance)/(2f*.13f*.13f));
            heights[i]=SmoothToward(heights[i],.06f+.4f*bump,delta,.09);
            opacities[i]=SmoothToward(opacities[i],.3f+.7f*bump,delta,.09);
        }
    }
    protected override void OnRender(DrawingContext context)
    {
        var width=VisualWidth;
        var height=VisualHeight;
        var count=Math.Min(BarCountFor(width),MaxBars);
        if(count<=0||height<=0)return;
        EnsureCapacity(count);
        var total=count*BarWidth+(count-1)*BarGap;
        var left=Math.Max(0,(width-total)/2);
        var center=height/2;
        var span=height-MinBarHeight;
        if(span<0)span=0;
        for(var i=0;i<count;i++)
        {
            var energy=heights[i];
            if(float.IsNaN(energy)||energy<0f)energy=0f;
            else if(energy>1f)energy=1f;
            var opacity=opacities[i]*dim;
            if(float.IsNaN(opacity)||opacity<0f)opacity=0f;
            else if(opacity>1f)opacity=1f;
            if(opacity>0)
            {
                var barHeight=Math.Min(height,MinBarHeight+energy*span);
                context.PushOpacity(opacity);
                context.DrawRoundedRectangle(paused?PausedBrush:InkBrush,null,new Rect(left,center-barHeight/2,BarWidth,barHeight),1,1);
                context.Pop();
            }
            left+=BarWidth+BarGap;
        }
    }
}
