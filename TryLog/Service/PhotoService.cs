using System;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Hosting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TryLog.Service
{
    /// <summary>
    /// 打卡照片：縮小成 JPEG、送 Azure AI Content Safety 檢查、存到 App_Data。
    /// 放在 App_Data 是因為那裡不能用網址直接打開，要經過程式確認是本人才給看。
    /// </summary>
    public class PhotoService
    {
        /// <summary>上傳檔案的上限。前端會先縮過，正常不會碰到。</summary>
        public const int MaxUploadBytes = 3 * 1024 * 1024;

        /// <summary>存檔時長邊最多幾 px。</summary>
        public const int MaxSide = 1280;

        // 太大的圖解開會吃光記憶體，先看尺寸擋掉
        private const int MaxSourceSide = 12000;

        // 嚴重度 0 安全、2 輕微、4 中等、6 嚴重；中等以上擋下（12/6 決定）
        private const int BlockSeverity = 4;

        private const string ApiVersion = "2024-09-01";

        // HttpClient 要共用，每次 new 會把連線用光
        private static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        private readonly string endpoint = ConfigurationManager.AppSettings["ContentSafety:Endpoint"];
        private readonly string apiKey = ConfigurationManager.AppSettings["ContentSafety:ApiKey"];

        /// <summary>把上傳的圖轉正、縮到長邊 1280px、轉成 JPEG；不是圖片時丟 ArgumentException。</summary>
        public static byte[] Shrink(Stream input)
        {
            using (Image source = Image.FromStream(input, true, true))
            {
                if (source.Width > MaxSourceSide || source.Height > MaxSourceSide)
                {
                    throw new ArgumentException("圖片太大");
                }
                RotateByExif(source);

                double scale = Math.Min(1.0, (double)MaxSide / Math.Max(source.Width, source.Height));
                int width = Math.Max(1, (int)Math.Round(source.Width * scale));
                int height = Math.Max(1, (int)Math.Round(source.Height * scale));

                // 畫到新的圖上，原本的 EXIF（含拍攝地點）就不會跟著存下來
                using (var bitmap = new Bitmap(width, height))
                using (Graphics g = Graphics.FromImage(bitmap))
                using (var output = new MemoryStream())
                using (var parameters = new EncoderParameters(1))
                {
                    // PNG 的透明背景轉 JPEG 會變黑，先鋪白
                    g.Clear(Color.White);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(source, 0, 0, width, height);

                    ImageCodecInfo jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);
                    bitmap.Save(output, jpeg, parameters);
                    return output.ToArray();
                }
            }
        }

        /// <summary>送 Content Safety 檢查；沒設金鑰、額度用完或連不上都算 Unavailable。</summary>
        public async Task<PhotoCheck> CheckAsync(byte[] jpeg)
        {
            if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(apiKey))
            {
                return PhotoCheck.Unavailable;
            }

            string url = endpoint.TrimEnd('/') + "/contentsafety/image:analyze?api-version=" + ApiVersion;
            var body = new JObject { ["image"] = new JObject { ["content"] = Convert.ToBase64String(jpeg) } };
            using (var request = new HttpRequestMessage(HttpMethod.Post, url))
            {
                request.Headers.Add("Ocp-Apim-Subscription-Key", apiKey);
                request.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
                try
                {
                    using (HttpResponseMessage response = await http.SendAsync(request))
                    {
                        if (!response.IsSuccessStatusCode)
                        {
                            return PhotoCheck.Unavailable;
                        }
                        var categories = JObject.Parse(await response.Content.ReadAsStringAsync())["categoriesAnalysis"] as JArray;
                        if (categories == null)
                        {
                            return PhotoCheck.Unavailable;
                        }
                        return categories.Any(c => ((int?)c["severity"] ?? 0) >= BlockSeverity) ? PhotoCheck.Blocked : PhotoCheck.Passed;
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
                {
                    return PhotoCheck.Unavailable;
                }
            }
        }

        /// <summary>存成新檔案，回傳要存進 CheckIn.PhotoPath 的相對路徑（使用者 Id/隨機檔名.jpg）。</summary>
        public string Save(int userId, byte[] jpeg)
        {
            string name = Guid.NewGuid().ToString("N") + ".jpg";
            string folder = Path.Combine(Root, userId.ToString());
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name), jpeg);
            return userId + "/" + name;
        }

        /// <summary>相對路徑轉成實際檔案位置；路徑不在照片資料夾裡就回傳 null。</summary>
        public string FullPath(string photoPath)
        {
            string full = Path.GetFullPath(Path.Combine(Root, photoPath.Replace('/', Path.DirectorySeparatorChar)));
            return full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? full : null;
        }

        /// <summary>刪掉照片檔；檔案已經不在就算了。</summary>
        public void Delete(string photoPath)
        {
            string full = FullPath(photoPath);
            try
            {
                if (full != null && File.Exists(full))
                {
                    File.Delete(full);
                }
            }
            catch (IOException)
            {
                // 刪不掉只會留下沒人用的檔案，不影響資料
            }
        }

        /// <summary>刪掉一個使用者的整個照片資料夾；刪不掉只寫錯誤紀錄，不丟例外。</summary>
        public void DeleteUserFolder(int userId)
        {
            if (userId <= 0)
            {
                return;
            }

            try
            {
                string folder = Path.GetFullPath(Path.Combine(Root, userId.ToString(CultureInfo.InvariantCulture)));
                // 路徑算錯的話，會刪到別人的照片，甚至整個 photos
                if (!IsUserFolder(folder, userId))
                {
                    Trace.TraceError("沒有刪除照片資料夾：使用者 {0} 的路徑不對（{1}）", userId, folder);
                    return;
                }
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
            catch (Exception ex)
            {
                // 這時帳號已經刪掉了，丟出去的話使用者會以為沒刪成功
                Trace.TraceError("使用者 {0} 的照片資料夾沒有刪乾淨：{1}", userId, ex);
            }
        }

        private static bool IsUserFolder(string folder, int userId)
        {
            return string.Equals(Path.GetDirectoryName(folder), Root, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(folder) == userId.ToString(CultureInfo.InvariantCulture);
        }

        private static string Root
        {
            get { return Path.GetFullPath(HostingEnvironment.MapPath("~/App_Data/photos")); }
        }

        private static void RotateByExif(Image image)
        {
            const int orientationId = 0x0112;
            if (!image.PropertyIdList.Contains(orientationId))
            {
                return;
            }
            // 手機拍的照片是橫著存、用 EXIF 標方向，不轉的話直的照片會躺著
            switch (image.GetPropertyItem(orientationId).Value[0])
            {
                case 2: image.RotateFlip(RotateFlipType.RotateNoneFlipX); break;
                case 3: image.RotateFlip(RotateFlipType.Rotate180FlipNone); break;
                case 4: image.RotateFlip(RotateFlipType.Rotate180FlipX); break;
                case 5: image.RotateFlip(RotateFlipType.Rotate90FlipX); break;
                case 6: image.RotateFlip(RotateFlipType.Rotate90FlipNone); break;
                case 7: image.RotateFlip(RotateFlipType.Rotate270FlipX); break;
                case 8: image.RotateFlip(RotateFlipType.Rotate270FlipNone); break;
            }
        }
    }

    /// <summary>
    /// 照片檢查的結果。Unavailable 是沒檢查到（沒設金鑰、額度用完、連不上），一樣不存。
    /// </summary>
    public enum PhotoCheck
    {
        Passed,
        Blocked,
        Unavailable
    }
}