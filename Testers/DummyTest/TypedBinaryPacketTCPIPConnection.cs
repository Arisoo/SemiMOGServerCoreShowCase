using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace DummyTest
{

    public interface ITypedBinaryPacketTCPIPConnectionReceiver
    {
        void OnReceive(int size, int type, byte[]? bodystring); // message 1개의 수신완료 통보
        void OnClose();                                        // Recv 백그라운드 루프 에러 발생 시 곧바로 닫고 종료 통보
    }

    public sealed class TypedBinaryPacketTCPIPConnection : IDisposable
    {
        private const int HeaderSize = sizeof(int) * 2; // size(4) + type(4)

        private readonly ITypedBinaryPacketTCPIPConnectionReceiver _receiver;
        private readonly object _stateLock = new();
        private readonly SemaphoreSlim _connectLock = new(1, 1);
        private readonly SemaphoreSlim _sendLock = new(1, 1);

        private TcpClient? _client;
        private NetworkStream? _stream;
        private CancellationTokenSource? _cts;
        private long _sessionId;
        private bool _closeNotified;
        private bool _disposed;

        public bool IsConnected
        {
            get
            {
                lock (_stateLock)
                    return !_disposed && _stream is not null && _client is { Connected: true };
            }
        }

        public TypedBinaryPacketTCPIPConnection(ITypedBinaryPacketTCPIPConnectionReceiver receiver)
        {
            _receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
        }

        /// <summary>
        /// 연결성공통보를 따로 안하기 때문에 await ConnectAsync() 꼭 하기를
        /// </summary>
        /// <param name="ip"></param>
        /// <param name="port"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        /// <exception cref="ObjectDisposedException"></exception>
        public async Task ConnectAsync(string ip, int port, CancellationToken ct = default)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);

            await _connectLock.WaitAsync(ct);
            try
            {
                ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);

                // 기존 연결이 있다면 먼저 정리 (명시적 교체이므로 OnClose 미발생)
                Disconnect();

                TcpClient client = new() { NoDelay = true };
                try
                {
                    await client.ConnectAsync(ip, port, ct);
                }
                catch
                {
                    client.Dispose();
                    throw;
                }

                lock (_stateLock)
                {
                    if (_disposed)
                    {
                        client.Dispose();
                        throw new ObjectDisposedException(nameof(TypedStringPacketTCPIPConnection));
                    }

                    long sessionId = ++_sessionId;
                    _client = client;
                    _stream = client.GetStream();
                    _cts = new CancellationTokenSource();
                    _closeNotified = false;

                    _ = Task.Run(() => RecvAsync(sessionId, _stream, _cts.Token));
                }
            }
            finally
            {
                _connectLock.Release();
            }
        }

        public async Task SendAsync(int type, byte[] bodyBytes, CancellationToken ct = default)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);

            int totalSize = HeaderSize + bodyBytes.Length;
            byte[] packet = new byte[totalSize];

            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(0, 4), totalSize);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(4, 4), type);
            Buffer.BlockCopy(bodyBytes, 0, packet, HeaderSize, bodyBytes.Length);

            await _sendLock.WaitAsync(ct);
            try
            {
                NetworkStream? stream;
                lock (_stateLock)
                    stream = _stream;

                if (stream is null)
                    throw new InvalidOperationException("서버에 연결되어 있지 않습니다.");

                await stream.WriteAsync(packet, ct);
                await stream.FlushAsync(ct);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        public void Disconnect()
        {
            CancellationTokenSource? cts;
            NetworkStream? stream;
            TcpClient? client;

            lock (_stateLock)
            {
                _sessionId++;         // 이전 RecvAsync 세션 무효화
                _closeNotified = true; // 명시적 Disconnect 시 OnClose 억제
                DetachResourcesLocked(out cts, out stream, out client);
            }

            DisposeResources(cts, stream, client);
        }

        private async Task RecvAsync(long sessionId, NetworkStream stream, CancellationToken ct)
        {
            byte[] header = new byte[HeaderSize];

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await stream.ReadExactlyAsync(header, ct);

                    int size = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0, 4));
                    int type = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4, 4));

                    int bodySize = size - HeaderSize;
                    if (bodySize < 0)
                        throw new InvalidDataException($"잘못된 패킷 크기입니다. size={size}");

                    if (bodySize > 0)
                    {
                        byte[] bodyBytes = new byte[bodySize];
                        await stream.ReadExactlyAsync(bodyBytes, ct);
                        _receiver.OnReceive(size, type, bodyBytes);
                    }
                    else
                    {
                        _receiver.OnReceive(size, type, null);
                    }                        
                }
            }
            catch (Exception)
            {
                CancellationTokenSource? cts = null;
                NetworkStream? s = null;
                TcpClient? c = null;
                bool shouldNotify = false;

                lock (_stateLock)
                {
                    // 현재 활성 세션일 때만 닫고 종료 통보
                    if (_sessionId == sessionId)
                    {
                        DetachResourcesLocked(out cts, out s, out c);
                        if (!_closeNotified)
                        {
                            _closeNotified = true;
                            shouldNotify = true;
                        }
                    }
                }

                DisposeResources(cts, s, c);

                if (shouldNotify)
                    _receiver.OnClose();
            }
        }

        private void DetachResourcesLocked(
            out CancellationTokenSource? cts,
            out NetworkStream? stream,
            out TcpClient? client)
        {
            cts = _cts;
            stream = _stream;
            client = _client;

            _cts = null;
            _stream = null;
            _client = null;
        }

        private static void DisposeResources(
            CancellationTokenSource? cts,
            NetworkStream? stream,
            TcpClient? client)
        {
            try { cts?.Cancel(); } catch { }
            stream?.Dispose();
            client?.Dispose();
            cts?.Dispose();
        }

        public void Dispose()
        {
            if (Volatile.Read(ref _disposed))
                return;

            lock (_stateLock)
                _disposed = true;

            Disconnect();
        }
    }
}
