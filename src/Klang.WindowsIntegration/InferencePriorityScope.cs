using System.Diagnostics;

namespace Klang.WindowsIntegration;

/// <summary>Yields this application's CPU scheduling priority during explicit Quiet Mode inference.</summary>
public sealed class InferencePriorityScope : IDisposable
{
    private readonly Process? process;
    private readonly ProcessPriorityClass original;
    public InferencePriorityScope(bool enabled)
    {
        if(!enabled)return;
        Process? candidate=null;
        try
        {
            candidate=Process.GetCurrentProcess();
            original=candidate.PriorityClass;
            if(original==ProcessPriorityClass.Normal){candidate.PriorityClass=ProcessPriorityClass.BelowNormal;process=candidate;}
            else candidate.Dispose();
        }
        catch(System.ComponentModel.Win32Exception){candidate?.Dispose();}
        catch(InvalidOperationException){candidate?.Dispose();}
    }
    public void Dispose()
    {
        if(process is null)return;
        try{process.PriorityClass=original;}
        catch(System.ComponentModel.Win32Exception){ }
        catch(InvalidOperationException){ }
        finally{process.Dispose();}
    }
}
