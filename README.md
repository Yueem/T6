# 🎮 第六大陸 T6 啟動器

> [!TIP]
> **📥 [前往最新發佈頁下載 Windows 安裝檔](https://github.com/Yueem/T6/releases/latest)**
>
> 在發佈說明開頭點選 Windows 安裝檔連結。[查看所有版本](https://github.com/Yueem/T6/releases)

<p align="center">
  <img src="launcher/Assets/Logo.png" width="320" alt="第六大陸遊戲標誌">
</p>

《第六大陸》（This6／T6）的非官方玩家啟動器，適用於 **Windows 10 22H2 或 Windows 11（64 位元）**。啟動器會準備遊戲需要的 360Chrome 與 Flash，並在進遊戲前自動測試五條線路。

## 🚀 安裝與開始遊戲

1. **下載並安裝**。從[最新發佈頁](https://github.com/Yueem/T6/releases/latest)下載安裝檔。閱讀 360Chrome 與 Flash 的使用說明後，選擇安裝位置和語言。首次安裝預設繁體中文，也可選簡體中文。
2. **開啟啟動器**。輸入宅基地帳密後按「開始遊戲」，或按「直接進入遊戲」並在遊戲內手動登入。
3. **等待啟動器選線**。第一次會先準備遊戲瀏覽器與 Flash。環境就緒後，啟動器會自動測速並開啟選出的線路。

## 🎯 遊戲線路

按「開始遊戲」或「直接進入遊戲」後，啟動器會測試下列五個網域，優先比較連線成功次數，再比較延遲中位數。選好線路後才會開啟遊戲。

| 線路 | 測速網域 |
| --- | --- |
| 第六大陸 | `a.center.this6.com` |
| 移動入口 T1 | `t1.7juju.com` |
| 移動入口 T6 | `t6.7juju.com` |
| 海外入口 HK | `hk.7juju.com` |
| 移動入口 T2 | `t2.7juju.com` |

若要手動選線，請先登入宅基地，再從會員頁點選對應入口。 [宅基地登入頁](http://www.zhaijidi.com/)

## 🖼️ 登入畫面

![第六大陸登入轉接頁，顯示登入進度、立即登入和手動登入入口](docs/images/login-preview.png)

登入轉接頁會顯示表單送出進度，也可從這裡前往宅基地手動登入。

## 💬 常見問題

<details>
<summary><strong>360Chrome 出現「停用」提示</strong></summary>

要保留登入後自動跳轉，請按提示右上角的「×」。若已按「停用」，登入宅基地後仍可從會員頁手動選線路。

</details>

<details>
<summary><strong>Flash 下載或驗證失敗</strong></summary>

下載專案提供的 [`ppflash.zip`](ppflash.zip)，放在啟動器旁，或在失敗提示中選擇本機 ZIP。

</details>

<details>
<summary><strong>Windows 封鎖安裝檔</strong></summary>

到發佈頁核對版本、SHA-256 與簽章狀態。尚未簽章的版本可能會被 Smart App Control 封鎖。 [最新發佈頁](https://github.com/Yueem/T6/releases/latest)

</details>

## 🔄 更新與解除安裝

- **更新**。完全關閉啟動器與遊戲瀏覽器，再將新版安裝到原本的位置。
- **解除安裝**。從 Windows「已安裝的應用程式」移除，或開啟安裝資料夾內的 `Uninstall.exe`。可在解除安裝時選擇是否一併刪除已儲存的帳密。

## 🛠️ 原始碼與建置

- [啟動器原始碼與建置說明](launcher/README.md)
- [Windows 安裝程式原始碼](installer/Installer.nsi)

<details>
<summary>手動準備的檔案</summary>

- [360 極速瀏覽器 13.5.2036.0 官方安裝檔](https://down.360safe.com/cse/360cse_13.5.2036.0.exe)
- [專案提供的 Flash 播放元件](ppflash.zip)

</details>

《第六大陸》由廣州左右軟體技術有限公司開發。遊戲使用舊版瀏覽器與 Flash，宅基地登入表單透過 HTTP 傳送。
