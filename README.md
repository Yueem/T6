# 第六大陸 T6 啟動器

**[前往最新發佈頁下載 Windows 安裝檔](https://github.com/Yueem/T6/releases/latest)** · [查看歷史版本](https://github.com/Yueem/T6/releases)

在發佈說明的「下載與更新」段落點選安裝檔，即可下載 `T6Launcher-v…-Setup-win-x64.exe`。發佈頁也有版本更新說明和檔案的 SHA-256。

本專案是《第六大陸》（This6／T6）的非官方玩家啟動器，適用於 **Windows 10 22H2 或 Windows 11（64 位元）**。它會協助準備遊戲需要的 360Chrome 與 Flash，並在開啟遊戲前測試五條線路。

![第六大陸遊戲畫面](https://github.com/Yueem/T6/assets/116643627/ebc95759-ae61-4ecc-a0b8-d0c918f6cee5)

## 安裝與開始遊戲

1. 從[最新發佈頁](https://github.com/Yueem/T6/releases/latest)下載並執行 Windows 安裝檔。
2. 閱讀 360Chrome 與 Flash 的使用說明，再選擇安裝位置和啟動器語言。首次安裝預設為繁體中文，也可選簡體中文。
3. 安裝後開啟啟動器。若要自動登入宅基地，輸入帳密後按「開始遊戲」。若想在遊戲內手動登入，按「直接進入遊戲」。
4. 第一次啟動遊戲時，啟動器會準備瀏覽器與 Flash。環境就緒後會自動測速，再開啟選出的線路。

## 常見問題

- **看到 360Chrome 的「停用」提示**。若要保留登入後的自動跳轉，請按提示右上角的「×」關閉視窗。若已按「停用」，登入宅基地後仍可從會員頁手動選線路。
- **下載或驗證 Flash 失敗**。可下載專案提供的 [`ppflash.zip`](https://github.com/Yueem/T6/blob/main/ppflash.zip)，將 ZIP 放在啟動器旁，或在失敗提示中選擇本機 ZIP。
- **Windows 封鎖安裝檔**。請到發佈頁核對版本與 SHA-256，並查看該版的簽章狀態。尚未簽章的版本可能會被 Smart App Control 封鎖。 [最新發佈頁](https://github.com/Yueem/T6/releases/latest)

## 更新與解除安裝

更新前先完全關閉啟動器與遊戲瀏覽器，再下載新版，安裝到原本的位置。要解除安裝，可使用 Windows 的「已安裝的應用程式」，或開啟安裝資料夾內的 `Uninstall.exe`。畫面上可選擇是否一併刪除已儲存的帳密。

## 原始碼與建置

- [啟動器原始碼與建置說明](launcher/README.md)
- [Windows 安裝程式原始碼](installer/Installer.nsi)

<details>
<summary>手動準備的檔案</summary>

- [360 極速瀏覽器 13.5.2036.0 官方安裝檔](https://down.360safe.com/cse/360cse_13.5.2036.0.exe)
- [專案提供的 Flash 播放元件 ppflash.zip](https://github.com/Yueem/T6/blob/main/ppflash.zip)

</details>

《第六大陸》由廣州左右軟體技術有限公司開發。遊戲使用舊版瀏覽器與 Flash，宅基地登入表單透過 HTTP 傳送。
