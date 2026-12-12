# SumatraPDF PaperTranslate

在 SumatraPDF 里选中一段英文，按 **Ctrl + X**，就能在鼠标旁的小窗里阅读简体中文译文。也可以右键打开 **选择 → Google 翻译（弹窗）**。原有的 Google 翻译菜单仍会打开浏览器。

翻译小窗按需启动，支持日间和夜间配色、原文对照、复制译文和窗口固定。

## 安装

适用于 64 位 Windows、.NET Framework 4.8、Windows PowerShell 5.1 和已安装的 SumatraPDF 3.6.1。安装脚本读取当前用户的配置，暂不支持便携版。翻译需要一项本机 HTTP 或混合代理服务。

1. 至少启动过一次 SumatraPDF，保存工作后关闭阅读器。
2. 下载完整项目并解压到可写目录。双击 `Install.cmd`，安装程序会在本机从源码编译，不需要下载预编译的程序。
3. 打开一份能复制文字的 PDF，选中英文后按 **Ctrl + X**。第一次使用时，请在小窗中填写代理软件的 HTTP 或混合端口。点「保存并重试」后，选文会发给 Google 翻译。

以后可点小窗左下角的「本地代理」更改端口。程序只连接 `127.0.0.1` 上指定的代理，不修改系统代理，代理不可用时不会自动直连。

## 使用技巧

| 操作 | 效果 |
| --- | --- |
| 点「原文」 | 对照英文，检查长段是否完整 |
| 点「固定」 | 点击论文后仍保留小窗，拖动标题栏可移动 |
| 点「日间」或「夜间」 | 切换小窗配色，重新打开时沿用上次选择 |
| 点「复制译文」 | 将译文写入剪贴板 |
| 按 Esc | 关闭小窗 |

快捷键只注册在阅读器里，也可能占用其搜索框、页码框的剪切快捷键。需要剪切时可以使用输入框的右键菜单。

程序会整理断行和常见的印刷连字。SumatraPDF 3.6 会限制传给外部程序的文字长度。对于较长的选文，程序会尝试在当前前台 SumatraPDF 窗口中读取选区，核对开头后再翻译。看到截断提醒时请检查原文或分段选择。单次选文上限为 16,000 个字符，扫描图片需先做文字识别。

## 隐私与限制

- 点击翻译或重试时，扩展通过本机代理把选中的文字发给 Google 的在线翻译接口。长段会拆成多次请求。程序不上传 PDF 文件或文件名，不保存翻译历史。请勿翻译不适合交由第三方处理的内容。
- Windows 使用本地协议启动程序，选文和安装标识可能出现在进程命令行或系统日志中。报告问题时请勿公开原始日志、设置和备份。
- 该接口无需 API 密钥，可能限流或变更。若翻译失败，请检查代理端口和连通性，再稍后重试。

## 本机改动与卸载

安装器会向 `%LOCALAPPDATA%\SumatraPDF\SumatraPDF-settings.txt` 的 `SelectionHandlers` 添加菜单项，并在当前用户的 `HKCU\Software\Classes\sumatra-paper-cn` 注册协议。可执行文件、安装标识、端口、主题和配置备份保存在 `%LOCALAPPDATA%\SumatraPDF\PaperTranslate`。

更新前请关闭小窗和阅读器，再运行新版 `Install.cmd`。已有端口与配色会保留。卸载时关闭小窗和阅读器，运行 `Uninstall.cmd`。卸载会保留原设置备份，备份可能包含阅读记录，请妥善保管。

## 从源码构建

在项目根目录用 Windows PowerShell 运行以下命令。构建和检查都不安装程序，也不会访问翻译服务。

```powershell
.\src\Build.ps1
.\src\Build.ps1 -Check
```

生成的程序与测试预览保存在 `build` 目录。离线测试涵盖链接参数、选文整理、长段分割、代理端口校验、模拟翻译响应解析和配色切换。

[SumatraPDF 选文菜单文档](https://www.sumatrapdfreader.org/docs/Customize-search-translation-services) · [SumatraPDF 3.6 设置说明](https://www.sumatrapdfreader.org/settings/settings3-6)
