using System.IO;
using System.Threading;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Uni2Tag.Services;

namespace Uni2Tag;

public partial class TagEditorWindow : Window
{
    class TagRow
    {
        public string Path = "";
        public string FileName { get; init; } = "";
        public string Bitrate { get; init; } = "";
        public string Time { get; init; } = "";
        public AudioTagInfo Info = new();
        public AudioTagInfo Original = new();
    }

    readonly List<TagRow> _rows = new();
    TagRow? _current;
    bool _id3Mode;   // 所有檔案都是 MP3：顯示 ID3v1 / ID3v2 分頁與核取方塊
    AudioTagInfo? _clipboard;
    bool _loading;   // 程式正在把資料填進欄位：此時的文字變動不是使用者編輯，不觸發連動
    readonly Dictionary<Control, string> _keys = new();   // 欄位控制項 → 連動用的欄位鍵
    readonly HashSet<Control> _v1Controls = new();

    public TagEditorWindow(IEnumerable<string> paths)
    {
        InitializeComponent();
        BuildLinkMap();
        foreach (var p in paths)
        {
            try
            {
                var (br, dur, vbr) = TagService.ReadProperties(p);
                var row = new TagRow
                {
                    Path = p,
                    FileName = Path.GetFileName(p),
                    Bitrate = vbr ? br + "+" : br.ToString(),
                    Time = $"{(int)dur.TotalMinutes}:{dur.Seconds:00}",
                    Info = TagService.ReadFull(p),
                    Original = TagService.ReadFull(p),
                };
                _rows.Add(row);
            }
            catch (Exception ex) when (ex is TagLib.CorruptFileException or TagLib.UnsupportedFormatException or IOException)
            {
                // 無法讀取的檔案略過
            }
        }
        SetupId3Mode();
        LVTags.ItemsSource = _rows;
        // 下拉選單列出這批檔案已有的值，方便套用到其他檔案（同原版的下拉清單）
        TbArtist.ItemsSource = Distinct(r => r.Info.Artist);
        TbAlbum.ItemsSource = Distinct(r => r.Info.Album);
        TbGenre.ItemsSource = Distinct(r => r.Info.Genre);
        TbAlbumArtist.ItemsSource = Distinct(r => r.Info.AlbumArtist);
        if (_rows.Count > 0) LVTags.SelectedIndex = 0;
    }

    // ───── 連動 ─────
    void BuildLinkMap()
    {
        foreach (var (c, k) in new (Control, string)[]
        {
            (TbTrack, "Track"), (TbTitle, "Title"), (TbArtist, "Artist"), (TbAlbum, "Album"), (TbYear, "Year"),
            (TbGenre, "Genre"), (TbComment, "Comment"), (TbAlbumArtist, "AlbumArtist"), (TbDisc, "Disc"),
            (TbDiscCount, "DiscCount"), (TbComposer, "Composer"), (TbCopyright, "Copyright"),
        })
            _keys[c] = k;

        foreach (var (c, k) in new (Control, string)[]
        {
            (TbV1Track, "Track"), (TbV1Title, "Title"), (TbV1Artist, "Artist"), (TbV1Album, "Album"),
            (TbV1Year, "Year"), (CbV1Genre, "Genre"), (TbV1Comment, "Comment"),
        })
        {
            _keys[c] = k;
            _v1Controls.Add(c);
        }

        // 還原各欄位的連動開關（ID3v1 頁的開關以資料繫結跟著 ID3v2 頁走）
        foreach (var t in new[] { LnkArtist, LnkAlbum, LnkYear, LnkGenre, LnkComment,
                                  LnkAlbumArtist, LnkDisc, LnkDiscCount, LnkComposer, LnkCopyright })
            t.IsChecked = TagLinkPrefs.Get((string)t.Tag);
    }

