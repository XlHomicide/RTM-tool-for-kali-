using System.Collections.Generic;
using AriseOutfitRtm.Core.Connection;
using Xunit;

namespace AriseOutfitRtm.Core.Tests.Connection
{
    public class FtpDirectoryListingParserTests
    {
        [Fact]
        public void Parse_UnixStyleListing_ParsesFilesAndDirectories()
        {
            string listing =
                "drwxr-xr-x    2 root     root          512 Jan 01  2024 savedata\r\n" +
                "-rw-r--r--    1 root     root         1234 Feb 02  2024 param.sfo\r\n";

            List<FtpEntry> entries = FtpDirectoryListingParser.Parse(listing);

            Assert.Equal(2, entries.Count);
            Assert.Equal("savedata", entries[0].Name);
            Assert.True(entries[0].IsDirectory);
            Assert.Equal(512, entries[0].SizeBytes);
            Assert.Equal("param.sfo", entries[1].Name);
            Assert.False(entries[1].IsDirectory);
            Assert.Equal(1234, entries[1].SizeBytes);
        }

        [Fact]
        public void Parse_FileNameWithSpaces_JoinsRemainingTokens()
        {
            string listing = "-rw-r--r--    1 root     root         100 Jan 01  2024 my save file.bin";

            List<FtpEntry> entries = FtpDirectoryListingParser.Parse(listing);

            Assert.Single(entries);
            Assert.Equal("my save file.bin", entries[0].Name);
        }

        [Fact]
        public void Parse_EmptyOrMalformedLines_AreSkipped()
        {
            string listing = "\nnot a valid listing line\n   \n";
            Assert.Empty(FtpDirectoryListingParser.Parse(listing));
        }

        [Fact]
        public void Parse_EmptyInput_ReturnsEmptyList()
        {
            Assert.Empty(FtpDirectoryListingParser.Parse(""));
            Assert.Empty(FtpDirectoryListingParser.Parse(null!));
        }
    }
}
