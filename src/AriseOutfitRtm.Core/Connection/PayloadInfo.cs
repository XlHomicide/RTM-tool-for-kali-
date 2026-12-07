using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace AriseOutfitRtm.Core.Connection
{
    /// <summary>What's actually on disk for one payload file - file facts plus a known/static description where one exists. Never a claim about firmware or game compatibility, which nobody has published for this file.</summary>
    public sealed class PayloadInfo
    {
        public string FileName { get; init; } = string.Empty;
        public string FullPath { get; init; } = string.Empty;
        public long SizeBytes { get; init; }
        public DateTime LastModifiedUtc { get; init; }
        public string Sha256 { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
    }

    public sealed class PayloadUploadLogEntry
    {
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public string Ip { get; set; } = string.Empty;
        public string PayloadFileName { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;

        public override string ToString() =>
            $"{TimestampUtc:yyyy-MM-dd HH:mm:ss}  [{(Success ? "OK" : "FAIL")}]  {PayloadFileName} -> {Ip}: {Message}";
    }

    /// <summary>
    /// Scans the payload/ directory for what's actually there - size, hash, last
    /// modified - and pairs it with a small, hand-written description for payloads
    /// this project documents (see CREDITS.md). An unrecognized file still gets its
    /// real file facts, just no description - never an invented one.
    /// </summary>
    public static class PayloadLibrary
    {
        private static readonly Dictionary<string, string> KnownDescriptions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ps4debug.bin"] = "ps4debug-NG v1.3.4 by Pharaoh2k (GPL-3.0) - the GoldHEN-loaded debug payload this project's PS4Connection/PS4DBG client talks to over TCP port 744. See CREDITS.md.",
        };

        public static List<PayloadInfo> Scan(string payloadDirectory)
        {
            List<PayloadInfo> list = new();
            if (!Directory.Exists(payloadDirectory))
                return list;

            foreach (string file in Directory.GetFiles(payloadDirectory, "*.bin"))
            {
                FileInfo fi = new(file);
                list.Add(new PayloadInfo
                {
                    FileName = fi.Name,
                    FullPath = fi.FullName,
                    SizeBytes = fi.Length,
                    LastModifiedUtc = fi.LastWriteTimeUtc,
                    Sha256 = ComputeSha256(file),
                    Description = KnownDescriptions.TryGetValue(fi.Name, out string? d) ? d : "No known description for this file.",
                });
            }
            return list;
        }

        private static string ComputeSha256(string path)
        {
            using SHA256 sha = SHA256.Create();
            using FileStream stream = File.OpenRead(path);
            byte[] hash = sha.ComputeHash(stream);
            return Convert.ToHexString(hash);
        }
    }
}
