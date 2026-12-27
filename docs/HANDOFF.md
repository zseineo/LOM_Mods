# 交接文件

給接手維護這個 repo 的人。照這份可以從一台乾淨的電腦做到：編譯、重建網頁資料、檢查、發布。

- 玩家怎麼安裝、每個 Mod 有什麼功能：[README.md](../README.md)
- 功能規則、存檔格式、網頁寫法規則、常改的表：[SPEC.md](SPEC.md)。改了規則要同步更新它。
- SPEC 裡的「使用者決定／使用者確認」指原作者（專案擁有人）拍板的規則，不是玩家回報。要改之前先弄清楚原因。

## 目前狀態（2026-12-27）

遊戲目前是 **1.0.6001.5**（2026-12-22 更新），repo 的程式與網頁資料做到 **1.0.6001.4**。

| Mod | 版本 | 已發布 | 在 6001.5 的檢查結果（離線） |
|---|---|---|---|
| TimeMachine | 0.9.2 | 是 | **讀檔壞掉**，見下方第 1 項；存檔正常 |
| Cheats | 0.1.0 | 是 | 通過 |
| CombatSpeed | 0.1.0 | 是 | 通過 |
| DialogTweaks | 0.1.0 | 是 | 通過 |
| SaveComments | 0.1.0 | **否** | 通過 |

「通過」只代表用到的遊戲型別、成員和 Harmony 目標都還在，不代表在遊戲內測過。

### 待辦，依優先順序

1. **修時光機讀檔（影響已發布的 0.9.2）**
   - 症狀：在 6001.5 用 F6 或網頁讀檔會丟出 `MissingMethodException: MissionManagerData.UpdateCheckMissions()`。
   - 原因：遊戲把它改成 `UpdateCheckMissions(bool fromLoad = false)`，遊戲自己的讀檔入口都傳 `true`。
   - 修法：`TimeMachine/GameBridge.cs` 的 `Load` 改成 `UpdateCheckMissions(fromLoad: true)`，再重編。
     **只重編不改程式是不夠的**：編得過，但會用預設的 `false`，讀到劇情場景的存檔時會多跑一次「新的一旬」的旗標與時間更新，和遊戲不同。
   - 改完的版本不能在 6001.4 以前的遊戲上讀檔，發布說明要寫最低遊戲版本；SPEC 第 1 節「存讀檔流程」一起更新。
2. **網頁資料更新到 6001.5**：照下方「遊戲更新時」做。已先比對過，事件資料只有一處不同：`S2200/S2200_01` 的時間從「第2年4月上旬」變成「第2年4月上旬～5月中旬」。
3. **發布 SaveComments 0.1.0**：程式已完成，還沒有 Release。
4. **遊戲內實測**，下列項目沒有實測紀錄：
   - TimeMachine 0.9.1 以後的版本，只做過離線檢查
   - TimeMachine 的「江陵」關鍵節點
   - DialogTweaks 的滾輪下一句、F8 自動跳過已讀
   - SaveComments 全部功能
5. **`rebuild_guide.sh` 不會自己建 `preview/`**，全新 clone 直接跑會失敗，目前要先手動 `mkdir`。

### 還沒定案

- 時光機「什麼算不同劇情線」，見 SPEC 的「覆蓋規則」。
- F6 時光機視窗要不要改名。
- 日文、韓文：架構做好了，翻譯一句都還沒有，見 SPEC 的「多語言」。

### 評估過、決定不做

- 跳到沒有存過檔的時間點。
- 把 F7 網頁拆成獨立的 Mod：網頁要讀時光機的存檔，拆過一次又合回來。

## 環境

只在 Windows 上做過。`.sh` 用 Git Bash 執行。

