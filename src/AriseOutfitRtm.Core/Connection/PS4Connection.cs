using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AriseOutfitRtm.Core.Ps4Debug;

namespace AriseOutfitRtm.Core.Connection
{
    /// <summary>
    /// Ported from Arise RTM's PS4Connection.cs. Handles the GoldHEN payload-loader
    /// handoff (raw TCP port 9090) and the ps4debug command connection (port 744),
    /// exactly as the original Windows tool does - nothing invented here.
    /// </summary>
    public sealed class PS4Connection : IDisposable
    {
        private PS4DBG? ps4;

        public bool IsConnected { get; private set; }

        /// <summary>
        /// The real reason the most recent <see cref="IsDebugActive"/>,
        /// <see cref="IsPayloadLoaderReachable"/> or <see cref="InjectPayload"/> call
        /// failed - e.g. "Connection refused", "Connection timed out", "No route to
        /// host" - as reported by the socket itself, not a guess. Null after a call
        /// that succeeded, or before any of them have run.
        /// </summary>
        public string? LastConnectionErrorDetail { get; private set; }

        private static string DescribeSocketFailure(Exception ex, int timeoutMs) =>
            ex switch
            {
                SocketException se when se.SocketErrorCode == SocketError.ConnectionRefused =>
                    "connection refused (nothing is listening on that port)",
                SocketException se when se.SocketErrorCode == SocketError.HostUnreachable
                    || se.SocketErrorCode == SocketError.NetworkUnreachable =>
                    "host unreachable (check the IP address and that you're on the same network)",
                SocketException se when se.SocketErrorCode == SocketError.TimedOut =>
                    $"connection timed out after {timeoutMs} ms",
                SocketException se => se.SocketErrorCode.ToString(),
                _ => ex.Message,
            };

        /// <summary>True if something is already answering on the ps4debug command port.</summary>
        public bool IsDebugActive(string ip, int timeoutMs = 500)
        {
            try
            {
                using TcpClient client = new TcpClient();
                var result = client.BeginConnect(ip, 744, null, null);
                bool success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(timeoutMs));
                if (success)
                {
                    client.EndConnect(result);
                    LastConnectionErrorDetail = null;
                    return true;
                }
                LastConnectionErrorDetail = $"connection timed out after {timeoutMs} ms";
            }
            catch (Exception ex)
            {
                // treated as "not active" - caller will fall back to injecting the payload
                LastConnectionErrorDetail = DescribeSocketFailure(ex, timeoutMs);
            }
            return false;
        }

        /// <summary>
        /// Sends the ps4debug payload to GoldHEN's "Payload Loader" server (default
        /// port 9090). This is GoldHEN's own loader protocol: connect and send the
        /// raw ELF bytes. Requires "Payload Loader" to be enabled in GoldHEN's
        /// Server Settings on the console.
        /// </summary>
        public bool InjectPayload(string ip, string payloadPath, int payloadPort = 9090)
        {
            try
            {
                if (!File.Exists(payloadPath))
                {
                    LastConnectionErrorDetail = $"payload file not found at \"{payloadPath}\"";
                    return false;
                }

                byte[] data = File.ReadAllBytes(payloadPath);

                using Socket sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                sock.ReceiveTimeout = 3000;
                sock.SendTimeout = 3000;
                sock.Connect(ip, payloadPort);
                sock.Send(data);
                sock.Close();
                LastConnectionErrorDetail = null;
                return true;
            }
            catch (Exception ex)
            {
                LastConnectionErrorDetail = DescribeSocketFailure(ex, 3000);
                return false;
            }
        }

        public void Connect(string ip)
        {
            ps4 = new PS4DBG(ip);
            ps4.Connect();
            IsConnected = true;
        }

        public void Disconnect()
        {
            ps4?.Disconnect();
            IsConnected = false;
        }

        public void Dispose() => Disconnect();

        public void Notify(string message)
        {
            if (IsConnected)
                ps4!.Notify(222, message);
        }

