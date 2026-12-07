using System.IO;
using System.Threading.Tasks;
using AriseOutfitRtm.Core;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    /// <summary>
    /// Covers ConnectToPs4Async's error messages: each failure category must name
    /// its real, specific cause (missing payload file vs. nothing listening on the
    /// loader port, with the actual socket error) rather than a single generic
    /// "connection failed" bucket.
    /// </summary>
    public class OutfitRtmSessionConnectTests
    {
        [Fact]
        public async Task ConnectToPs4Async_NamesPayloadFileAsMissing_WhenItDoesNotExist()
        {
            using OutfitRtmSession session = new OutfitRtmSession(Path.GetTempPath());
            (bool success, string message) = await session.ConnectToPs4Async("127.0.0.1", "/nonexistent/ps4debug.bin");

            Assert.False(success);
            Assert.Contains("Payload file missing", message);
        }

        [Fact]
        public async Task ConnectToPs4Async_NamesTheRealLoaderPort_AndSocketDetail_WhenNothingListens()
        {
            using OutfitRtmSession session = new OutfitRtmSession(Path.GetTempPath());
            string tempPayload = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(tempPayload, new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F' });

                (bool success, string message) = await session.ConnectToPs4Async("127.0.0.1", tempPayload, payloadPort: 9193);

                Assert.False(success);
                Assert.Contains("port 9193", message);
                Assert.Contains("refused", message);
            }
            finally
            {
                File.Delete(tempPayload);
            }
        }
    }
}
