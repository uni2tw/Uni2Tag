using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Uni2Tag.Services;

/// <summary>取得 Windows 外殼的資料夾 / 磁碟機小圖示（原版 TdfsSystemTreeView 使用系統圖示）。</summary>
public static class ShellIcons
{
    const uint SHGFI_ICON = 0x100, SHGFI_SMALLICON = 0x1, SHGFI_OPENICON = 0x2, SHGFI_USEFILEATTRIBUTES = 0x10;
    const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attrs, ref SHFILEINFO fi, uint size, uint flags);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr h);

    static BitmapSource? _folder, _folderOpen;
    static readonly Dictionary<string, BitmapSource?> _drives = new();

    public static BitmapSource? Folder => _folder ??= Get("folder", FILE_ATTRIBUTE_DIRECTORY, SHGFI_USEFILEATTRIBUTES);
    public static BitmapSource? FolderOpen => _folderOpen ??= Get("folder", FILE_ATTRIBUTE_DIRECTORY, SHGFI_USEFILEATTRIBUTES | SHGFI_OPENICON);

    public static BitmapSource? Drive(string root)
    {
        if (!_drives.TryGetValue(root, out var img))
            _drives[root] = img = Get(root, 0, 0);
        return img;
    }

    static BitmapSource? Get(string path, uint attrs, uint flags)
    {
        var fi = new SHFILEINFO();
        var r = SHGetFileInfo(path, attrs, ref fi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_SMALLICON | flags);
        if (r == IntPtr.Zero || fi.hIcon == IntPtr.Zero) return null;
        try
        {
            var src = Imaging.CreateBitmapSourceFromHIcon(fi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally { DestroyIcon(fi.hIcon); }
    }
}
