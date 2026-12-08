using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace Uni2Tag.Controls;

/// <summary>判斷 TreeViewItem 是否為同層最後一個（決定垂直虛線是否截斷）。</summary>
public class IsLastItemConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is TreeViewItem item &&
            ItemsControl.ItemsControlFromItemContainer(item) is { } parent)
        {
            return parent.ItemContainerGenerator.IndexFromContainer(item) == parent.Items.Count - 1;
        }
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
