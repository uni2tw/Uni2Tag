namespace Uni2Tag.Services.Tags;

/// <summary>
/// 一種檔案格式（容器 + Tag 類型）的讀寫策略。TagService 依開啟後的 TagLib 檔案型別挑選處理器，
/// 讓各格式自己決定：欄位如何對應、要不要做舊編碼修正、寫入時要不要移除舊 Tag。
/// </summary>
public interface ITagHandler
{
    /// <summary>此處理器是否負責這個檔案。依序比對，第一個回傳 true 的生效。</summary>
    bool CanHandle(TagLib.File file);

    AudioTagInfo Read(TagLib.File file);

    /// <summary>寫入欄位到記憶體中的 Tag；呼叫端負責 Save。</summary>
    void Write(TagLib.File file, AudioTagInfo info);
}
