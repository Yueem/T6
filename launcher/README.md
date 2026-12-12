# 第六大陸玩家啟動器

Windows 10 22H2 / Windows 11（64 位元）的非官方測試版。啟動器可直接下載指定的 360 極速瀏覽器 13.5.2036.0。

1. 開啟 `T6Launcher.exe`。還沒裝瀏覽器時，先開啟「設定」，再按「下載指定瀏覽器」。啟動器會直接從 360 下載並驗證安裝程式。完成後按「開始安裝」，依照 Windows 和安裝程式的提示操作。安裝時可保留原本的預設瀏覽器。下載時會顯示進度條、已下載量與下載速度，也可取消。安裝檔會存到啟動器所在的資料夾，設定內會顯示可複製的儲存位置，下載完成後可以開啟安裝檔資料夾。若連線逾時，請重試或按「用瀏覽器下載」。
2. 安裝程式關閉後，啟動器會嘗試自動尋找瀏覽器。也可以手動按「重新偵測」。設定內會顯示已找到的瀏覽器位置，並可開啟所在資料夾。如果找不到，按「手動選擇」，選取已安裝的 `360Chrome\Chrome\Application\360chrome.exe`，或同資料夾中的 `360cse.exe`。
3. 按「設定 Flash」。啟動器會從本儲存庫的固定版本下載並驗證檔案，放進瀏覽器對應的 `components\ppflash` 資料夾。
4. 可按「重新測試連線」比較各入口的 HTTP 回應時間。選擇遊戲入口並按「開始遊戲」。之後可直接回到這個畫面啟動遊戲。

舊版瀏覽器和 Flash 已停止安全更新。請只用它們開啟遊戲，並保留 Windows 防護。啟動器會要求瀏覽器使用獨立的使用者資料目錄，是否生效仍需在指定版本上實測。

如果設定時表示已有未通過驗證的 Flash，請先關閉遊戲瀏覽器並備份錯誤訊息中列出的版本資料夾。將該版本資料夾移出後，可以再執行設定。

## 建置 Windows 測試版

在儲存庫根目錄使用 .NET 10 SDK：

```sh
dotnet publish launcher/T6Launcher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist/launcher
```

發布目錄中的 `T6Launcher.exe` 內含 .NET 執行階段。瀏覽器與 Flash 由玩家第一次使用時個別取得。
