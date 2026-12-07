using System;
using AriseOutfitRtm.Core.Connection;
using AriseOutfitRtm.Core.Ps4Debug;
using Xunit;

namespace AriseOutfitRtm.Core.Tests
{
    /// <summary>
    /// Covers the "no PS4 attached" failure paths: everything here must behave
    /// safely (no crash, no hang, a clear false/null/-1) when there is nothing
    /// listening on the other end, since that is the normal state for most of
    /// this project's CI and development environments.
    /// </summary>
    public class ConnectionErrorHandlingTests
    {
        [Fact]
        public void IsDebugActive_ReturnsFalse_WhenNothingListensOnPort744()
        {
            using PS4Connection connection = new PS4Connection();
            bool active = connection.IsDebugActive("127.0.0.1", timeoutMs: 200);
            Assert.False(active);
        }

        [Fact]
        public void InjectPayload_ReturnsFalse_WhenPayloadFileIsMissing()
        {
            using PS4Connection connection = new PS4Connection();
            bool injected = connection.InjectPayload("127.0.0.1", "/nonexistent/ps4debug.bin");
            Assert.False(injected);
        }

        [Fact]
        public void InjectPayload_SetsLastConnectionErrorDetail_WhenPayloadFileIsMissing()
        {
            using PS4Connection connection = new PS4Connection();
            connection.InjectPayload("127.0.0.1", "/nonexistent/ps4debug.bin");
            Assert.Contains("not found", connection.LastConnectionErrorDetail, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void InjectPayload_ReturnsFalse_WhenNothingListensOnLoaderPort()
        {
            using PS4Connection connection = new PS4Connection();
            string tempPayload = System.IO.Path.GetTempFileName();
            try
            {
                System.IO.File.WriteAllBytes(tempPayload, new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F' });
                bool injected = connection.InjectPayload("127.0.0.1", tempPayload, payloadPort: 9191); // unused port
                Assert.False(injected);
            }
            finally
            {
                System.IO.File.Delete(tempPayload);
            }
        }

        [Fact]
        public void InjectPayload_SetsLastConnectionErrorDetail_ToConnectionRefused_WhenNothingListens()
        {
            using PS4Connection connection = new PS4Connection();
            string tempPayload = System.IO.Path.GetTempFileName();
            try
            {
                System.IO.File.WriteAllBytes(tempPayload, new byte[] { 0x7F, (byte)'E', (byte)'L', (byte)'F' });
                connection.InjectPayload("127.0.0.1", tempPayload, payloadPort: 9192); // unused loopback port -> actively refused
                Assert.Contains("refused", connection.LastConnectionErrorDetail, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                System.IO.File.Delete(tempPayload);
            }
        }

        [Fact]
        public void IsDebugActive_SetsLastConnectionErrorDetail_ToConnectionRefused_WhenNothingListens()
        {
            using PS4Connection connection = new PS4Connection();
            connection.IsDebugActive("127.0.0.1", timeoutMs: 200);
            Assert.NotNull(connection.LastConnectionErrorDetail);
        }

        [Fact]
        public void IsPayloadLoaderReachable_ClearsLastConnectionErrorDetail_OnSuccess()
        {
            using System.Net.Sockets.TcpListener listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
                using PS4Connection connection = new PS4Connection();
                connection.IsDebugActive("127.0.0.1", timeoutMs: 200); // populate a failure first
                Assert.NotNull(connection.LastConnectionErrorDetail);

                bool reachable = connection.IsPayloadLoaderReachable("127.0.0.1", payloadPort: port, timeoutMs: 2000);

                Assert.True(reachable);
                Assert.Null(connection.LastConnectionErrorDetail);
            }
            finally
            {
                listener.Stop();
            }
        }

        [Fact]
        public void ReadMemory_ReturnsNull_WhenNotConnected()
        {
            using PS4Connection connection = new PS4Connection();
            byte[]? data = connection.ReadMemory(1, 0x1000, 4);
            Assert.Null(data);
        }

        [Fact]
        public void WriteMemory_DoesNotThrow_WhenNotConnected()
        {
            using PS4Connection connection = new PS4Connection();
            Exception? ex = Record.Exception(() => connection.WriteMemory(1, 0x1000, new byte[] { 1, 2, 3, 4 }));
            Assert.Null(ex);
        }

        [Fact]
        public void GetProcessMaps_ReturnsNull_WhenNotConnected()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.Null(connection.GetProcessMaps(1));
        }

        [Fact]
        public void GetProcessMaps_ReturnsNull_ForInvalidPid()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.Null(connection.GetProcessMaps(0));
            Assert.Null(connection.GetProcessMaps(-1));
        }

        [Fact]
        public void FindProcessId_ReturnsMinusOne_WhenNotConnected()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.Equal(-1, connection.FindProcessId("eboot.bin"));
        }

