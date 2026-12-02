using System;

namespace CapsuleGame
{
    /// <summary>Case-insensitive lookup of "-flag value" style command line arguments.</summary>
    public static class CommandLineArguments
    {
        public static string[] Current => Environment.GetCommandLineArgs();

        public static bool Has(string[] args, string flag)
        {
            return IndexOf(args, flag) >= 0;
        }

        /// <summary>Returns the value after the flag, or null when the flag is absent or has no value.</summary>
        public static string TryGetValue(string[] args, string flag)
        {
            int index = IndexOf(args, flag);
            if (index < 0) return null;
            int next = index + 1;
            return next < args.Length && !LooksLikeFlag(args[next]) ? args[next] : null;
        }

        static int IndexOf(string[] args, string flag)
        {
            if (args == null || string.IsNullOrEmpty(flag)) return -1;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        // A leading '-' marks a flag, except negative numbers such as "-1".
        static bool LooksLikeFlag(string token)
        {
            return !string.IsNullOrEmpty(token) && token[0] == '-' && token.Length > 1 && !char.IsDigit(token[1]);
        }
    }
}
