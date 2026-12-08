# 版本紀錄

版號寫在 `Uni2Tag.csproj`（`Version` / `AssemblyVersion` / `FileVersion`），標題列顯示為「Uni2Tag 1.0.0.0」。
發版時：改版號 → 在最上方補一節 → commit → 打 tag（例如 `v1.0.1.0`）。

## 未發佈
- 修正：啟動時下拉顯示上次的檔名格式，但「更改檔名」沒有套用；現在啟動後會立即套用。

## 1.0.0.0
- 首次納入版控。
- 目錄樹、檔名格式範本、繁簡轉換（OpenCC）、Tag 編輯器。
- Tag 格式：ID3v1 / ID3v2（UTF-8）、FLAC、Ogg Vorbis / Opus、MP4（m4a）、APE（mpc / ape）。
- Tag 編輯器：欄位連動開關、ID3v1 / ID3v2 分頁與勾選移除、ID3v1 寫入 Latin-1 / GBK / Big5、VBR 顯示、存檔進度與中止。
- 單檔發佈：`PublishSingle.bat`（x64 / x86）。
