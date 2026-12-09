using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace Uni2Tag;

/// <summary>在背景執行長時間工作（解壓、輸出），顯示進度並可取消的小視窗。</summary>
public sealed class ProgressWindow : Window
{
    readonly TextBlock _text = new() { Margin = new Thickness(0, 0, 0, 8), TextTrimming = TextTrimming.CharacterEllipsis };
    readonly ProgressBar _bar = new() { Height = 16, IsIndeterminate = true };
    readonly Button _cancel = new() { Content = "取消", Width = 75, Height = 25, Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
    readonly CancellationTokenSource _cts = new();
    bool _finished;

    ProgressWindow(Window owner, string title, string label)
    {
        Title = title;
        Owner = owner;
        Width = 380;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = SystemColors.ControlBrush;

        _text.Text = label;
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(_text);
        panel.Children.Add(_bar);
        panel.Children.Add(_cancel);
        Content = panel;

        _cancel.Click += (_, _) => { _cancel.IsEnabled = false; _cancel.Content = "取消中…"; _cts.Cancel(); };
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_finished) { e.Cancel = true; _cts.Cancel(); }   // 工作還在跑：先要求取消，由工作結束時關閉視窗
        base.OnClosing(e);
    }

    void Finish()
    {
        _finished = true;
        Close();
    }

    /// <summary>執行 work 並顯示進度視窗；完成後回傳例外（沒有則 null）。使用者取消時回傳 <see cref="OperationCanceledException"/>。</summary>
    public static Exception? Run(Window owner, string title, string label, Action<IProgress<(int Done, int Total)>, CancellationToken> work)
    {
        var w = new ProgressWindow(owner, title, label);
        Exception? error = null;
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            if (p.Total <= 0) return;
            w._bar.IsIndeterminate = false;
            w._bar.Maximum = p.Total;
            w._bar.Value = p.Done;
            w._text.Text = $"{label}  {p.Done} / {p.Total}";
        });
        w.Loaded += async (_, _) =>
        {
            try { await Task.Run(() => work(progress, w._cts.Token)); }
            catch (Exception ex) { error = ex; }
            w.Finish();
        };
        w.ShowDialog();
        return error;
    }
}

/// <summary>輸入輸出資料夾路徑的小對話框。</summary>
public sealed class FolderPathDialog : Window
{
    readonly TextBox _box = new() { Height = 22, VerticalContentAlignment = VerticalAlignment.Center };

    FolderPathDialog(Window owner, string prompt, string defaultPath)
    {
        Title = "輸出到資料夾";
        Owner = owner;
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = SystemColors.ControlBrush;

        _box.Text = defaultPath;
        var ok = new Button { Content = "確定", Width = 75, Height = 25, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "取消", Width = 75, Height = 25, IsCancel = true };
        ok.Click += (_, _) => DialogResult = true;

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(_box);
        panel.Children.Add(buttons);
        Content = panel;
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }

    /// <summary>詢問輸出資料夾；取消回傳 null。</summary>
    public static string? Ask(Window owner, string prompt, string defaultPath)
    {
        var d = new FolderPathDialog(owner, prompt, defaultPath);
        return d.ShowDialog() == true && d._box.Text.Trim().Length > 0 ? d._box.Text.Trim() : null;
    }
}
