using System.Text;
using Xunit;

// 這些類別使用靜態狀態（Id3v1Writer.Mode、LegacyTextDecoder.Mode、TagLinkPrefs.Flags），不平行執行
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Uni2Tag.Tests;

/// <summary>測試用的暫存資料夾，Dispose 時刪除。</summary>
public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "u2tests_" + Guid.NewGuid().ToString("N"));

    public TempDir() => Directory.CreateDirectory(Path);

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch (IOException) { }
    }
}

/// <summary>合成的最小音訊檔（不需要真實音樂檔）。</summary>
public static class Synth
{
    static Synth() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>MPEG1 Layer3、128 kbps、44.1 kHz 的靜音框，共 count 個（CBR，沒有 Xing）。</summary>
    public static string Mp3(string path, int count = 12)
    {
        var frame = new byte[417];
        frame[0] = 0xFF; frame[1] = 0xFB; frame[2] = 0x90; frame[3] = 0x00;
        using var fs = System.IO.File.Create(path);
        for (int i = 0; i < count; i++) fs.Write(frame, 0, frame.Length);
        return path;
    }

    /// <summary>只有 STREAMINFO 區塊的 FLAC（44.1 kHz、16 bit、立體聲），TagLib 可開啟並寫入 Vorbis Comment。</summary>
    public static string Flac(string path)
    {
        var si = new byte[34];
        si[0] = 0x10; si[1] = 0x00; si[2] = 0x10; si[3] = 0x00;   // min / max block size 4096
        // 取樣率 44100 (20 bit) | 聲道數-1 = 1 (3 bit) | 位元數-1 = 15 (5 bit) | 總取樣數 (36 bit)
        ulong packed = ((ulong)44100 << 44) | ((ulong)1 << 41) | ((ulong)15 << 36) | 441000UL;
        for (int i = 0; i < 8; i++) si[10 + i] = (byte)(packed >> (56 - 8 * i));
        using var fs = System.IO.File.Create(path);
        fs.Write(Encoding.ASCII.GetBytes("fLaC"));
        fs.WriteByte(0x80);   // 最後一個 metadata 區塊 | 型別 0（STREAMINFO）
        fs.WriteByte(0); fs.WriteByte(0); fs.WriteByte(34);
        fs.Write(si);
        fs.Write(new byte[] { 0xFF, 0xF8, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 });   // 一個假的音訊框
        return path;
    }

    /// <summary>把中文字用 GBK / Big5 編成位元組，再以 Latin-1 讀成字串（等同舊 MP3 經 TagLib 讀出的亂碼）。</summary>
    public static string AsLatin1Mojibake(string text, int codePage) =>
        Encoding.Latin1.GetString(Encoding.GetEncoding(codePage).GetBytes(text));
}
