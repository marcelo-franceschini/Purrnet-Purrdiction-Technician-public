using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace CapsuleGame
{
    /// <summary>Session password handling: only the SHA-256 digest is stored, compared or sent.</summary>
    public static class SessionToken
    {
        public const int Sha256HexLength = 64;

        public static string Hash(string rawToken)
        {
            if (string.IsNullOrEmpty(rawToken)) return string.Empty;
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(rawToken));
                var hex = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++) hex.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        /// <summary>Accepts exactly 64 hexadecimal characters and returns them in lower case.</summary>
        public static bool TryNormalizeSha256(string hex, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string trimmed = hex.Trim();
            if (trimmed.Length != Sha256HexLength) return false;
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (!IsHexDigit(trimmed[i])) return false;
            }
            normalized = trimmed.ToLowerInvariant();
            return true;
        }

        /// <summary>Compares two strings in time that does not depend on where they differ.</summary>
        [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
        public static bool FixedTimeEquals(string expected, string actual)
        {
            if (string.IsNullOrEmpty(expected)) return string.IsNullOrEmpty(actual);
            if (string.IsNullOrEmpty(actual)) return false;
            byte[] a = Encoding.UTF8.GetBytes(expected);
            byte[] b = Encoding.UTF8.GetBytes(actual);
            int length = Math.Max(a.Length, b.Length);
            int difference = a.Length ^ b.Length;
            for (int i = 0; i < length; i++)
            {
                byte left = i < a.Length ? a[i] : (byte)0;
                byte right = i < b.Length ? b[i] : (byte)0;
                difference |= left ^ right;
            }
            return difference == 0;
        }

        static bool IsHexDigit(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }
    }
}
