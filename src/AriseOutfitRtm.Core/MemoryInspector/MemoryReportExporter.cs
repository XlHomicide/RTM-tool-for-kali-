using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AriseOutfitRtm.Core.MemoryInspector
{
    /// <summary>Formats scan/diff results as a plain-text report. Pure text formatting - writing the file is the caller's job.</summary>
    public static class MemoryReportExporter
    {
        public static string FormatScanReport(IReadOnlyList<MemoryScanHit> hits, MemoryValueType type, string? title = null)
        {
            StringBuilder sb = new();
            sb.AppendLine(title ?? "Memory scan results");
            sb.AppendLine($"Generated: {DateTime.UtcNow:O} UTC");
            sb.AppendLine($"Data type: {type}");
            sb.AppendLine($"Hits: {hits.Count}");
            sb.AppendLine();
            foreach (MemoryScanHit hit in hits)
                sb.AppendLine($"{HexAddress.Format(hit.Address)}\t{hit.Value.ToString(CultureInfo.InvariantCulture)}");
            return sb.ToString();
        }

        public static string FormatDiffReport(IReadOnlyList<MemoryDiffHit> hits, MemoryValueType type, SnapshotCompareMode mode, string? title = null)
        {
            StringBuilder sb = new();
            sb.AppendLine(title ?? "Memory snapshot comparison");
            sb.AppendLine($"Generated: {DateTime.UtcNow:O} UTC");
            sb.AppendLine($"Data type: {type}");
            sb.AppendLine($"Mode: {mode}");
            sb.AppendLine($"Hits: {hits.Count}");
            sb.AppendLine();
            foreach (MemoryDiffHit hit in hits)
                sb.AppendLine($"{HexAddress.Format(hit.Address)}\t{hit.OldValue.ToString(CultureInfo.InvariantCulture)} -> {hit.NewValue.ToString(CultureInfo.InvariantCulture)}");
            return sb.ToString();
        }

        /// <summary>Keeps only diff hits whose address (hex, case-insensitive substring) or old/new value matches the filter text. Empty filter keeps everything.</summary>
        public static List<MemoryDiffHit> FilterDiffHits(IReadOnlyList<MemoryDiffHit> hits, string? filterText)
        {
            if (string.IsNullOrWhiteSpace(filterText))
                return hits.ToList();

            string needle = filterText.Trim();
            return hits.Where(h =>
                HexAddress.Format(h.Address).Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                h.OldValue.ToString(CultureInfo.InvariantCulture).Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                h.NewValue.ToString(CultureInfo.InvariantCulture).Contains(needle, StringComparison.OrdinalIgnoreCase)
            ).ToList();
        }

        /// <summary>Same as <see cref="FilterDiffHits"/>, for single-snapshot scan hits.</summary>
        public static List<MemoryScanHit> FilterScanHits(IReadOnlyList<MemoryScanHit> hits, string? filterText)
        {
            if (string.IsNullOrWhiteSpace(filterText))
                return hits.ToList();

            string needle = filterText.Trim();
            return hits.Where(h =>
                HexAddress.Format(h.Address).Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                h.Value.ToString(CultureInfo.InvariantCulture).Contains(needle, StringComparison.OrdinalIgnoreCase)
            ).ToList();
        }
    }
}
