using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace CapsuleGame
{
    /// <summary>Finds, reads and applies server-config.json.</summary>
    public static class SessionConfigFileReader
    {
        public const string FileName = "server-config.json";

        /// <summary>First existing server-config.json next to the AppImage, the player, the working directory or persistent data.</summary>
        public static string FindDefaultPath()
        {
            foreach (string candidate in CandidatePaths())
            {
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        public static bool TryRead(string path, out SessionConfigFile data, out string error)
        {
            data = null;
            error = string.Empty;
            try
            {
                data = JsonUtility.FromJson<SessionConfigFile>(File.ReadAllText(path, Encoding.UTF8));
                if (data != null) return true;
                error = $"Arquivo de configuracao vazio ou invalido: {path}";
                return false;
            }
            catch (Exception ex)
            {
                error = $"Erro ao ler '{path}': {ex.Message}";
                return false;
            }
        }

        /// <summary>Copies file values into <paramref name="target"/>; reports whether the file asks for internet access.</summary>
        public static bool TryApply(SessionConfigFile file, SessionRuntimeConfig target, out bool allowInternet, out string error)
        {
            error = string.Empty;
            allowInternet = false;
            string mode = file.mode?.Trim();
            bool modeInternet = string.Equals(mode, "PrivateInternet", StringComparison.OrdinalIgnoreCase);
            bool modeLoopback = string.IsNullOrWhiteSpace(file.mode) || string.Equals(mode, "Loopback", StringComparison.OrdinalIgnoreCase);
            if (!modeInternet && !modeLoopback)
            {
                error = $"Modo invalido no config ('{file.mode}'): use 'Loopback' ou 'PrivateInternet'.";
                return false;
            }

            allowInternet = file.allowInternet || modeInternet;
            if (!TryApplyPort(file.port, target, out error)) return false;

            target.MaxPlayers = Mathf.Clamp(file.maxPlayers <= 0 ? ControllerContract.MaxPlayers : file.maxPlayers, 1, ControllerContract.MaxPlayers);
            target.SessionName = string.IsNullOrWhiteSpace(file.sessionName) ? SessionDefaults.SessionName : file.sessionName.Trim();
            target.BindAddress = string.IsNullOrWhiteSpace(file.bindAddress)
                ? (allowInternet ? SessionDefaults.AnyAddress : SessionDefaults.LoopbackAddress)
                : file.bindAddress.Trim();
            target.RemoteAddress = string.IsNullOrWhiteSpace(file.remoteAddress) ? SessionDefaults.LoopbackAddress : file.remoteAddress.Trim();
            target.TimeoutSeconds = Mathf.Clamp(file.timeoutSeconds <= 0 ? SessionDefaults.TimeoutSeconds : file.timeoutSeconds, 3f, 60f);
            return TryApplyToken(file, target, out error);
        }

        static bool TryApplyPort(int port, SessionRuntimeConfig target, out string error)
        {
            error = string.Empty;
            if (port > 0 && port <= ushort.MaxValue)
            {
                target.Port = (ushort)port;
            }
            else if (port != 0)
            {
                error = $"Porta invalida no config ({port}): use 1..65535.";
                return false;
            }
            return true;
        }

        static bool TryApplyToken(SessionConfigFile file, SessionRuntimeConfig target, out string error)
        {
            error = string.Empty;
            string hash;
            if (!string.IsNullOrEmpty(file.token))
            {
                hash = SessionToken.Hash(file.token);
            }
            else if (!string.IsNullOrWhiteSpace(file.tokenSha256))
            {
                if (!SessionToken.TryNormalizeSha256(file.tokenSha256, out hash))
                {
                    error = "Campo tokenSha256 invalido: deve conter exatamente 64 caracteres hexadecimais SHA-256.";
                    return false;
                }
            }
            else
            {
                return true;
            }
            target.RequiredTokenHash = hash;
            target.ClientTokenProof = hash;
            return true;
        }

        static IEnumerable<string> CandidatePaths()
        {
            string appImage = Environment.GetEnvironmentVariable("APPIMAGE");
            if (!string.IsNullOrEmpty(appImage))
            {
                string directory = Path.GetDirectoryName(appImage);
                if (!string.IsNullOrEmpty(directory)) yield return Path.Combine(directory, FileName);
            }
            if (!string.IsNullOrEmpty(Application.dataPath))
            {
                DirectoryInfo parent = Directory.GetParent(Application.dataPath);
                if (parent != null) yield return Path.Combine(parent.FullName, FileName);
            }
            string workingDirectory = Directory.GetCurrentDirectory();
            if (!string.IsNullOrEmpty(workingDirectory)) yield return Path.Combine(workingDirectory, FileName);
            if (!string.IsNullOrEmpty(Application.persistentDataPath)) yield return Path.Combine(Application.persistentDataPath, FileName);
        }
    }
}
