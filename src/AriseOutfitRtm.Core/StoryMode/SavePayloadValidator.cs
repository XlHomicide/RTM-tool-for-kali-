using System;
using System.Collections.Generic;
using AriseOutfitRtm.Core.StoryMode.SaveFormat;

namespace AriseOutfitRtm.Core.StoryMode
{
    /// <summary>One checked stage of a save's real decrypt/parse pipeline, or one of its editors.</summary>
    public sealed record PayloadValidationStep(string Name, bool Passed, string Detail);

    /// <summary>
    /// What a specific save file actually is, honestly: this project has no "payload" in
    /// the GoldHEN/live-memory sense for Story Mode (see AriseOutfitRtm.Core.Connection.PS4Connection
    /// for the one real payload this project has, which only targets GTA Online outfits). For
    /// Story Mode, "payload" here means the save's own encrypted content - this report runs the
    /// real decrypt/parse pipeline (<see cref="GtaVPs4SaveDocument"/> uses the same calls) one
    /// stage at a time and records exactly where it stops, instead of guessing.
    /// </summary>
    public sealed class PayloadValidationReport
    {
        public IReadOnlyList<PayloadValidationStep> Steps { get; init; } = Array.Empty<PayloadValidationStep>();

        /// <summary>True only if every pipeline stage (not every optional editor) passed.</summary>
        public bool IsLoadable { get; init; }

        public string Summary => IsLoadable
            ? "This save decrypts and parses correctly; see below for which editors it supports."
            : "This save could not be fully decrypted/parsed - see below for exactly where it stopped.";
    }

    public static class SavePayloadValidator
    {
        /// <summary>
        /// Runs the real pipeline (PS4 header -> AES-256-ECB decrypt -> block container ->
        /// checksum -> RAGE PSO tree -> each editor's own lookup) against one save file, stage
        /// by stage, and reports exactly which stage failed and why. Never claims success past
        /// the first stage that throws.
        /// </summary>
        public static PayloadValidationReport Validate(string path)
        {
            List<PayloadValidationStep> steps = new();

            byte[] fileBytes;
            try
            {
                fileBytes = Ps4SgtaFile.ReadAllBytesLimited(path);
                steps.Add(new PayloadValidationStep("Read file", true, $"{fileBytes.Length:N0} bytes."));
            }
            catch (Exception ex)
            {
                steps.Add(new PayloadValidationStep("Read file", false, ex.Message));
                return new PayloadValidationReport { Steps = steps, IsLoadable = false };
            }

            Ps4SgtaFile sgta;
            try
            {
                sgta = Ps4SgtaFile.Read(fileBytes);
                steps.Add(new PayloadValidationStep("PS4 outer header", true, $"Title: \"{sgta.Title}\"."));
            }
            catch (Exception ex)
            {
                steps.Add(new PayloadValidationStep("PS4 outer header", false, ex.Message));
                return new PayloadValidationReport { Steps = steps, IsLoadable = false };
            }

            byte[] decrypted;
            try
            {
                decrypted = Ps4SaveCrypto.Decrypt(sgta.EncryptedBody);
                steps.Add(new PayloadValidationStep("AES-256-ECB decrypt", true, $"{decrypted.Length:N0} bytes."));
            }
            catch (Exception ex)
            {
                steps.Add(new PayloadValidationStep("AES-256-ECB decrypt", false, ex.Message));
                return new PayloadValidationReport { Steps = steps, IsLoadable = false };
            }

            BlockContainer body;
            try
            {
                body = BlockContainer.Parse(decrypted);
                steps.Add(new PayloadValidationStep("Block container (PSIN/PMAP/PSCH/CHKS)", true, $"{body.Blocks.Count} block(s)."));
            }
            catch (Exception ex)
            {
                steps.Add(new PayloadValidationStep("Block container (PSIN/PMAP/PSCH/CHKS)", false, ex.Message));
                return new PayloadValidationReport { Steps = steps, IsLoadable = false };
            }

            try
            {
                IntegrityReport integrity = body.Verify();
                steps.Add(new PayloadValidationStep("CHKS checksum", integrity.IsValid, integrity.Summary));
            }
            catch (Exception ex)
            {
                steps.Add(new PayloadValidationStep("CHKS checksum", false, ex.Message));
            }

            PsoDocument pso;
            try
            {
                pso = PsoDocument.Load(body);
                steps.Add(new PayloadValidationStep("RAGE PSO tree", true, "Parsed."));
            }
            catch (Exception ex)
            {
                steps.Add(new PayloadValidationStep("RAGE PSO tree", false, ex.Message));
                return new PayloadValidationReport { Steps = steps, IsLoadable = true };
            }

            StatStore? stats = TryStep(steps, "Money & stats", () => StatStore.Load(body));
            Checklist? checklist = TryStep(steps, "100% checklist", () => Checklist.Load(pso, stats!));
            TryStep(steps, "Story missions", () => StoryMissions.Load(pso, stats!, checklist));
            TryStep(steps, "Weapons & inventory", () => WeaponStore.Load(pso));
            TryStep(steps, "Safehouse garages", () => Garages.Load(pso));
            TryStep(steps, "Hangar/dock/helipad vehicles", () => PropertyVehicleSlot.Load(pso));
            TryStep(steps, "Businesses", () => Property.Load(pso));
            TryStep(steps, "Collectibles", () => Collectibles.Load(pso, stats!, checklist));
            TryStep(steps, "Weapon unlocks", () => WeaponUnlocks.Load(stats!));
            TryStep(steps, "Clothing (wardrobe)", () => Wardrobe.Load(pso));
            TryStep(steps, "Director Mode unlocks", () => DirectorModeUnlocks.Load(pso));
            TryStep(steps, "Flight School", () => FlightSchool.Load(pso, checklist));
            TryStep(steps, "Strangers and Freaks", () => StrangersAndFreaks.Load(pso, checklist));

            return new PayloadValidationReport { Steps = steps, IsLoadable = true };
        }

        private static T? TryStep<T>(List<PayloadValidationStep> steps, string name, Func<T> load) where T : class
        {
            try
            {
                T value = load();
                steps.Add(new PayloadValidationStep(name, true, "OK."));
                return value;
            }
            catch (Exception ex)
            {
                steps.Add(new PayloadValidationStep(name, false, ex.Message));
                return null;
            }
        }
    }
}