| 需要 | 目前用的版本 | 用途 |
|---|---|---|
| 活俠傳（Steam） | 1.0.6001.5，64 位元 | 編譯時參照遊戲 DLL、抽資料 |
| BepInEx | 6.0.0-be.692 win-x64，裝在遊戲資料夾 | 編譯時參照、執行 Mod |
| .NET SDK | 8.0.404 | 編譯；net48 參考組件由 NuGet 自動下載 |
| Python | 3.12 | 抽資料、產生網頁 |
| ilspycmd | 8.1.1.7464 | 反編譯遊戲 DLL |
| Chrome | 任意新版 | 網頁檢查 |
| GitHub CLI（`gh`） | 任意新版 | 發布 |

```bash
pip install UnityPy==1.25.3 TypeTreeGeneratorAPI==0.0.10 openpyxl==3.1.5
dotnet tool install -g ilspycmd --version 8.1.1.7464
```

遊戲不在 `C:\Program Files (x86)\Steam\steamapps\common\LegendOfMortal` 時：

- 編譯：`dotnet build -c Release "-p:GameDir=D:\你的路徑\LegendOfMortal"`
- `tools/refresh_data.sh`、`tools/rebuild_guide.sh`：改檔案開頭的 `GAME=`

## 第一次建置

在 repo 根目錄的 Git Bash 執行：

```bash
mkdir -p preview
bash tools/refresh_data.sh     # 從遊戲抽資料到 data/，約 2 分鐘
bash tools/rebuild_guide.sh    # 產生算命仙網頁，約 20 秒；會直接裝進遊戲的 plugins 資料夾
for m in TimeMachine Cheats CombatSpeed DialogTweaks SaveComments tools/SaveDump; do (cd $m && dotnet build -c Release); done
```

- `data/` 和 `preview/` 是遊戲文字與產生的檔案，不進 git，**也不要上傳**。
- `refresh_data.sh` 抽「遊戲設定物件」時會印出 4 段 Traceback 和 `errors 6`，6001.4 與 6001.5 都一樣，屬正常。數字變多才要查。

測試自己改的 Mod：關遊戲，把 `<Mod>/bin/Release/LOM_<Mod>.dll` 複製到遊戲的 `BepInEx/plugins/LOM_<Mod>/`，再開遊戲。
只改網頁的話跑 `rebuild_guide.sh`，瀏覽器按 F5 就好。

## 檢查

都不用開遊戲。

**Mod 相容性**：DLL 用到的遊戲型別、成員、Harmony 目標和反射名稱是否都還在。出現 `BAD` 就是壞了。

```bash
G="C:/Program Files (x86)/Steam/steamapps/common/LegendOfMortal"
(cd tools/check/compat && dotnet build -c Release)
tools/check/compat/bin/Release/net8.0/Check.exe "$G/Mortal_Data/Managed" "$G/BepInEx/core" "$G"/BepInEx/plugins/LOM_*/*.dll
```

**時光機存讀檔**：實際呼叫一次存、讀流程。要看到 `create: OK`、`log=past (expect past)`，沒有 `ERR`。

```bash
powershell -ExecutionPolicy Bypass -File tools/check/save_load/bridge.ps1
```

預設測剛編好的 DLL；加 `-Mod <路徑>` 可以測已安裝或已發布的版本。
它不檢查傳給遊戲方法的參數值，所以待辦第 1 項「只重編」的版本也會通過；參數要自己和反編譯的遊戲程式對。

**算命仙網頁**：開所有分頁找 JS 錯誤，並檢查每個條件的寫法，約 10 秒。

```bash
bash tools/check/audit.sh
```

第一行要是 `errors=[]`。可疑寫法列在 `preview/check/audit.txt`，6001.4 的基準是：內部符號 3、重複字 1、要從特定 30、一定成立／不會成立 19、正反可疑 25＋25。
改規則前先另存一份 `audit.txt`，改完用 diff 看多了什麼。

**連上遊戲的狀態**：`tools/check/mock_server.py` 用存檔模擬 Mod 的 API，用法寫在檔案開頭。

## 遊戲更新時

遊戲更新後 Mod 可能直接壞掉，**編譯通過不代表沒問題**。6001.0 和 6001.5 都改了存讀檔流程，原始碼照樣編得過，已發布的版本卻壞了。

