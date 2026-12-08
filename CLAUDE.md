# CLAUDE.md

Uni2Tag：.NET 6 WPF 的 MP3 / 音訊檔名與 Tag 管理工具（原 WhatName，Borland C++ Builder 版的重寫）。支援 UTF-8 Tag 與繁簡轉換（OpenCC）。

## 溝通
- 預設用繁體中文回覆，簡潔直接。
- 每次回覆結尾附 token 估算，只給區間，例如 `約 200-400 tokens`；無法估算就寫 `無法估算`。
- 回報時明確寫出「哪些沒測到」（例如 Win7 實機、真實 FLAC / Opus / m4a 檔、高 DPI、效能）。
- 不主動把截圖傳給使用者；使用者要求才給。自己驗證時可截圖來看，平常以 UI Automation 取值與文字回報。
- 測試用的暫存檔、暫存資料夾、測試程序用完要清掉。
- **新功能先評估**：先說明做法、風險與有疑問的假設，使用者同意再動手；使用者已明確要求的小修正可直接做。

## 慣例
- 檔案一律 **CRLF**、**UTF-8 無 BOM**。
- 單行修改用 Edit 最安全；`sed -i` 與 bash heredoc 容易弄壞 CRLF 或反斜線，Python 腳本寫檔要小心跳脫（`\U`、`\n`，建議用 raw 字串）。改完用 `git diff --stat` 確認沒有整檔變動。
- 功能有變動時，同步更新 `README.md`、`Task.md`；有使用者可見的變更再補 `CHANGELOG.md`。
- 只改與任務相關的檔案，不覆蓋既有的無關變更。

## 建置 / 執行 / 發佈
```powershell
dotnet build -c Release                      # 輸出 bin\Release\net6.0-windows\Uni2Tag.exe
.\PublishSingle.bat [x64|x86] [nopause]      # 單檔 self-contained exe -> publish-single-<arch>\Uni2Tag.exe
```
- 執行中的 exe 會鎖住輸出檔（MSB3021）：請使用者關閉，或用 `-o` 建到暫存資料夾。
- 單檔版首次啟動會自解壓，較慢；Win7 需 SP1 + KB4474419（尚未實機驗證）。

## 版本與 git
- 版號唯一來源：`Uni2Tag.csproj` 的 `Version` / `AssemblyVersion` / `FileVersion`；標題列顯示 `Uni2Tag x.y.z.w`。
- 發版：改版號 → `CHANGELOG.md` 最上方補一節 → commit → 打 tag `vX.Y.Z.W`。
- 遠端 `origin` = https://github.com/uni2tw/Uni2Tag.git，分支 `main`。commit / push / tag 只在使用者要求時才做，不 force push。
- commit 訊息第一行簡短說明，結尾加上 `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`。
- push 後用 `git ls-remote --heads origin <分支>`（tag 用 `--tags`）確認遠端確實有。

## 架構
- `MainWindow`：目錄樹 + 檔案清單 + 檔名格式下拉（範本驅動，`Services/FilenameFormats.cs`，設定存 `Uni2Tag.ini`）。
- `TagEditorWindow`：Tag 編輯器（ID3v1/v2 分頁、欄位連動開關、批次功能、背景寫入 + 進度列，可中止）。
- `Services/TagService.cs`：依 TagLib 開檔型別分派 `ITagHandler`（順序 Id3 → Flac → Ogg → Mp4 → Ape → Generic），實作在 `Services/Tags/`。
  - Vorbis / APE / MP4 為 UTF-8；ID3 v1/v2 的舊式（Latin-1 誤存 GBK/Big5）由 `LegacyTextDecoder` 修正顯示。
  - 存檔寫 ID3v2.4 UTF-8；ID3v1 可選 Latin-1 / GBK / Big5（`Id3v1Writer`），無法編碼的字元會移除 v1 並回報 `Warning`。
  - TagLib 會在記憶體自動建立 v1/v2，判斷磁碟上真正有哪些請用 `file.TagTypesOnDisk`。
- `Services/TagLinkPrefs.cs`：連動欄位偏好（曲目、編號永不連動；碟號、備註預設不連動），存於 settings.json 的 `TagLinks`。
- `Services/AppSettings.cs`：設定目錄；環境變數 `UNI2TAG_DATA` 可改指定（測試隔離用）。
- 相依：TagLibSharp 2.3.0、OpenCCNET 1.1.0（需字典資源，單檔發佈靠 `IncludeAllContentForSelfExtract`）。

## 測試方式
- 沒有單元測試專案；以 UI Automation（AutomationId = `x:Name`）驅動 WPF 視窗，搭配 `PrintWindow` 截圖驗證。
- 一律設 `UNI2TAG_DATA` 指向暫存資料夾，避免動到使用者設定；樣本檔先複製到暫存資料夾再改，不要動原檔。
- 樣本在 `..\Samples`（使用者的測試資料，GBK 舊式 Tag，檔案也帶 APE tag），不納入版控。
- 本機視窗約 21 秒才出現（單檔與多檔版皆然），自動化等待要夠久。
- 殺程序用 PowerShell `Process.Kill()`（以 PID），不要用 `taskkill /IM`。

## 已知待辦
見 `Task.md`（封面圖讀寫、FLAC/ogg/opus/m4a/ape/mpc 實檔測試、Win7 實機驗證等）。
