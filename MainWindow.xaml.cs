using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Uni2Tag.Services;

namespace Uni2Tag;

public partial class MainWindow : Window
{
    readonly ObservableCollection<FileItem> _files = new();
    readonly Stack<List<(FileItem Item, string OldPath)>> _undo = new();
    string? _currentDir;
    bool _syncing;

    /// <summary>版號取自組件，顯示前三段（Uni2Tag.csproj 的 Version）。</summary>
    public static string AppVersion { get; } =
        System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?";

    public MainWindow()
    {
        // 目錄樹連接線寬度 = 1 個實體像素，高 DPI 縮放下才會是 1 點 1 空的點線（而不是被放大成實線）
        Application.Current.Resources["TreeLineThickness"] = 1.0 / System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        InitializeComponent();
        Title = $"Uni2Tag {AppVersion}";
        LVFiles.ItemsSource = _files;
        LVNewFiles.ItemsSource = _files;
        // 輸入框自帶的剪下/複製/貼上選單會蓋掉清單的右鍵選單，改為手動開啟清單的選單
        LVNewFiles.PreviewMouseRightButtonUp += (_, a) =>
        {
            var cm = LVNewFiles.ContextMenu;
            cm.PlacementTarget = LVNewFiles;
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            cm.IsOpen = true;
            a.Handled = true;
        };
        LoadDrives();
        Loaded += (_, _) => Startup();
    }

    /// <summary>有任何異動（預覽被改過，或有可回復的改名）時，「回復」才可按。</summary>
    void UpdateUndoState() => BtnUndo.IsEnabled = _undo.Count > 0 || _files.Any(f => f.IsChanged);

    /// <summary>離開「更改檔名」的編輯模式（輸入框失去焦點，回到一般檢視）。</summary>
    void ExitEdit()
    {
        System.Windows.Input.Keyboard.ClearFocus();
        LVFiles.Focus();
    }

    // 原版沒有狀態列：錯誤訊息用對話框，一般結果不打擾
    void Say(string msg) => MessageBox.Show(this, msg, "Uni2Tag");