        public int FindProcessId(string processName)
        {
            if (!IsConnected)
                return -1;

            ProcessList list = ps4!.GetProcessList();
            ProcessEntry? proc = list.FindProcess(processName);
            return proc?.Pid ?? -1;
        }

        public int GetConsoleFirmwareRaw()
        {
            if (!IsConnected || ps4 == null)
                return 0;
            return ps4.GetExtFwVersion();
        }

        public string GetConsoleFirmwareText()
        {
            int raw = GetConsoleFirmwareRaw();
            if (raw <= 0)
                return "N/D";

            int major = raw / 100;
            int minor = raw % 100;
            return $"{major}.{minor:00}";
        }

        /// <summary>CMD_VERSION: the running ps4debug payload's own version string, as it reports itself - not a file property.</summary>
        public string? GetRunningPayloadVersion()
        {
            if (!IsConnected || ps4 == null)
                return null;
            try
            {
                return ps4.GetConsoleDebugVersion();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// True if something is already answering on GoldHEN's Payload Loader port (9090),
        /// without sending it anything - a reachability check only, distinct from
        /// <see cref="InjectPayload"/> which actually sends the payload.
        /// </summary>
        public bool IsPayloadLoaderReachable(string ip, int payloadPort = 9090, int timeoutMs = 500)
        {
            try
            {
                using TcpClient client = new TcpClient();
                var result = client.BeginConnect(ip, payloadPort, null, null);
                bool success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(timeoutMs));
                if (success)
                {
                    client.EndConnect(result);
                    LastConnectionErrorDetail = null;
                    return true;
                }
                LastConnectionErrorDetail = $"connection timed out after {timeoutMs} ms";
            }
            catch (Exception ex)
            {
                // treated as "not reachable"
                LastConnectionErrorDetail = DescribeSocketFailure(ex, timeoutMs);
            }
            return false;
        }

        /// <summary>
        /// True if something is already answering on GoldHEN's FTP server port (2121 by
        /// default) - a reachability check only, no login attempted. Used purely as a
        /// corroborating signal: if this is reachable but <see cref="IsPayloadLoaderReachable"/>
        /// is not, GoldHEN itself is running and the Payload Loader setting specifically is
        /// off, rather than GoldHEN/the jailbreak not being active at all.
        /// </summary>
        public bool IsFtpServerReachable(string ip, int ftpPort = 2121, int timeoutMs = 500)
        {
            try
            {
                using TcpClient client = new TcpClient();
                var result = client.BeginConnect(ip, ftpPort, null, null);
                bool success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(timeoutMs));
                if (success)
                {
                    client.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                // not reachable - callers only use this as a secondary signal, not an error path
            }
            return false;
        }

        public bool TryGetProcessInfo(int pid, out ProcessInfo processInfo)
        {
            processInfo = default;
            if (!IsConnected || ps4 == null || pid <= 0)
                return false;

            try
            {
                processInfo = ps4.GetProcessInfo(pid);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public byte[]? ReadMemory(int pid, ulong address, int size)
        {
            if (!IsConnected)
                return null;
            return ps4!.ReadMemory(pid, address, size);
        }

        public void WriteMemory(int pid, ulong address, byte[] data)
        {
            if (IsConnected)
                ps4!.WriteMemory(pid, address, data);
        }

        /// <summary>Lists the target process's memory regions (module/segment name, bounds, protection) via CMD_PROC_MAPS.</summary>
        public ProcessMap? GetProcessMaps(int pid)
        {
            if (!IsConnected || ps4 == null || pid <= 0)
                return null;
            return ps4.GetProcessMaps(pid);
        }

        /// <summary>
        /// Reads APP_VER/VERSION out of the title's param.sfo over the console's FTP
        /// server (GoldHEN exposes one for exactly this purpose), so the game patch
        /// can be confirmed before any outfit write is attempted. Ported from
        /// PS4Connection.TryGetGamePatchVersionFromFtp.
        /// </summary>
        public bool TryGetGamePatchVersionFromFtp(string consoleIp, string titleId, out string appVersion, int preferredPort = 2121)
        {
            appVersion = string.Empty;
            if (string.IsNullOrWhiteSpace(consoleIp) || string.IsNullOrWhiteSpace(titleId))
                return false;

            string cleanTitleId = titleId.Trim().ToUpperInvariant();
            string[] candidatePaths =
            {
                $"/system_data/priv/appmeta/{cleanTitleId}/param.sfo",
                $"/user/appmeta/{cleanTitleId}/param.sfo",
                $"/mnt/sandbox/{cleanTitleId}_000/app0/sce_sys/param.sfo",
            };
            int[] ftpPorts = preferredPort == 21 ? new[] { 21, 2121 } : new[] { preferredPort, 2121, 21 };

            foreach (string remotePath in candidatePaths)
            {
                if (!TryDownloadFileFromFtp(consoleIp, remotePath, ftpPorts, WebRequestMethods.Ftp.DownloadFile, out byte[]? sfoBytes))
                    continue;

                if (sfoBytes != null && sfoBytes.Length > 0 && TryParseSfoAppVersion(sfoBytes, out appVersion))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Downloads any file from the console's GoldHEN FTP server to a local path - the
        /// same mechanism <see cref="TryGetGamePatchVersionFromFtp"/> already uses for
        /// param.sfo, generalized to an arbitrary remote path (Console Manager's FTP browser).
        /// </summary>
        public bool DownloadFtpFile(string consoleIp, string remotePath, string localPath, int preferredPort = 2121)
        {
            int[] ftpPorts = preferredPort == 21 ? new[] { 21, 2121 } : new[] { preferredPort, 2121, 21 };
            if (!TryDownloadFileFromFtp(consoleIp, remotePath, ftpPorts, WebRequestMethods.Ftp.DownloadFile, out byte[]? data) || data == null)
                return false;

            File.WriteAllBytes(localPath, data);
            return true;
        }

        /// <summary>
        /// Lists a directory on the console's GoldHEN FTP server, parsed via
        /// <see cref="FtpDirectoryListingParser"/>. Uses the standard FTP LIST command -
        /// the same server already relied on for param.sfo reads.
        /// </summary>
        public List<FtpEntry>? ListFtpDirectory(string consoleIp, string remotePath, int preferredPort = 2121)
        {
            int[] ftpPorts = preferredPort == 21 ? new[] { 21, 2121 } : new[] { preferredPort, 2121, 21 };
            if (!TryDownloadFileFromFtp(consoleIp, remotePath, ftpPorts, WebRequestMethods.Ftp.ListDirectoryDetails, out byte[]? data) || data == null)
                return null;

            string listing = Encoding.UTF8.GetString(data);
            return FtpDirectoryListingParser.Parse(listing);
        }

        private static bool TryDownloadFileFromFtp(string consoleIp, string remotePath, int[] ftpPorts, string method, out byte[]? data)
        {
            data = null;
            NetworkCredential[] credentials =
            {
                new NetworkCredential("anonymous", "anonymous"),
                new NetworkCredential("anonymous", string.Empty),
                new NetworkCredential(string.Empty, string.Empty),
            };
            bool[] passiveModes = { true, false };

            foreach (NetworkCredential credential in credentials)
            {
                foreach (bool usePassive in passiveModes)
                {
                    foreach (int ftpPort in ftpPorts)
                    {
                        try
                        {
                            string url = $"ftp://{consoleIp}:{ftpPort}{remotePath}";
#pragma warning disable SYSLIB0014 // FtpWebRequest is obsolete but still functional and cross-platform on .NET; GoldHEN's FTP server speaks plain legacy FTP.
                            FtpWebRequest request = (FtpWebRequest)WebRequest.Create(url);
#pragma warning restore SYSLIB0014
                            request.Method = method;
                            request.Credentials = credential;
                            request.UseBinary = true;
                            request.UsePassive = usePassive;
                            request.KeepAlive = false;
                            request.EnableSsl = false;
                            request.Proxy = null;
                            request.Timeout = 8000;
                            request.ReadWriteTimeout = 8000;

                            using FtpWebResponse response = (FtpWebResponse)request.GetResponse();
                            using Stream? responseStream = response.GetResponseStream();
                            if (responseStream == null)
                                continue;

                            using MemoryStream memory = new MemoryStream();
                            responseStream.CopyTo(memory);
                            data = memory.ToArray();
                            if (data.Length > 0)
                                return true;
                        }
                        catch
                        {
                            // try the next credential/mode/port combination
                        }
                    }
                }
            }
            return false;
        }

        private static bool TryParseSfoAppVersion(byte[] data, out string appVersion)
        {
            appVersion = string.Empty;

            int sfoOffset = -1;
            for (int i = 0; i <= data.Length - 4; i++)
            {
                if (data[i] == 0x00 && data[i + 1] == 0x50 && data[i + 2] == 0x53 && data[i + 3] == 0x46)
                {
                    sfoOffset = i;
                    break;
                }
            }
            if (sfoOffset < 0)
                return false;

            if (sfoOffset + 0x14 > data.Length)
                return false;

            uint keyTableOffset = BitConverter.ToUInt32(data, sfoOffset + 0x08);
            uint dataTableOffset = BitConverter.ToUInt32(data, sfoOffset + 0x0C);
            uint entryCount = BitConverter.ToUInt32(data, sfoOffset + 0x10);
            if (entryCount == 0 || entryCount > 1024)
                return false;

            int indexTableStart = sfoOffset + 0x14;
            int keyTableStart = sfoOffset + (int)keyTableOffset;
            int valueTableStart = sfoOffset + (int)dataTableOffset;

            for (int i = 0; i < entryCount; i++)
            {
                int entryOffset = indexTableStart + (i * 0x10);
                if (entryOffset + 0x10 > data.Length)
                    break;

                ushort keyOffset = BitConverter.ToUInt16(data, entryOffset + 0x00);
                ushort format = BitConverter.ToUInt16(data, entryOffset + 0x02);
                uint paramLen = BitConverter.ToUInt32(data, entryOffset + 0x04);
                uint valueOffset = BitConverter.ToUInt32(data, entryOffset + 0x0C);

                int keyStart = keyTableStart + keyOffset;
                string key = ReadNullTerminatedAscii(data, keyStart);
                if (!string.Equals(key, "APP_VER", StringComparison.OrdinalIgnoreCase))
                    continue;

                int valueStart = valueTableStart + (int)valueOffset;
                string value = ReadSfoStringValue(data, valueStart, paramLen, format);
                if (string.IsNullOrWhiteSpace(value))
                    continue;

                appVersion = value;
                return true;
            }

            return false;
        }

        private static string ReadNullTerminatedAscii(byte[] data, int start)
        {
            if (start < 0 || start >= data.Length)
                return string.Empty;

            int end = start;
            while (end < data.Length && data[end] != 0x00)
                end++;

            int length = end - start;
            return length <= 0 ? string.Empty : Encoding.ASCII.GetString(data, start, length).Trim();
        }

        private static string ReadSfoStringValue(byte[] data, int start, uint length, ushort format)
        {
            if (start < 0 || start >= data.Length || length == 0)
                return string.Empty;

            int maxLength = (int)Math.Min(length, (uint)(data.Length - start));
            if (maxLength <= 0)
                return string.Empty;

            if (format != 0x0204 && format != 0x0004)
                return string.Empty;

            string raw = Encoding.UTF8.GetString(data, start, maxLength);
            int nullIndex = raw.IndexOf('\0');
            if (nullIndex >= 0)
                raw = raw.Substring(0, nullIndex);
            return raw.Trim();
        }
    }
}
