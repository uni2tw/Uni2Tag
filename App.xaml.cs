using System.IO;
using System.Windows;
using Uni2Tag.Services;

namespace Uni2Tag;

public partial class App : Application
{
    public App()
    {
        // 未處理的例外：顯示訊息並寫入記錄檔，而不是讓程式無聲消失
        DispatcherUnhandledException += (_, e) =>
        {
            Log(e.Exception);
            MessageBox.Show(e.Exception.Message + "\n\n詳細內容已寫入 " + LogPath, "Uni2Tag 發生錯誤",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }

    static string LogPath => Path.Combine(AppSettings.Dir, "error.log");

    static void Log(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Dir);
            File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
