# 第六大陸玩家啟動器

Windows 10 22H2 / Windows 11（64 位元）的非官方測試版。啟動器可直接下載指定的 360 極速瀏覽器 13.5.2036.0。

1. 將 ZIP 完整解壓縮到你有寫入權限的資料夾，再開啟其中的 `T6Launcher.exe`。第一次開啟時會在桌面建立「第六大陸」捷徑，之後可透過捷徑開啟。
2. 選擇遊戲入口並按「開始遊戲」。第一次會下載並驗證指定的 360 檔案，將瀏覽器解壓到啟動器旁的 `Browser` 資料夾。啟動器會顯示下載進度與安裝狀態，並配置 Flash。
3. 遊戲環境完整後，直接以遊戲專用瀏覽器開啟所選入口。啟動器不執行 360 原廠安裝精靈，也不變更 Windows 的預設瀏覽器。

瀏覽器安裝檔及 `Browser` 都在 `T6Launcher.exe` 的同一層。可以用「設定」查看路徑。第一次準備瀏覽器使用 Windows 內建的 `tar.exe`。如果下載出錯，可以重新按「開始遊戲」再試。

啟動與重新測試時會比較各入口的 HTTP 回應時間，自動選擇有成功回應且延遲最低的入口。也可以手動選線。若所有入口都測不到，就保留原本的選擇。

可以拖曳視窗邊緣調整大小。遊戲背景與操作面板會一起保持 16:10 的比例，最大化時會保留完整畫面。

舊版瀏覽器和 Flash 已停止安全更新。請只用它們開啟遊戲，並保留 Windows 防護。啟動器會要求瀏覽器使用獨立的使用者資料目錄，是否生效仍需在指定版本上實測。

如果設定時表示已有未通過驗證的 Flash，請先關閉遊戲瀏覽器並備份錯誤訊息中列出的版本資料夾。將該版本資料夾移出後，可以再執行設定。

## 建置 Windows 測試版

在儲存庫根目錄使用 .NET 10 SDK：

```sh
dotnet publish launcher/T6Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist/launcher
```

發布目錄中的 `T6Launcher.exe` 內含 .NET 執行階段。瀏覽器與 Flash 由玩家第一次使用時個別取得。
