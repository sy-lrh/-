using System;
using System.Configuration;
using System.Data;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Communication.Core.Device.Interfaces;
using Communication.Core.Device.Implementations;
using Communication.Core.Device;
using Serilog;

namespace Communication
{
    public partial class App : Application
    {
        private const string DefaultDeviceConfigFile = "Config/devices.json";
        private const string DeviceConfigEnvironmentVariable = "COMMUNICATION_DEVICE_CONFIG";
        private const string HslAuthorizationEnvironmentVariable = "HSL_AUTHORIZATION_CODE";
        private readonly IHost _host;

        public App()
        {
            // 配置 Serilog 日志写入本地文件和控制台
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Information()
                .WriteTo.Console()
                .WriteTo.File("Logs/log-.txt", 
                    rollingInterval: RollingInterval.Day, 
                    retainedFileCountLimit: 30,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
                .CreateLogger();

            _host = Host.CreateDefaultBuilder()
                .UseSerilog() // 替换默认日志提供者为 Serilog
                .ConfigureAppConfiguration((context, builder) =>
                {
                    builder.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
                })
                .ConfigureServices((context, services) =>
                {
                    // Configure Options
                    services.Configure<DeviceConfig>(context.Configuration.GetSection("DeviceConfig"));

                    // Register Core Services
                    services.AddSingleton<IPointTableParser, CsvPointTableParser>();
                    services.AddSingleton<IPlcManagerService, PlcManagerService>();
                    
                    // Register Views and ViewModels
                    services.AddTransient<Communication.ViewModels.MainWindowViewModel>();
                    services.AddTransient<MainWindow>();
                })
                .Build();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            
            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            mainWindow.Show();

            var configuration = _host.Services.GetRequiredService<IConfiguration>();
            var hslAuthorizationCode = Environment.GetEnvironmentVariable(HslAuthorizationEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(hslAuthorizationCode))
            {
                hslAuthorizationCode = configuration["HslCommunication:AuthorizationCode"];
            }

            if (!string.IsNullOrWhiteSpace(hslAuthorizationCode))
            {
                // HslCommunication 授权码属于本机/项目私有配置，不写入代码仓库。
                HslCommunication.Authorization.SetAuthorizationCode(hslAuthorizationCode);
            }
            else
            {
                Log.Warning("未配置 HslCommunication 授权码，部分通讯能力可能受限。");
            }

            await _host.StartAsync();

            // 后台启动，不阻塞 UI
            _ = Task.Run(async () =>
            {
                try
                {
                    var managerService = _host.Services.GetRequiredService<IPlcManagerService>();
                    var configFilePath = Environment.GetEnvironmentVariable(DeviceConfigEnvironmentVariable);
                    if (string.IsNullOrWhiteSpace(configFilePath))
                    {
                        configFilePath = configuration["DeviceConfigFile"];
                    }
                    if (string.IsNullOrWhiteSpace(configFilePath))
                    {
                        configFilePath = DefaultDeviceConfigFile;
                    }

                    Log.Information("使用设备配置文件启动 PLC 服务: {DeviceConfigFile}", configFilePath);
                    await managerService.InitFromConfigAsync(configFilePath);
                    await managerService.StartAllAsync();
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "后台初始化 PLC 服务时发生严重异常。");
                }
            });
        }

        protected override async void OnExit(ExitEventArgs e)
        {
            var managerService = _host.Services.GetRequiredService<IPlcManagerService>();
            await managerService.StopAllAsync();

            await _host.StopAsync();
            _host.Dispose();
            
            Log.CloseAndFlush(); // 关闭并刷清日志，确保写入本地文件
            
            base.OnExit(e);
        }
    }
}
