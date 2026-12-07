using System;

namespace AriseOutfitRtm.Core.Connection
{
    /// <summary>A saved "label -> IP" shortcut, nothing more - never trusted as proof a console is reachable.</summary>
    public sealed class ConsoleProfile
    {
        public string Label { get; set; } = string.Empty;
        public string Ip { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>One attempted connection step, kept for local diagnostics only.</summary>
    public sealed class ConnectionHistoryEntry
    {
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public string Ip { get; set; } = string.Empty;
        public string Step { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;

        public override string ToString() =>
            $"{TimestampUtc:yyyy-MM-dd HH:mm:ss}  [{(Success ? "OK" : "FAIL")}]  {Step} ({Ip}): {Message}";
    }
}
