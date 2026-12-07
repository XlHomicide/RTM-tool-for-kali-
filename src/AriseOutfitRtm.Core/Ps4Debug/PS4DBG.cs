using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace AriseOutfitRtm.Core.Ps4Debug
{
    /// <summary>
    /// Minimal, cross-platform port of jogolden/ps4debug's "libdebug" C# client,
    /// trimmed to the commands an outfit-only tool needs (process lookup, raw
    /// memory read/write, firmware/version query, console notify). The wire
    /// protocol (magic, command IDs, packet layout) is unchanged so this stays
    /// compatible with ps4debug and ps4debug-NG (Pharaoh2k) running on the PS4 -
    /// nothing here is an invented protocol.
    /// </summary>
    public sealed class PS4DBG : IDisposable
    {
        private const int Ps4dbgPort = 744;
        private const int NetMaxLength = 0x20000; // 128kb, matches server rx/tx buffer
        private const uint CmdPacketMagic = 0xFFAABBCC;
        private const int CmdPacketSize = 12;
        private const int ConnectTimeoutMs = 5000;

        private enum Cmd : uint
        {
            Version = 0xBD000001,
            ExtFwVersion = 0xBD000500,

            ProcList = 0xBDAA0001,
            ProcRead = 0xBDAA0002,
            ProcWrite = 0xBDAA0003,
            ProcMaps = 0xBDAA0004,
            ProcInfo = 0xBDAA000A,

            ConsoleNotify = 0xBDDD0004,
            ConsoleEnd = 0xBDDD0002,
        }

        private enum CmdStatus : uint
        {
            Success = 0x80000000,
            Error = 0xF0000001,
            TooMuchData = 0xF0000002,
            DataNull = 0xF0000003,
            AlreadyDebug = 0xF0000004,
            InvalidIndex = 0xF0000005,
        }

        private readonly Socket sock;
        private readonly IPEndPoint endpoint;

        public bool IsConnected { get; private set; }

        public PS4DBG(string ip)
        {
            IPAddress addr = IPAddress.Parse(ip);
            endpoint = new IPEndPoint(addr, Ps4dbgPort);
            sock = new Socket(endpoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        }

        /// <summary>
        /// Connects with a bounded timeout. A refused connection (nothing listening)
        /// still fails immediately with the usual SocketException; only a console
        /// that is unreachable/unresponsive (bad IP, firewalled, powered off) is now
        /// bounded to <see cref="ConnectTimeoutMs"/> instead of hanging on the OS's
        /// default TCP connect timeout (which can be a minute or more).
        /// </summary>
        public bool Connect()
        {
            if (IsConnected)
                return true;

            sock.NoDelay = true;
            sock.ReceiveBufferSize = NetMaxLength;
            sock.SendBufferSize = NetMaxLength;
            sock.ReceiveTimeout = 10_000;
            sock.SendTimeout = 10_000;

            IAsyncResult result = sock.BeginConnect(endpoint, null, null);
            bool signaled = result.AsyncWaitHandle.WaitOne(ConnectTimeoutMs);
            if (!signaled)
            {
                try { sock.Close(); } catch { /* best-effort */ }
                throw new TimeoutException(
                    $"No response from {endpoint.Address}:{Ps4dbgPort} within {ConnectTimeoutMs / 1000}s.");
            }

            sock.EndConnect(result); // throws the usual SocketException if the connection was refused
            IsConnected = true;
            return true;
        }

        public void Disconnect()
        {
            if (!IsConnected)
                return;

            try { SendCmdPacket(Cmd.ConsoleEnd, 0); } catch { /* best-effort */ }
            try { sock.Shutdown(SocketShutdown.Both); } catch { /* ignore */ }
            sock.Close();
            IsConnected = false;
        }

        public void Dispose() => Disconnect();

        /// <summary>
        /// CMD_EXT_FW_VERSION: returns firmware as major*100+minor (e.g. 1402 = 14.02).
        /// Matches libdebug's GetExtFWVersion exactly: this command replies with the
        /// raw 2-byte value directly, with no status word first.
        /// </summary>
        public int GetExtFwVersion()
        {
            CheckConnected();
            SendCmdPacket(Cmd.ExtFwVersion, 0);
            byte[] data = ReceiveData(2);
            return BitConverter.ToUInt16(data, 0);
        }

        public string GetConsoleDebugVersion()
        {
            CheckConnected();
            SendCmdPacket(Cmd.Version, 0);

            byte[] ldata = new byte[4];
            ReceiveExact(ldata, 4);
            int length = BitConverter.ToInt32(ldata, 0);

            byte[] data = ReceiveData(length);
            return ConvertAscii(data, 0);
        }

        public ProcessList GetProcessList()
        {
            CheckConnected();
            SendCmdPacket(Cmd.ProcList, 0);
            CheckStatus();

            byte[] countBytes = new byte[4];
            ReceiveExact(countBytes, 4);
            int number = BitConverter.ToInt32(countBytes, 0);

            const int entrySize = 36;
            byte[] processData = ReceiveData(number * entrySize);

            string[] names = new string[number];
            int[] pids = new int[number];
            for (int i = 0; i < number; i++)
            {
                int offset = i * entrySize;
                names[i] = ConvertAscii(processData, offset);
                pids[i] = BitConverter.ToInt32(processData, offset + 32);
            }

            return new ProcessList(number, names, pids);
        }

        public ProcessInfo GetProcessInfo(int pid)
        {
            CheckConnected();
            SendCmdPacket(Cmd.ProcInfo, 4, pid);
            CheckStatus();

            byte[] data = ReceiveData(188);
            return BytesToStruct<ProcessInfo>(data);
        }

        public byte[] ReadMemory(int pid, ulong address, int length)
        {
            CheckConnected();
            SendCmdPacket(Cmd.ProcRead, 16, pid, address, length);
            CheckStatus();
            return ReceiveData(length);
        }

        public void WriteMemory(int pid, ulong address, byte[] data)
        {
            CheckConnected();
            SendCmdPacket(Cmd.ProcWrite, 16, pid, address, data.Length);
            CheckStatus();
            SendData(data, data.Length);
            CheckStatus();
        }

        // CMD_PROC_MAPS (0xBDAA0004): same command ID and 58-byte entry layout
        // (char name[32]; uint64 start, end, offset; uint16 prot) in both
        // jogolden/ps4debug's reference client and the bundled ps4debug-NG fork's
        // own protocol.h/proc.h - verified against both sources, not guessed.
        private const int ProcMapEntrySize = 58;

        public ProcessMap GetProcessMaps(int pid)
        {
            CheckConnected();
            SendCmdPacket(Cmd.ProcMaps, 4, pid);
            CheckStatus();

            byte[] countBytes = new byte[4];
            ReceiveExact(countBytes, 4);
            int number = BitConverter.ToInt32(countBytes, 0);

            byte[] data = ReceiveData(number * ProcMapEntrySize);

            MemoryEntry[] entries = new MemoryEntry[number];
            for (int i = 0; i < number; i++)
            {
                int offset = i * ProcMapEntrySize;
                entries[i] = new MemoryEntry
                {
                    name = ConvertAscii(data, offset),
                    start = BitConverter.ToUInt64(data, offset + 32),
                    end = BitConverter.ToUInt64(data, offset + 40),
                    offset = BitConverter.ToUInt64(data, offset + 48),
                    prot = BitConverter.ToUInt16(data, offset + 56),
                };
            }

            return new ProcessMap(pid, entries);
        }

        public void Notify(int messageType, string message)
        {
            CheckConnected();
            string raw = message + "\0";
            SendCmdPacket(Cmd.ConsoleNotify, 8, messageType, raw.Length);
            SendData(Encoding.ASCII.GetBytes(raw), raw.Length);
            CheckStatus();
        }

        // ---- wire helpers, ported 1:1 from libdebug's framing ----------------

        private void SendCmdPacket(Cmd cmd, int length, params object[] fields)
        {
            byte[] header = new byte[CmdPacketSize];
            BitConverter.GetBytes(CmdPacketMagic).CopyTo(header, 0);
            BitConverter.GetBytes((uint)cmd).CopyTo(header, 4);
            BitConverter.GetBytes((uint)length).CopyTo(header, 8);
            SendData(header, CmdPacketSize);

            if (length <= 0)
                return;

            using MemoryStream ms = new MemoryStream();
            foreach (object field in fields)
            {
                byte[]? bytes = field switch
                {
                    byte b => new[] { b },
                    short s => BitConverter.GetBytes(s),
                    ushort us => BitConverter.GetBytes(us),
                    int i => BitConverter.GetBytes(i),
                    uint u => BitConverter.GetBytes(u),
                    long l => BitConverter.GetBytes(l),
                    ulong ul => BitConverter.GetBytes(ul),
                    byte[] arr => arr,
                    _ => null,
                };
                if (bytes != null)
                    ms.Write(bytes, 0, bytes.Length);
            }

            byte[] data = ms.ToArray();
            SendData(data, length);
        }

        private void SendData(byte[] data, int length)
        {
            int left = length;
            int offset = 0;
            while (left > 0)
            {
                int chunk = Math.Min(left, NetMaxLength);
                int sent = sock.Send(data, offset, chunk, SocketFlags.None);
                offset += sent;
                left -= sent;
            }
        }

        private byte[] ReceiveData(int length)
        {
            byte[] data = new byte[length];
            ReceiveExact(data, length);
            return data;
        }

        private void ReceiveExact(byte[] buffer, int length)
        {
            int left = length;
            int offset = 0;
            while (left > 0)
            {
                int recv = sock.Receive(buffer, offset, Math.Min(left, NetMaxLength), SocketFlags.None);
                if (recv == 0)
                    throw new IOException("ps4debug: connection closed by remote host");
                offset += recv;
                left -= recv;
            }
        }

        private CmdStatus ReceiveStatus()
        {
            byte[] status = new byte[4];
            ReceiveExact(status, 4);
            return (CmdStatus)BitConverter.ToUInt32(status, 0);
        }

        private void CheckStatus()
        {
            CmdStatus status = ReceiveStatus();
            if (status != CmdStatus.Success)
                throw new Ps4DebugProtocolException(status.ToString());
        }

        private void CheckConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("ps4debug: not connected");
        }

        private static string ConvertAscii(byte[] data, int offset)
        {
            int length = Array.IndexOf(data, (byte)0, offset);
            length = length < 0 ? data.Length - offset : length - offset;
            return Encoding.ASCII.GetString(data, offset, length);
        }

        private static T BytesToStruct<T>(byte[] data) where T : struct
        {
            int size = System.Runtime.InteropServices.Marshal.SizeOf<T>();
            IntPtr ptr = System.Runtime.InteropServices.Marshal.AllocHGlobal(size);
            try
            {
                System.Runtime.InteropServices.Marshal.Copy(data, 0, ptr, size);
                return System.Runtime.InteropServices.Marshal.PtrToStructure<T>(ptr);
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.FreeHGlobal(ptr);
            }
        }
    }

    public sealed class Ps4DebugProtocolException : Exception
    {
        public Ps4DebugProtocolException(string status) : base($"ps4debug status: {status}") { }
    }
}
