# 开发与构建

面向从源码构建、调试或二次开发的用户。普通安装和使用步骤请回到 [README](../README.md)。

## 环境

- Windows 10 2004+ 或 Windows 11
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- Visual Studio 2022、Visual Studio Code 或 Rider（可选）

## 构建

```powershell
dotnet build -c Release
```

生成文件：

```text
bin\Release\net9.0-windows\WheelReverse.exe
```

## 发布

推荐发布自包含单文件版本，用户不需要另外安装 .NET：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

如果希望发布依赖系统运行时的较小版本：

```powershell
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

应用清单要求管理员权限，双击发布后的 exe 会弹出 UAC。为了避免 Windows SmartScreen 警告，正式发布时建议对 exe 进行代码签名。

## 非管理员调试

调试界面和 Raw Input 时，可以绕过 exe 清单，用非管理员方式启动：

```powershell
dotnet bin\Debug\net9.0-windows\WheelReverse.dll
```

非管理员模式可以查看设备、识别活动设备、切换主题，但无法写入注册表或重新加载设备。

## 项目结构

```text
App.xaml / App.xaml.cs              启动、单实例、主题初始化、诊断入口
MainWindow.xaml / MainWindow.xaml.cs 界面、托盘与原生标题栏主题
Themes/                              浅色/深色主题资源
Services/RawInputService.cs         Raw Input 全局鼠标活动监听
Services/MouseDeviceCatalog.cs      枚举设备并识别触控板
Services/WheelRegistry.cs           HID 注册表路径解析与 FlipFlopWheel 读写
Services/DeviceRestartService.cs    pnputil 重载设备
Services/ConfigStore.cs             JSON 配置持久化
Services/ThemeManager.cs            运行时主题切换
Services/DiagnosticReport.cs        只读诊断报告
ViewModels/                         设备列表、状态和自动应用逻辑
Models/                             配置、设备和主题模型
```

## 实现概要

1. **识别活动设备**：通过 `RegisterRawInputDevices` 和 `RIDEV_INPUTSINK` 接收全局鼠标活动。Raw Input 只观察设备，不拦截或模拟输入。
2. **处理触控板**：精密触控板产生的鼠标事件常常没有设备句柄（`hDevice = 0`）。程序会根据名称以及 ACPI/I2C 父设备链识别内置触控板，并将这类事件归给它。
3. **映射注册表**：把 Raw Input 设备路径转换为 PnP 实例 ID，再定位到 `HKLM\SYSTEM\CurrentControlSet\Enum\HID\...\Device Parameters`。
4. **写入配置**：将 `FlipFlopWheel` 写为 `0`（标准）或 `1`（反向），类型为 DWORD。
5. **立即生效**：Windows 在 HID 设备加载时读取该值。程序可选地调用 `pnputil /restart-device` 重启单个设备，让驱动重新读取。
6. **主题切换**：浅色/深色资源字典在运行时替换，界面通过 `DynamicResource` 即时更新；主题选择保存到配置文件。

## 诊断

源码目录下可以直接运行只读诊断：

```powershell
dotnet bin\Debug\net9.0-windows\WheelReverse.dll --diagnose C:\Temp\WheelReverse-diagnose.txt
```

报告内容与排查说明见 [配置、恢复和诊断](configuration.md#诊断)。

## 参考

- [Reverse Mouse or Touchpad Scrolling in Windows 10](https://mefmobile.org/how-to-reverse-mouse-and-touchpad-scrolling-direction-on-windows-10/)
- [SuperUser: FlipFlopWheel 与免重启应用方式讨论](https://superuser.com/revisions/38b6ce72-5a83-41d9-a7f9-b035fda3103b/view-source)
- [Microsoft: Precision Touchpad Input](https://learn.microsoft.com/en-us/windows/win32/input-precisiontouchpad/precision-touchpad-portal)
- [Stack Overflow: Precision Touchpad 与 WM_INPUT](https://stackoverflow.com/questions/68087772)
