# 维护与发布

普通使用者直接下载 [最新版本](https://github.com/giuiu9527/IMM-Lock/releases/latest)，自行构建也只需要仓库中的公钥。

## 发布新版本

需要 Windows PowerShell、.NET Framework 4.8、Git 和已登录且有仓库写权限的 GitHub CLI。只在可信的发布机器和经审核的代码上签名。

1. 更新 `src/App.cs` 中正式构建的 `AssemblyVersion` 和 `src/app.manifest` 的版本号。使用 `主版本.次版本.修订号.0`。在 `releases/` 下添加对应的发布说明。
2. 执行 `.\build.ps1 -Test`，检查截图和测试。提交预期修改并推送至 `main`，保持工作区干净。
3. 在项目根目录执行以下命令，替换示例中的版本号。`-Publish` 会在 GitHub 上创建公开的正式 Release，不带该参数时只生成本地签名包。

```powershell
.\tools\Publish.ps1 -Publish -Notes .\releases\v1.1.0.md
.\build.ps1 -VerifyRelease
```

发布脚本要求 `HEAD` 与远程 `main` 一致。它将 `dist\IMM-Lock.exe` 和二进制签名 `dist\IMM-Lock.exe.sig` 一起上传。验证命令创建隔离的测试程序，模拟旧版从公开发布页下载更新，使用正式更新代码校验签名并替换测试程序，最后与本地发布包比对 SHA-256。不会启动锁屏。

## 签名与仓库绑定

- 发布者私钥位于发布机器的 `%LOCALAPPDATA%\IMMLock-Publishing\signing-key.dpapi`，由 Windows DPAPI 绑定当前用户。不要上传私钥、登录令牌或设置目录。请妥善备份发布环境；仅复制加密文件到其他账户通常无法使用。丢失原密钥后，旧客户端不会信任新密钥签名的更新。
- 程序内置 `assets/update-key.xml` 公钥和 `assets/repository.txt` 仓库名。签名使用 RSA-3072 / SHA-256。签名内容为 UTF-8 编码的仓库名、`vX.Y.Z` 和 EXE 的大写 SHA-256 摘要，以单个 LF 分隔，无尾随换行。该签名供应用内更新器验证，不是 Windows Authenticode 证书。
- 独立发行的分支应修改 `assets/repository.txt` 和测试期望值，在独立的 Windows 发布账户中移除分支里的旧公钥后执行一次 `.\tools\New-UpdateKey.ps1`。只提交新公钥。不要在已发行版本的维护中随意更换公钥。
