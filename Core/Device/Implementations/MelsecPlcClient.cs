using System;
using System.Threading;
using System.Threading.Tasks;
using Communication.Core.Device.Interfaces;
using Communication.Core.Utils;
using HslCommunication;
using HslCommunication.Profinet.Melsec;
using Microsoft.Extensions.Logging;

namespace Communication.Core.Device.Implementations
{
    public class MelsecPlcClient : IPlcClient
    {
        private readonly string _ip;
        private readonly int _port;
        private readonly ILogger<MelsecPlcClient> _logger;
        private readonly MelsecMcNet _melsecNet;
        private bool _isConnected;
        private System.Collections.Generic.List<ReadChunkGroup>? _cachedChunkGroups;
        private readonly object _cacheLock = new object();
        private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

        public event EventHandler<bool>? ConnectionStateChanged;

        public bool IsConnected
        {
            get => _isConnected;
            private set
            {
                if (_isConnected != value)
                {
                    _isConnected = value;
                    ConnectionStateChanged?.Invoke(this, _isConnected);
                }
            }
        }

        public MelsecPlcClient(string ip, int port, string? protocol, ILogger<MelsecPlcClient> logger)
        {
            _ip = ip;
            _port = port;
            _logger = logger;
            
            if (string.Equals(protocol, "ascii", StringComparison.OrdinalIgnoreCase))
            {
                _melsecNet = new MelsecMcAsciiNet(ip, port)
                {
                    ConnectTimeOut = 5000,
                    ReceiveTimeOut = 10000
                };
            }
            else
            {
                _melsecNet = new MelsecMcNet(ip, port)
                {
                    ConnectTimeOut = 5000,
                    ReceiveTimeOut = 10000
                };
            }
        }