    void Link_Toggled(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { Tag: string key } t) TagLinkPrefs.Set(key, t.IsChecked == true);
    }

    void Field_Changed(object sender, TextChangedEventArgs e) => OnUserEdit(e.OriginalSource);
    void V1Genre_Changed(object sender, SelectionChangedEventArgs e) => OnUserEdit(CbV1Genre);

    /// <summary>使用者改了某個欄位：若該欄位連動，把新值套用到其他全部檔案；顯示的仍是目前這首自己的值。</summary>
    void OnUserEdit(object? source)
    {
        if (_loading || _current == null) return;
        var fe = source as FrameworkElement;
        var ctrl = fe?.TemplatedParent as Control ?? fe as Control;   // 可編輯下拉的文字框，其樣板父層就是 ComboBox
        if (ctrl == null || !_keys.TryGetValue(ctrl, out var key)) return;

        bool isV1 = _v1Controls.Contains(ctrl);
        var before = _current.Info.Clone();
        FieldsToCurrent();
        if (isV1) UpdateV1Warning();

        // 值其實沒變就不是「使用者編輯」：可編輯下拉的文字框是樣板套用後才建立，那時會補發一次 TextChanged，
        // 若當成編輯處理，會把第一首的值連動套到所有檔案。
        if (isV1)
        {
            if (before.V1 == null || _current.Info.V1 == null || !FieldChanged(before.V1, _current.Info.V1, key)) return;
        }
        else if (!FieldChanged(before, _current.Info, key)) return;
        if (!TagLinkPrefs.Get(key)) return;

        foreach (var r in _rows)
        {
            if (r == _current) continue;
            if (isV1)
            {
                if (_current.Info.V1 != null && r.Info.V1 != null) CopyField(_current.Info.V1, r.Info.V1, key);
            }
            else CopyField(_current.Info, r.Info, key);
        }
    }

    static bool FieldChanged(AudioTagInfo a, AudioTagInfo b, string key)
    {
        var tmp = a.Clone();
        CopyField(b, tmp, key);
        return !FieldEquals(a, tmp, key);
    }

    static bool FieldEquals(AudioTagInfo a, AudioTagInfo b, string key) => key switch
    {
        "Track" => a.Track == b.Track,
        "Title" => a.Title == b.Title,
        "Artist" => a.Artist == b.Artist,
        "Album" => a.Album == b.Album,
        "Year" => a.Year == b.Year,
        "Genre" => a.Genre == b.Genre,
        "Comment" => a.Comment == b.Comment,
        "AlbumArtist" => a.AlbumArtist == b.AlbumArtist,
        "Disc" => a.Disc == b.Disc,
        "DiscCount" => a.DiscCount == b.DiscCount,
        "Composer" => a.Composer == b.Composer,
        "Copyright" => a.Copyright == b.Copyright,
        _ => true,
    };

    static void CopyField(AudioTagInfo s, AudioTagInfo d, string key)
    {
        switch (key)
        {
            case "Track": d.Track = s.Track; break;
            case "Title": d.Title = s.Title; break;
            case "Artist": d.Artist = s.Artist; break;
            case "Album": d.Album = s.Album; break;
            case "Year": d.Year = s.Year; break;
            case "Genre": d.Genre = s.Genre; break;
            case "Comment": d.Comment = s.Comment; break;
            case "AlbumArtist": d.AlbumArtist = s.AlbumArtist; break;
            case "Disc": d.Disc = s.Disc; break;
            case "DiscCount": d.DiscCount = s.DiscCount; break;
            case "Composer": d.Composer = s.Composer; break;
            case "Copyright": d.Copyright = s.Copyright; break;
        }
    }

    void SetupId3Mode()
    {
        _id3Mode = _rows.Count > 0 && _rows.All(r => r.Info.V1 != null);
        CbV1Genre.ItemsSource = new[] { "" }.Concat(TagLib.Genres.Audio).ToList();
        CbV1Encoding.SelectedIndex = (int)Uni2Tag.Services.Tags.Id3v1Writer.Mode;
        if (_id3Mode)
        {
            TabV2.Header = "ID3v2";
            CbWriteV1.IsChecked = _rows.Any(r => r.Info.HadV1);   // 原本有 ID3v1 才預設保留
            CbWriteV2.IsChecked = true;
            Tabs.SelectedItem = TabV2;
            UpdateTabVisibility();
        }
        else
        {
            // 混有其他格式（FLAC、M4A…）：沒有 ID3v1 / ID3v2 的概念，維持單一 Tag 頁
            Id3Panel.Visibility = Visibility.Collapsed;
            TabV1.Visibility = Visibility.Collapsed;
        }
    }

    List<string> Distinct(Func<TagRow, string> pick) =>
        _rows.Select(pick).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase).ToList();

    // ───── 欄位 <-> 資料列 ─────
    void FieldsToCurrent()
    {
        if (_current == null) return;
        var i = _current.Info;
        i.Track = uint.TryParse(TbTrack.Text, out var t) ? t : 0;
        i.Title = TbTitle.Text; i.Artist = TbArtist.Text; i.Album = TbAlbum.Text;
        i.Year = uint.TryParse(TbYear.Text, out var y) ? y : 0;
        i.Genre = TbGenre.Text; i.Comment = TbComment.Text;
        i.Composer = TbComposer.Text; i.Copyright = TbCopyright.Text;
        i.AlbumArtist = TbAlbumArtist.Text;
        i.Disc = uint.TryParse(TbDisc.Text, out var d) ? d : 0;
        i.DiscCount = uint.TryParse(TbDiscCount.Text, out var dc) ? dc : 0;

        if (_id3Mode && i.V1 is { } v)
        {
            v.Track = uint.TryParse(TbV1Track.Text, out var vt) ? vt : 0;
            v.Title = TbV1Title.Text; v.Artist = TbV1Artist.Text; v.Album = TbV1Album.Text;
            v.Year = uint.TryParse(TbV1Year.Text, out var vy) ? vy : 0;
            v.Genre = CbV1Genre.SelectedItem as string ?? "";
            v.Comment = TbV1Comment.Text;
        }
    }

    void CurrentToFields()
    {
        _loading = true;
        try { CurrentToFieldsCore(); }
        finally { _loading = false; }
        UpdateV1Warning();
    }

    void CurrentToFieldsCore()
    {
        var i = _current?.Info ?? new AudioTagInfo();
        TbTrack.Text = i.Track == 0 ? "" : i.Track.ToString();
        TbTitle.Text = i.Title; TbArtist.Text = i.Artist; TbAlbum.Text = i.Album;
        TbYear.Text = i.Year == 0 ? "" : i.Year.ToString();
        TbGenre.Text = i.Genre; TbComment.Text = i.Comment;
        TbComposer.Text = i.Composer; TbCopyright.Text = i.Copyright;
        TbAlbumArtist.Text = i.AlbumArtist;
        TbDisc.Text = i.Disc == 0 ? "" : i.Disc.ToString();
        TbDiscCount.Text = i.DiscCount == 0 ? "" : i.DiscCount.ToString();

        var v = i.V1 ?? new AudioTagInfo();
        TbV1Track.Text = v.Track == 0 ? "" : v.Track.ToString();
        TbV1Title.Text = v.Title; TbV1Artist.Text = v.Artist; TbV1Album.Text = v.Album;
        TbV1Year.Text = v.Year == 0 ? "" : v.Year.ToString();
        CbV1Genre.SelectedItem = (CbV1Genre.ItemsSource as List<string>)?.FirstOrDefault(g => g == v.Genre && g != "");
        TbV1Comment.Text = v.Comment;
    }

    // ───── ID3v1 ─────
    void WriteFlag_Changed(object sender, RoutedEventArgs e)
    {
        UpdateTabVisibility();
        UpdateV1Warning();
    }

    /// <summary>
    /// 沒勾選的 Tag 不給編輯（隱藏該頁），存檔時會從檔案移除該 Tag。
    /// 目前顯示的頁被隱藏時，切到另一頁；兩個都沒勾就沒有頁面可編輯。
    /// </summary>
    void UpdateTabVisibility()
    {
        if (!_id3Mode || CbWriteV1 == null || CbWriteV2 == null || Tabs == null) return;
        TabV1.Visibility = CbWriteV1.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TabV2.Visibility = CbWriteV2.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        if (Tabs.SelectedItem is TabItem { Visibility: Visibility.Collapsed } || Tabs.SelectedItem == null)
            Tabs.SelectedItem = TabV2.Visibility == Visibility.Visible ? TabV2
                              : TabV1.Visibility == Visibility.Visible ? TabV1 : null;
    }

    void V1Encoding_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (CbV1Encoding.SelectedItem is ComboBoxItem { Tag: string t })
            Uni2Tag.Services.Tags.Id3v1Writer.Mode = Enum.Parse<Uni2Tag.Services.Tags.Id3v1Encoding>(t);
        UpdateV1Warning();
    }

    /// <summary>依目前的寫入編碼提醒：含中文卻選 Latin-1、或有字元無法以 GBK / Big5 編碼，存檔時該檔 ID3v1 會被移除。</summary>
    void UpdateV1Warning()
    {
        if (TxtV1Warn == null || CbWriteV1 == null) return;
        var fields = new[] { TbV1Title.Text, TbV1Artist.Text, TbV1Album.Text, TbV1Comment.Text };
        string? msg = null;
        if (_id3Mode && CbWriteV1.IsChecked == true && fields.Any(t => t.Any(c => c > 0xFF)))
        {
            var mode = Uni2Tag.Services.Tags.Id3v1Writer.Mode;
            var enc = Uni2Tag.Services.Tags.Id3v1Writer.Strict(mode);
            if (enc == null)
                msg = "ID3v1 只能存 Latin-1，含中文的欄位無法寫入；存檔時會移除這個檔案的 ID3v1。要保留請在「寫入編碼」改選 GBK 或 Big5，或取消勾選 ID3v1。";
            else if (!fields.All(t => Uni2Tag.Services.Tags.Id3v1Writer.CanEncode(enc, t)))
                msg = $"有字元無法以 {Uni2Tag.Services.Tags.Id3v1Writer.Name(mode)} 編碼（例如簡繁混用）；存檔時會移除這個檔案的 ID3v1。可改選另一種編碼。";
        }
        TxtV1Warn.Text = msg ?? "";
        TxtV1Warn.Visibility = msg != null ? Visibility.Visible : Visibility.Collapsed;
    }

    static string Cut(string s, int n) => s.Length > n ? s[..n] : s;

    void CopyV2ToV1_Click(object sender, RoutedEventArgs e)
    {
        FieldsToCurrent();
        foreach (var r in _rows)
        {
            var i = r.Info;
            i.V1 = new AudioTagInfo
            {
                Track = Math.Min(i.Track, 255), Title = Cut(i.Title, 30), Artist = Cut(i.Artist, 30), Album = Cut(i.Album, 30),
                Year = i.Year <= 9999 ? i.Year : 0,
                Genre = TagLib.Genres.Audio.Contains(i.Genre) ? i.Genre : "",
                Comment = Cut(i.Comment, 28),
            };
        }
        CurrentToFields();
    }

    void LVTags_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        FieldsToCurrent();
        _current = LVTags.SelectedItem as TagRow;
        CurrentToFields();
    }

    void Refresh()
    {
        FieldsToCurrent();
        CurrentToFields();
    }

    // ───── 命令列 ─────
    bool _writing;
    CancellationTokenSource? _cts;

    /// <summary>寫入中：鎖住編輯區，「取消」變成「中止」（做完手上這一首就停）。</summary>
    void SetBusy(bool busy)
    {
        LVTags.IsEnabled = RightPane.IsEnabled = TopMenu.IsEnabled = !busy;
        BtnOk.IsEnabled = BtnRestore.IsEnabled = !busy;
        BtnCancel.Content = busy ? "中止" : "取消";
        BtnCancel.IsEnabled = true;
    }

    async void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_writing) return;
        FieldsToCurrent();
        if (_id3Mode)
            foreach (var r in _rows) { r.Info.WriteV1 = CbWriteV1.IsChecked == true; r.Info.WriteV2 = CbWriteV2.IsChecked == true; }

        var rows = _rows.ToList();
        var errors = new List<string>();
        int written = 0;
        _writing = true;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        SetBusy(true);
        PbWrite.Maximum = rows.Count;
        PbWrite.Value = 0;

        // 很快就寫完的情況不顯示進度列，避免一閃而過
        var delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        delay.Tick += (_, _) => { delay.Stop(); if (_writing) ProgressPanel.Visibility = Visibility.Visible; };
        delay.Start();

        var progress = new Progress<(int Done, string Name)>(p =>
        {
            PbWrite.Value = p.Done;
            TxtProgress.Text = $"寫入中 {Math.Min(p.Done + 1, rows.Count)} / {rows.Count}　{p.Name}";
        });

        await Task.Run(() =>
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (token.IsCancellationRequested) break;
                var r = rows[i];
                ((IProgress<(int, string)>)progress).Report((i, r.FileName));
                try
                {
                    TagService.Write(r.Path, r.Info);
                    written++;
                    if (r.Info.Warning != null) errors.Add($"{r.FileName}: {r.Info.Warning}");
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TagLib.CorruptFileException)
                { errors.Add($"{r.FileName}: {ex.Message}"); }
            }
        });

        delay.Stop();
        _writing = false;
        ProgressPanel.Visibility = Visibility.Collapsed;
        if (token.IsCancellationRequested)
            errors.Insert(0, $"已中止：已寫入 {written} / {rows.Count} 首，其餘未動。");
        if (errors.Count > 0)
            MessageBox.Show(this, string.Join("\n", errors), "存檔提醒");
        DialogResult = written > 0;
    }

    void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_writing)
        {
            _cts?.Cancel();
            BtnCancel.IsEnabled = false;
            BtnCancel.Content = "中止中…";
            return;
        }
        DialogResult = false;
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_writing) e.Cancel = true;   // 寫入中不可關閉視窗（請按「中止」）
        base.OnClosing(e);
    }

    void Restore_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in _rows) r.Info = r.Original.Clone();
        CurrentToFields();
    }

    // ───── 批次功能 ─────
    void FillTrackNo_Click(object sender, RoutedEventArgs e)
    {
        FieldsToCurrent();
        uint n = 1;
        foreach (var r in _rows) r.Info.Track = n++;
        CurrentToFields();
    }

    void ForAll(Action<AudioTagInfo> a)
    {
        FieldsToCurrent();
        foreach (var r in _rows) a(r.Info);
        CurrentToFields();
    }

    void AllToSimplified_Click(object sender, RoutedEventArgs e) =>
        ForAll(i => i.Map(ChineseConverter.ToSimplified));

    void AllToTraditional_Click(object sender, RoutedEventArgs e) =>
        ForAll(i => i.Map(ChineseConverter.ToTraditional));

    void SetTitles(Func<string, string> f)
    {
        FieldsToCurrent();
        foreach (var r in _rows) r.Info.Title = f(Path.GetFileNameWithoutExtension(r.Path));
        CurrentToFields();
    }

    void TitleFromFilename_Click(object sender, RoutedEventArgs e) => SetTitles(s => s);

    void TitleFromFilenameTrim_Click(object sender, RoutedEventArgs e)
    {
        // 以所有檔名的共同前綴長度為預設，詢問要消去的字元數（對話框會即時預覽前 3 個）
        var names = _rows.Select(r => Path.GetFileNameWithoutExtension(r.Path)).ToList();
        var n = TrimPrefixDialog.Ask(this, names, TitleTrim.CommonPrefixLength(names));
        if (n == null) return;
        SetTitles(s => TitleTrim.Apply(s, n.Value));
    }

    void TitleCapitalize_Click(object sender, RoutedEventArgs e) =>
        SetTitles(s => Regex.Replace(s, @"\b[a-z]", m => m.Value.ToUpperInvariant()));

    // ───── 搜尋 ─────
    /// <summary>用目前畫面上的演出者、曲目、專輯（含尚未存檔的修改）開 Google 搜尋。</summary>
    void GoogleSearch_Click(object sender, RoutedEventArgs e)
    {
        var q = WebSearch.BuildQuery(TbArtist.Text, TbTitle.Text, TbAlbum.Text);
        if (q.Length == 0)
        {
            MessageBox.Show(this, "沒有可搜尋的內容（演出者、曲目、專輯都是空的）。", "Uni2Tag", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try { WebSearch.Open(WebSearch.GoogleUrl(q)); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        { MessageBox.Show(this, "無法開啟瀏覽器：" + ex.Message, "Uni2Tag", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    void CopyTag_Click(object sender, RoutedEventArgs e)
    {
        FieldsToCurrent();
        if (_current != null) _clipboard = _current.Info.Clone();
    }

    void PasteTag_Click(object sender, RoutedEventArgs e)
    {
        if (_clipboard == null || _current == null) return;
        _current.Info = _clipboard.Clone();
        CurrentToFields();
    }
}
