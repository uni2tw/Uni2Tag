using System.Windows;
using System.Windows.Controls;
using Uni2Tag.Services;

namespace Uni2Tag;

/// <summary>「消除前頭字元」對話框：輸入字數時，即時預覽前 3 個檔名改完的曲目。</summary>
public sealed class TrimPrefixDialog : Window
{
    readonly IReadOnlyList<string> _names;
    readonly TextBox _box = new() { Height = 22, VerticalContentAlignment = VerticalAlignment.Center };
    readonly TextBlock _preview = new() { FontFamily = new System.Windows.Media.FontFamily("Consolas, MingLiU"), TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _warn = new() { Foreground = System.Windows.Media.Brushes.Firebrick, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
    readonly Button _ok = new() { Content = "確定", Width = 75, Height = 25, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };

    public int Count { get; private set; }

    TrimPrefixDialog(Window owner, IReadOnlyList<string> names, int initial)
    {
        _names = names;
        Title = "消除前頭字元";
        Owner = owner;
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = SystemColors.ControlBrush;

        var cancel = new Button { Content = "取消", Width = 75, Height = 25, IsCancel = true };
        _ok.Click += (_, _) => DialogResult = true;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(_ok);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "曲目 = 檔名消去前頭幾個字元（剩下開頭的空白、- 、_ 也一併去掉）。\n預設值是所有檔名共同的前綴長度。", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(new TextBlock { Text = "要消除前頭多少字元長度?", Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(_box);
        panel.Children.Add(new TextBlock { Text = "預覽（前 3 個檔案）：", Margin = new Thickness(0, 10, 0, 4) });
        panel.Children.Add(new Border { BorderThickness = new Thickness(1), BorderBrush = SystemColors.ControlDarkBrush, Background = System.Windows.Media.Brushes.White, Padding = new Thickness(6), Child = _preview });
        panel.Children.Add(_warn);
        panel.Children.Add(buttons);
        Content = panel;

        _box.TextChanged += (_, _) => Refresh();
        _box.Text = initial.ToString();
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }

    void Refresh()
    {
        bool valid = int.TryParse(_box.Text, out var n) && n >= 0;
        _ok.IsEnabled = valid;
        if (!valid)
        {
            _preview.Text = "（請輸入 0 以上的整數）";
            _warn.Text = "";
            return;
        }
        Count = n;
        _preview.Text = string.Join("\n", _names.Take(3).Select(s => $"{s}\n  → {TitleTrim.Apply(s, n)}"));
        int untouched = _names.Count(s => n > 0 && s.Length <= n);
        _warn.Text = untouched > 0 ? $"有 {untouched} 個檔名不比 {n} 字長，這些會維持完整檔名。" : "";
    }

    /// <summary>詢問要消去的字數；取消回傳 null。</summary>
    public static int? Ask(Window owner, IReadOnlyList<string> names, int initial)
    {
        var d = new TrimPrefixDialog(owner, names, initial);
        return d.ShowDialog() == true ? d.Count : null;
    }
}
