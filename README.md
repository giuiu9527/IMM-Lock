# IMM Lock

适用于 Windows 10 / 11 的中文桌面隐私锁屏工具。双击单个 EXE 即可使用，支持深浅主题、多显示器和离线锁屏。

**[下载最新稳定版 IMM-Lock.exe](https://github.com/giuiu9527/IMM-Lock/releases/latest/download/IMM-Lock.exe)** · [版本记录](https://github.com/giuiu9527/IMM-Lock/releases) · [使用说明](使用说明.md)

![深色模式下的锁屏中心](preview/Home.png)

## 快速开始

1. 把 `IMM-Lock.exe` 放在当前用户可写的本地文件夹中，然后双击运行。需要 .NET Framework 4.8 或更高版本。
2. 点击「全屏预览」查看样式，按 `Esc` 返回。在「锁屏外观」里可以选用风景照片、本地图片或模糊桌面。
3. 在「密码与安全」设置独立密码。按 `Ctrl + Alt + L` 锁屏，默认输入正确密码即解锁。按 `Ctrl + Alt + B` 临时黑屏，按键或单击即可返回。
4. 「自动锁屏」支持按空闲时长或每周计划锁屏。默认关闭主窗口后保留托盘图标，右键可以退出。

**安全提示：** 应用通过置顶窗口遮挡桌面，适合临时保护隐私。Windows 快捷键和任务管理器仍可使用。离开电脑或需要保护账户时，请按 `Win + L` 或点击「系统锁屏」。

![锁屏效果](preview/Lock.png)

## 自动更新

在「关于 → 软件更新」中可以手动检查版本，也可以开关自动更新。默认启动时和每 24 小时查询一次 GitHub Releases，只获取正式版。更新时不上传密码、设置、桌面截图或自定义壁纸。GitHub 会收到正常网络请求所需的信息。

程序验证更新包的独立签名、版本和产品名称。安装会等到解除锁屏后进行，保留上一版为同目录的 `.previous` 文件。点击「重启生效」或下次启动即可使用新版。断网不影响锁屏。首次安装请从本仓库的发布页下载。

![更新设置](preview/About.png)

## 构建与发布

在安装了 .NET Framework 4.8 的 Windows 桌面上，用 Windows PowerShell 在项目根目录执行：

```powershell
.\build.ps1          # 编译为 IMM Lock.exe
.\build.ps1 -Test    # 使用临时配置测试并刷新预览图
```

发布维护流程见 [tools/README.md](tools/README.md)。壁纸来源见 [assets/credits.md](assets/credits.md)。
