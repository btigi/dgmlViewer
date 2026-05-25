using System.Windows;
using System.Windows.Media;

namespace DgmlViewer.Services;

public static class NodeBadgeMetrics
{
    public const double FontSize = 10d;
    public const string FontFamilyName = "Segoe UI";

    // Border(1) + Padding(4) + TextBlock margin(4) on each side
    public const double HorizontalChrome = 18d;
    public const double VerticalChrome = 14d;

    static readonly Typeface Typeface = new(
        new FontFamily(FontFamilyName),
        FontStyles.Normal,
        FontWeights.Normal,
        FontStretches.Normal);

    public static Size MeasureBadge(string text)
    {
        var label = MeasureLabel(text);
        return new Size(Math.Max(label.Width + HorizontalChrome * 2d, 48d), Math.Max(label.Height + VerticalChrome * 2d, 28d));
    }

    public static Size MeasureLabel(string text)
    {
        var formatted = new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            Typeface,
            FontSize,
            Brushes.Black,
            96d);

        return new Size(formatted.Width, formatted.Height);
    }
}