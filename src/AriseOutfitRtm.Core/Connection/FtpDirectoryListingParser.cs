using System;
using System.Collections.Generic;
using System.Linq;

namespace AriseOutfitRtm.Core.Connection
{
    public sealed class FtpEntry
    {
        public string Name { get; init; } = string.Empty;
        public bool IsDirectory { get; init; }
        public long SizeBytes { get; init; }
        public string RawDate { get; init; } = string.Empty;
    }

    /// <summary>
    /// Parses the classic Unix-style "LIST" output GoldHEN's FTP server returns
    /// (the same format vsftpd/proftpd use), e.g.:
    /// "drwxr-xr-x    2 root     root          512 Jan 01  2024 somedir"
    /// Lines that don't match this shape are skipped rather than guessed at.
    /// </summary>
    public static class FtpDirectoryListingParser
    {
        public static List<FtpEntry> Parse(string listing)
        {
            List<FtpEntry> entries = new();
            if (string.IsNullOrEmpty(listing))
                return entries;

            foreach (string rawLine in listing.Split('\n'))
            {
                string line = rawLine.TrimEnd('\r');
                if (TryParseLine(line, out FtpEntry? entry) && entry != null)
                    entries.Add(entry);
            }
            return entries;
        }

        private static bool TryParseLine(string line, out FtpEntry? entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(line))
                return false;

            string[] tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // perms links owner group size month day year/time name...
            if (tokens.Length < 9)
                return false;

            string perms = tokens[0];
            if (perms.Length == 0 || (perms[0] != 'd' && perms[0] != '-' && perms[0] != 'l'))
                return false;

            if (!long.TryParse(tokens[4], out long size))
                return false;

            string date = string.Join(" ", tokens[5], tokens[6], tokens[7]);
            string name = string.Join(" ", tokens.Skip(8));
            if (name.Length == 0)
                return false;

            entry = new FtpEntry
            {
                Name = name,
                IsDirectory = perms[0] == 'd',
                SizeBytes = size,
                RawDate = date,
            };
            return true;
        }
    }
}
