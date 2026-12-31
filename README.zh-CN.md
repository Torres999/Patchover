<p align="center">
  <img src="docs/icon.png" width="96" alt="Patchover 图标" />
</p>

<p align="center">
  <b>先预览文件夹覆盖差异，再只写入有变化的文件。</b><br />
  目标里多出来的文件会保留。被替换的旧文件会留在目标旁边的历史记录目录中。
</p>

<p align="center">
  <a href="https://github.com/Torres999/Patchover"><b>GitHub</b></a> ·
  <a href="#安装"><b>安装</b></a> ·
  <a href="#图形界面">图形界面</a> ·
  <a href="#命令行">命令行</a> ·
  <a href="#开发">开发</a>
</p>

<p align="center">
  <a href="LICENSE"><img src="docs/badges/license.svg" alt="许可证：GPL-3.0-or-later" /></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="docs/badges/dotnet.svg" alt=".NET 10" /></a>
  <a href="#系统要求"><img src="docs/badges/platform.svg" alt="平台：macOS、Windows" /></a>
  <a href="#图形界面"><img src="docs/badges/gui.svg" alt="界面：桌面应用" /></a>
  <a href="#设置"><img src="docs/badges/lang.svg" alt="语言：中文 / EN" /></a>
  <a href="https://github.com/Torres999/Patchover/actions/workflows/ci.yml"><img src="docs/badges/ci.svg" alt="CI：macOS、Windows" /></a>
  <img src="docs/badges/status.svg" alt="状态：v0.2" />
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <b>简体中文</b>
</p>

<table>
  <tr>
    <td width="33%" valign="top">
      <b>先预览</b><br />
      选择新文件夹和旧文件夹，比较差异，确认后才写入。
    </td>
    <td width="33%" valign="top">
      <b>该留的留下</b><br />
      旧文件夹中多出的文件会保留。被替换的文件会先移入历史记录，再写入新文件。
    </td>
    <td width="33%" valign="top">
      <b>只在本机处理</b><br />
      比较看文件内容。Patchover 离线工作，结果写在同一台电脑上。
    </td>
  </tr>
</table>

## 截图

<p align="center">
  <img src="docs/screenshots/pick.png" width="720" alt="选择新版本和旧版本文件夹" />
</p>

<p align="center">
  <img src="docs/screenshots/diff.png" width="720" alt="覆盖前查看差异" />
</p>

## 安装

日常使用从 GitHub 压缩包和一次双击开始。仓库本身保持精简：第一次启动时再下载对应程序。

