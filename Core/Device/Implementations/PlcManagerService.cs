using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Data;
using Communication.Core.Device.Interfaces;
using Microsoft.Extensions.Logging;

namespace Communication.Core.Device.Implementations
{
    public class PlcManagerService : IPlcManagerService
    {
        private readonly ILoggerFactory _loggerFactory;
        private readonly IPointTableParser _pointParser;
        private readonly ILogger<PlcManagerService> _logger;
        private readonly object _collectionLock = new object();

        public ObservableCollection<IPlcDataService> ConnectedPLCs { get; } = new ObservableCollection<IPlcDataService>();

        public PlcManagerService(ILoggerFactory loggerFactory, IPointTableParser pointParser)
        {
            _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
            _pointParser = pointParser ?? throw new ArgumentNullException(nameof(pointParser));
            _logger = _loggerFactory.CreateLogger<PlcManagerService>();

            BindingOperations.EnableCollectionSynchronization(ConnectedPLCs, _collectionLock);
        }

        public async Task InitFromConfigAsync(string configFilePath)
        {
            if (!File.Exists(configFilePath))
            {
                _logger.LogError($"Cannot find device configuration file: {configFilePath}");
                return;
            }

            try
            {
                string json = await File.ReadAllTextAsync(configFilePath);
                var configs = JsonSerializer.Deserialize<List<DeviceConfig>>(json);

                if (configs == null) return;

                foreach (var cfg in configs)
                {
                    if (!cfg.IsEnabled) continue;

                    // Create Client
                    var clientLogger = _loggerFactory.CreateLogger<MelsecPlcClient>();
                    var plcClient = new MelsecPlcClient(cfg.IP, cfg.Port, cfg.Protocol, clientLogger);

                    // Create Service
                    var serviceLogger = _loggerFactory.CreateLogger<PlcDataService>();
                    var options = Microsoft.Extensions.Options.Options.Create(cfg);
                    var plcService = new PlcDataService(plcClient, _pointParser, options, serviceLogger);

                    ConnectedPLCs.Add(plcService);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to parse configuration file.");
            }
        }

        public async Task StartAllAsync()
        {
            foreach (var plc in ConnectedPLCs)
            {
                await plc.StartAsync();
            }
        }

        public async Task StopAllAsync()
        {
            foreach (var plc in ConnectedPLCs)
            {
                await plc.StopAsync();
            }
        }

        public void Dispose()
        {
            StopAllAsync().Wait();
            foreach (var plc in ConnectedPLCs)
            {
                plc.Dispose();
            }
            ConnectedPLCs.Clear();
        }
    }
}
