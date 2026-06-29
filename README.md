# ScreenTune 双屏调色工具

这是一个轻量、无需安装的 Windows 10/11 双屏调色工具，用于目视匹配多台显示器的亮度与颜色。

[下载最新便携版](https://github.com/Lixiangyun/ScreenTune/releases/latest)

## 使用方法

1. 从 Releases 下载 `ScreenTune-Portable-Windows.zip`。
2. 解压后双击 `ScreenTune.exe`，无需安装。
3. 分别选择每台显示器，调整参数并点击“保存配置”。

## 可调参数

- 每台显示器独立选择和保存配置。
- 亮度、对比度：通过显示器 DDC/CI 接口直接调节硬件。
- Gamma、红/绿/蓝增益：通过显卡 Gamma Ramp 分屏调节。
- 5000K、6500K、7500K 色温预设。

## 建议调节顺序

1. 在两台显示器菜单中选用相同图像模式，并关闭 HDR、动态对比度、护眼模式和自动亮度。
2. 在 ScreenTune 中先匹配亮度，再用灰色/白色画面匹配 RGB，最后微调对比度。
3. 点击“Save profile”保存每台显示器的参数。

## 限制

- 硬件亮度/对比度需要显示器支持并开启 DDC/CI；部分 HDMI 转接器、扩展坞不透传 DDC/CI。
- 软件 RGB/Gamma 可能在显卡驱动重启、休眠、HDR 切换或系统重新应用 ICC 配置后失效，此时重新打开并点击 Apply。
- 软件只能目视匹配两块屏幕，无法替代校色仪生成准确 ICC 配置。
- “重置色彩”只恢复软件色彩，不改动显示器的硬件亮度和对比度。

## 隐私

ScreenTune 完全在本地运行，不联网、不收集或上传任何数据。配置保存在程序目录下的 `profiles.json`。

## 从源码构建

在 Windows 10/11 中双击 `build.cmd`。脚本使用系统自带的 .NET Framework C# 编译器生成 `ScreenTune.exe`，无需安装 Visual Studio。

## 文件说明

- `ScreenTune.exe`：直接运行的便携程序。
- `profiles.json`：点击“保存配置”后自动生成，应与 EXE 放在同一目录。
- `Program.cs`、`build.cmd`：源代码与重新编译脚本，可不复制到目标电脑。

## 许可证

[MIT License](LICENSE)
