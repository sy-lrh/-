using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Communication.Core.Utils;

namespace Communication.Core.Device.Interfaces
{
    public interface IPlcClient : IDisposable
    {
        bool IsConnected { get; }
        Task<OperationResult> ConnectAsync();
        Task DisconnectAsync();
        Task<OperationResult<string>> ReadPlcTypeAsync();
        Task<OperationResult<T>> ReadAsync<T>(string address);
        Task<OperationResult> WriteAsync<T>(string address, T value);
        Task<OperationResult> WriteDataAsync(Communication.Core.Core.PLCData data);
        Task<OperationResult> RefreshDataAsync(IEnumerable<Communication.Core.Core.PLCData> points);
        
        event EventHandler<bool>? ConnectionStateChanged;
    }
}
