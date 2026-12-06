using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace AriseOutfitRtm.Core.StoryMode
{
    /// <summary>Computes and checks plain SHA-256 file hashes - a real, standard integrity check that needs no knowledge of the save's internal format.</summary>
    public static class SaveIntegrityChecker
    {
        public static string ComputeSha256Hex(string path)
        {
            using FileStream stream = File.OpenRead(path);
            using SHA256 sha256 = SHA256.Create();
            byte[] hash = sha256.ComputeHash(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        /// <summary>Hashes a PS4 save-container folder as a whole: every file's relative path and bytes, in a stable sorted order, so the result changes if any file in the container changes.</summary>
        public static string ComputeSha256Hex(SaveFileInfo save)
        {
            if (!save.IsDirectory)
                return ComputeSha256Hex(save.FullPath);

            using SHA256 sha256 = SHA256.Create();
            foreach (string file in Directory.EnumerateFiles(save.FullPath, "*", SearchOption.AllDirectories)
                         .OrderBy(f => f, StringComparer.Ordinal))
            {
                string relative = Path.GetRelativePath(save.FullPath, file);
                byte[] nameBytes = System.Text.Encoding.UTF8.GetBytes(relative);
                sha256.TransformBlock(nameBytes, 0, nameBytes.Length, null, 0);

                byte[] content = File.ReadAllBytes(file);
                sha256.TransformBlock(content, 0, content.Length, null, 0);
            }
            sha256.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexString(sha256.Hash!).ToLowerInvariant();
        }

        public static bool Matches(string path, string expectedHashHex)
        {
            return string.Equals(ComputeSha256Hex(path), expectedHashHex.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
