using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Uni2Tag.Controls;

/// <summary>仿 TRzToolbarButton：左圖右字的平面按鈕，停用時換灰階圖。</summary>
public class GlyphButton : Button
{
    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(ImageSource), typeof(GlyphButton));
    public static readonly DependencyProperty GlyphDisabledProperty =
        DependencyProperty.Register(nameof(GlyphDisabled), typeof(ImageSource), typeof(GlyphButton));

    public ImageSource? Glyph
    {
        get => (ImageSource?)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public ImageSource? GlyphDisabled
    {
        get => (ImageSource?)GetValue(GlyphDisabledProperty);
        set => SetValue(GlyphDisabledProperty, value);
    }

}
