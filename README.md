# Uni2Tag（原 WhatName，WPF 重寫版）

原作者 unicorn (uni2) 約 2001 年以 Borland C++ Builder 寫成 WhatName（MP3 檔名 / Tag 管理工具），現更名 Uni2Tag，以 .NET 6 + WPF 重寫。專案資料夾、命名空間、exe 皆為 `Uni2Tag`。
版本紀錄見 [CHANGELOG.md](CHANGELOG.md)；目前版號 1.0.4（改版號只需改 `Uni2Tag.csproj`，標題列會自動顯示）。
舊版原始碼在上一層目錄（Big5 編碼），僅供參考。

## 為什麼重寫
- Tag 與檔名全面支援 Unicode，ID3v2 寫入 **UTF-8 (v2.4)**。
- 繁簡轉換使用 OpenCC（詞彙級、台灣用語，例如 软件 → 軟體）。

## 技術
| 項目 | 選用 |
|---|---|
| 框架 | .NET 6（net6.0-windows）、WPF（套用 Classic 主題還原舊版外觀）；可在 Win7 SP1 以上執行 |
| Tag 讀寫 | TagLibSharp（ID3v1/v2、APE、OGG、M4A…） |
| 繁簡轉換 | OpenCCNET |

執行：

```powershell
dotnet run --project Uni2Tag
dotnet run --project Uni2Tag -- "D:\Music\某資料夾"   # 啟動時直接開啟指定資料夾
```

## 發佈（含 Win7）
在方案根目錄（`Uni2Tag` 資料夾的上一層）執行；若在專案資料夾內執行，請去掉 `.\Uni2Tag` 這段，改在 `-o` 後用 `.\publish`。
專案目標為 `net6.0-windows`，Win7 SP1 以上可執行（.NET 6 已結束支援，Win7 亦同，使用上請自行評估）。
建議以 self-contained 發佈，免在目標機器另外安裝 .NET：

```powershell
dotnet publish .\Uni2Tag -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .\publish   # 32 位元系統改用 win-x86
```

