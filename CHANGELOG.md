# 版本紀錄

版號寫在 `Uni2Tag.csproj`（`Version` / `AssemblyVersion` / `FileVersion`），標題列顯示為「Uni2Tag x.y.z」。
一版一分支（分支名即版號）：改版號 → 在最上方補一節 → commit → push → 由使用者開 PR 合併；tag 在合併後的 `main` 上打（例如 `v1.0.1`）。版號三段：修 bug 加第三段、新功能加第二段、大改版加第一段。

## 1.0.4
- 修正：用 Tag 編輯器按「確定」存檔後，主頁依 Tag 產生的新檔名沒有更新；現在會對剛編輯的檔案重新套用目前的檔名格式（按「取消」不更新，「不預設」格式不動手動改過的檔名）。

## 1.0.3
- 新增單元測試專案 `tests/Uni2Tag.Tests`（xUnit，67 個測試）：檔名範本、FileItem、舊編碼（GBK / Big5 / UTF-8）偵測、繁簡轉換、ID3v1 GBK / Big5 寫入與截斷、連動偏好、MP3 與 FLAC 的 Tag 讀寫。
- 主專案排除 `tests\**`，避免測試程式碼被編進主程式。
- 待辦清單整理：勾掉已完成項目，確認不需要的功能移到 Task.md 的「決定不做」。

## 1.0.2
- 修正：改寫 C# 11 清單模式語法，.NET 6 SDK 也能建置（Win7 開發機）。
- `LangVersion` 固定為 10.0，避免再用到 .NET 6 SDK 編不過的語法。
- `global.json` 加入 `.gitignore`，各機器可自行用它固定 SDK 版本。

## 1.0.1
- 修正：進入 Tag 編輯器時，各檔案不同的作者／專輯等連動欄位被統一成第一首的值。
- 新增 CLAUDE.md（開發規則、一版一分支流程）。

## 1.0.0.0
- 首次納入版控。
- 目錄樹、檔名格式範本、繁簡轉換（OpenCC）、Tag 編輯器。
- Tag 格式：ID3v1 / ID3v2（UTF-8）、FLAC、Ogg Vorbis / Opus、MP4（m4a）、APE（mpc / ape）。
- Tag 編輯器：欄位連動開關、ID3v1 / ID3v2 分頁與勾選移除、ID3v1 寫入 Latin-1 / GBK / Big5、VBR 顯示、存檔進度與中止。
- 單檔發佈：`PublishSingle.bat`（x64 / x86）。
- 啟動時還原上次的檔名格式，並立即套用到更改檔名。
