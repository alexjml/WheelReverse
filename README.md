<p align="center">
  <img src="docs/images/app-icon.png" width="88" alt="WheelReverse icon" />
</p>

<h1 align="center">WheelReverse</h1>

<p align="center">
  <strong>让每一只鼠标和触控板拥有自己的滚轮方向。</strong><br />
  <sub>Per-device wheel direction for mice and precision touchpads on Windows.</sub>
</p>

<p align="center">
  <img alt="Windows 10 2004+" src="https://img.shields.io/badge/Windows-10%202004%2B-0F766E?logo=windows&logoColor=white" />
  <img alt=".NET 9" src="https://img.shields.io/badge/.NET-9-512BD4?logo=dotnet&logoColor=white" />
  <img alt="Light and dark themes" src="https://img.shields.io/badge/UI-Light%20%7C%20Dark-334155" />
  <img alt="MIT License" src="https://img.shields.io/badge/License-MIT-0F766E" />
</p>

<p align="center">
  <img src="docs/images/wheelreverse-light.png" width="88%" alt="WheelReverse 界面" />
</p>

<p align="center">
  <sub>浅色模式 · <a href="docs/images/wheelreverse-dark.png">查看深色模式截图</a></sub>
</p>

WheelReverse 是一个 Windows 托盘小工具。它会识别你正在使用的鼠标或触控板，并按设备保存独立的滚轮方向：

- 鼠标 A：标准滚动
- 鼠标 B：反向滚动
- 笔记本触控板：标准滚动

切换设备后，程序会自动应用对应配置，不需要每次都进注册表修改。

## 下载与安装

本仓库的 **Releases** 提供两种 Windows x64 包：

| 发布包 | 是否包含 .NET 运行时 | 适合谁 |
| --- | --- | --- |
| `WheelReverse-v1.0.4-win-x64-self-contained.zip` | 包含 .NET 9 运行时 | **推荐**，无需另外安装 .NET；文件较大 |
| `WheelReverse-v1.0.4-win-x64-requires-dotnet9.zip` | 不包含 | 已经安装 .NET 9 Desktop Runtime 的用户；文件较小 |

1. 从 Releases 下载适合的 zip。
2. 解压到任意目录，双击 `WheelReverse.exe`。这是单文件发布包，不需要额外 DLL。
3. Windows 会请求管理员权限，允许后程序会出现在系统托盘。
4. 只有 `requires-dotnet9` 版本需要先安装 [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)。

> 如果没有可用的预编译版本，可以按照 [开发与构建](docs/development.md) 自行构建。

**系统要求**

- Windows 10 2004+ 或 Windows 11
- HID 鼠标或精密触控板（PS/2 等非 HID 设备不支持）
- 管理员权限（写入设备注册表和重新加载设备需要）
- 精简版需要 .NET 9 Desktop Runtime；自包含版无需额外运行时

> 当前构建没有购买商业代码签名证书，首次运行时 Windows SmartScreen 可能提示未知发布者。建议只从本仓库的 Releases 下载，或者自行从源码构建。不要运行来源不明的可执行文件。

## 快速上手

1. 启动程序，移动任意鼠标或触控板。右侧“当前活动设备”卡片会显示当前设备，列表中对应的那一行会标记“使用中”。
2. 在设备行选择“标准”或“反向”。修改会自动保存。
3. 保持“激活时自动应用配置”开启。切换鼠标时，程序会把对应方向写入该设备。
4. 建议保持“写入后自动重新加载设备”开启。Windows 在 HID 设备加载时读取滚轮方向，重新加载会让修改立即生效；鼠标可能会短暂断开一下。
5. 如果关闭了自动重新加载，可以点击设备行的“重新加载”，或重新插拔鼠标。
6. 右侧“外观”卡片可切换浅色/深色模式，选择会保存。

程序关闭窗口后会隐藏到系统托盘。需要完全退出时，右键托盘图标选择“退出”。

## 功能

- 自动识别当前使用的鼠标或触控板
- 为每台设备保存独立的滚轮方向
- 可选自动应用配置、自动重新加载设备
- 支持 USB、蓝牙 HID 鼠标、复合设备和部分精密触控板
- 浅色 / 深色主题切换
- 设备很多时，左侧设备列表可独立用滚轮滚动
- 配置自动保存，不需要联网或登录
- 关闭窗口后继续在托盘监听

