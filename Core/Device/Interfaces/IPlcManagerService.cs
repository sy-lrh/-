using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Communication.Core.Device.Implementations;
using Communication.Core.Device.Interfaces;
using Microsoft.Extensions.Logging;

namespace Communication.Core.Device.Interfaces
{
    public interface IPlcManagerService : IDisposable
    {
        ObservableCollection<IPlcDataService> ConnectedPLCs { get; }
        Task InitFromConfigAsync(string configFilePath);
        Task StartAllAsync();
        Task StopAllAsync();
    }
}
