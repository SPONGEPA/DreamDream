using System;
using System.IO;
using System.Net.Sockets;
using System.Collections.Generic;

namespace DreamNet
{
    internal enum Packet : byte { Hello = 1, State, Rejected, Choose, Ready, Input, Ping, Loaded, Intent, Loadout }

    internal sealed class Peer : IDisposable
    {
        public const ushort Version = 0xD101, SceneVersion = 0xD207;
        private const int Limit = 60 * 1024;
        private readonly Socket socket;
        private readonly byte[] incoming = new byte[Limit + 2];
        private readonly Queue<byte[]> commands = new Queue<byte[]>();
        private byte[] latest, sending;
        private int used, offset;
        public int Id;
        public double LastRead;
        public string Rejection;

        public Peer(Socket socket, double now)
        {
            this.socket = socket;
            socket.Blocking = false;
            socket.NoDelay = true;
            LastRead = now;
        }

        public static byte[] Frame(Packet kind, Action<BinaryWriter> body)
        {
            using (var stream = new MemoryStream(512))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((ushort)0);
                writer.Write((byte)kind);
                if (body != null) body(writer);
                if (stream.Length > Limit + 2) throw new InvalidDataException("房间数据过长");
                stream.Position = 0;
                writer.Write((ushort)(stream.Length - 2));
                return stream.ToArray();
            }
        }

        public void Queue(Packet kind, Action<BinaryWriter> body)
        {
            if (commands.Count >= 48) throw new IOException("连接拥堵");
            commands.Enqueue(Frame(kind, body));
        }

        public void Publish(Match game, bool sceneBattle = false, int sequence = 0, byte[] frame = null, bool preserve = false)
        {
            Action<BinaryWriter> write = delegate(BinaryWriter w)
            {
                w.Write(sceneBattle ? SceneVersion : Version);
                w.Write((byte)Id);
                Snapshot.Write(w, game, sceneBattle);
                if (!sceneBattle) return;
                w.Write(sequence);
                w.Write((ushort)(frame == null ? 0 : frame.Length));
                if (frame != null) w.Write(frame);
            };
            if (preserve)
            {
                latest = null;
                Queue(Packet.State, write);
            }
            else latest = Frame(Packet.State, write);
        }

        public void Reject(string message)
        {
            Rejection = message;
            latest = null;
            Queue(Packet.Rejected, w => w.Write(message));
        }

        public bool Flush()
        {
            for (int i = 0; i < 12; i++)
            {
                if (sending == null)
                {
                    if (commands.Count > 0) sending = commands.Dequeue();
                    else { sending = latest; latest = null; }
                    if (sending == null) return true;
                    offset = 0;
                }
                SocketError error;
                int n = socket.Send(sending, offset, sending.Length - offset, SocketFlags.None, out error);
                if (error == SocketError.WouldBlock || error == SocketError.NoBufferSpaceAvailable) return false;
                if (error != SocketError.Success) throw new SocketException((int)error);
                if (n <= 0) throw new EndOfStreamException();
                offset += n;
                if (offset == sending.Length) sending = null;
            }
            return false;
        }

        public void Receive(double now, Action<Packet, BinaryReader> handle)
        {
            int frames = 0;
            for (int attempt = 0; attempt < 6 && Rejection == null && socket.Poll(0, SelectMode.SelectRead); attempt++)
            {
                SocketError error;
                int n = socket.Receive(incoming, used, incoming.Length - used, SocketFlags.None, out error);
                if (error == SocketError.WouldBlock) break;
                if (error != SocketError.Success) throw new SocketException((int)error);
                if (n == 0) throw new EndOfStreamException();
                used += n;
                int start = 0;
                while (used - start >= 2 && Rejection == null)
                {
                    int size = incoming[start] | (incoming[start + 1] << 8);
                    if (size < 1 || size > Limit) throw new InvalidDataException("无效数据长度");
                    if (used - start < 2 + size) break;
                    if (++frames > 64) throw new InvalidDataException("发送过于频繁");
                    using (var stream = new MemoryStream(incoming, start + 2, size, false))
                    using (var reader = new BinaryReader(stream))
                    {
                        handle((Packet)reader.ReadByte(), reader);
                        if (stream.Position != stream.Length && Rejection == null) throw new InvalidDataException("消息含有多余数据");
                    }
                    LastRead = now;
                    start += 2 + size;
                }
                used -= start;
                if (used > 0 && start > 0) Buffer.BlockCopy(incoming, start, incoming, 0, used);
            }
        }

        public void Dispose()
        {
            socket.Close();
        }
    }
}