1. 對**已安裝和已發布的** DLL 跑上面的「Mod 相容性」和「時光機存讀檔」，不要只測重編的。
2. `bash tools/refresh_data.sh`。舊資料會改名成 `data_old_<時間>`。
3. 比對反編譯結果，重點看 `SaveSystem`、`LoadSlotPanel`、`MissionManagerData`：讀檔步驟有沒有多、少，參數有沒有變。
   `diff -r data_old_<時間>/decomp data/decomp`
4. 看有沒有新的 `StatGroupType` 種類、新的 `CombatEventAction*` 類別，處理方式見 SPEC 第 6 節。
5. `bash tools/rebuild_guide.sh`，再比對事件資料：
   `python -I tools/diff_graph.py data_old_<時間>/graph.json data/graph.json`
   有變的逐項對照手寫條件（`build_graph.py` 的 `TARGETS`、`tools/guides.json`）。
6. `bash tools/check/audit.sh`。
7. 開遊戲實測後再發布。

## 發布

每個 Mod 各自發一個 Release，標成 pre-release。

1. 改 `<Mod>/Plugin.cs` 的 `VERSION` 和 SPEC 開頭的版本表，commit 並 push。
2. 時光機要先跑 `rebuild_guide.sh`，**不要加 `--save`**，那會把你自己的已讀紀錄做進網頁。
3. 編譯後排成下面的結構再壓縮，玩家解壓縮到遊戲資料夾就裝好：

   ```
   BepInEx/plugins/LOM_<Mod>/LOM_<Mod>.dll
   BepInEx/plugins/LOM_TimeMachine/guide/index.html   ← 只有時光機
   BepInEx/plugins/LOM_TimeMachine/strings.tsv        ← 只有時光機
   ```

   後兩個檔案從遊戲的 `BepInEx/plugins/LOM_TimeMachine/` 複製，是 `rebuild_guide.sh` 裝進去的。
   在放 `BepInEx` 的那層執行 `python -m zipfile -c ../LOM_<Mod>_v<版本>.zip BepInEx`。
4. 確認壓縮檔裡沒有自己的使用者名稱、SteamID、存檔路徑。
5. 對壓縮檔裡的 DLL 再跑一次檢查，然後：

   ```bash
   gh release create <Mod>-v<版本> LOM_<Mod>_v<版本>.zip --prerelease --title "<中文名> v<版本>（測試版）" --notes-file notes.md
   ```

   說明的寫法參考 [TimeMachine-v0.9.2](https://github.com/zseineo/LOM_Mods/releases/tag/TimeMachine-v0.9.2)：最低遊戲版本、修了什麼、有沒有在遊戲內測過。

## 不要改的東西

- 各 Mod `Plugin.cs` 的 `GUID`（`zseineo.mortal.*`）：改了玩家的設定檔會全部重置。
- 時光機的存檔位置與檔名、`SaveSlotComments.ini` 的檔名與格式：改了玩家的舊資料會讀不到。

## 查問題

- Mod 完全沒反應：看遊戲資料夾 `BepInEx/LogOutput.log` 的修改時間。沒更新就是 BepInEx 沒載入，先確認裝的是 x64 版。
- 「事件觸發不出來」：先看時光機的 `event_log.txt` 和 `draw_log.csv`，位置與格式見 SPEC 第 3 節。

## 交接時要一起處理的

這些要專案擁有人處理：

- **GitHub repo 權限**：轉移、加協作者，或由接手的人 fork。換網址的話，README、Release 說明裡的連結要一起改。
- **問題回報表單**：網頁右上角連到擁有人的 Google 表單，要移交表單，或換掉 `tools/flowchart_template.html` 裡的連結。
- **程式碼授權**：repo 沒有 LICENSE，接手的人要修改並再發布之前需要先講清楚。
  來自 smilin.net wiki 的內容（`tools/wiki_names.json`、`tools/guides.json` 及網頁中由它們產生的部分）是 CC BY-NC-SA 4.0：要標示來源、不得商用、以相同條款分享。
