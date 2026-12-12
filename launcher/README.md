# 第六大陸玩家啟動器

Windows 10 22H2 / Windows 11（64 位元）的非官方測試版。啟動器可直接下載指定的 360 極速瀏覽器 13.5.2036.0。

1. 開啟 `T6Launcher.exe`，選擇遊戲入口，再按「開始遊戲」。
2. 第一次使用時，啟動器會下載並驗證缺少的元件。如果出現 Windows 或 360 安裝視窗，依照畫面提示完成安裝。找到瀏覽器後，啟動器會接著配置 Flash 並開啟選好的入口。
3. 遊戲環境完整時，按「開始遊戲」會直接開啟選好的入口。

下載途中會顯示進度條、下載量與速度。360 安裝檔存到啟動器所在的資料夾。如果 360 安裝視窗仍開著，完成後再按一次「開始遊戲」。在「設定」可查看瀏覽器和安裝檔的位置，也可重新偵測、手動選擇瀏覽器或改用瀏覽器下載安裝檔。

可按「重新測試連線」比較各入口的 HTTP 回應時間。

舊版瀏覽器和 Flash 已停止安全更新。請只用它們開啟遊戲，並保留 Windows 防護。啟動器會要求瀏覽器使用獨立的使用者資料目錄，是否生效仍需在指定版本上實測。

如果設定時表示已有未通過驗證的 Flash，請先關閉遊戲瀏覽器並備份錯誤訊息中列出的版本資料夾。將該版本資料夾移出後，可以再執行設定。

## 建置 Windows 測試版

在儲存庫根目錄使用 .NET 10 SDK：

```sh
dotnet publish launcher/T6Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist/launcher
```

發布目錄中的 `T6Launcher.exe` 內含 .NET 執行階段。瀏覽器與 Flash 由玩家第一次使用時個別取得。
