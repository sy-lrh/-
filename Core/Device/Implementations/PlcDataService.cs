using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using Communication.Core.Core;
using Communication.Core.Device.Interfaces;
using Communication.Core.Utils;
using Microsoft.Extensions.Logging;

namespace Communication.Core.Device.Implementations
{
    public class PlcDataService : IPlcDataService
    {
        private readonly IPlcClient _plcClient;
        private readonly IPointTableParser _pointParser;
        private readonly ILogger<PlcDataService> _logger;
        private readonly DeviceConfig _config;

        private CancellationTokenSource? _cts;
        private Task? _pollingTask;
        private Task? _reconnectTask;
        private readonly object _stateLock = new object();
        
        private bool _lastConnectFailedLogged = false;
        private bool _lastPollFailedLogged = false;

        private readonly object _collectionLock1 = new object();
        private readonly object _collectionLock2 = new object();
        private readonly object _collectionLock3 = new object();
        private readonly object _collectionLock4 = new object();

        public ObservableCollection<PLCData> PLCDatas { get; } = new ObservableCollection<PLCData>();
        public ObservableCollection<PLCData> MonitoringPoints { get; } = new ObservableCollection<PLCData>();
        public ObservableCollection<PLCData> ControlPoints { get; } = new ObservableCollection<PLCData>();
        public ObservableCollection<PLCData> AlarmPoints { get; } = new ObservableCollection<PLCData>();

        public string DeviceName => _config.DeviceName;
        public string IP => _config.IP;
        public int Port => _config.Port;
        public bool IsConnected => _plcClient.IsConnected;
        
