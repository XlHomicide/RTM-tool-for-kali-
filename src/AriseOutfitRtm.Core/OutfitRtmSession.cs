using System;
using System.IO;
using System.Threading.Tasks;
using AriseOutfitRtm.Core.Connection;
using AriseOutfitRtm.Core.GameCompat;
using AriseOutfitRtm.Core.Outfits;
using AriseOutfitRtm.Core.Ps4Debug;

namespace AriseOutfitRtm.Core
{
    public enum PatchCheckResult
    {
        Confirmed,
        Unconfirmed,
        Mismatch,
    }

    public sealed class ConnectGameResult
    {
        public bool Success;
        public string Message = string.Empty;
        public int Pid;
        public string TitleId = string.Empty;
        public string Patch = string.Empty;
    }

    /// <summary>
    /// Ties PS4Connection + GameCompatibility + GTAOutfits together, mirroring the
    /// outfit-relevant parts of Arise RTM's MainForm connect flow (ConnectToPs4Async
    /// / ConnectToGameAsync), minus everything stat-engine related.
    /// </summary>
    public sealed class OutfitRtmSession : IDisposable
    {
        public const string GameProcessName = "eboot.bin";
        public const string TargetGameVersion = "1.57";

        public PS4Connection Connection { get; } = new PS4Connection();
        public GTAOutfits? Outfits { get; private set; }
        public GameCompatibility? Compatibility { get; private set; }

        private readonly string profileDirectory;

        public bool IsGameReady { get; private set; }
        public int GamePid { get; private set; } = -1;

        public OutfitRtmSession(string profileDirectory)
        {
            this.profileDirectory = profileDirectory;
        }

        public void LoadProfile()
        {
            OutfitOffsets offsets = OutfitOffsets.Load(Path.Combine(profileDirectory, "offsets.ini"), TargetGameVersion);
            Compatibility = GameCompatibility.Load(Path.Combine(profileDirectory, "game.ini"), TargetGameVersion);
            Outfits = new GTAOutfits(Connection, offsets);
        }

        /// <summary>Step 1: reach the PS4's ps4debug command port, injecting the payload via GoldHEN's loader if needed.</summary>
        public async Task<(bool Success, string Message)> ConnectToPs4Async(string ip, string payloadPath, int payloadPort = 9090)
        {
            try
            {
                bool active = await Task.Run(() => Connection.IsDebugActive(ip));
                if (!active)
                {
                    if (!File.Exists(payloadPath))
                        return (false, $"Payload file missing: \"{payloadPath}\" does not exist. Reinstall or re-publish the app so payload/ps4debug.bin is present.");

                    bool injected = await Task.Run(() => Connection.InjectPayload(ip, payloadPath, payloadPort));
                    if (!injected)
                    {
                        string detail = Connection.LastConnectionErrorDetail ?? "unknown reason";
                        bool ftpReachable = await Task.Run(() => Connection.IsFtpServerReachable(ip));
                        string corroboration = ftpReachable
                            ? " GoldHEN's FTP server IS reachable on this console, so GoldHEN itself is running - this means the \"Payload Loader\" toggle specifically is off (or unsaved) in its Server Settings, not that the jailbreak/GoldHEN is missing."
                            : " GoldHEN's FTP server is not reachable either, so GoldHEN itself may not be running at all on this console right now - check the jailbreak/GoldHEN is actually loaded, not just the Payload Loader setting.";
                        return (false, $"Could not reach GoldHEN's Payload Loader on port {payloadPort}: {detail}. Enable \"Payload Loader\" in GoldHEN's Server Settings, and confirm the IP and that GoldHEN is running.{corroboration}");
                    }

                    await Task.Delay(1200);
                }

                await Task.Run(() => Connection.Connect(ip));
                if (!Connection.IsConnected)
                    return (false, "Could not connect to ps4debug on port 744 after the payload was sent. The payload may be incompatible with the console's firmware, or GoldHEN may have rejected it - check the console's GoldHEN log if available.");

                Connection.Notify("Arise Outfit RTM (Linux): Connected to PS4!");
                return (true, $"Connected. Firmware: {Connection.GetConsoleFirmwareText()}");
            }
            catch (Exception ex)
            {
                return (false, "PS4 connection error: " + ex.Message);
            }
        }

        /// <summary>Step 2: find GTA V, verify title ID + game version, then attach the outfit editor.</summary>
        public async Task<ConnectGameResult> ConnectToGameAsync(string ip, int ftpPort = 2121)
        {
            if (Compatibility == null || Outfits == null)
                throw new InvalidOperationException("Call LoadProfile() first.");

            ConnectGameResult result = new ConnectGameResult();

            int pid = await Task.Run(() => Connection.FindProcessId(GameProcessName));
            if (pid <= 0)
            {
                result.Message = "eboot.bin not found. Start GTA V on the console first.";
                return result;
            }
            result.Pid = pid;

            string titleId = "N/D";
            if (Connection.TryGetProcessInfo(pid, out ProcessInfo info))
                titleId = CleanValue(info.titleid);
            result.TitleId = titleId;

            if (!Compatibility.IsTitleIdSupported(titleId))
            {
                result.Message = $"Title ID {titleId} is not supported by this build.";
                return result;
            }

            string patch = await Task.Run(() =>
                Connection.TryGetGamePatchVersionFromFtp(ip, titleId, out string appVersion, ftpPort)
                    ? NormalizeVersion(appVersion)
                    : string.Empty);

            result.Patch = patch;
            if (patch.Length == 0)
            {
                result.Message = "Game version could not be confirmed via FTP (param.sfo). Refusing to attach without a confirmed version match.";
                return result;
            }

            if (!Compatibility.IsPatchSupported(patch))
            {
                result.Message = $"Game version {patch} is not supported (expected {Compatibility.GameVersion}).";
                return result;
            }

            GamePid = pid;
            IsGameReady = true;
            Outfits.SetProcess(pid);
            try { Connection.Notify("Arise Outfit RTM (Linux): GTA V connected"); } catch { /* best-effort */ }

            result.Success = true;
            result.Message = $"GTA V found (PID {pid}), version {patch} confirmed.";
            return result;
        }

        public void DetachGame()
        {
            IsGameReady = false;
            GamePid = -1;
            Outfits?.SetProcess(-1);
        }

        public void Disconnect()
        {
            DetachGame();
            Connection.Disconnect();
        }

        public void Dispose() => Connection.Dispose();

        private static string CleanValue(string? value) =>
            string.IsNullOrWhiteSpace(value) ? "N/D" : value.Trim().TrimEnd('\0');

        private static string NormalizeVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            // param.sfo's APP_VER is typically "01.57"; the profile's section key is "1.57".
            string trimmed = raw.Trim().TrimEnd('\0');
            return trimmed.TrimStart('0');
        }
    }
}
