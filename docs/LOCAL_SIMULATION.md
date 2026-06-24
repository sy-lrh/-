# Local Simulation Guide

## Purpose

本文件用于验证上位机数采程序在本机模拟环境下能正常启动、加载点位、连接 MC ASCII 模拟器，并完成读取和下发前的基础检查。

## Config Files

- 真实设备配置：`Config/devices.json`，仅保存在本机，不提交到 Git。
- 本机模拟配置：`Config/devices.local.json`，仅保存在本机，不提交到 Git。
- 示例真实配置：`Config/devices.example.json`。
- 示例本机配置：`Config/devices.local.example.json`。
- 示例点位表：`Config/Points/sample-points.csv`。
- 默认启动配置：`appsettings.json` 里的 `DeviceConfigFile`，仅保存在本机，不提交到 Git。

启动时配置优先级：

1. 环境变量 `COMMUNICATION_DEVICE_CONFIG`
2. `appsettings.json` 的 `DeviceConfigFile`
3. 默认值 `Config/devices.json`

HslCommunication 授权码配置优先级：

1. 环境变量 `HSL_AUTHORIZATION_CODE`
2. `appsettings.json` 的 `HslCommunication:AuthorizationCode`

## Start With Local Config

在 PowerShell 中进入项目目录：

```powershell
cd "C:\baidunetdiskdownload\LRH_WORK\LRH_WORK\6_04\Communication(2)\Communication"
$env:COMMUNICATION_DEVICE_CONFIG = "Config/devices.local.json"
dotnet run --configuration Debug
```

如果是新电脑首次拉取仓库，可以先用示例配置启动：

```powershell
Copy-Item .\appsettings.example.json .\appsettings.json
Copy-Item .\Config\devices.local.example.json .\Config\devices.local.json
$env:COMMUNICATION_DEVICE_CONFIG = "Config/devices.local.json"
$env:HSL_AUTHORIZATION_CODE = "你的本机授权码"
dotnet run --configuration Debug
```

重新打开 PowerShell 后环境变量会失效；如果要回到真实配置，关闭当前 PowerShell 或执行：

```powershell
Remove-Item Env:\COMMUNICATION_DEVICE_CONFIG
```

## Simulator Setup

使用 HslCommunicationDemo 或 MC Virtual Server 模拟三菱 MC ASCII 设备：

- 协议选择：MC ASCII。
- 本机地址：`127.0.0.1`。
- 端口：`6000` 到 `6007`，分别对应 8 台模拟设备。
- 如果模拟工具一次只能开一个端口，可以先只启动 `6000`，验证 OSP 抗氧化线。

端口对应关系：

| Port | Device |
| --- | --- |
| 6000 | OSP抗氧化线 |
| 6001 | 去毛刺除胶渣 |
| 6002 | 干膜前处理-火山灰 |
| 6003 | 干膜前处理-精密磨 |
| 6004 | 显影线 |
| 6005 | 棕化 |
| 6006 | 碱性蚀刻-退锡段 |
| 6007 | 酸性蚀刻-真空蚀刻 |

## Expected Results

未启动模拟器时：

- 程序可以正常打开。
- 设备列表加载 8 台本机模拟设备。
- 连接状态显示未连接或重连中。
- `Logs` 下记录连接失败日志，但不会刷屏。

启动模拟器后：

- 对应端口设备显示已连接。
- PLC CPU 信息可读取时会显示。
- 监控点、报警点开始刷新。
- 如果某些点位无值，先检查模拟器是否支持对应 D 地址范围。

## Acceptance Checklist

- 程序可以通过默认配置启动。
- 程序可以通过 `COMMUNICATION_DEVICE_CONFIG=Config/devices.local.json` 启动本机模拟配置。
- 点位 CSV 能全部加载，不报找不到文件。
- 未连接模拟器时程序不崩溃。
- 连接单台模拟器时，只影响对应设备，不影响其他设备继续重连。
- 切回真实配置不需要改代码。

## Notes

- 本机模拟阶段不建议随意打开真实下发按钮；下发能力应先在模拟器里验证地址、类型、比例和读回值。
- 点位表里的长度决定读取位宽，比例只做业务换算，不改变 PLC 底层数据类型。
- 三菱 MC ASCII 是报文格式选择，不只是普通字符串编码选择。
