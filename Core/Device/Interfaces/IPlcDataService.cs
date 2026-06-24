using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Communication.Core.Core;
using Communication.Core.Utils;

namespace Communication.Core.Device.Interfaces
{
    public interface IPlcDataService : IDisposable, System.ComponentModel.INotifyPropertyChanged
    {
        ObservableCollection<PLCData> PLCDatas { get; }
        ObservableCollection<PLCData> MonitoringPoints { get; }
        ObservableCollection<PLCData> ControlPoints { get; }
        ObservableCollection<PLCData> AlarmPoints { get; }

        string DeviceName { get; }
        string IP { get; }
        int Port { get; }
        bool IsConnected { get; }
        string PLCCPU { get; }

        event EventHandler<bool>? ConnectionStateChanged;

        Task StartAsync();
        Task StopAsync();
        
        Task<OperationResult> SetDataAsync<T>(string category, string item, T valueT);
        Task<OperationResult> SetDataAsync(PLCData plcData);
        OperationResult<T> GetData<T>(string category, string item);
    }
}
