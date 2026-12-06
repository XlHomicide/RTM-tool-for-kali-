using AriseOutfitRtm.Core.StoryMode.SaveFormat;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.StoryMode.SaveFormat
{
    /// <summary>
    /// Full pipeline test against a synthetic (self-built, not genuine) PS4 save: load/decrypt,
    /// edit a stat, rebuild/re-encrypt, save, reload, and confirm the change persisted, unrelated
    /// data is untouched, and the integrity checksum still verifies.
    /// </summary>
    public class GtaVPs4SaveDocumentTests : IDisposable
    {
        private readonly string tempDir;

        public GtaVPs4SaveDocumentTests()
        {
            tempDir = Path.Combine(Path.GetTempPath(), "arise-outfit-rtm-storymode-ps4doc-" + Guid.NewGuid());
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }

        private string WriteSyntheticSave(string name, IReadOnlyDictionary<string, int>? cash = null)
        {
            string path = Path.Combine(tempDir, name);
            File.WriteAllBytes(path, SyntheticSave.BuildPs4SaveFile("TEST", cash));
            return path;
        }

        [Fact]
        public void Load_DecryptsAndVerifiesASyntheticSave()
        {
            string path = WriteSyntheticSave("save1.bin");

            GtaVPs4SaveDocument doc = GtaVPs4SaveDocument.Load(path);

            Assert.True(doc.Integrity.IsValid);
            Assert.Equal("TEST", doc.Title);
        }

        [Fact]
        public void EndToEnd_ChangeMichaelsCashAndReload()
        {
            Dictionary<string, int> initial = new()
            {
                ["SP0_TOTAL_CASH"] = 100_000,
                ["SP1_TOTAL_CASH"] = 250_000,
                ["SP2_TOTAL_CASH"] = 5_000,
            };
            string original = WriteSyntheticSave("original.bin", initial);
            string working = Path.Combine(tempDir, "working.bin");
            File.Copy(original, working);

            GtaVPs4SaveDocument doc = GtaVPs4SaveDocument.Load(working);
            Assert.Equal(100_000, doc.Stats.GetInt("SP0_TOTAL_CASH"));

            doc.Stats.SetInt("SP0_TOTAL_CASH", 9_999_999);
            doc.Save(working);

            GtaVPs4SaveDocument reloaded = GtaVPs4SaveDocument.Load(working);
            Assert.True(reloaded.Integrity.IsValid);
            Assert.Equal(9_999_999, reloaded.Stats.GetInt("SP0_TOTAL_CASH"));

            // Franklin and Trevor's cash must be untouched.
            Assert.Equal(250_000, reloaded.Stats.GetInt("SP1_TOTAL_CASH"));
            Assert.Equal(5_000, reloaded.Stats.GetInt("SP2_TOTAL_CASH"));

            // The original backup file, never written to, must be unchanged.
            byte[] originalBytes = File.ReadAllBytes(original);
            GtaVPs4SaveDocument fromOriginal = GtaVPs4SaveDocument.Load(original);
            Assert.Equal(100_000, fromOriginal.Stats.GetInt("SP0_TOTAL_CASH"));
            Assert.NotEqual(originalBytes, File.ReadAllBytes(working));
        }

        [Fact]
        public void Save_ProducesAFileLoadableAgainByAFreshDocumentInstance()
        {
            string path = WriteSyntheticSave("roundtrip.bin");
            GtaVPs4SaveDocument doc = GtaVPs4SaveDocument.Load(path);
            doc.Stats.SetInt("SP1_TOTAL_CASH", 42);
            doc.Save(path);

            GtaVPs4SaveDocument reloaded = GtaVPs4SaveDocument.Load(path);

            Assert.True(reloaded.Integrity.IsValid);
            Assert.Equal(42, reloaded.Stats.GetInt("SP1_TOTAL_CASH"));
        }

        [Fact]
        public void Load_ThrowsForAFileThatIsNotAPs4Save()
        {
            string path = Path.Combine(tempDir, "notasave.bin");
            File.WriteAllBytes(path, new byte[200]);

            Assert.Throws<SaveFormatException>(() => GtaVPs4SaveDocument.Load(path));
        }
    }
}
