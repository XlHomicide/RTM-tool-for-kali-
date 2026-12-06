using System;
using System.IO;
using System.Linq;
using AriseOutfitRtm.Core.StoryMode;
using AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode
{
    public class SavePayloadValidatorTests : IDisposable
    {
        private readonly string tempDir;

        public SavePayloadValidatorTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-payload-validator-" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        [Fact]
        public void Validate_GenuineSave_PassesEveryStageAndEveryEditor()
        {
            string path = Path.Combine(tempDir, "good.bin");
            File.WriteAllBytes(path, SyntheticSave.BuildPs4SaveFileWithMissions());

            PayloadValidationReport report = SavePayloadValidator.Validate(path);

            Assert.True(report.IsLoadable);
            Assert.All(report.Steps, s => Assert.True(s.Passed, $"{s.Name}: {s.Detail}"));
            Assert.Contains(report.Steps, s => s.Name == "Safehouse garages");
            Assert.Contains(report.Steps, s => s.Name == "Businesses");
        }

        [Fact]
        public void Validate_TruncatedFile_FailsAtReadOrHeaderStageWithAReason()
        {
            string path = Path.Combine(tempDir, "truncated.bin");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });

            PayloadValidationReport report = SavePayloadValidator.Validate(path);

            Assert.False(report.IsLoadable);
            PayloadValidationStep failed = report.Steps.Last();
            Assert.False(failed.Passed);
            Assert.False(string.IsNullOrWhiteSpace(failed.Detail));
        }

        [Fact]
        public void Validate_MissingFile_FailsAtReadStage()
        {
            PayloadValidationReport report = SavePayloadValidator.Validate(Path.Combine(tempDir, "does-not-exist.bin"));

            Assert.False(report.IsLoadable);
            Assert.Equal("Read file", report.Steps.Single().Name);
            Assert.False(report.Steps.Single().Passed);
        }

        [Fact]
        public void Validate_CorruptedEncryptedBody_IsCaughtSomewhereNotReportedClean()
        {
            byte[] bytes = SyntheticSave.BuildPs4SaveFileWithMissions();
            // Flip bytes well inside the encrypted body (past the PS4 header) so the
            // AES block, the block-container parse or the checksum that follows it
            // breaks - whichever it is, it must be caught, never silently accepted.
            for (int i = 0x200; i < bytes.Length && i < 0x220; i++)
                bytes[i] ^= 0xFF;
            string path = Path.Combine(tempDir, "corrupted.bin");
            File.WriteAllBytes(path, bytes);

            PayloadValidationReport report = SavePayloadValidator.Validate(path);

            Assert.Contains(report.Steps, s => !s.Passed);
        }
    }
}