        public async Task<OperationResult> ConnectAsync()
        {
            await _lock.WaitAsync();
            try
            {
                if (IsConnected) return OperationResult.Success();

                _logger.LogInformation($"Connecting to Melsec PLC at {_ip}:{_port}...");
                try
                {
                    // 即使是单独运行，重连前也必须主动清理底层Socket资源，否则连续重连仍会导致套接字泄露
                    await _melsecNet.ConnectCloseAsync();

                    var result = await _melsecNet.ConnectServerAsync();
                    IsConnected = result.IsSuccess;
                    
                    if (IsConnected)
                    {
                        _logger.LogInformation($"Successfully connected to Melsec PLC at {_ip}:{_port}");
                        return OperationResult.Success();
                    }
                    else
                    {
                        _logger.LogWarning($"Failed to connect to Melsec PLC at {_ip}:{_port}. Reason: {result.Message}");
                        return OperationResult.Failure(result.Message);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Exception occurred while connecting to Melsec PLC at {_ip}:{_port}");
                    return OperationResult.Failure(ex.Message, ex);
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task DisconnectAsync()
        {
            await _lock.WaitAsync();
            try
            {
                await _melsecNet.ConnectCloseAsync();
                _logger.LogInformation($"Disconnected from Melsec PLC at {_ip}:{_port}");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Exception occurred while disconnecting from Melsec PLC at {_ip}:{_port}");
            }
            finally
            {
                IsConnected = false;
                _lock.Release();
            }
        }

        public async Task<OperationResult<string>> ReadPlcTypeAsync()
        {
            if (!IsConnected) return OperationResult<string>.Failure("Not connected.");
            
            await _lock.WaitAsync();
            try
            {
                var response = await _melsecNet.ReadPlcTypeAsync();
                if (response.IsSuccess)
                {
                    return OperationResult<string>.Success(response.Content);
                }
                else
                {
                    return OperationResult<string>.Failure(response.Message);
                }
            }
            catch (Exception ex)
            {
                return OperationResult<string>.Failure(ex.Message, ex);
            }
            finally
            {
                _lock.Release();
            }
        }

        public Task<OperationResult<T>> ReadAsync<T>(string address)
        {
            // Implementation mapping HslCommunication methods based on T
            throw new NotImplementedException();
        }

        public Task<OperationResult> WriteAsync<T>(string address, T value)
        {
            // Implementation mapping HslCommunication methods based on T
            throw new NotImplementedException();
        }

        public async Task<OperationResult> WriteDataAsync(Communication.Core.Core.PLCData data)
        {
            if (!IsConnected) return OperationResult.Failure("Not connected.");
            await _lock.WaitAsync();
            try
            {
                var realAddr = data.Addr;
                var scale = data.Scale ?? 1;
                var datatype = data.DataType?.ToLower() ?? "";
                
                string addrStr = realAddr;
                int bitIndex = -1;
                if (addrStr.Contains("."))
                {
                    var parts = addrStr.Split('.');
                    addrStr = parts[0];
                    if (parts.Length > 1) int.TryParse(parts[1], out bitIndex);
                }
                
                HslCommunication.OperateResult writeResult = new HslCommunication.OperateResult();

                if (datatype == "bit")
                {
                    bool bVal = (data.Data == "1" || data.Data.ToLower() == "true");
                    if (data.Reverse.HasValue && data.Reverse.Value) bVal = !bVal;
                    
                    if (bitIndex >= 0) return OperationResult.Failure("直接按位写入寄存器(D.x)在此版本暂不支持");
                    else writeResult = await _melsecNet.WriteAsync(realAddr, bVal);
                }
                else if (datatype == "word")
                {
                    var setdata = double.Parse(data.Data) / scale;
                    writeResult = await _melsecNet.WriteAsync(realAddr, (short)Math.Round(setdata));
                }
                else if (datatype == "int")
                {
                    var setdata = double.Parse(data.Data) / scale;
                    writeResult = await _melsecNet.WriteAsync(realAddr, (short)Math.Round(setdata));
                }
                else if (datatype == "dint")
                {
                    var setdata = double.Parse(data.Data) / scale;
                    writeResult = await _melsecNet.WriteAsync(realAddr, (int)Math.Round(setdata));
                }
                else if (datatype == "dword")
                {
                    var setdata = double.Parse(data.Data) / scale;
                    writeResult = await _melsecNet.WriteAsync(realAddr, (uint)Math.Round(setdata));
                }
                else if (datatype == "real")
                {
                    var setdata = (float)(double.Parse(data.Data) / scale);
                    writeResult = await _melsecNet.WriteAsync(realAddr, setdata);
                }
                else if (datatype == "ascii")
                {
                    writeResult = await _melsecNet.WriteAsync(realAddr, data.Data);
                }

                if (!writeResult.IsSuccess) return OperationResult.Failure(writeResult.Message);

                data.IsChanged = (data.OldData != data.Data);
                data.OldData = data.Data;
                return OperationResult.Success();
            }
            catch (Exception ex)
            {
                return OperationResult.Failure($"Write failed: {ex.Message}", ex);
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<OperationResult> RefreshDataAsync(System.Collections.Generic.IEnumerable<Communication.Core.Core.PLCData> points)
        {
            if (!IsConnected) return OperationResult.Failure("Not connected.");
            if (points == null || !System.Linq.Enumerable.Any(points)) return OperationResult.Success();

            await _lock.WaitAsync();
            try
            {
                if (_cachedChunkGroups == null)
                {
                    lock (_cacheLock)
                    {
                        if (_cachedChunkGroups == null)
                        {
                            _cachedChunkGroups = BuildChunkGroups(points);
                        }
                    }
                }

                foreach (var chunk in _cachedChunkGroups)
                {
                    await ReadChunkAsync(chunk.Prefix, chunk.MinIndex, chunk.Length, chunk.Points, chunk.IsBitRegion);
                }
                return OperationResult.Success();
            }
            catch (Exception ex)
            {
                if (ex.InnerException is System.Net.Sockets.SocketException || ex.Message.Contains("连接") || ex.Message.Contains("失败") || ex.Message.Contains("Socket") || ex.Message.Contains("Receive"))
                {
                    IsConnected = false;
                }
                return OperationResult.Failure($"RefreshData failed: {ex.Message}", ex);
            }
            finally
            {
                _lock.Release();
            }
        }

        private System.Collections.Generic.List<ReadChunkGroup> BuildChunkGroups(System.Collections.Generic.IEnumerable<Communication.Core.Core.PLCData> points)
        {
            var chunkGroups = new System.Collections.Generic.List<ReadChunkGroup>();
            var validPoints = System.Linq.Enumerable.Where(points, p => !string.IsNullOrWhiteSpace(p.Addr));
            
            var parsedPoints = System.Linq.Enumerable.GroupBy(
                System.Linq.Enumerable.Select(validPoints, p => {
                    string prefix = new string(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.TakeWhile(p.Addr, char.IsLetter))).ToUpper();
                    string numStr = p.Addr.Substring(prefix.Length).Split('.')[0];
                    
                    int index = 0;
                    if (prefix == "X" || prefix == "Y") index = numStr == "" ? 0 : Convert.ToInt32(numStr, 16);
                    else int.TryParse(numStr, out index);
                    
                    return new CachedPoint { Point = p, Prefix = prefix, Index = index };
                }), 
                p => p.Prefix);

            foreach (var group in parsedPoints)
            {
                string prefix = group.Key;
                if (string.IsNullOrEmpty(prefix)) continue;

                bool isBitRegion = (prefix == "M" || prefix == "X" || prefix == "Y" || prefix == "B" || prefix == "L");
                int CHUNK_SIZE = isBitRegion ? 256 : 64; // 对字设备限制最大读取长度为64个字，防止超出PLC网卡单次缓冲区限制
                int MAX_GAP = isBitRegion ? 128 : 16;   // 限制相邻点之间的最大空洞，超过则强制拆分，避免读取海量无用数据

                var sorted = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderBy(group, p => p.Index));
                if (sorted.Count == 0) continue;

                int currentMin = sorted[0].Index;
                int currentMax = currentMin;
                var currentChunkPoints = new System.Collections.Generic.List<CachedPoint>();

                foreach (var item in sorted)
                {
                    int span = 1;
                    if (!isBitRegion)
                    {
                        string dt = item.Point.DataType?.ToLower() ?? "";
                        if (dt == "dword" || dt == "dint" || dt == "real") span = 2;
                    }

                    int itemMax = item.Index + span - 1;

                    // 判断是否需要拆分：超出单次读取大小限制，或者两个相邻寄存器之间存在过大的空洞
                    bool shouldSplit = false;
                    if (itemMax - currentMin >= CHUNK_SIZE)
                    {
                        shouldSplit = true;
                    }
                    else if (currentChunkPoints.Count > 0 && item.Index - currentMax > MAX_GAP)
                    {
                        shouldSplit = true;
                    }

                    if (shouldSplit)
                    {
                        chunkGroups.Add(new ReadChunkGroup
                        {
                            Prefix = prefix,
                            MinIndex = currentMin,
                            Length = currentMax - currentMin + 1,
                            IsBitRegion = isBitRegion,
                            Points = new System.Collections.Generic.List<CachedPoint>(currentChunkPoints)
                        });
                        currentMin = item.Index;
                        currentMax = itemMax;
                        currentChunkPoints.Clear();
                    }

                    currentChunkPoints.Add(item);
                    if (itemMax > currentMax) currentMax = itemMax;
                }

                if (currentChunkPoints.Count > 0)
                {
                    chunkGroups.Add(new ReadChunkGroup
                    {
                        Prefix = prefix,
                        MinIndex = currentMin,
                        Length = currentMax - currentMin + 1,
                        IsBitRegion = isBitRegion,
                        Points = currentChunkPoints
                    });
                }
            }

            return chunkGroups;
        }

        private async Task ReadChunkAsync(string prefix, int minIndex, int length, System.Collections.Generic.List<CachedPoint> points, bool isBitRegion)
        {
            string startAddr = prefix + (prefix == "X" || prefix == "Y" ? Convert.ToString(minIndex, 16) : minIndex.ToString());
            
            if (isBitRegion)
            {
                var readRes = await _melsecNet.ReadBoolAsync(startAddr, (ushort)length);
                if (!readRes.IsSuccess) throw new Exception($"读取 {startAddr} 失败: {readRes.Message}");
                
                bool[] bits = readRes.Content;
                foreach(var item in points)
                {
                    int offset = item.Index - minIndex;
                    if (offset >= bits.Length) continue;

                    bool val = bits[offset];
                    if (item.Point.Reverse.HasValue && item.Point.Reverse.Value) val = !val;
                    
                    string newVal = val.ToString();
                    if (item.Point.Data != newVal) item.Point.Data = newVal;
                }
            }
            else
            {
                var readRes = await _melsecNet.ReadAsync(startAddr, (ushort)length);
                if (!readRes.IsSuccess) throw new Exception($"读取 {startAddr} 失败: {readRes.Message}");
                
                byte[] bytes = readRes.Content;
                
                foreach(var item in points)
                {
                    int offsetBytes = (item.Index - minIndex) * 2;
                    if (offsetBytes + 2 > bytes.Length) continue; 
                    
                    string dt = item.Point.DataType?.ToLower() ?? "";
                    double scale = item.Point.Scale ?? 1;
                    double finalVal = 0;
                    
                    if (dt == "word") finalVal = Math.Round(_melsecNet.ByteTransform.TransUInt16(bytes, offsetBytes) * scale, 3);
                    else if (dt == "int") finalVal = Math.Round(_melsecNet.ByteTransform.TransInt16(bytes, offsetBytes) * scale, 3);
                    else if (dt == "dword") { if (offsetBytes + 4 <= bytes.Length) finalVal = Math.Round(_melsecNet.ByteTransform.TransUInt32(bytes, offsetBytes) * scale, 3); }
                    else if (dt == "dint") { if (offsetBytes + 4 <= bytes.Length) finalVal = Math.Round(_melsecNet.ByteTransform.TransInt32(bytes, offsetBytes) * scale, 3); }
                    else if (dt == "real") { if (offsetBytes + 4 <= bytes.Length) finalVal = Math.Round(_melsecNet.ByteTransform.TransSingle(bytes, offsetBytes) * scale, 3); }
                    else if (dt == "bit") {
                        string addrStr = item.Point.Addr;
                        int bitIndex = -1;
                        if (addrStr.Contains(".")) int.TryParse(addrStr.Split('.')[1], out bitIndex);
                        
                        if (bitIndex >= 0 && bitIndex < 16)
                        {
                            ushort wVal = _melsecNet.ByteTransform.TransUInt16(bytes, offsetBytes);
                            bool bVal = (wVal & (1 << bitIndex)) != 0;
                            if (item.Point.Reverse.HasValue && item.Point.Reverse.Value) bVal = !bVal;
                            string newVal = bVal.ToString();
                            if (item.Point.Data != newVal) item.Point.Data = newVal;
                            continue;
                        }
                    }
                    
                    if (dt != "bit" && dt != "ascii")
                    {
                        string newVal = finalVal.ToString("0.###");
                        if (item.Point.Data != newVal) item.Point.Data = newVal;
                    }
                }
            }
        }

        private class CachedPoint
        {
            public Communication.Core.Core.PLCData Point { get; set; }
            public string Prefix { get; set; }
            public int Index { get; set; }
        }

        private class ReadChunkGroup
        {
            public string Prefix { get; set; }
            public int MinIndex { get; set; }
            public int Length { get; set; }
            public bool IsBitRegion { get; set; }
            public System.Collections.Generic.List<CachedPoint> Points { get; set; }
        }

        public void Dispose()
        {
            DisconnectAsync().Wait();
            _melsecNet.Dispose();
            _lock.Dispose();
        }
    }
}