- 產出單一 `Uni2Tag.exe`（約 76 MB，已含 .NET 執行階段與繁簡轉換字典），只需複製這個 exe（`.pdb` 可忽略）。首次執行會解壓到暫存資料夾，啟動稍慢；已驗證單獨一個 exe 可啟動且繁簡轉換正常。
- Win7 需為 SP1，並安裝 SHA-2 更新（KB4474419）。
- 可直接執行 `PublishSingle.bat`（預設 x64；32 位元 Win7 用 `PublishSingle.bat x86`），輸出到 `publish-single-x64\` 或 `publish-single-x86\`，只需複製 `Uni2Tag.exe`（約 71–76 MB）。
- 單檔 exe 首次啟動會自解壓到暫存資料夾，會稍慢。
- 已在 Win11 驗證 net6 建置與啟動；Win7 實機尚未驗證。

## 目前功能

### 主視窗
- 左側目錄樹（系統圖示、連接線、+/- 方框；磁碟機顯示為「磁碟名稱 (C:)」，選取目錄後橫向捲動會回到最左）；起始目錄見下方「記住上次狀態」，也可由命令列參數或拖放資料夾指定。
- 過濾：ALL / MP3 / MPC / OGG（含 .oga、.opus）/ APE / M4A（含 .m4b）（預設 MP3）。
- **壓縮檔（zip / 7z / rar）**：目錄樹裡的壓縮檔節點（壓縮檔圖示）點選或展開時解壓到暫存資料夾，內部資料夾可展開瀏覽、編輯。編輯的是暫存副本，**不會寫回壓縮檔**；上方提示列的「輸出到資料夾」把整份內容複製到新資料夾（預設：壓縮檔旁、以壓縮檔名命名；已存在且有內容時詢問合併），「放棄」丟掉暫存。有未輸出的編輯時離開程式會詢問。也可拖放壓縮檔或用命令列參數開啟。加密的壓縮檔不支援。
- 右側雙欄清單：「原始檔名」與「更改檔名」，選取與捲動同步。
- **更改檔名欄可編輯（單筆）**：點擊該列任何位置（含檔名右側空白處）即進入編輯模式並全選該筆；兩個清單都只能單選；輸入框內不支援文字拖曳；Enter 確認並移到下一列，Esc 還原成原檔名。按工具列或選單的任何功能（改檔名、回復、標籤、批次轉換等）都會先離開編輯模式，回到一般檢視。
- **改檔名**：僅對「原始檔名 ≠ 更改檔名」的檔案實際改名；失敗的檔案會彙整提示，其餘照改。
- **回復**：有任何異動就可按。預覽欄有尚未執行的更改時，先把這些預覽還原成原檔名；沒有時才還原最近一次實際改名的批次（可連續多次）。切換目錄、改過濾或重新整理後，舊的改名紀錄會清除，回復按鈕只在目前清單有異動時才亮。
- **檔名格式下拉（範本驅動）**：選取即套用到預覽欄（全部檔案）；切換目錄後會自動以目前格式重算，尚未選過時自動選第一項。
  - 預設格式（來自舊版 `WhatName.ini` 的 `[ChgFF]`；新安裝另加 `%O - %T`、`%O %T (%A)` 兩筆，既有使用者的格式清單需自行在「設定」新增）：Title `%T`、No. and Title `%N %T`、No. - Title `%N - %T`、Artist - No - Title `%A - %N - %T`、Track為首簡單表示 `%N Track%I`、Various Artists `%N %T (%A)`、不預設（空範本 = 不改檔名）。
  - 範本記號：`%T` 曲目、`%A` 作者、`%L` 專輯、`%Y` 年份、`%G` 分類、`%C` 備註(前 30 字)、`%N` 編號(兩位數)、`%n` 編號(原樣)、`%I` 清單流水號(從 1 起)、`%O` 原檔名開頭的數字（如 602）、`%F` 原檔名（不含副檔名）。只用 `%O`/`%F` 的格式不需 Tag，也可套用在非音樂檔；原檔名沒有數字開頭時 `%O` 無資料，該檔保留原檔名。
  - 清單最後的「設定」可開啟格式編輯器（Title / Format 兩欄，可新增、修改、刪除），關閉時存檔。
  - 與舊版不同：Tag 缺欄位導致記號沒被替換（例如沒有曲目卻用 `%T`）時，保留原檔名，不會產生 `%T.mp3`。
- **記住上次狀態**：離開時存下目前目錄、過濾選項、檔名格式，下次啟動還原。起始目錄優先順序：命令列參數 > 上次目錄 > 程式所在目錄 > `C:\`。設定存於 `%AppData%\Uni2Tag\settings.json`，格式清單存於同資料夾的 `Uni2Tag.ini`（UTF-8）；由舊名稱 WhatName 改名而來，第一次啟動會自動把 `%AppData%\WhatName` 的 settings.json 與 WhatName.ini 複製過來（舊資料夾保留）。啟動時還原的格式只會選取、不會立刻套用到預覽（避免一開啟就有未儲存的更改）；之後切換目錄或重新選格式才套用。
- **錯誤處理**：未處理的例外會顯示訊息，並寫入 `%AppData%\Uni2Tag\error.log`，程式不會無聲關閉。
- 「更改檔名」右鍵選單：複製到剪貼簿、從剪貼簿貼上、移除副檔名、增加副檔名、繁體 -> 簡體、簡體 -> 繁體（只轉換檔名，副檔名不變）。
- 「功能」選單：重新整理、舊標籤編碼、剪貼簿簡字轉繁字、以 Tag 命名（以目前格式套用到全部檔案）、檔名簡↔繁、單字首字大寫、移除前方編號。
- 右鍵與「功能」選單的批次功能一律作用在清單中的全部檔案，不看目前選取的列（同舊版）；只有「更改檔名」欄的編輯是單筆。

### Tag 編輯器（工具列「標籤」）
- 版面對齊原版：左側檔案清單（Filename / Bitrate / Time）加「命令列」群組（復原、取消、確定），右側欄位表單；編號靠右、年與分類同一列、作者 / 專輯 / 分類為可編輯下拉（列出這批檔案已有的值）；專輯作者、碟號、作曲家、版權是新版加的欄位，排在備註下方。Bitrate 欄對 VBR 的 MP3 會在數字後加 `+`（平均位元率；只認 Xing / VBRI 標頭，CBR 常見的 Info 標頭不標示，其他格式也不標示）。
- **欄位連動（原版曲目前的 `*` 的新表達）**：每個欄位右側有連結圖示開關。亮起（藍底、兩環扣住）＝連動：在任一首改這個欄位，同一批全部檔案一起改；關閉（灰色、兩環分開）＝只改這一首。預設連動：作者、專輯作者、專輯、年、分類、碟數、作曲家、版權；預設只改這一首（可自行開啟連動）：碟號、備註。曲目、編號沒有連動開關，永遠只改這一首（全部檔案變成同一個曲目 / 編號沒有意義；批次請用「批次功能」的依序填編號、以檔名填曲目），設定檔裡的舊記錄也會被忽略。只有使用者實際編輯才會連動，切換檔案不會；載入時各檔案值不同也維持顯示該首自己的值（改了才一起覆蓋）。ID3v1 頁的開關與 ID3v2 頁同名欄位共用（v1 的曲目、編號同樣沒有開關）。開關狀態會記住（settings.json 的 `TagLinks`）。誤改整批可按「復原」。已用 UI 自動化驗證：連動欄位同步、不連動欄位不動、關閉連動後不再同步、設定寫入。
- **ID3v1 / ID3v2 分頁**（所有檔案都是 MP3 時）：上方「ID3v1」「ID3v2」核取方塊決定存檔時是否寫入該 Tag：沒勾選的 Tag，其編輯頁會隱藏（不給編輯），存檔時從檔案移除該 Tag；重新勾選頁面會回來，已編輯的內容保留；兩個都沒勾就沒有頁面，存檔會移除兩種 Tag。檔案裡的 APE Tag（有些 MP3 同時帶有）不受影響。ID3v1 預設只在檔案原本有時才勾選，ID3v2 預設勾選。兩個分頁分開編輯：ID3v2 頁是完整欄位（UTF-8）；ID3v1 頁依規格限制曲目 / 作者 / 專輯 30 字、備註 28 字，分類只能選標準分類清單。沒有 ID3v2 的舊檔，ID3v2 頁會預填 ID3v1 的內容（已做舊編碼修正）。ID3v1 欄位含中文時，依「寫入編碼」處理：預設 Latin-1 無法存中文，頁面顯示紅字提醒，存檔時該檔的 ID3v1 會被移除並在結果訊息中列出；改選 GBK（簡體）或 Big5（繁體）則把中文以舊式位元組寫入 ID3v1（早年中文播放器的做法，給舊播放器讀；新播放器請讀 ID3v2）。欄位長度以位元組計，會在字元邊界截斷（曲目 / 作者 / 專輯 30 位元組，有編號時備註 28）；有字元無法以所選編碼表示（例如 Big5 放簡體字）時一樣移除並提醒。選擇會記住，存於 settings.json 的 `Id3v1WriteEncoding`；「全部檔案：由 ID3v2 複製到 ID3v1」可一次填好（超過長度會截斷）。混有 FLAC、M4A 等其他格式時，不顯示核取方塊與 ID3v1 頁，維持單一「Tag」頁。批次功能（填編號、以檔名填曲目等）只作用在 ID3v2 頁，「全部欄位繁↔簡」則兩頁都轉換。已用合成 MP3 驗證 v1 / v2 同時寫入、只寫其一、全部移除與含中文時的處理，以及 GBK / Big5 寫入後位元組正確、可由「舊標籤編碼」讀回（含長欄位截斷）；尚未用真實舊播放器實測。
- 欄位：編號、碟號 / 總碟數、曲目、作者、專輯作者、專輯、年、分類、備註、作曲家、版權；檔案清單顯示檔名 / Bitrate / 時間。
- 批次功能：依順序填編號、全部欄位繁↔簡、以檔名填曲目（含消去前 N 字元：對話框即時預覽前 3 個檔案的結果；單字首字大寫）、複製 / 貼上全部 Tag。
- 搜尋：選單列「搜尋 → Google 搜尋」，用目前畫面上的演出者 + 曲目 + 專輯（含未存檔修改）以預設瀏覽器搜尋。
- 確定 → 寫入檔案；取消 → 放棄；復原 → 還原成開啟時的內容。
- **舊標籤中文亂碼修正**：早年 MP3 常把 GBK / Big5 位元組塞進標示為 Latin-1 的欄位（ID3v1、ID3v2 encoding=0）。讀取時以標準 Latin-1 取回原始位元組，再依序嘗試 UTF-8、GBK、Big5 重新解碼；已是正確 Unicode 的標籤不受影響，西歐重音字（Zoë、Café）會保留。
  - 「功能 → 舊標籤編碼」可選自動偵測 / GBK(簡體) / Big5(繁體)，設定會被記住。自動偵測以常用字命中數與位元組分布判斷，過短的標題偶爾可能判錯，此時請手動指定。
  - 此修正同時作用於檔名格式預覽與 Tag 編輯器。
- **存檔進度**：按「確定」後在背景寫入，視窗底部顯示「寫入中 N / 總數　檔名」與進度條（超過 0.3 秒才浮現）；寫入中編輯區鎖定，「取消」變「中止」（做完手上這一首就停，已寫入的不會回復），寫入中不可關閉視窗。
- **存檔一律寫入 UTF-8（ID3v2.4）**：用 Tag 編輯器存一次，舊式編碼的檔案就轉為現代編碼。標籤含中文等非 Latin-1 字元時，會移除檔案尾端的 ID3v1（ID3v1 只能存 Latin-1，寫入會變成 `?`）。

### 進階欄位：專輯作者、碟號
- 專輯作者（Album Artist）、碟號與總碟數，MP3 / FLAC / Ogg / Opus / M4A 都可讀寫（ID3 TPE2 與 TPOS、Vorbis ALBUMARTIST 與 DISCNUMBER / DISCTOTAL、MP4 aART 與 disk）。留空或 0 表示未設定，存檔時會清除該欄位。「全部欄位繁↔簡」也會轉換專輯作者。已用手工合成檔對四種格式驗證寫入、讀回、清除；尚未用真實檔案實測。
- 檔名格式範本尚未加入對應記號（目前沒有 %B 專輯作者、%D 碟號之類）。

### 格式分派（Tag 讀寫架構）
- TagService 開檔後依 TagLib 檔案型別挑選 ITagHandler（Services\Tags\），各格式自己決定欄位對應、舊編碼修正與寫入細節；新增格式只要加一個處理器並登記在 TagService.Handlers。GenericTagHandler 是後備。Services\Tags\FlacTagHandler...
- 目前專屬處理器：Id3TagHandler（MP3：ID3v1 / ID3v2）、FlacTagHandler（FLAC：Vorbis Comment）、OggTagHandler（.ogg / .oga / .opus：Vorbis Comment）；FLAC 與 Ogg 共用 `XiphTagHandler`、`Mp4TagHandler`（.m4a / .m4b：iTunes atoms）、`ApeTagHandler`（.ape / .mpc：APE Tag）。其他格式（WMA 等）暫由 GenericTagHandler 處理。
- **FLAC**：讀寫 Vorbis Comment（UTF-8），欄位 TITLE / ARTIST / ALBUM / DATE / GENRE / COMMENT / COMPOSER / COPYRIGHT / TRACKNUMBER；因為規格本來就是 UTF-8，不做 GBK / Big5 修正，也沒有 ID3v1 要處理；檔頭若另夾 ID3v2 則不更動。目前以合成的最小 FLAC 檔驗證過讀寫與重複存檔，尚未用真實 FLAC 實測。多位演出者以單一字串存放（不拆多值）。
- **Ogg Vorbis / Opus**：與 FLAC 同一套 Vorbis Comment 欄位對照與 UTF-8 規則，由同一個 Xiph 基底處理。目前以手工組出的最小 Opus 與 Vorbis 檔驗證（開檔、寫入、讀回、重複存檔、檔內為 UTF-8），尚未用真實檔案實測；Opus 的 R128 增益、封面圖（METADATA_BLOCK_PICTURE）尚未處理。
- **APE / MPC**：讀寫 APEv2 Tag（UTF-8），專輯作者、碟號也支援。有 APE Tag 時不做 GBK / Big5 修正；檔尾若另帶 ID3v1，含中文時會移除（驗證時 ID3v1 確實被移除）；少數只有 ID3 的舊 .mpc 視同 MP3 處理並做舊編碼修正。以手工組出的最小 .mpc（SV7）與 .ape（3.99 以上檔頭）驗證寫入、讀回、清除、重複存檔，尚未用真實檔案實測。WavPack（.wv）同為 APE Tag，但未列入支援清單。
- **MP4（.m4a / .m4b）**：讀寫 iTunes atoms（曲名 ©nam、演出者 ©ART、專輯 ©alb、年 ©day、分類 ©gen、備註 ©cmt、作曲 ©wrt、版權 cprt、曲目 trkn），文字為 UTF-8，不做 GBK / Big5 修正。目前以手工組出的最小 m4a 驗證（開檔、寫入、讀回、重複存檔），尚未用真實檔案實測；封面（covr）、Album Artist（aART）、碟號（disk）、自訂 ---- atom 尚未處理。.mp4 影片檔不列入音訊副檔名。

## 尚未移植
- APE / OGG / M4A 的分頁式 Tag 編輯（目前以單一表單編輯，由 TagLib 自動對應格式）
- 其餘待辦見 [Task.md](Task.md)；設定頁、語系檔、M3U / XML / HTML 輸出、AMG / Cddb 貼上等舊版功能已決定不做。

## 已知差異
- 清單空白處沒有延伸格線；目錄樹連接線已是 1 像素點線（依螢幕 DPI 調整線寬），沒有子資料夾的節點不顯示 +（展開節點時才逐一偵測子資料夾，略過隱藏 / 系統資料夾）；選取列文字固定為反白色。

## 專案結構
```
Uni2Tag/
  App.xaml                    Classic 主題
  MainWindow.xaml(.cs)        主視窗
  TagEditorWindow.xaml(.cs)   Tag 編輯器
  Controls/                   GlyphButton（工具列按鈕）、IsLastItemConverter（樹狀虛線）
  MainWindow.Archive.cs       壓縮檔節點、提示列、輸出
  ArchiveDialogs.cs           進度視窗、輸出資料夾對話框
  FormatSetupWindow.xaml(.cs) 檔名格式編輯器
  Services/                   ArchiveService（壓縮檔解壓 / 輸出）、TagService、Tags/（ITagHandler、Id3 / Flac / Generic 處理器）、LegacyTextDecoder、ChineseConverter、ShellIcons、FileItem、AudioTagInfo、AppSettings、FilenameFormats
  Assets/                     從舊版 dfm 抽出的工具列圖示與程式圖示
  tests/Uni2Tag.Tests/        單元測試（xUnit；dotnet test tests/Uni2Tag.Tests）
  README.md / Task.md         功能說明 / 待辦清單
```

## 維護約定
- 新增或變更功能時，同步更新本文件的「目前功能」與「尚未移植」，並在 Task.md 勾選完成項目。
- 檔案編碼 UTF-8（無 BOM）、換行 CRLF。
- 核心邏輯（檔名範本、Tag 讀寫、編碼偵測、繁簡轉換）有單元測試，修改後請執行 `dotnet test tests/Uni2Tag.Tests`。