1. 打开 [Patchover 的 GitHub 页面](https://github.com/Torres999/Patchover)，选择 **Code → Download ZIP**。
2. 解压下载的压缩包。
3. 按系统双击打开文件：
   - macOS：**打开 Patchover.command**
   - Windows：**打开 Patchover.bat**
4. 第一次启动时保持联网。程序会下载这台电脑对应的版本，然后打开。

之后再次双击会直接打开已下载的程序。若 macOS 拦截打开文件，请右键 **打开 Patchover.command**，再选择 **打开**。本地 macOS 构建未签名，首次打开时可能被 Gatekeeper 拦截，需要在系统设置 → 隐私与安全性中允许。

## 系统要求

- macOS 15 或更高版本，或 Windows 10 或更高版本
- 第一次双击下载时需要联网
- 支持 Apple Silicon、Intel、Windows x64 与 Windows ARM64
- 旧文件夹必须已经存在
- 新文件夹和旧文件夹必须是两个不同目录，并且互不包含
- 在 Windows 上复制符号链接需要打开开发人员模式，或以提升权限运行
- 从源码构建需要 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

## 图形界面

1. 打开 **同步**。
2. 选择或拖入 **新版本** 文件夹和 **旧版本** 文件夹。
3. 点击 **比较差异**，查看列表。不需要写入的项目可以取消勾选。
4. 点击 **确认执行**，再点击 **开始覆盖**。

**历史记录** 用来查看某个目标文件夹历次覆盖留下的版本。**忽略规则** 显示内置规则，并可添加仅本次运行有效的规则。**设置** 可在英语和简体中文之间切换界面。应用启动时使用简体中文。

## 设置

打开 **设置**，可在英语和简体中文之间切换界面。语言选择只在本次运行中有效。

不能把 `/`、`/Volumes/MyDrive`、`C:\` 这类卷根目录作为目标。

## 特性

- **单向覆盖。** 文件从新文件夹写到旧文件夹。
- **按内容比较。** 使用 BLAKE3 计算文件内容。普通文件的时间戳会随文件一起复制。比较看内容和文件名。
- **先预览再确认。** 图形界面和命令行都会在写入前给出计划。
- **保留多余文件。** 只存在于旧文件夹中的文件会留在原处。
- **先备份再替换。** 被覆盖的文件会先移入 `old-folder.patchover-backup/`。
- **跳过已变化的文件。** 预览后如果文件发生变化，该项会被跳过并写入报告。
- **符号链接。** 按链接本身比较和复制。
- **忽略规则。** 默认跳过 macOS 与 Windows 元数据文件。额外规则使用 `.gitignore` 语法。
- **JSON 与报告。** 命令行可以输出 JSON，也可以把报告写到文件。
- **英语与简体中文。** 在设置中切换图形界面语言。
- **额外设置只在本次运行有效。** 自定义忽略规则和语言选择不会写入磁盘。Patchover 不在用户资源库目录保存缓存或配置。

## 命令行

先预览：

```sh
patchover sync /path/to/new-folder /path/to/old-folder
```

确认后执行。`--apply` 会重新扫描并询问 `y/N`：

```sh
patchover sync /path/to/new-folder /path/to/old-folder --apply
```

脚本中跳过询问：

```sh
patchover sync /path/to/new-folder /path/to/old-folder --apply --yes
```

```text
patchover sync <源> <目标> [--apply] [--yes] [--include-conflicts] [--ignore <规则>] [--json] [--report <路径>]
patchover backups list <目标> [--json]
patchover --help
```

| 参数 | 含义 |
| --- | --- |
| `--apply` | 重新扫描并写入。省略时只预览。 |
| `--yes` | 跳过 `y/N` 确认。 |
| `--include-conflicts` | 纳入类型冲突项。省略时跳过这些项。 |
| `--ignore <规则>` | 追加一条忽略规则。可重复使用。 |
| `--json` | 输出 JSON。脚本从 JSON 中读取差异数量。 |
| `--report <路径>` | 额外把 JSON 报告写到该路径。 |

`--json --apply` 必须同时带 `--yes`。

### 差异类型

| 类型 | 默认操作 |
| --- | --- |
| 新增 | 复制到目标 |
| 修改 | 覆盖。文件名不同时保留源文件名 |
| 多余 | 保留。文件留在原处 |
| 类型冲突 | 跳过。一侧是目录，另一侧是文件或符号链接 |
| 相同 | 跳过 |

## 忽略规则

默认忽略：

- `.DS_Store`
- `._*`
- `.Spotlight-V100`
- `.Trashes`
- `.fseventsd`
- `Thumbs.db`
- `desktop.ini`
- `$RECYCLE.BIN`
- `System Volume Information`

程序还会忽略自己产生的临时文件 `.patchover-tmp-*` 和 `.patchover-rename-*`。

规则使用 `.gitignore` 语法，支持 `!` 取反和目录规则。Patchover 使用你传入的规则，目录树里的 `.gitignore` 文件保持原样、不会被读取。被忽略的路径在读取属性之前排除。

图形界面里添加的规则只在本次运行有效。命令行用 `--ignore` 追加。

## 历史记录

```text
old-folder.patchover-backup/
  0001/
    notes.txt
  manifests/
    0001.json
  .patchover.lock
```

```sh
patchover backups list /path/to/old-folder
```

一次运行里只要发生覆盖，就会生成一个编号版本。`manifests/<序号>.json` 记录覆盖和新增了哪些文件。只新增、没有覆盖的运行不会生成历史版本。

需要旧文件时，从对应版本目录复制回去。历史记录页面用于查看。

保留最近 5 个成功版本。失败或取消的运行会留下已有的成功版本。

如果无法在目标旁边创建历史记录目录、该目录不可写，或与目标不在同一磁盘，任务会停止。

## 退出码

| 码 | 含义 |
| --- | --- |
| 0 | 成功。预览发现差异时返回 0。确认时取消也返回 0。 |
| 1 | 任务完成，但有项目因文件已变化而跳过。 |
| 2 | 用法或配置错误。 |
| 3 | 任务中止或致命错误。 |

## 限制

- 当前版本适用于 macOS 15+ 与 Windows 10+。
- 取回旧文件需要从历史记录目录手动复制。
- 卷根目录不能作为目标。
- 旧文件移入历史记录后如果复制失败，目标上该文件可能暂时缺失，需要手动取回或重新执行。
- 覆盖 `.app` 应用包可能破坏其内部代码签名。
- Windows 会把符号链接按链接复制。目录联接会复制为目录符号链接。

## 开发

```text
src/Patchover.Core         扫描、比较、计划、执行、备份
src/Patchover.Platform     文件系统元数据、独占改名、文件锁
src/Patchover.Cli          命令行
src/Patchover.App          图形界面
tests/Patchover.Core.Tests
```

```sh
git clone https://github.com/Torres999/Patchover.git
cd Patchover
dotnet build Patchover.slnx
dotnet test Patchover.slnx --filter "FullyQualifiedName!~BenchmarkTests"
```

若 SDK 装在 macOS 的 `~/.dotnet`，当前终端需要先执行 `export PATH="$HOME/.dotnet:$PATH"`。

在 macOS 上，从构建生成的应用包打开图形界面：

```sh
dotnet build src/Patchover.App
open src/Patchover.App/bin/Debug/net10.0/Patchover.app
```

直接运行 `dotnet run --project src/Patchover.App` 时，macOS 会把进程当成普通可执行文件，程序坞显示默认的 `exec` 图标。

在 Windows 上，从构建输出启动图形界面：

```bat
dotnet build src/Patchover.App
src\Patchover.App\bin\Debug\net10.0\Patchover.exe
```

按架构发布自包含命令行：

```sh
dotnet publish src/Patchover.Cli -c Release -r osx-arm64 --self-contained
dotnet publish src/Patchover.Cli -c Release -r osx-x64 --self-contained
dotnet publish src/Patchover.Cli -c Release -r win-x64 --self-contained
dotnet publish src/Patchover.Cli -c Release -r win-arm64 --self-contained
```

发布后的可执行文件在 macOS 上名为 `patchover`，在 Windows 上名为 `patchover.exe`。推送 `v*` 标签后，会把双击下载用的安装包发布到 GitHub Releases。

10 万文件基准测试为可选项：

```sh
dotnet test Patchover.slnx --filter "FullyQualifiedName~BenchmarkTests"
```

欢迎提交 Pull Request，并保证测试通过。涉及覆盖、备份、符号链接或大小写配对的改动需要补充测试。

如果 Patchover 帮你完成了一次稳妥的覆盖，点个 ⭐ 能让更多人发现它。

## 隐私

Patchover 在你的电脑上比较和复制文件。它不上传文件，不收集使用数据，也不发送遥测。

## 许可证

[GPL-3.0-or-later](LICENSE)
