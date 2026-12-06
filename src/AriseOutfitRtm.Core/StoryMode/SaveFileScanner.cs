using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AriseOutfitRtm.Core.StoryMode
{
    /// <summary>
    /// Finds real save files/folders under a user-chosen directory. This only reads
    /// filesystem metadata (names, sizes, timestamps) - it never opens, decrypts or
    /// interprets save content, because no verified GTA V save-content format or PS4
    /// save-container key exists for this project to rely on.
    ///
    /// Recognition rules, both drawn from publicly documented, non-invented sources:
    ///  - PC profile saves are named "SGTA5####" (#### = save slot - 1), per GTA V's
    ///    documented Profiles folder layout.
    ///  - A PS4 save export (via the console's own "Back Up to USB" feature, or a
    ///    homebrew dump) is a folder containing an "sce_sys" subfolder - that is the
    ///    PS4 save container's own metadata directory, documented on the PS4
    ///    developer wiki.
    /// Anything else found is still listed, just as "Unknown", so nothing in the
    /// folder the user points at is hidden from them.
    /// </summary>
    public static class SaveFileScanner
    {
        private static readonly Regex PcProfileSaveName = new(@"^SGTA5\d{4}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static IReadOnlyList<SaveFileInfo> Scan(string rootDirectory, int maxDepth = 6)
        {
            if (!Directory.Exists(rootDirectory))
                throw new DirectoryNotFoundException($"Save folder not found: {rootDirectory}");

            List<SaveFileInfo> results = new();
            HashSet<string> consumedDirectories = new(StringComparer.OrdinalIgnoreCase);
            ScanDirectory(rootDirectory, maxDepth, results, consumedDirectories);
            return results
                .OrderByDescending(s => s.LastModifiedUtc)
                .ToList();
        }

        private static void ScanDirectory(string directory, int depthRemaining, List<SaveFileInfo> results, HashSet<string> consumedDirectories)
        {
            if (depthRemaining < 0 || consumedDirectories.Contains(directory))
                return;

            IEnumerable<string> subDirectories;
            IEnumerable<string> files;
            try
            {
                subDirectories = Directory.EnumerateDirectories(directory);
                files = Directory.EnumerateFiles(directory);
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }

            foreach (string dir in subDirectories)
            {
                if (IsPs4SaveContainer(dir))
                {
                    results.Add(DescribePs4Container(dir));
                    consumedDirectories.Add(dir);
                    continue;
                }

                ScanDirectory(dir, depthRemaining - 1, results, consumedDirectories);
            }

            foreach (string file in files)
            {
                FileInfo info = new(file);
                SaveKind kind = PcProfileSaveName.IsMatch(info.Name) ? SaveKind.PcProfileSave : SaveKind.Unknown;
                results.Add(new SaveFileInfo
                {
                    FullPath = info.FullName,
                    Name = info.Name,
                    IsDirectory = false,
                    SizeBytes = info.Length,
                    LastModifiedUtc = info.LastWriteTimeUtc,
                    Kind = kind,
                });
            }
        }

        private static bool IsPs4SaveContainer(string directory)
        {
            return Directory.Exists(Path.Combine(directory, "sce_sys"));
        }

        private static SaveFileInfo DescribePs4Container(string directory)
        {
            DirectoryInfo info = new(directory);
            long totalSize = 0;
            DateTime newest = info.LastWriteTimeUtc;
            try
            {
                foreach (FileInfo file in info.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    totalSize += file.Length;
                    if (file.LastWriteTimeUtc > newest)
                        newest = file.LastWriteTimeUtc;
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Partial size is still honest - just note what we could read.
            }

            return new SaveFileInfo
            {
                FullPath = info.FullName,
                Name = info.Name,
                IsDirectory = true,
                SizeBytes = totalSize,
                LastModifiedUtc = newest,
                Kind = SaveKind.Ps4ContainerExport,
            };
        }
    }
}
