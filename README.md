# Communication

.NET 8 WPF 上位机数采项目，用于三菱 MC ASCII 设备的数据采集、报警读取和参数下发验证。

## Current Version

`v0-local-simulation`

- 支持通过配置文件或环境变量切换设备配置。
- 默认保留真实环境运行方式。
- 新增本机模拟配置模板，方便在服务器测试前完成本地验证。
- 真实 PLC IP、真实点位表、授权码和服务器环境配置不进入 Git。

## Local Start

```powershell
Copy-Item .\appsettings.example.json .\appsettings.json
Copy-Item .\Config\devices.local.example.json .\Config\devices.local.json
$env:COMMUNICATION_DEVICE_CONFIG = "Config/devices.local.json"
dotnet run --configuration Debug
```

更多说明见：

- `docs/LOCAL_SIMULATION.md`
- `docs/VERSION_PLAN.md`