## 权限与安全

WheelReverse 需要管理员权限，因为它会：

- 写入 HID 设备下的 `Device Parameters\FlipFlopWheel` DWORD
- 调用 `pnputil /restart-device` 重新加载对应设备

它不会：

- 拦截、屏蔽或修改鼠标输入（只用 Raw Input 判断哪个设备正在活动）
- 上传设备信息、配置或使用数据
- 连接网络、检查更新或发送遥测
- 修改 HID 设备参数以外的系统设置

关闭程序或重启电脑不会自动恢复默认滚轮方向。想恢复时，在程序里把对应设备改为“标准”，点击“应用”和“重新加载”；卸载程序前也建议先恢复。手动恢复方法见 [配置与恢复](docs/configuration.md#恢复默认)。

## 常见问题

<details>
<summary><strong>修改后没有生效怎么办？</strong></summary>

1. 确认程序以管理员身份运行（右侧当前活动设备卡片上应显示“管理员”）。
2. 点击设备行的“应用”，再点击“重新加载”。
3. 如果仍然无效，重新插拔该鼠标，或重启系统。
4. 检查设备是否支持 HID `FlipFlopWheel`；PS/2、部分厂商专有驱动和非 HID 设备无法使用。
5. 如仍无法解决，可以生成诊断报告并提交 Issue，方法见 [配置与诊断](docs/configuration.md#诊断)。
</details>

<details>
<summary><strong>为什么切换后鼠标会短暂断开？</strong></summary>

Windows 只在 HID 设备初始化时读取 `FlipFlopWheel`。程序通过重启该 HID 设备让修改立即生效，所以鼠标会短暂消失后恢复。部分蓝牙鼠标可能需要重新连接。
</details>

<details>
<summary><strong>关闭软件或重启电脑后，设置还在吗？</strong></summary>

设置保存在配置文件和设备注册表中，关闭软件或重启电脑不会自动清除。关闭软件后，“切换设备自动应用”会停止，需要重新启动程序才能继续自动切换。
</details>

<details>
<summary><strong>支持触控板吗？</strong></summary>

支持能在 `HID\...\Device Parameters` 下找到设置的精密触控板。部分老式 OEM 触控板会把自己伪装成普通鼠标，无法单独识别。
</details>

<details>
<summary><strong>可以在两台完全相同的鼠标上使用吗？</strong></summary>

可以。程序优先使用设备的完整实例 ID 区分设备。首次遇到同型号新设备时，会先继承相同硬件 ID 的已有配置，随后可以单独修改。
</details>

<details>
<summary><strong>程序会自动开机启动吗？</strong></summary>

目前没有内置开机自启动。可以把快捷方式放入启动目录，但程序需要管理员权限，登录时可能弹出 UAC。也可以自行创建以最高权限运行的计划任务。
</details>

<details>
<summary><strong>怎么确认它不会影响其他设备？</strong></summary>

每台 HID 鼠标/触控板都有独立的设备实例和 `Device Parameters`。程序只对当前匹配到的设备写入 `FlipFlopWheel`，不会批量修改整个系统的鼠标设置。
</details>

## 已知限制

- 只支持 HID 设备；PS/2、部分厂商专有鼠标驱动无法使用。
- 自动切换需要程序保持运行。
- 没有内置开机自启动。
- 自动重新加载会短暂断开鼠标；蓝牙设备可能需要重新连接。
- USB 端口、接收器或蓝牙配对变化可能产生新的设备实例。程序会尝试按硬件 ID 继承旧配置。
- 没有设备句柄的精密触控板事件会按内置 ACPI/I2C 设备做启发式归属；多块内置指针设备可能无法完全区分。
- 当前版本需要管理员权限，且没有代码签名。

## 更多文档

- [配置、恢复和诊断](docs/configuration.md)
- [开发与构建](docs/development.md)
- [配置文件示例](config.example.json)

## 许可证

本项目使用 [MIT License](LICENSE)。你可以自由使用、修改和分发，包括商业用途；分发时请保留版权和许可声明。

## 反馈与贡献

欢迎提交 Issue 或 Pull Request。提交问题时，建议附上程序版本、Windows 版本和诊断报告（注意先检查报告里是否包含你不想公开的设备信息）。

如果这个项目对你有帮助，欢迎点一个 Star。
