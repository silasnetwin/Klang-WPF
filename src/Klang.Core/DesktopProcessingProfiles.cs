namespace Klang.Core;

public enum DesktopProcessingProfile { Eco, Balanced, Maximum }
public static class DesktopProcessingProfiles
{
    public static void Apply(AppSettings settings,DesktopProcessingProfile profile)
    {
        // Explicit resource selection only; never change the speech model or quality routing.
        settings.QuietMode=profile==DesktopProcessingProfile.Eco;
        settings.ParakeetThreads=profile==DesktopProcessingProfile.Maximum?Math.Min(8,Environment.ProcessorCount):Math.Min(4,Environment.ProcessorCount);
        settings.ProcessingDevice=profile==DesktopProcessingProfile.Maximum?ProcessingDevice.Gpu:ProcessingDevice.Cpu;
        settings.Validate();
    }
    public static DesktopProcessingProfile? Current(AppSettings settings)
    {
        if(settings.QuietMode)return DesktopProcessingProfile.Eco;
        if(settings.ParakeetThreads==Math.Min(4,Environment.ProcessorCount)&&settings.ProcessingDevice!=ProcessingDevice.Gpu)return DesktopProcessingProfile.Balanced;
        if(settings.ParakeetThreads==Math.Min(8,Environment.ProcessorCount)&&settings.ProcessingDevice==ProcessingDevice.Gpu)return DesktopProcessingProfile.Maximum;
        return null;
    }
}
