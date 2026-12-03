# 配置、恢复和诊断

本文面向需要手动编辑配置或排查问题的用户。普通安装和使用步骤请回到 [README](../README.md)。

## 配置文件位置

```text
%LOCALAPPDATA%\WheelReverse\config.json
```

首次启动时，程序会扫描已连接的 HID 指针设备，为每台设备生成一个配置项，并以它当前的滚轮方向作为初始值。

界面右侧的“打开配置”和“打开目录”可以直接打开文件。手动编辑 JSON 后，点击“重新载入”读取最新配置。

## 配置示例

```json
{
  "version": 1,
  "theme": "light",
  "autoApply": true,
  "autoRestart": true,
  "profiles": [
    {
      "instanceId": "HID\\VID_0461&PID_4E54\\6&10628D75&0&0000",
      "hardwareId": "VID_0461&PID_4E54",
      "displayName": "Tiger USB Optical Mouse",
      "direction": "reversed"
    }
  ]
}
```

| 字段 | 说明 |
| --- | --- |
| `version` | 配置格式版本，当前为 `1` |
| `theme` | `light`（浅色）或 `dark`（深色） |
| `autoApply` | 设备成为当前活动设备时，自动应用它的配置 |
| `autoRestart` | 写入后自动重新加载对应 HID 设备，使修改立即生效 |
| `profiles[].instanceId` | PnP 设备实例 ID，配置的主键 |
| `profiles[].hardwareId` | 硬件 ID，用于设备换端口或重新配对后的配置继承 |
| `profiles[].displayName` | 仅用于展示的名称 |
| `profiles[].direction` | `normal`（标准）或 `reversed`（反向） |

配置里的方向是“期望值”。Windows 实际使用的值保存在对应 HID 设备的注册表中；当鼠标成为活动设备且自动应用开启时，程序会把期望值同步过去。

## 设备身份与继承

- 主键是完整 PnP 实例 ID，因此两台完全相同的鼠标也可以分别配置。
- USB 端口、接收器或蓝牙配对变化后，Windows 可能生成新的实例 ID。
- 新实例第一次出现时，如果已有相同 `hardwareId` 的配置，程序会继承那份方向配置。
- 如果不再需要某台旧设备的记录，可以直接从 JSON 的 `profiles` 数组中删除，再重新载入。

## 恢复默认

### 在程序里恢复

1. 选择对应设备。
2. 将滚轮方向改为“标准”。
3. 点击“应用”。
4. 点击“重新加载”，或重新插拔鼠标。

卸载程序不会自动恢复滚轮方向，建议卸载前先恢复。

### 手动恢复

打开注册表编辑器，定位到：

```text
HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Enum\HID\<硬件键>\<实例>\Device Parameters
```

将 `FlipFlopWheel` 设置为 `0`，然后重新插拔设备或重启系统。

如果不方便操作注册表：

- 重新插拔鼠标。
- 在设备管理器中禁用再启用该鼠标。
- 最坏情况下重启系统。

## 诊断

程序提供只读诊断模式，不会修改注册表：

```powershell
WheelReverse.exe --diagnose C:\Temp\WheelReverse-diagnose.txt
```

不指定路径时，报告会输出到：

```text
%TEMP%\WheelReverse-diagnose.txt
```

报告包含：

- 程序版本、权限和当前主题
- 配置文件位置和配置项
- 当前 Raw Input 指针设备
- Raw Input 路径、PnP 实例 ID、硬件 ID
- 映射到的注册表路径和当前 `FlipFlopWheel`
- 触控板识别结果和父设备链
- 路径解析自检结果

公开提交诊断报告前，请先检查其中是否包含不希望公开的硬件信息。

## 相关文档

- [返回 README](../README.md)
- [开发与构建](development.md)
