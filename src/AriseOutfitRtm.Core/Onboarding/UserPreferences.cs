using System;
using System.Collections.Generic;
using System.Linq;

namespace AriseOutfitRtm.Core.Onboarding
{
    /// <summary>
    /// Local, single-user preferences: whether the first-time setup wizard has
    /// been completed (or explicitly skipped), and which tools the user has
    /// favourited/pinned to the Dashboard. Nothing here is read back to drive
    /// connection behaviour - it only changes what the GUI shows and whether the
    /// wizard auto-opens on launch.
    /// </summary>
    public sealed class UserPreferences
    {
        public bool FirstRunCompleted { get; set; }
        public DateTime? FirstRunCompletedUtc { get; set; }
        public List<string> FavoriteToolIds { get; set; } = new();
        public List<string> PinnedToolIds { get; set; } = new();

        public bool IsFavorite(string toolId) => FavoriteToolIds.Contains(toolId, StringComparer.OrdinalIgnoreCase);

        public bool IsPinned(string toolId) => PinnedToolIds.Contains(toolId, StringComparer.OrdinalIgnoreCase);

        public void ToggleFavorite(string toolId)
        {
            if (IsFavorite(toolId))
                FavoriteToolIds.RemoveAll(id => string.Equals(id, toolId, StringComparison.OrdinalIgnoreCase));
            else
                FavoriteToolIds.Add(toolId);
        }

        public void TogglePinned(string toolId)
        {
            if (IsPinned(toolId))
                PinnedToolIds.RemoveAll(id => string.Equals(id, toolId, StringComparison.OrdinalIgnoreCase));
            else
                PinnedToolIds.Add(toolId);
        }

        public void MarkFirstRunCompleted()
        {
            FirstRunCompleted = true;
            FirstRunCompletedUtc = DateTime.UtcNow;
        }
    }
}