    // ───── 目錄樹 ─────
    void LoadDrives()
    {
        foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady))
        {
            var n = MakeNode(DriveLabel(d), d.Name, ShellIcons.Drive(d.Name));
            n.Uid = "root";
            DirTree.Items.Add(n);
        }
    }

    /// <summary>磁碟機顯示成「磁碟名稱 (C:)」，與檔案總管一致。</summary>
    static string DriveLabel(DriveInfo d)
    {
        string letter = d.Name.TrimEnd('\\');
        string label;
        try { label = d.VolumeLabel; } catch { label = ""; }
        if (string.IsNullOrEmpty(label)) label = d.DriveType == DriveType.Network ? "網路磁碟機" : d.DriveType == DriveType.CDRom ? "光碟機" : "本機磁碟";
        return $"{label} ({letter})";
    }

    TreeViewItem MakeNode(string header, string path, ImageSource? icon = null)
    {
        var img = new Image { Source = icon ?? ShellIcons.Folder, Width = 16, Height = 16, Margin = new Thickness(0, 0, 3, 0) };
        var text = new TextBlock { Text = header, VerticalAlignment = VerticalAlignment.Center };
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(img);
        panel.Children.Add(text);

        var n = new TreeViewItem { Header = panel, Tag = path };
        // 有子資料夾（或壓縮檔）才放佔位（顯示 +），展開時才載入；壓縮檔解開的暫存區不再列出壓縮檔
        if (HasVisibleSubdir(path) || (SessionFor(path) == null && HasArchive(path))) n.Items.Add(null);
        n.Expanded += Node_Expanded;
        n.Collapsed += Node_Collapsed;
        return n;
    }

    /// <summary>是否有可顯示的子資料夾（略過隱藏 / 系統資料夾，與展開時的規則一致）；讀不到的資料夾視為沒有。</summary>
    static bool HasVisibleSubdir(string path)
    {
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path))
                if ((new DirectoryInfo(dir).Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0) return true;
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
        return false;
    }

    /// <summary>資料夾裡是否有壓縮檔（zip / 7z / rar，略過隱藏 / 系統檔）；讀不到的資料夾視為沒有。</summary>
    static bool HasArchive(string path)
    {
        try
        {
            return Directory.EnumerateFiles(path).Any(f => ArchiveService.IsArchive(f) &&
                (new FileInfo(f).Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0);
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
        return false;
    }

    void Node_Expanded(object sender, RoutedEventArgs e)
    {
        var n = (TreeViewItem)sender;
        if (e.OriginalSource != n) return; // 子節點展開的事件冒泡上來，忽略
        if (IsArchiveNode(n))
        {
            // 壓縮檔節點：展開時才解壓；失敗或取消就收合回去
            if (n.Items.Count == 1 && n.Items[0] == null && !EnsureExtracted(n))
                Dispatcher.BeginInvoke(new Action(() => n.IsExpanded = false));
            return;
        }
        if (!IsDrive(n)) SetIcon(n, ShellIcons.FolderOpen);
        if (n.Items.Count != 1 || n.Items[0] != null) return;
        n.Items.Clear();
        var path = (string)n.Tag;
        AddChildFolders(n, path);
        if (SessionFor(path) == null) AddChildArchives(n, path);
    }

    void AddChildFolders(TreeViewItem n, string path)
    {
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            {
                var attr = new DirectoryInfo(dir).Attributes;
                if ((attr & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                n.Items.Add(MakeNode(Path.GetFileName(dir), dir));
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    void AddChildArchives(TreeViewItem n, string path)
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(path).Where(ArchiveService.IsArchive).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            {
                if ((new FileInfo(f).Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                n.Items.Add(MakeArchiveNode(f));
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    static void Node_Collapsed(object sender, RoutedEventArgs e)
    {
        var n = (TreeViewItem)sender;
        if (e.OriginalSource == n && !IsDrive(n) && !IsArchiveNode(n)) SetIcon(n, ShellIcons.Folder);
    }

    static bool IsDrive(TreeViewItem n) => n.Uid == "root";

    static void SetIcon(TreeViewItem n, ImageSource? src)
    {
        if (n.Header is StackPanel { Children.Count: > 0 } sp && sp.Children[0] is Image img && src != null) img.Source = src;
    }

    /// <summary>在樹中逐層展開並選取指定路徑。</summary>
    void SelectPath(string path)
    {
        string full;
        try { full = Path.GetFullPath(path); } catch (ArgumentException) { return; }
        var root = Path.GetPathRoot(full);
        if (string.IsNullOrEmpty(root)) return;

        ItemsControl cur = DirTree;
        var prefix = root;
        var parts = new List<string> { root };
        parts.AddRange(full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries));

        TreeViewItem? found = null;
        for (int i = 0; i < parts.Count; i++)
        {
            if (i > 0) prefix = Path.Combine(prefix, parts[i]);
            found = cur.Items.OfType<TreeViewItem>().FirstOrDefault(t =>
                string.Equals(((string)t.Tag).TrimEnd('\\'), prefix.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
            if (found == null) return;
            if (i < parts.Count - 1) found.IsExpanded = true;
            cur = found;
        }
        if (found == null) return;
        found.IsSelected = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            found.BringIntoView();
            // BringIntoView 會順便橫向捲動，讓樹的左側被切掉；選取後把橫向位置拉回最左
            if (FindScrollViewer(DirTree) is { } sv) sv.ScrollToHorizontalOffset(0);
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    void DirTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not TreeViewItem n) return;
        if (IsArchiveNode(n)) OpenArchiveNode(n);
        else LoadDirectory((string)n.Tag);
    }

    // ───── 檔案清單 ─────
    string[]? CurrentExtensions()
    {
        if (RbAll.IsChecked == true) return null;
        if (RbMpc.IsChecked == true) return new[] { ".mpc", ".mp+" };
        if (RbOgg.IsChecked == true) return new[] { ".ogg", ".oga", ".opus" };
        if (RbApe.IsChecked == true) return new[] { ".ape" };
        if (RbM4a.IsChecked == true) return new[] { ".m4a", ".m4b" };
        return new[] { ".mp3" };
    }

    void LoadDirectory(string dir)
    {
        _currentDir = dir;
        DirName.Text = DisplayPath(dir);
        _files.Clear();
        _undo.Clear(); // 換目錄/重新載入後，舊目錄的改名紀錄不再適用
        var exts = CurrentExtensions();
        try
        {
            foreach (var f in Directory.EnumerateFiles(dir).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            {
                if (exts != null && !exts.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)) continue;
                var item = new FileItem(f);
                item.PropertyChanged += (_, a) => { if (a.PropertyName == nameof(FileItem.IsChanged)) UpdateUndoState(); };
                _files.Add(item);
            }
            if (_initDone && CoBoxType.SelectedIndex < 0 && _formats.Count > 0) CoBoxType.SelectedIndex = 0; // 觸發套用
            else if (_initDone && CoBoxType.SelectedIndex >= 0) ApplyFormat();        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            Say(ex.Message);
        }
        UpdateArchiveBar();
        UpdateUndoState();
    }

    void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && _currentDir != null) LoadDirectory(_currentDir);
    }

    void Refresh_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        if (_currentDir != null) LoadDirectory(_currentDir);
    }

    void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        var p = paths[0];
        if (File.Exists(p) && ArchiveService.IsArchive(p)) OpenArchiveFile(p);
        else SelectPath(Directory.Exists(p) ? p : Path.GetDirectoryName(p)!);
    }

    // 欄寬隨清單寬度自動撐滿（原版 Column.AutoSize）
    void LV_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var col = sender == LVFiles ? ColOld : ColNew;
        col.Width = Math.Max(200, ((ListView)sender).ActualWidth - 6);
    }

    // 點進「更改檔名」的輸入框時，同步選取該列
    void Row_GotKeyboardFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
    {
        if (sender is ListViewItem item && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.None
            && ItemsControl.ItemsControlFromItemContainer(item) is ListView lv && lv.SelectedItems.Count != 1)
            lv.SelectedItem = item.DataContext; // 只編輯單筆：選取改為這一列
    }

    // 長檔名超出欄寬時，沒在編輯的輸入框一律從頭顯示（否則文字被改過後會停在尾端、看起來像靠右）
    void NewNameBox_ToHome(object sender, RoutedEventArgs e)
    {
        var tb = (TextBox)sender;
        if (tb.IsKeyboardFocused) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            tb.CaretIndex = 0;
            tb.ScrollToHome();
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    // 禁止輸入框內的文字拖曳（不需要拖放，避免把文字拖到別列）
    void NewNameBox_Loaded(object sender, RoutedEventArgs e)
    {
        NewNameBox_ToHome(sender, e);
        ((TextBox)sender).PreviewMouseMove += (_, a) =>
        {
            if (a.LeftButton == System.Windows.Input.MouseButtonState.Pressed) a.Handled = true; // 不啟動文字拖曳
        };
    }

    void NewNameBox_GotFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e) =>
        ((TextBox)sender).SelectAll();

    // Enter：確定並跳到下一列；Esc：還原成原檔名
    void NewNameBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var tb = (TextBox)sender;
        if (e.Key == System.Windows.Input.Key.Escape && tb.DataContext is FileItem fi)
        {
            fi.NewName = fi.Name;
            tb.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == System.Windows.Input.Key.Enter)
        {
            tb.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Down));
            e.Handled = true;
        }
    }

    // 點右邊任一筆：只選取該筆並進入編輯模式，輸入框內容全選
    void LVNew_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject src) return;

        var item = FindAncestor<ListViewItem>(src);
        if (item == null) return;

        // 已在編輯中、再點輸入框內：交給輸入框自己處理（移動游標）
        var inBox = FindAncestor<TextBox>(src);
        if (inBox is { IsKeyboardFocused: true }) return;

        var lv = (ListView)sender;
        lv.SelectedItem = item.DataContext;
        e.Handled = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var tb = FindDescendant<TextBox>(item);
            if (tb == null) return;
            tb.Focus();
            tb.SelectAll();
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    static T? FindAncestor<T>(DependencyObject d) where T : DependencyObject
    {
        for (var c = d; c != null; c = c is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(c) : LogicalTreeHelper.GetParent(c))
            if (c is T t) return t;
        return null;
    }

    static T? FindDescendant<T>(DependencyObject d) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            if (c is T t) return t;
            if (FindDescendant<T>(c) is { } r) return r;
        }
        return null;
    }

    // 兩個清單選取與捲動同步
    void LV_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            // 單選模式下 SelectedItems 唯讀，不能 Add/Clear，要用 SelectedItem
            var src = (ListView)sender;
            var dst = src == LVFiles ? LVNewFiles : LVFiles;
            dst.SelectedItem = src.SelectedItem;
        }
        finally { _syncing = false; }
    }

    void LV_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_syncing || e.VerticalChange == 0) return;
        var other = sender == LVFiles ? LVNewFiles : LVFiles;
        var sv = FindScrollViewer(other);
        if (sv == null) return;
        _syncing = true;
        sv.ScrollToVerticalOffset(e.VerticalOffset);
        _syncing = false;
    }

    static ScrollViewer? FindScrollViewer(DependencyObject d)
    {
        if (d is ScrollViewer sv) return sv;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            if (FindScrollViewer(VisualTreeHelper.GetChild(d, i)) is { } r) return r;
        return null;
    }

    /// <summary>批次功能一律作用在清單中的全部檔案（同舊版：不看選取）。</summary>
    IEnumerable<FileItem> Targets() => _files.ToList();

    // ───── 改名 / 回復 ─────
    void Execute_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        var changed = _files.Where(f => f.IsChanged).ToList();
        if (changed.Count == 0) return;

        var batch = new List<(FileItem, string)>();
        var errors = new List<string>();
        foreach (var f in changed)
        {
            try
            {
                var old = f.Commit();
                if (old != null) batch.Add((f, old));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                errors.Add($"{f.Name}: {ex.Message}");
            }
        }
        if (batch.Count > 0) _undo.Push(batch);
        UpdateUndoState();
        if (errors.Count > 0) Say(string.Join("\n", errors));
    }

    void Undo_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        // 有尚未執行的更改時，先還原這些預覽；沒有時才回復上一次實際改名
        var pending = _files.Where(f => f.IsChanged).ToList();
        if (pending.Count > 0)
        {
            foreach (var f in pending) f.NewName = f.Name;
            UpdateUndoState();
            return;
        }
        if (_undo.Count == 0) return;
        foreach (var (item, oldPath) in _undo.Pop().AsEnumerable().Reverse())
        {
            try
            {
                File.Move(item.FullPath, oldPath);
                item.Rebind(oldPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Say($"回復失敗: {ex.Message}");
            }
        }
        UpdateUndoState();
    }

    // ───── 檔名批次功能（只改「更改檔名」預覽欄，按「改檔名」才實際執行）─────
    void Transform(Func<FileItem, string> f)
    {
        ExitEdit();
        foreach (var it in Targets()) it.NewName = f(it);
    }

    static string Sanitize(string s) =>
        string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();

    // ───── 啟動 / 離開：還原與儲存上次狀態 ─────
    readonly AppSettings _settings = AppSettings.Load();
    List<FormatEntry> _formats = new();
    bool _initDone, _suppressFormat;
    int _lastFormatIndex = -1;

    RadioButton[] FilterRadios => new[] { RbAll, RbMp3, RbMpc, RbOgg, RbApe, RbM4a };

    void UpdateEncChecks()
    {
        EncAuto.IsChecked = LegacyTextDecoder.Mode == LegacyEncodingMode.Auto;
        EncGbk.IsChecked = LegacyTextDecoder.Mode == LegacyEncodingMode.Gbk;
        EncBig5.IsChecked = LegacyTextDecoder.Mode == LegacyEncodingMode.Big5;
    }

    // 舊標籤編碼：自動偵測 / GBK / Big5，切換後以新解碼重算預覽
    void LegacyEncoding_Click(object sender, RoutedEventArgs e)
    {
        var mode = Enum.Parse<LegacyEncodingMode>((string)((MenuItem)sender).Tag);
        _settings.LegacyEncoding = LegacyTextDecoder.Mode = mode;
        UpdateEncChecks();
        ApplyFormat();
    }

    void Startup()
    {
        ArchiveService.CleanStaleTemp();
        LegacyTextDecoder.Mode = _settings.LegacyEncoding;
        Uni2Tag.Services.Tags.Id3v1Writer.Mode = _settings.Id3v1WriteEncoding;
        TagLinkPrefs.Flags = _settings.TagLinks ??= new();
        UpdateEncChecks();

        // 過濾選項
        var radios = FilterRadios;
        radios[Math.Clamp(_settings.FilterIndex, 0, radios.Length - 1)].IsChecked = true;

        // 檔名格式下拉（先不套用）
        _formats = FilenameFormats.Load();
        BuildFormatCombo();
        _suppressFormat = true;
        var last = _formats.FindIndex(f => f.Title == _settings.FormatName);
        CoBoxType.SelectedIndex = last;
        _lastFormatIndex = last;
        _suppressFormat = false;

        // 起始目錄：命令列參數 > 上次目錄 > 程式所在目錄 > C:\
        var arg = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault();
        string? argArchive = arg != null && File.Exists(arg) && ArchiveService.IsArchive(arg) ? Path.GetFullPath(arg) : null;
        string? argDir = arg == null ? null : (Directory.Exists(arg) ? arg : Path.GetDirectoryName(arg));
        foreach (var dir in new[] { argDir, _settings.LastPath, AppContext.BaseDirectory, @"C:\" })
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
            SelectPath(dir);
            if (_currentDir != null) break;
        }
        _initDone = true;
        ApplyFormat();   // 還原上次的檔名格式後，一併套用到目前清單（下拉顯示什麼，更改檔名就是什麼）
        if (argArchive != null) OpenArchiveFile(argArchive);   // 命令列帶壓縮檔：直接開啟
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        var lastDir = RealCurrentDir();   // 先取：關閉壓縮檔暫存後就查不到了
        if (!ConfirmArchivesOnClose()) { e.Cancel = true; return; }
        _settings.LastPath = lastDir ?? "";
        _settings.FilterIndex = Math.Max(0, Array.FindIndex(FilterRadios, r => r.IsChecked == true));
        _settings.FormatName = CurrentFormat?.Title ?? "";
        _settings.Id3v1WriteEncoding = Uni2Tag.Services.Tags.Id3v1Writer.Mode;
        _settings.Save();
        base.OnClosing(e);
    }

    // ───── 檔名格式（範本驅動）─────
    FormatEntry? CurrentFormat =>
        CoBoxType.SelectedIndex >= 0 && CoBoxType.SelectedIndex < _formats.Count ? _formats[CoBoxType.SelectedIndex] : null;

    /// <summary>格式名稱 + 分隔線 + 「設定」（同舊版下拉）。</summary>
    void BuildFormatCombo()
    {
        CoBoxType.Items.Clear();
        foreach (var f in _formats) CoBoxType.Items.Add(f.Title);
        CoBoxType.Items.Add("--------------------------------------------------");
        CoBoxType.Items.Add("設定");
    }

    /// <summary>以目前格式重算「更改檔名」（全部檔案；流水號 %I 從 1 起算）。</summary>
    void ApplyFormat(IEnumerable<FileItem>? only = null)
    {
        var fmt = CurrentFormat;
        if (fmt == null) return;
        var set = only?.ToHashSet();
        for (int i = 0; i < _files.Count; i++)
            if (set == null || set.Contains(_files[i]))
                _files[i].NewName = FilenameFormats.Apply(fmt.Format, _files[i], i + 1);
    }

    void CoBoxType_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressFormat) return;
        int idx = CoBoxType.SelectedIndex;
        if (idx < 0) return;

        if (idx == _formats.Count + 1)          // 設定
        {
            new FormatSetupWindow { Owner = this }.ShowDialog();
            _formats = FilenameFormats.Load();
            _suppressFormat = true;
            BuildFormatCombo();
            CoBoxType.SelectedIndex = _lastFormatIndex = _formats.Count - 1;
            _suppressFormat = false;
            ApplyFormat();
        }
        else if (idx == _formats.Count)         // 分隔線：退回原本的選項
        {
            _suppressFormat = true;
            CoBoxType.SelectedIndex = _lastFormatIndex;
            _suppressFormat = false;
        }
        else
        {
            _lastFormatIndex = idx;
            ApplyFormat();
        }
    }

    void NameByTag_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        if (CurrentFormat == null && _formats.Count > 0) CoBoxType.SelectedIndex = 0; // 觸發套用
        else ApplyFormat(Targets());
    }

    void NameToTraditional_Click(object sender, RoutedEventArgs e) =>
        Transform(it => ChineseConverter.ToTraditional(Path.GetFileNameWithoutExtension(it.NewName)) + Path.GetExtension(it.NewName));

    void NameToSimplified_Click(object sender, RoutedEventArgs e) =>
        Transform(it => ChineseConverter.ToSimplified(Path.GetFileNameWithoutExtension(it.NewName)) + Path.GetExtension(it.NewName));

    void Capitalize_Click(object sender, RoutedEventArgs e) =>
        Transform(it =>
            Regex.Replace(Path.GetFileNameWithoutExtension(it.NewName), @"\b[a-z]", m => m.Value.ToUpperInvariant())
            + Path.GetExtension(it.NewName));

    void RemoveTrackNo_Click(object sender, RoutedEventArgs e) =>
        Transform(it => Regex.Replace(it.NewName, @"^\s*\d{1,3}\s*[-._)\]]*\s*", ""));

    // 右鍵選單
    void CopyNames_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        var text = string.Join(Environment.NewLine, Targets().Select(f => f.NewName));
        if (text.Length > 0) Clipboard.SetText(text);
    }

    void PasteNames_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        if (!Clipboard.ContainsText()) return;
        var lines = Clipboard.GetText().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        int i = 0;
        foreach (var it in Targets())
        {
            if (i >= lines.Length) break;
            var line = Sanitize(lines[i++]);
            if (line.Length > 0) it.NewName = line;
        }
    }

    void RemoveExt_Click(object sender, RoutedEventArgs e) =>
        Transform(it => Path.GetFileNameWithoutExtension(it.NewName));

    void AddExt_Click(object sender, RoutedEventArgs e) =>
        Transform(it => Path.GetExtension(it.NewName).Length == 0 ? it.NewName + it.Extension : it.NewName);

    void ClipboardToTraditional_Click(object sender, RoutedEventArgs e)
    {
        if (!Clipboard.ContainsText()) return;
        Clipboard.SetText(ChineseConverter.ToTraditional(Clipboard.GetText()));
    }

    // ───── 其他視窗 ─────
    void Tag_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        var items = Targets().Where(f => TagService.IsAudio(f.FullPath)).ToList();
        if (items.Count == 0) return;
        bool saved = new TagEditorWindow(items.Select(f => f.FullPath)) { Owner = this }.ShowDialog() == true;

        // Tag 改了，依 Tag 產生的新檔名要跟著更新（只重算剛編輯的檔案；「不預設」格式不動手動改過的檔名）
        if (saved && !string.IsNullOrEmpty(CurrentFormat?.Format)) ApplyFormat(items);
    }

    void About_Click(object sender, RoutedEventArgs e) =>
        MessageBox.Show(this, "Uni2Tag（原 WhatName，WPF 重寫版）\n原作者: unicorn (uni2)\nTag: TagLib#，繁簡: OpenCC", "關於");

    void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
