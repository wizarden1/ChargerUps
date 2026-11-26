using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace ChargerUps.Gui;

/// <summary>Text in the system UI font, sized for an element's DPI.</summary>
internal sealed class CurveText(Visual visual)
{
    private const double SmallScale = 0.9;

    private readonly Typeface _face = new(
        SystemFonts.MessageFontFamily,
        SystemFonts.MessageFontStyle,
        SystemFonts.MessageFontWeight,
        FontStretches.Normal
    );
    private readonly double _size = SystemFonts.MessageFontSize;
    private readonly double _dip = VisualTreeHelper.GetDpi(visual).PixelsPerDip;

    public double LineHeight => _size * SystemFonts.MessageFontFamily.LineSpacing;

    public double Width(string s) => Make(s, Brushes.Black, false).Width;

    /// <summary>Returns the height taken, which grows when maxWidth wraps the text.</summary>
    public double Draw(
        DrawingContext dc,
        string s,
        Point at,
        Brush brush,
        bool small = false,
        bool alignRight = false,
        double maxWidth = 0
    )
    {
        var t = Make(s, brush, small);
        if (maxWidth > 0)
        {
            t.MaxTextWidth = maxWidth;
        }
        dc.DrawText(t, alignRight ? new Point(at.X - t.Width, at.Y) : at);
        return t.Height;
    }

    /// <summary>One line centred between x0 and x1, cut with an ellipsis when it does not fit.</summary>
    public void Centered(DrawingContext dc, string s, double x0, double x1, double y, Brush brush, bool small = false)
    {
        var t = Make(s, brush, small);
        t.MaxTextWidth = Math.Max(1, x1 - x0);
        t.TextAlignment = TextAlignment.Center;
        t.Trimming = TextTrimming.CharacterEllipsis;
        t.MaxLineCount = 1;
        dc.DrawText(t, new Point(x0, y));
    }

    private FormattedText Make(string s, Brush brush, bool small) =>
        new(
            s,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            _face,
            small ? _size * SmallScale : _size,
            brush,
            _dip
        );
}
