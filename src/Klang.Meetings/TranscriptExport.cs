using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Klang.Meetings;

/// <summary>Plain-text transcript PDF used by the file transcription exports.</summary>
public static class TranscriptExport
{
    public static void Pdf(string title, string text, string path)
    {
        using var document = new PdfDocument();
        document.Info.Title = title;
        document.Info.Author = "Klang · SilasNet";
        var body = new XFont("Segoe UI", 10);
        var heading = new XFont("Segoe UI", 16);
        XGraphics? graphics = null;
        double y = 0;
        var pageNumber = 0;
        void Page()
        {
            graphics?.Dispose();
            var page = document.AddPage();
            page.Size = PdfSharp.PageSize.A4;
            graphics = XGraphics.FromPdfPage(page);
            y = 55;
            pageNumber++;
            graphics.DrawString("Klang  ·  " + pageNumber, body, XBrushes.Gray, new XPoint(48, 810));
        }
        Page();
        graphics!.DrawString(title, heading, XBrushes.Black, new XPoint(48, 40));
        foreach (var paragraph in (text ?? "").Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (graphics!.MeasureString(candidate, body).Width > 495 && line.Length > 0)
                {
                    if (y > 770) Page();
                    graphics!.DrawString(line, body, XBrushes.Black, new XPoint(48, y));
                    y += 15;
                    line = word;
                }
                else line = candidate;
            }
            if (y > 770) Page();
            graphics!.DrawString(line, body, XBrushes.Black, new XPoint(48, y));
            y += 15;
        }
        graphics?.Dispose();
        document.Save(path);
    }
}
