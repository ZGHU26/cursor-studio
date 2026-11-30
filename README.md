# Cursor Studio · 鼠标指针工作室

一个轻量的 Windows 鼠标外观与特效工具。选择喜欢的造型和配色，搭配拖尾、跟随光圈与点击涟漪，再把自己的搭配保存为方案。

**当前版本：2.4.0 · 中文界面 · Windows 便携版 · MIT 许可**

![150% DPI 界面](docs/screenshots/main-150.png)

## 下载与运行

到本仓库的 **[Releases 下载页面](https://github.com/ZGHU26/cursor-studio/releases/latest)**，下载 `CursorStudio-2.4.0-Windows.zip`，解压后双击 `MouseStudio.exe`。

- 面向 Windows 10 / 11，需已安装 .NET Framework 4.8。
- 不需要安装程序，使用鼠标功能不需要联网或注册账号；检查更新需要访问 GitHub。
- 程序和数据保存在同一个文件夹中，移动时请一起移动。请放在可写目录，不要放入 Program Files 或只读共享目录。
- 发布页附有 `SHA256SUMS.txt`，可用于核对下载文件。

## 应用内一键更新

发现新版本时，窗口右下角的刷新按钮会变为 **更新到 x.y.z**。点击后自动下载、校验、更新并重新打开，保留个人配置、收藏和图片。无需手动解压或运行安装程序。

默认启动时和运行中每 6 小时检查一次；可在「启动与关闭」中关闭自动检查，手动刷新仍可使用。更新只在点击后开始。

2.3 及更早版本没有更新器，需手动换到本版一次，此后即可应用内更新。更多说明见 [更新与发布](docs/UPDATING.md)。

## 可以做什么

| 功能 | 说明 |
| --- | --- |
| 指针换装 | 箭头、像素、爱心、猫爪、准星、星光、火箭、菱形，共 8 种造型 |
| 自由配色 | 6 种快捷配色、自定义颜色、24–96 像素大小 |
| 自定义图片 | 导入透明 PNG 或静态 CUR，等比缩放并支持点选点击位置 |
| 指针导出 | 将当前造型导出为 Windows CUR 文件 |
| 彩色拖尾 | 柔光点阵、流动丝带、星尘，可调长度、粗细和可见度 |
| 点击反馈 | 跟随光圈、左右键点击涟漪，右键使用暖色区分 |
| 记住设置 | 重开软件保留上次选择，可自动应用 |
| 我的方案 | 修改后可命名收藏，带造型、配色和尺寸预览，双击直接使用 |
| 托盘与启动 | 可选登录 Windows 后启动；关闭时可选收起到托盘或退出 |
| 快速恢复 | 恢复按钮、`Ctrl + Alt + R`、恢复脚本与异常退出守护 |

## 保存自己的搭配

1. 在「指针外观」选择形状、颜色和大小。
2. 在「移动与点击特效」搭配拖尾、光圈和涟漪。
3. 点击「应用当前方案」。修改过搭配时，会询问是否保存。
4. 选择「保存到我的方案」并命名，之后可以在「我的方案」中直接选用。
5. 也可以选择「仅记住当前设置」，应用并保留设置，不增加收藏。
6. 选择「取消」会撤回本次修改，同时回滚已记住的配置，下次启动不会启用被取消的搭配。

精选搭配和已有收藏可以直接载入使用，不会每次重复要求命名。

## 关闭、后台运行与恢复

- 点击窗口右上角 **×**：询问「最小化到托盘」「退出程序」或「取消」，默认收起到托盘。
- 最小化到托盘后继续保留效果；双击托盘图标重新打开。
- 可以记住关闭选择，在「启动与关闭」中改回每次询问。
- 托盘菜单的「退出并恢复」始终能够直接退出。
- 退出、关机或注销时会尝试恢复指针；系统会话结束不会弹出关闭询问。
- 主程序异常结束时，后台守护进程会尝试恢复首次应用前的指针和系统拖尾。
- 若需要手动恢复，运行 `恢复系统鼠标.cmd`。

开机启动由用户在设置中开启，使用当前用户的 `HKCU Run` 项。若移动软件目录，请重新设置开机启动以更新路径。

## 本地数据

运行后生成 `数据/` 文件夹，保存当前设置、命名方案、自定义图片和应用偏好。发布包不包含开发者的个人数据。

```text
CursorStudio/
├─ MouseStudio.exe
├─ 启动鼠标指针.cmd
├─ 恢复系统鼠标.cmd
├─ 使用说明.txt
├─ LICENSE.txt
└─ 数据/                    # 首次运行后生成
   ├─ 设置.xml
   ├─ 偏好设置.xml
   ├─ 我的方案/
   └─ 自定义图片/
```

不上传鼠标行为，不记录键盘或点击历史，不安装全局输入钩子。点击特效仅在本机采样按键状态用于绘制。

## 从源码构建

采用 C#、Windows Forms、GDI+ 和 Win32 原生接口，无第三方运行时包。

在 Windows PowerShell 中运行：

```powershell
.\src\build.ps1
```

构建脚本自动查找 32/64 位系统编译器，嵌入版本、图标与 PerMonitorV2 清单，生成 `MouseStudio.exe` 和配套 `.config` 文件。请保留两个文件。

运行不改变系统指针的检查：

```powershell
Start-Process .\MouseStudio.exe -ArgumentList '--self-test', '.\test-results' -Wait
Get-Content .\test-results\test-result.txt
```

`--integration-test` 会短暂修改系统指针并自动恢复，请与日常使用分开执行。更多测试信息见 [验证说明](docs/TESTING.md)。

一键运行普通测试（不会修改生产数据）：

```powershell
.\src\test.ps1
```

真实系统恢复测试需显式传入 `-Integration`。发布打包使用 `.\scripts\package.ps1`，只包含允许发布的文件。

## 使用范围

文本、缩放和忙碌指针保留操作语义，链接指针可选是否换装。某些游戏、独占全屏程序、自带指针的软件和 Windows 安全桌面可能覆盖指针或遮挡特效。

当前支持 PNG 和静态 CUR，暂不支持 ANI 动画指针。已在开发电脑完成验证，尚未覆盖全部 Windows 版本、显卡和显示器组合。发布的 EXE 尚未进行代码签名。

## 开源参考与许可

本项目为独立 C# / Win32 实现，参考了 [PowerToys Mouse Utilities](https://github.com/microsoft/PowerToys)、[Bibata Cursor](https://github.com/ful1e5/Bibata_Cursor) 等项目的交互、视觉和通用覆盖层架构。

未捆绑 Bibata 指针素材，也未分发许可不明确项目的源码或二进制。具体参考位置见 [开源参考与许可](docs/开源参考与许可.txt)。

原创源码采用 [MIT License](LICENSE)。欢迎通过 Issues 提交问题或建议。

---

**English:** A portable Windows cursor customization app with custom shapes and colors, PNG/CUR import, colored trails, click ripples, saved presets, tray mode, and cursor recovery. The current interface is Chinese. Download the portable build from Releases, or build the C# source on Windows.


## 历史修复范围

见 [评审处理记录](docs/REVIEW-2.3.md)：取消回滚、系统拖尾快照、测试隔离、150% DPI 验证，以及尚未实现的后续项目。


