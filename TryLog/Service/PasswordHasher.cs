using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Web;

namespace TryLog.Service
{
    /// <summary>
    /// 把密碼雜湊後再存，登入時用同樣方式比對。
    /// 資料庫外洩時，攻擊者拿不到原本的密碼。
    /// </summary>
    public class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        // 次數太低的話，拿到雜湊的人可以很快暴力猜出密碼
        private const int Iterations = 100000;
        private const char Separator = ':';

        /// <summary>產生「迭代次數:鹽:雜湊」格式的字串，存進 PasswordHash 欄位。</summary>
        public string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("密碼不可為空。", nameof(password));
            }

            byte[] salt = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            byte[] hash = DeriveHash(password, salt, Iterations, HashSize);

            // 不存迭代次數的話，以後調高次數，舊密碼就驗證不過
            return string.Join(
                Separator.ToString(),
                Iterations,
                Convert.ToBase64String(salt),
                Convert.ToBase64String(hash));
        }

        /// <summary>檢查輸入的密碼和存起來的雜湊是否相符；格式不對或沒有密碼（Google 帳號）一律回傳 false。</summary>
        public bool VerifyPassword(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
            {
                return false;
            }

            string[] parts = storedHash.Split(Separator);
            if (parts.Length != 3)
            {
                return false;
            }

            if (!int.TryParse(parts[0], out int iterations) || iterations <= 0)
            {
                return false;
            }

            byte[] salt;
            byte[] expectedHash;
            try
            {
                salt = Convert.FromBase64String(parts[1]);
                expectedHash = Convert.FromBase64String(parts[2]);
            }
            catch (FormatException)
            {
                return false;
            }

            if (salt.Length == 0 || expectedHash.Length == 0)
            {
                return false;
            }

            byte[] actualHash = DeriveHash(password, salt, iterations, expectedHash.Length);
            return AreEqualFixedTime(actualHash, expectedHash);
        }

        private static byte[] DeriveHash(string password, byte[] salt, int iterations, int byteCount)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(byteCount);
            }
        }

        private static bool AreEqualFixedTime(byte[] left, byte[] right)
        {
            // 提早結束比對的話，可以從回應時間猜出雜湊對了幾個 byte
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < left.Length; i++)
            {
                diff |= left[i] ^ right[i];
            }

            return diff == 0;
        }
    }
}
