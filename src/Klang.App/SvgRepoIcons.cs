using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Xml.Linq;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;

namespace Klang.App;

internal static class SvgRepoIcons
{
    private sealed record IconAsset(double Width, double Height, double StrokeWidth, Geometry Geometry);

    private static readonly string[] IconNames =
    [
        "bar-chart", "copy", "files", "folder-open", "history", "home", "mic", "minimize",
        "more-horizontal", "pin", "refresh-cw", "search", "settings", "square", "undo", "x"
    ];

    private static readonly Dictionary<string, IconAsset> Cache = new(StringComparer.Ordinal);

    internal static IReadOnlyCollection<string> Names => IconNames;

    internal static UIElement Create(string name, double size = 16)
    {
        if (!double.IsFinite(size) || size <= 0)
            throw new ArgumentOutOfRangeException(nameof(size), "Icon size must be a positive finite number.");

        var asset = Load(name);
        var canvas = new Canvas
        {
            Width = asset.Width,
            Height = asset.Height,
            ClipToBounds = true
        };
        var path = new Path
        {
            Data = asset.Geometry,
            Fill = Brushes.Transparent,
            StrokeThickness = asset.StrokeWidth,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            SnapsToDevicePixels = true
        };
        path.SetBinding(Shape.StrokeProperty, new Binding(nameof(Control.Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
        });
        canvas.Children.Add(path);

        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.Both,
            ClipToBounds = true,
            IsHitTestVisible = false,
            Child = canvas
        };
    }

    private static IconAsset Load(string name)
    {
        if (!IconNames.Contains(name, StringComparer.Ordinal))
            throw new ArgumentOutOfRangeException(nameof(name), name, "The SVG Repo icon is not in the approved local icon set.");

        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var cached))
                return cached;

            var uri = new Uri($"pack://application:,,,/Klang.App;component/Assets/Icons/{name}.svg", UriKind.Absolute);
            using var stream = Application.GetResourceStream(uri)?.Stream
                ?? throw new FileNotFoundException($"The embedded SVG Repo icon '{name}' could not be found.", uri.ToString());
            var document = XDocument.Load(stream, LoadOptions.None);
            var root = document.Root ?? throw new InvalidDataException($"The embedded SVG Repo icon '{name}' has no root element.");
            if (root.Name.LocalName != "svg")
                throw new InvalidDataException($"The embedded icon '{name}' is not an SVG document.");

            var viewBox = ReadNumbers(root.Attribute("viewBox")?.Value, 4, "viewBox");
            if (viewBox[2] <= 0 || viewBox[3] <= 0)
                throw new InvalidDataException($"The embedded SVG Repo icon '{name}' has an invalid viewBox.");

            var geometry = new GeometryGroup { FillRule = FillRule.EvenOdd };
            foreach (var element in root.Descendants().Where(IsDrawable))
                geometry.Children.Add(ReadGeometry(element));

            if (geometry.Children.Count == 0)
                throw new InvalidDataException($"The embedded SVG Repo icon '{name}' has no supported vector shapes.");
            if (viewBox[0] != 0 || viewBox[1] != 0)
                geometry.Transform = new TranslateTransform(-viewBox[0], -viewBox[1]);
            geometry.Freeze();

            var asset = new IconAsset(
                viewBox[2],
                viewBox[3],
                ReadNumber(root.Attribute("stroke-width")?.Value, 2, "stroke-width"),
                geometry);
            if (asset.StrokeWidth <= 0)
                throw new InvalidDataException($"The embedded SVG Repo icon '{name}' has an invalid stroke width.");

            Cache.Add(name, asset);
            return asset;
        }
    }

    private static bool IsDrawable(XElement element) => element.Name.LocalName is
        "path" or "line" or "circle" or "ellipse" or "rect" or "polyline" or "polygon";

    private static Geometry ReadGeometry(XElement element) => element.Name.LocalName switch
    {
        "path" => Geometry.Parse(RequiredAttribute(element, "d")),
        "line" => new LineGeometry(
            new Point(ReadNumber(element.Attribute("x1")?.Value, 0, "x1"), ReadNumber(element.Attribute("y1")?.Value, 0, "y1")),
            new Point(ReadNumber(element.Attribute("x2")?.Value, 0, "x2"), ReadNumber(element.Attribute("y2")?.Value, 0, "y2"))),
        "circle" => new EllipseGeometry(
            new Point(ReadNumber(element.Attribute("cx")?.Value, 0, "cx"), ReadNumber(element.Attribute("cy")?.Value, 0, "cy")),
            ReadNumber(RequiredAttribute(element, "r"), 0, "r"),
            ReadNumber(RequiredAttribute(element, "r"), 0, "r")),
        "ellipse" => new EllipseGeometry(
            new Point(ReadNumber(element.Attribute("cx")?.Value, 0, "cx"), ReadNumber(element.Attribute("cy")?.Value, 0, "cy")),
            ReadNumber(RequiredAttribute(element, "rx"), 0, "rx"),
            ReadNumber(RequiredAttribute(element, "ry"), 0, "ry")),
        "rect" => new RectangleGeometry(
            new Rect(
                ReadNumber(element.Attribute("x")?.Value, 0, "x"),
                ReadNumber(element.Attribute("y")?.Value, 0, "y"),
                ReadNumber(RequiredAttribute(element, "width"), 0, "width"),
                ReadNumber(RequiredAttribute(element, "height"), 0, "height")),
            ReadNumber(element.Attribute("rx")?.Value, 0, "rx"),
            ReadNumber(element.Attribute("ry")?.Value, 0, "ry")),
        "polyline" => ReadPoints(element, false),
        "polygon" => ReadPoints(element, true),
        _ => throw new NotSupportedException($"SVG element '{element.Name.LocalName}' is not supported.")
    };

    private static PathGeometry ReadPoints(XElement element, bool closed)
    {
        var values = ReadNumbers(RequiredAttribute(element, "points"), null, "points");
        if (values.Length < 4 || values.Length % 2 != 0)
            throw new InvalidDataException($"SVG element '{element.Name.LocalName}' has invalid point data.");

        var figure = new PathFigure
        {
            StartPoint = new Point(values[0], values[1]),
            IsClosed = closed
        };
        var segment = new PolyLineSegment();
        for (var index = 2; index < values.Length; index += 2)
            segment.Points.Add(new Point(values[index], values[index + 1]));
        figure.Segments.Add(segment);

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    private static string RequiredAttribute(XElement element, string name) =>
        element.Attribute(name)?.Value
        ?? throw new InvalidDataException($"SVG element '{element.Name.LocalName}' is missing '{name}'.");

    private static double ReadNumber(string? value, double fallback, string field)
    {
        if (value is null)
            return fallback;
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
            throw new InvalidDataException($"SVG field '{field}' contains an invalid number.");
        return number;
    }

    private static double[] ReadNumbers(string? value, int? expectedCount, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidDataException($"SVG field '{field}' is empty.");

        var tokens = value.Split([',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (expectedCount is int count && tokens.Length != count)
            throw new InvalidDataException($"SVG field '{field}' must contain {count} numbers.");

        var numbers = new double[tokens.Length];
        for (var index = 0; index < tokens.Length; index++)
            numbers[index] = ReadNumber(tokens[index], 0, field);
        return numbers;
    }
}
