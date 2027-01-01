# TryLog

> Find your goal, try your habit.

TryLog 是一個把「養成習慣」當成小實驗的網站：設一個目標，選一個方法試一段時間，每天記一下，試完再決定要留下還是換掉。

大部分習慣 App 只問「今天有沒有做到」。做不到的時候，你只會看到一排斷掉的紀錄，不知道是方法不適合，還是別的原因。TryLog 把**方法**也記下來，讓你看得出哪個方法對自己有用。

這是我的個人作品集專案。

## 怎麼用

| 頁面 | 做什麼 |
|---|---|
| **Goal** | 設目標和頻率（每天、一週幾天、指定星期幾），每天記做到、沒做到或跳過，可以加心得和照片 |
| **Try** | 幫目標選一個方法，試固定的一段時間，試完評估有沒有用 |
| **Log** | 每個目標試過的方法、結果和每天的紀錄 |
| **Trends** | 從全部紀錄看自己的規律：心情、休息、星期幾，還有用方法前後的差別 |

**Goal**：每天記一下，看這週做得怎樣

![Goal 頁：五個目標和本週的打卡紀錄](.github/images/goal.jpg)

**Try**：正在試的方法，試完就評估

![Try 頁：等待評估、進行中和沿用中的方法](.github/images/try.jpg)

**Trends**：從紀錄看出自己的規律

![Trends 頁：心情、星期幾、休息和方法對成功率的影響](.github/images/trends.jpg)

截圖裡是示範資料。

其他功能：

- Email 註冊（要驗證信箱）、忘記密碼、用 Google 帳戶登入
- 打卡照片，存檔前先用 Azure AI Content Safety 檢查
- 瀏覽器推播提醒，也可以把提醒匯出成行事曆檔（.ics）
- Log 和 Trends 可以匯出成報告，列印或存成 PDF
- 深色模式、手機版面、每個使用者自己的時區

## 使用技術

| 項目 | 使用 |
|---|---|
| 後端 | C#、ASP.NET MVC5（.NET Framework 4.8.1） |
| 資料庫 | SQL Server、Entity Framework 6（Code First Migrations） |
| 前端 | Razor View、自己寫的 CSS 和 JavaScript，沒有用 Bootstrap 或前端框架 |
| 登入 | FormsAuthentication、OWIN（只用在 Google 登入） |
| 排程和通知 | Hangfire、Web Push |
| 照片檢查 | Azure AI Content Safety |

## 幾個設計重點

**「今天」用使用者的時區算**
時間都存 UTC，「今天是哪一天」再用使用者的時區換算，不用伺服器時間。改時區從隔天才生效，當天的打卡日期才不會跳動。
→ [`TimeZoneHelper.cs`](TryLog/Service/TimeZoneHelper.cs)

**方法的狀態不存，用算的**
還沒開始、進行中、待評估、沿用中、暫停，都從日期和評估結果算出來，不會有狀態跟日期對不上的問題。只有推算不出來的事才存，例如使用者哪天決定不再沿用。
→ [`GoalCalendar.cs`](TryLog/Service/GoalCalendar.cs)

**改頻率不影響過去的成績**
每次修改都新增一筆有生效日的設定，不覆蓋舊的，以前那幾週還是用當時的標準算。
→ [`GoalSchedule.cs`](TryLog/Models/GoalSchedule.cs)

**打卡規則只寫一份**
哪天可以補、哪天已經鎖住，畫面和存檔用同一套規則。前端負責顯示，真正擋下來的是後端。
→ [`CheckInRules.cs`](TryLog/Service/CheckInRules.cs)

**兩種登入方式，同一張登入票**
OWIN 只負責跳去 Google 再帶著身分回來，最後跟密碼登入一樣發 FormsAuthentication 票。每個請求都會比對票裡的 SecurityStamp，所以改密碼後，其他裝置會被登出。
→ [`Startup.cs`](TryLog/Startup.cs)、[`AuthService.cs`](TryLog/Service/AuthService.cs)

**防止帳號被搶先註冊**
如果有人先用你的 Email 註冊但沒驗證，你用 Google 登入時會刪掉那個帳號再建新的，不會合併進去。
→ [`AccountController.cs`](TryLog/Controllers/AccountController.cs)

## 在本機執行

需要 Windows、SQL Server（Express 就可以），以及支援 `.slnx` 的 Visual Studio，並安裝「ASP.NET 與網頁程式開發」工作負載。

1. 下載專案，用 Visual Studio 打開 `TryLog.slnx`，還原 NuGet 套件。
2. 在 `TryLog` 資料夾裡，把 `ConnectionStrings.example.config` 複製成 `ConnectionStrings.config`，填入自己的資料庫連線。
3. 同一個資料夾裡，把 `AppSecrets.example.config` 複製成 `AppSecrets.config`。
4. 在「套件管理器主控台」執行 `Update-Database`，建立資料表。
5. 按 F5，網站會開在 `https://localhost:44336`。

`AppSecrets.config` 的設定可以先留空，網站照樣能開，只是少了對應的功能：

| 設定 | 沒填的話 |
|---|---|
| `Google:*` | 不能用 Google 登入，密碼登入正常。要填的話，Google 後台的重新導向網址是 `https://localhost:44336/signin-google` |
| `Smtp:User`、`Smtp:Password` | 信不會寄出，會存成 `App_Data/mail` 裡的 `.eml` 檔，打開就能點驗證連結 |
| `ContentSafety:*` | 不能上傳照片 |
| `WebPush:*` | 不能用瀏覽器推播 |

這兩個設定檔都不進版控，請不要把密碼或金鑰 commit 上去。

## 專案結構

```text
TryLog/
├─ Controllers/   接收請求、檢查權限
├─ Service/       規則和計算（時區、打卡、方法狀態、Trends）
├─ Models/        資料表
├─ Migrations/    資料庫版本
├─ ViewModels/    每個畫面要的資料
├─ Views/         Razor 畫面
├─ Content/       CSS、圖示
└─ Scripts/       JavaScript
```

## 想法來源

- 《Tiny Experiments》，Anne-Laure Le Cunff：把改變當成一次次小實驗
- 《G-PDCA勉強術》，石川和男：在 PDCA 前面加上目標

TryLog 只參考書中的方法，跟作者和 Ness Labs 沒有合作關係，也不代表 App 本身經過研究驗證。

## 關於我

我是 Hank，正在找後端工程師的工作，主要使用 C# 和 ASP.NET。
TryLog 由我設計和開發，過程中用 AI 協助寫程式。

- GitHub：[unclehank5255](https://github.com/unclehank5255)
- Email：[hankwang0129@gmail.com](mailto:hankwang0129@gmail.com)

## 授權

作品集專案，保留所有權利。歡迎閱讀程式碼，如果想使用或改作，請先跟我聯絡。

### 第三方素材

**圖示**：部分圖示來自 [Phosphor Icons](https://phosphoricons.com/)（Bold），以 MIT 授權使用。

<details>
<summary>Phosphor Icons 授權全文</summary>

```text
MIT License

Copyright (c) 2023 Phosphor Icons

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

</details>

**Google 標誌**：Google 和 G 標誌是 Google LLC 的商標，只用在「使用 Google 帳戶繼續」按鈕上。
