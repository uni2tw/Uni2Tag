using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Uni2Tag.Services;

namespace Uni2Tag;

/// <summary>
/// 壓縮檔（zip / 7z / rar）：目錄樹裡的壓縮檔節點，點選或展開時解壓到暫存資料夾，之後和一般資料夾一樣編輯；
/// 編輯結果用「輸出到資料夾」另存，不會改動原壓縮檔。
/// </summary>
public partial class MainWindow
{
    sealed class ArchiveSession
    {
        public string ArchivePath = "";
        public string TempDir = "";
        public TreeViewItem Node = null!;
        public Dictionary<string, (long Length, DateTime Modified)> Snapshot = new();
    }

    readonly List<ArchiveSession> _archives = new();

    static bool IsArchiveNode(TreeViewItem n) => n.Uid.StartsWith("archive:", StringComparison.Ordinal);

    static string ArchivePathOf(TreeViewItem n) => n.Uid["archive:".Length..];

    ArchiveSession? SessionFor(string? dir)
    {
        if (string.IsNullOrEmpty(dir)) return null;
        return _archives.FirstOrDefault(s =>
            string.Equals(dir.TrimEnd('\\'), s.TempDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ||
            dir.StartsWith(s.TempDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>顯示用路徑：暫存資料夾的路徑換成「壓縮檔路徑\內部資料夾」。</summary>
    string DisplayPath(string dir)
    {
        var s = SessionFor(dir);
        return s == null ? dir : s.ArchivePath + dir[s.TempDir.TrimEnd('\\').Length..];
    }

    /// <summary>記錄「上次資料夾」用：在壓縮檔內時記壓縮檔所在的資料夾，不記暫存路徑。</summary>
    string? RealCurrentDir()
    {
        var s = SessionFor(_currentDir);
        return s == null ? _currentDir : Path.GetDirectoryName(s.ArchivePath);
    }

    TreeViewItem MakeArchiveNode(string archivePath)
    {
        var n = MakeNode(Path.GetFileName(archivePath), archivePath, ShellIcons.ForExtension(Path.GetExtension(archivePath)));
        n.Uid = "archive:" + archivePath;
        n.Items.Clear();
        n.Items.Add(null);   // 佔位（顯示 +）：展開或選取時才解壓
        return n;
    }

    /// <summary>確保這個壓縮檔節點已解壓（含載入子資料夾節點）；失敗或使用者取消回傳 false。</summary>
    bool EnsureExtracted(TreeViewItem n)
    {
        if (_archives.Any(s => s.Node == n)) return true;

        var archive = ArchivePathOf(n);
        var temp = ArchiveService.NewTempDir();
        var error = ProgressWindow.Run(this, "解壓縮", Path.GetFileName(archive),
            (progress, ct) => ArchiveService.Extract(archive, temp, progress, ct));

        if (error != null)
        {
            ArchiveService.DeleteQuietly(temp);
            if (error is not OperationCanceledException)
                Say($"無法開啟壓縮檔：{Path.GetFileName(archive)}\n{error.Message}");
            return false;
        }

        _archives.Add(new ArchiveSession
        {
            ArchivePath = archive,
            TempDir = temp,
            Node = n,
            Snapshot = ArchiveService.Snapshot(temp),
        });
        n.Tag = temp;
        n.Items.Clear();
        AddChildFolders(n, temp);
        return true;
    }

    /// <summary>壓縮檔節點被選取：解壓（若尚未）後顯示內容；失敗時退回上一層。</summary>
    void OpenArchiveNode(TreeViewItem n)
    {
        if (EnsureExtracted(n)) { LoadDirectory((string)n.Tag); return; }
        // 解壓失敗或取消：選回上一層（延後執行，避免在選取變更事件裡再改選取）
        Dispatcher.BeginInvoke(new Action(() =>
        {
            n.IsSelected = false;
            if (n.Parent is TreeViewItem p) p.IsSelected = true;
        }));
    }

    /// <summary>目前資料夾若在壓縮檔暫存區內：顯示提示列。</summary>
    void UpdateArchiveBar()
    {
        var s = SessionFor(_currentDir);
        ArchiveBar.Visibility = s == null ? Visibility.Collapsed : Visibility.Visible;
        if (s != null)
            TxtArchive.Text = $"壓縮檔模式：{Path.GetFileName(s.ArchivePath)}　編輯的是暫存副本，原壓縮檔不會被改動；要保留請按「輸出到資料夾」。";
    }

    // ───── 輸出 / 放棄 ─────
    void ArchiveExport_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        if (SessionFor(_currentDir) is { } s) ExportSession(s);
    }

    void ArchiveDiscard_Click(object sender, RoutedEventArgs e)
    {
        ExitEdit();
        if (SessionFor(_currentDir) is not { } s) return;
        if (IsDirty(s) && MessageBox.Show(this, "這個壓縮檔的編輯內容還沒輸出，放棄後就會遺失。確定放棄？", "Uni2Tag",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        var node = s.Node;
        var parent = node.Parent as TreeViewItem;
        _archives.Remove(s);
        node.IsExpanded = false;
        node.Items.Clear();
        node.Items.Add(null);
        node.Tag = s.ArchivePath;
        parent?.SetValue(TreeViewItem.IsSelectedProperty, true);
        ArchiveService.DeleteQuietly(s.TempDir);
    }

    static bool IsDirty(ArchiveSession s) => ArchiveService.IsModified(s.Snapshot, s.TempDir);

    /// <summary>詢問輸出資料夾並把暫存內容整份複製過去；成功回傳 true，使用者取消或失敗回傳 false。</summary>
    bool ExportSession(ArchiveSession s)
    {
        var parentDir = Path.GetDirectoryName(s.ArchivePath)!;
        var suggested = ArchiveService.UniqueDirectory(Path.Combine(parentDir, Path.GetFileNameWithoutExtension(s.ArchivePath)));
        var target = FolderPathDialog.Ask(this, $"把「{Path.GetFileName(s.ArchivePath)}」編輯後的內容輸出到資料夾：", suggested);
        if (target == null) return false;

        try { target = Path.GetFullPath(target); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        { Say("資料夾路徑無效：" + ex.Message); return false; }

        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any() &&
            MessageBox.Show(this, $"資料夾已存在且有內容：\n{target}\n\n要合併進去嗎？（同名檔案會被覆蓋）", "Uni2Tag",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return false;

        int copied = 0;
        var error = ProgressWindow.Run(this, "輸出", "複製檔案",
            (progress, ct) => copied = ArchiveService.CopyTree(s.TempDir, target, progress, ct));
        if (error != null)
        {
            if (error is not OperationCanceledException) Say("輸出失敗：" + error.Message);
            return false;
        }

        s.Snapshot = ArchiveService.Snapshot(s.TempDir);   // 輸出後視為沒有未存內容
        AddFolderToTree(target);
        Say($"已輸出 {copied} 個檔案到：\n{target}");
        return true;
    }

    /// <summary>輸出的新資料夾若落在已載入的樹節點底下，補一個節點，不用重開程式就能點進去。</summary>
    void AddFolderToTree(string folder)
    {
        var parentPath = Path.GetDirectoryName(folder);
        if (parentPath == null) return;
        var parent = FindLoadedNode(DirTree, parentPath);
        if (parent == null || (parent.Items.Count == 1 && parent.Items[0] == null)) return;   // 還沒展開過：展開時自然會列出
        if (parent.Items.OfType<TreeViewItem>().Any(t => !IsArchiveNode(t) &&
                string.Equals(((string)t.Tag).TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return;

        int index = 0;
        foreach (var t in parent.Items.OfType<TreeViewItem>())
        {
            if (IsArchiveNode(t) || string.Compare(Path.GetFileName((string)t.Tag), Path.GetFileName(folder), StringComparison.CurrentCultureIgnoreCase) > 0) break;
            index++;
        }
        parent.Items.Insert(index, MakeNode(Path.GetFileName(folder), folder));
    }

    static TreeViewItem? FindLoadedNode(ItemsControl root, string path)
    {
        foreach (var t in root.Items.OfType<TreeViewItem>())
        {
            if (!IsArchiveNode(t) && t.Tag is string p && string.Equals(p.TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return t;
            if (!IsArchiveNode(t) && t.Tag is string tp && path.StartsWith(tp.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)
                && FindLoadedNode(t, path) is { } r) return r;
        }
        return null;
    }

    // ───── 開啟 / 離開 ─────

    /// <summary>從路徑開啟壓縮檔（拖曳、命令列）：樹展開到它所在的資料夾，選取壓縮檔節點。</summary>
    void OpenArchiveFile(string path)
    {
        SelectPath(Path.GetDirectoryName(path)!);
        if (DirTree.SelectedItem is not TreeViewItem folder) return;
        folder.IsExpanded = true;
        var node = folder.Items.OfType<TreeViewItem>().FirstOrDefault(t =>
            IsArchiveNode(t) && string.Equals(ArchivePathOf(t), path, StringComparison.OrdinalIgnoreCase));
        if (node != null) node.IsSelected = true;
    }

    /// <summary>
    /// 程式關閉前：有還沒輸出的壓縮檔編輯內容就詢問。回傳 false 表示使用者要留在程式裡。
    /// 結束後清掉所有暫存資料夾。
    /// </summary>
    bool ConfirmArchivesOnClose()
    {
        var dirty = _archives.Where(IsDirty).ToList();
        if (dirty.Count > 0)
        {
            var names = string.Join("\n", dirty.Select(s => "・" + Path.GetFileName(s.ArchivePath)));
            var r = MessageBox.Show(this, $"下列壓縮檔的編輯內容還沒輸出：\n{names}\n\n要先輸出嗎？\n（是＝逐一輸出，否＝放棄並離開，取消＝回到程式）",
                "Uni2Tag", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (r == MessageBoxResult.Cancel) return false;
            if (r == MessageBoxResult.Yes)
                foreach (var s in dirty)
                    if (!ExportSession(s)) return false;
        }
        foreach (var s in _archives) ArchiveService.DeleteQuietly(s.TempDir);
        _archives.Clear();
        return true;
    }
}