        [Fact]
        public void GetConsoleFirmwareText_ReturnsND_WhenNotConnected()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.Equal("N/D", connection.GetConsoleFirmwareText());
        }

        [Fact]
        public void TryGetGamePatchVersionFromFtp_ReturnsFalse_WhenNothingListens()
        {
            using PS4Connection connection = new PS4Connection();
            bool ok = connection.TryGetGamePatchVersionFromFtp("127.0.0.1", "CUSA00411", out string appVersion, preferredPort: 59999);
            Assert.False(ok);
            Assert.Equal(string.Empty, appVersion);
        }

        [Fact]
        public void GetRunningPayloadVersion_ReturnsNull_WhenNotConnected()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.Null(connection.GetRunningPayloadVersion());
        }

        [Fact]
        public void IsPayloadLoaderReachable_ReturnsFalse_WhenNothingListens()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.False(connection.IsPayloadLoaderReachable("127.0.0.1", payloadPort: 59998, timeoutMs: 200));
        }

        [Fact]
        public void IsFtpServerReachable_ReturnsFalse_WhenNothingListens()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.False(connection.IsFtpServerReachable("127.0.0.1", ftpPort: 59995, timeoutMs: 200));
        }

        [Fact]
        public void IsFtpServerReachable_ReturnsTrue_WhenSomethingListens()
        {
            using System.Net.Sockets.TcpListener listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
                using PS4Connection connection = new PS4Connection();
                Assert.True(connection.IsFtpServerReachable("127.0.0.1", ftpPort: port, timeoutMs: 2000));
            }
            finally
            {
                listener.Stop();
            }
        }

        [Fact]
        public void DownloadFtpFile_ReturnsFalse_WhenNothingListens()
        {
            using PS4Connection connection = new PS4Connection();
            string tempPath = System.IO.Path.GetTempFileName();
            try
            {
                Assert.False(connection.DownloadFtpFile("127.0.0.1", "/whatever", tempPath, preferredPort: 59997));
            }
            finally
            {
                System.IO.File.Delete(tempPath);
            }
        }

        [Fact]
        public void ListFtpDirectory_ReturnsNull_WhenNothingListens()
        {
            using PS4Connection connection = new PS4Connection();
            Assert.Null(connection.ListFtpDirectory("127.0.0.1", "/", preferredPort: 59996));
        }

        [Fact]
        public void PS4DBG_Connect_ThrowsSocketException_WhenNothingListens()
        {
            using PS4DBG ps4 = new PS4DBG("127.0.0.1");
            Assert.ThrowsAny<System.Net.Sockets.SocketException>(() => ps4.Connect());
        }

        [Fact]
        public void PS4DBG_Constructor_ThrowsForInvalidIpAddress()
        {
            Assert.ThrowsAny<FormatException>(() => new PS4DBG("not-an-ip"));
        }

        [Fact]
        public void PS4DBG_ReadMemory_Throws_WhenNotConnected()
        {
            using PS4DBG ps4 = new PS4DBG("127.0.0.1");
            Assert.Throws<InvalidOperationException>(() => ps4.ReadMemory(1, 0x1000, 4));
        }

        [Fact]
        public void PS4DBG_GetProcessMaps_Throws_WhenNotConnected()
        {
            using PS4DBG ps4 = new PS4DBG("127.0.0.1");
            Assert.Throws<InvalidOperationException>(() => ps4.GetProcessMaps(1));
        }
    }
}
