using System.Collections.ObjectModel;
using System.Windows;
using Uni2Tag.Services;

namespace Uni2Tag;

/// <summary>檔名格式設定（舊版 FrmFormSetupFilenameFormat：Title / Format 兩欄的清單編輯器）。</summary>
public partial class FormatSetupWindow : Window
{
    readonly ObservableCollection<FormatEntry> _items;

    public FormatSetupWindow()
    {
        InitializeComponent();
        _items = new ObservableCollection<FormatEntry>(FilenameFormats.Load());
        Grid.ItemsSource = _items;
    }

    void Ok_Click(object sender, RoutedEventArgs e) => Close();

    // 與舊版相同：關閉視窗時存檔
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        Grid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true);
        FilenameFormats.Save(_items);
        base.OnClosing(e);
    }
}
