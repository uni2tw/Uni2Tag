using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Uni2Tag.Services;

/// <summary>檔案清單中的一列：原始檔名與預覽的新檔名。</summary>
public class FileItem : INotifyPropertyChanged
{
    string _newName;

    public FileItem(string fullPath)
    {
        FullPath = fullPath;
        _newName = Name;
    }

    public string FullPath { get; private set; }
    public string Name => Path.GetFileName(FullPath);
    public string Directory => Path.GetDirectoryName(FullPath)!;
    public string BaseName => Path.GetFileNameWithoutExtension(FullPath);
    public string Extension => Path.GetExtension(FullPath);

    public string NewName
    {
        get => _newName;
        set { if (_newName != value) { _newName = value; OnChanged(); OnChanged(nameof(IsChanged)); } }
    }

    public bool IsChanged => !string.Equals(Name, NewName, StringComparison.Ordinal);

    /// <summary>實際改名；成功後 FullPath 更新。回傳舊路徑供「回復」使用。</summary>
    public string? Commit()
    {
        if (!IsChanged) return null;
        var old = FullPath;
        var dest = Path.Combine(Directory, NewName);
        File.Move(old, dest);
        FullPath = dest;
        OnChanged(nameof(Name));
        OnChanged(nameof(IsChanged));
        return old;
    }

    public void Rebind(string path)
    {
        FullPath = path;
        _newName = Name;
        OnChanged(nameof(Name)); OnChanged(nameof(NewName)); OnChanged(nameof(IsChanged));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnChanged([CallerMemberName] string? n = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
