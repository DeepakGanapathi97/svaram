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
    public static PathGeometry Parse(string pathData)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pathData);

        PathGeometry geometry = new();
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
                    geometry.Figures.Add(currentFigure);
                    activeCommand = 'L';
                    break;

                case 'L':
                    Point lineEnd = ReadPoint(tokens, ref index);
                    EnsureFigure(geometry, ref currentFigure, lineEnd);
                    currentFigure!.Segments.Add(new LineSegment { Point = lineEnd });
                    break;

                case 'C':
                    Point c1 = ReadPoint(tokens, ref index);
                    Point c2 = ReadPoint(tokens, ref index);
                    Point end = ReadPoint(tokens, ref index);
                    EnsureFigure(geometry, ref currentFigure, end);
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

        return geometry;
    }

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