        private string _plccpu = string.Empty;
        public string PLCCPU 
        { 
            get => _plccpu; 
            private set
            {
                if (_plccpu != value)
                {
                    _plccpu = value;
                    PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(PLCCPU)));
                }
            }
        }

        public event EventHandler<bool>? ConnectionStateChanged;
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

        public PlcDataService(
            IPlcClient plcClient, 
            IPointTableParser pointParser,
            Microsoft.Extensions.Options.IOptions<DeviceConfig> config, 
            ILogger<PlcDataService> logger)
        {
            _plcClient = plcClient ?? throw new ArgumentNullException(nameof(plcClient));
            _pointParser = pointParser ?? throw new ArgumentNullException(nameof(pointParser));
            _config = config?.Value ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            // Enable collection synchronization for cross-thread updates
            BindingOperations.EnableCollectionSynchronization(PLCDatas, _collectionLock1);
            BindingOperations.EnableCollectionSynchronization(MonitoringPoints, _collectionLock2);
            BindingOperations.EnableCollectionSynchronization(ControlPoints, _collectionLock3);
            BindingOperations.EnableCollectionSynchronization(AlarmPoints, _collectionLock4);

            _plcClient.ConnectionStateChanged += OnConnectionStateChanged;
            LoadPoints();
        }

        private void LoadPoints()
        {
            if (string.IsNullOrWhiteSpace(_config.PointFilePath))
            {
                _logger.LogWarning("PointFilePath is not configured.");
                return;
            }

            var result = _pointParser.Parse(_config.PointFilePath);
            if (result.IsSuccess && result.Data != null)
            {
                foreach (var point in result.Data)
                {
                    PLCDatas.Add(point);
                    
                    if (point.Module == "监控" || point.Module == "Monitoring") MonitoringPoints.Add(point);
                    else if (point.Module == "控制" || point.Module == "Control") ControlPoints.Add(point);
                    else if (point.Module == "报警" || point.Module == "Alarm") AlarmPoints.Add(point);
                }
                _logger.LogInformation($"Successfully loaded {result.Data.Count} points from {_config.PointFilePath}.");
            }
            else
            {
                _logger.LogError($"Failed to load points: {result.ErrorMessage}");
            }
        }

        private void OnConnectionStateChanged(object? sender, bool isConnected)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsConnected)));
            ConnectionStateChanged?.Invoke(this, isConnected);
            if (isConnected)
            {
                Task.Run(async () =>
                {
                    var cpuResult = await _plcClient.ReadPlcTypeAsync();
                    if (cpuResult.IsSuccess && cpuResult.Data != null)
                    {
                        PLCCPU = cpuResult.Data;
                    }
                });
            }
        }

        public Task StartAsync()
        {
            lock (_stateLock)
            {
                if (_cts != null) return Task.CompletedTask;

                _cts = new CancellationTokenSource();
                
                // Add initial delay as per Dispatcher-Decongestion / Startup Delay memory
                var token = _cts.Token;
                
                _reconnectTask = Task.Run(async () => await ReconnectLoopAsync(token), token);
                _pollingTask = Task.Run(async () => await PollingLoopAsync(token), token);
            }
            return Task.CompletedTask;
        }

        public Task StopAsync()
        {
            lock (_stateLock)
            {
                if (_cts == null) return Task.CompletedTask;

                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }
            return _plcClient.DisconnectAsync();
        }

        private async Task ReconnectLoopAsync(CancellationToken token)
        {
            // 连接检测无需强制延迟，启动时立刻尝试连接
            while (!token.IsCancellationRequested)
            {
                if (!_plcClient.IsConnected)
                {
                    var result = await _plcClient.ConnectAsync();
                    if (!result.IsSuccess)
                    {
                        if (!_lastConnectFailedLogged)
                        {
                            _logger.LogWarning($"Reconnect to {_config.DeviceName} failed (subsequent failures will be suppressed to avoid log spam): {result.ErrorMessage}");
                            _lastConnectFailedLogged = true;
                        }
                    }
                    else
                    {
                        if (_lastConnectFailedLogged)
                        {
                            _logger.LogInformation($"Successfully reconnected to {_config.DeviceName}");
                            _lastConnectFailedLogged = false;
                        }
                    }
                }
                else
                {
                    _lastConnectFailedLogged = false;
                }
                
                // Heartbeat interval
                await Task.Delay(5000, token);
            }
        }

        private async Task PollingLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                if (_plcClient.IsConnected)
                {
                    try
                    {
                        var result = await _plcClient.RefreshDataAsync(PLCDatas);
                        if (!result.IsSuccess)
                        {
                            if (!_lastPollFailedLogged)
                            {
                                _logger.LogWarning($"Error during polling data for {_config.DeviceName} (subsequent failures will be suppressed): {result.ErrorMessage}");
                                _lastPollFailedLogged = true;
                            }
                        }
                        else
                        {
                            if (_lastPollFailedLogged)
                            {
                                _logger.LogInformation($"Successfully resumed polling data for {_config.DeviceName}");
                                _lastPollFailedLogged = false;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        if (!_lastPollFailedLogged)
                        {
                            _logger.LogError(ex, $"Error during polling data for {_config.DeviceName} (subsequent failures will be suppressed)");
                            _lastPollFailedLogged = true;
                        }
                    }
                }
                else
                {
                    // If disconnected, reset the poll failure log flag so it logs once when connection is restored and fails again
                    _lastPollFailedLogged = false;
                }
                
                // Polling interval
                await Task.Delay(500, token);
            }
        }

        public async Task<OperationResult> SetDataAsync<T>(string category, string item, T valueT)
        {
            if (string.IsNullOrEmpty(category) || string.IsNullOrEmpty(item))
                return OperationResult.Failure($"Group or Item is empty: {category}-{item}");
            
            if (valueT == null)
                return OperationResult.Failure("Data is null");

            var plcData = PLCDatas.FirstOrDefault(p => p.Module.Equals(category, StringComparison.OrdinalIgnoreCase) && p.Item.Equals(item, StringComparison.OrdinalIgnoreCase));
            if (plcData == null)
            {
                return OperationResult.Failure($"Cannot find definition for {category}-{item}");
            }
            
            plcData.Data = valueT.ToString() ?? string.Empty;
            return await SetDataAsync(plcData);
        }

        public async Task<OperationResult> SetDataAsync(PLCData plcData)
        {
            if (plcData == null)
                return OperationResult.Failure("PLCData is null");
                
            return await _plcClient.WriteDataAsync(plcData);
        }

        public OperationResult<T> GetData<T>(string category, string item)
        {
            var plcData = PLCDatas.FirstOrDefault(p => p.Module == category && p.Item == item);
            if (plcData == null)
            {
                return OperationResult<T>.Failure($"Cannot find definition for {category}-{item}");
            }
            
            // Temporary simple cast/convert
            try
            {
                T value = (T)Convert.ChangeType(plcData.Data, typeof(T));
                return OperationResult<T>.Success(value);
            }
            catch (Exception ex)
            {
                return OperationResult<T>.Failure($"Failed to convert data {plcData.Data} to type {typeof(T).Name}", ex);
            }
        }

        public void Dispose()
        {
            StopAsync().Wait();
            _plcClient.Dispose();
        }
    }
}
