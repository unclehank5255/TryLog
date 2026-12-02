using System;
using System.Security.Cryptography;
using System.Text;

namespace TryLog.Service
{
    /// <summary>
    /// 產生信件連結用的一次性權杖，並算出要存進資料庫的雜湊。
    /// 資料庫只存雜湊，外洩時也拿不到能用的連結。
    /// </summary>
    public static class TokenHelper
    {
        /// <summary>產生一個 32 bytes 的隨機權杖，回傳可以直接放進網址的字串。</summary>
        public static string CreateToken()
        {
            byte[] bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            // 一般 Base64 的 + / = 放進網址會被弄壞
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>算出權杖的 SHA-256 雜湊（64 個小寫十六進位字元），資料庫只存這個。</summary>
        public static string Hash(string token)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(token ?? string.Empty));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                {
                    sb.Append(b.ToString("x2"));
                }
                return sb.ToString();
            }
        }
    }
}
