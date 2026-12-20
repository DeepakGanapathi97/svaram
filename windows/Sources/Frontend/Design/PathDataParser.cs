using System.Globalization;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Svaram.Design;

/// <summary>
/// Parses normalized Lucide SVG path strings (limited to <c>M</c>, <c>L</c>, <c>C</c>, and <c>Z</c> commands
/// emitted by <c>sync-tokens.mjs</c> into <c>SvaramIcons.xaml</c>) into WinUI <see cref="PathGeometry"/> instances.
/// </summary>
public static class PathDataParser
{
    /// <summary>Parses a 24x24 Lucide SVG path data string into a WinUI <see cref="PathGeometry"/>.</summary>
    public static PathGeometry Parse(string pathData) =>
        ParseScaled(pathData, targetSize: 24.0, extractPointDots: false, out _);

    /// <summary>
    /// Parses a 24x24 Lucide SVG path string directly scaled into <paramref name="targetSize"/> DIPs and
    /// extracts subpixel point-dot segments (such as the question-mark dot) into <paramref name="dotCenters"/>
    /// so they rasterize as exact circular dots in Direct2D.
    /// </summary>
    public static PathGeometry ParseScaled(string pathData, double targetSize, out IReadOnlyList<Point> dotCenters) =>
        ParseScaled(pathData, targetSize, extractPointDots: true, out dotCenters);

    private static PathGeometry ParseScaled(
        string pathData,
        double targetSize,
        bool extractPointDots,
        out IReadOnlyList<Point> dotCenters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pathData);

        double scale = targetSize > 0 ? targetSize / 24.0 : 1.0;
        PathGeometry raw = new();
        PathFigure? currentFigure = null;
        string[] tokens = pathData.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        int index = 0;
        char activeCommand = '\0';
        while (index < tokens.Length)
        {
            string token = tokens[index];
            if (token.Length == 1 && IsCommand(token[0]))
            {
                activeCommand = token[0];
                index++;

                if (activeCommand == 'Z' && currentFigure is not null)
                {
                    currentFigure.IsClosed = true;
                    currentFigure = null;
                }

                continue;
            }

            switch (activeCommand)
            {
                case 'M':
                    Point start = ReadPoint(tokens, ref index);
                    currentFigure = new PathFigure
                    {
                        StartPoint = start,
                        IsFilled = false,
                    };
                    raw.Figures.Add(currentFigure);
                    activeCommand = 'L';
                    break;

                case 'L':
                    Point lineEnd = ReadPoint(tokens, ref index);
                    EnsureFigure(raw, ref currentFigure, lineEnd);
                    currentFigure!.Segments.Add(new LineSegment { Point = lineEnd });
                    break;

                case 'C':
                    Point c1 = ReadPoint(tokens, ref index);
                    Point c2 = ReadPoint(tokens, ref index);
                    Point end = ReadPoint(tokens, ref index);
                    EnsureFigure(raw, ref currentFigure, end);
                    currentFigure!.Segments.Add(new BezierSegment
                    {
                        Point1 = c1,
                        Point2 = c2,
                        Point3 = end,
                    });
                    break;

                default:
                    index++;
                    break;
            }
        }

        List<Point> dots = [];
        PathGeometry scaled = new();
        foreach (PathFigure figure in raw.Figures)
        {
            if (extractPointDots &&
                !figure.IsClosed &&
                figure.Segments.Count == 1 &&
                figure.Segments[0] is LineSegment dotSeg)
            {
                double dx = dotSeg.Point.X - figure.StartPoint.X;
                double dy = dotSeg.Point.Y - figure.StartPoint.Y;
                if ((dx * dx) + (dy * dy) < 0.01)
                {
                    dots.Add(ScalePoint(figure.StartPoint, scale));
                    continue;
                }
            }

            PathFigure copy = new()
            {
                StartPoint = ScalePoint(figure.StartPoint, scale),
                IsClosed = figure.IsClosed,
                IsFilled = false,
            };

            foreach (PathSegment seg in figure.Segments)
            {
                switch (seg)
                {
                    case LineSegment line:
                        copy.Segments.Add(new LineSegment
                        {
                            Point = ScalePoint(line.Point, scale),
                        });
                        break;

                    case BezierSegment bezier:
                        copy.Segments.Add(new BezierSegment
                        {
                            Point1 = ScalePoint(bezier.Point1, scale),
                            Point2 = ScalePoint(bezier.Point2, scale),
                            Point3 = ScalePoint(bezier.Point3, scale),
                        });
                        break;
                }
            }

            scaled.Figures.Add(copy);
        }

        dotCenters = dots;
        return scaled;
    }

    private static Point ScalePoint(Point p, double scale) => new(p.X * scale, p.Y * scale);

    private static bool IsCommand(char c) => c is 'M' or 'L' or 'C' or 'Z';

    private static void EnsureFigure(PathGeometry geometry, ref PathFigure? figure, Point fallbackStart)
    {
        if (figure is null)
        {
            figure = new PathFigure
            {
                StartPoint = fallbackStart,
                IsFilled = false,
            };
            geometry.Figures.Add(figure);
        }
    }

    private static Point ReadPoint(string[] tokens, ref int index)
    {
        double x = ParseNumber(tokens[index++]);
        double y = ParseNumber(tokens[index++]);
        return new Point(x, y);
    }

    private static double ParseNumber(string token) =>
        double.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);
}
