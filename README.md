# Eflay Game Save Manager

[中文说明](#中文说明) | [English](#english)

---

## 中文说明

Eflay Game Save Manager 是一个跨平台游戏存档管理工具，使用同一份 JSON 配置在多台设备间维护本地存档路径、本地备份与 S3 兼容云端同步。

当前主推桌面客户端为 **Avalonia** 版本，支持从零创建配置、管理游戏与存档路径、本地/云端备份恢复及全量迁移包；同时提供基于纯 C# 自绘引擎的 **AwAUI** 轻量桌面版、面向受限环境（如部分 Winlator 场景）的 **Lazarus** 备用版，以及 **MAUI** / **Kotlin** 两个 Android 客户端。

### 项目结构

#### `EflayGameSaveManager.Core`

共享核心业务逻辑库（桌面端、命令行工具与 MAUI 版共同复用）：

- 读写 `GameSaveManager.config.json` 与 `GameSaveManager.runtime.json`
- 解析 `<home>`、`<winDocuments>`、`<winLocalAppData>`、`<winRoamingAppData>` 等跨设备路径 Token
- 支持 `Folder`、`File`、`Zip`、`WinRegistry` 四种存档单元类型
- 创建与还原本地存档备份（zip + `Backups.json` 清单）
- 导出与恢复全量迁移包（包含完整配置与各游戏存档 ZIP，恢复前自动备份原配置）
- 基于 S3 兼容对象存储实现云端上传、列表查询、下载、恢复、删除与索引重建
- 支持本地与云端备份备注（`describe` 字段）独立编辑，修改备注不会重写存档压缩包或变动时间戳与设备头

**归档格式说明：**
- 桌面端创建的归档写入基础 RGSM v2 zip comment（`RGSM_ARCHIVE_V2` + JSON 元数据，`compression:"deflate"`）。
- 非 Zip 单元按稳定 unit id 目录打包；`Folder` 单元默认保留目录自身名称（如 unit `0` 的 `SAVEDATA` 打包为 `0/SAVEDATA/...`）。
- 恢复时兼容旧的扁平或无 comment 压缩包，并自动拆掉重复的同名外层目录。
- 当开启 `contents_only: true` 时，仅同步目录内部内容，适配不同设备目录名不一致的场景。
- 主界面云恢复默认恢复全设备中最新的一次备份并报告时间；在历史列表中选择具体条目则精确恢复该条目。

#### `EflayGameSaveManager.Avalonia`

主力 .NET 桌面客户端（推荐优先使用，支持 Windows 与 Bazzite / SteamOS 等 Linux 桌面）：

- 支持无现有配置启动，添加首个游戏后自动生成 `GameSaveManager.config.json`
- 支持游戏列表、收藏筛选、中文显示名与游戏备注、即时中英文切换（保存于 `GameSaveManager.runtime.json`）
- 支持添加/编辑游戏与多存档单元（`Folder` / `File` / `Zip` / `WinRegistry`），可配置排除规则、`delete_before_apply` 与 `contents_only`
- 支持按设备配置外部启动程序（如辅助工具）并直接启动、打开游戏目录与存档目录
- 支持本地备份管理、云端备份管理（上传/恢复/下载 ZIP/删除/重建索引/编辑备注）
- 支持顶部一键全量迁移包导出与恢复（迁移包可能包含云端凭据，请妥善保管）
- 内置 Settings 页面配置 S3 兼容存储与同步选项
- 非 Windows 平台自动规范化路径分隔符，并提供 Windows x64 与 Linux ARM64 Native AOT 发布脚本

构建与发布：
```powershell
dotnet build src\EflayGameSaveManager.Avalonia\EflayGameSaveManager.Avalonia.csproj -c Release
publishscript\publish-avalonia-aot-win-x64.bat
```

#### `EflayGameSaveManager.AwAUI`

基于 AwAUI（纯 C# 自绘 UI 引擎 + Fluent 主题）的轻量桌面版，布局与 Avalonia 主版保持一致：

- 复用 `EflayGameSaveManager.Core` 全部核心能力，无原生渲染大体积依赖
- 顶部全局操作栏：折叠环境信息、刷新云状态、全部备份到云端、全量迁移包导出/恢复、重新加载
- 左侧四色导航（游戏 / 收藏 / 添加 / 设置），支持游戏搜索与收藏筛选
- 右侧单游戏卡片流：编辑中文名与备注、上传/恢复云存档、启动游戏、打开目录、编辑游戏可执行路径、外部启动程序管理、云端备份管理、当前设备存档单元编辑、本地备份管理
- 独立的“添加游戏”页与“设置”页（支持中英文切换与 S3 参数配置）
- 默认使用稳定的 CPU 软件渲染；如需启用 GPU 渲染可传 `--gpu`

构建：
```powershell
dotnet build src\EflayGameSaveManager.AwAUI\EflayGameSaveManager.AwAUI.csproj -c Release
```

#### `EflayGameSaveManager.Maui`

.NET MAUI Android 客户端，共享 `EflayGameSaveManager.Core` 业务逻辑：

- 复用 Core 配置管理、路径解析与 S3 云端同步
- 支持游戏列表、收藏栏、云状态刷新、上传/恢复存档与备份备注编辑
- 支持 SAF 文件/文件夹选择器（`content://` 转真实路径）与 `MANAGE_EXTERNAL_STORAGE` 权限
- 首次启动从内置资源初始化配置，更新安装保留已有配置
- 支持通过 Shizuku（JNI 桥接）访问 `/Android/data/` 等受限目录，上传与恢复自动暂存/写回

构建：
```powershell
dotnet build src\EflayGameSaveManager.Maui\EflayGameSaveManager.Maui.csproj -c Debug -f net10.0-android
```

#### `EflayGameSaveManager.Kotlin`

原生 Kotlin / Jetpack Compose Android 客户端（独立实现，归档与配置格式与 C# Core 完全兼容）：

- 使用 `kotlinx.serialization` 匹配 C# snake_case JSON 配置，写入时保留未知字段与独立存档单元
- 内置 OkHttp + AWS4-HMAC-SHA256 S3 兼容客户端与兼容桌面端的 zip 归档/恢复逻辑
- 支持 SAF 路径解析、`MANAGE_EXTERNAL_STORAGE`、配置导入/导出与云端备份备注编辑
- 零外部依赖反射桥接 Shizuku，自动接管受限目录，顶栏提供 Shizuku 状态指示器

构建：
```bash
cd src/EflayGameSaveManager.Kotlin && ./gradlew assembleDebug
```

#### `EflayGameSaveManager.Lazarus`

轻量 Lazarus / FreePascal 备用桌面客户端，适用于 Avalonia 无法运行或启动过慢的受限环境：

- 支持游戏列表、当前设备路径编辑、本地备份、启动游戏、打开目录
- 支持 `Folder`、`File` 与 `WinRegistry` 存档单元
- 内置 S3 云状态、上传、恢复与索引重建（恢复解压依赖同目录或配置目录中的 `7zz.exe` / `7za.exe` / `7z.exe` + `7z.dll`）
- 支持 Lite 独立配置文件 `GameSaveManagerLite.config.json`（配置 `settings.forced_device_name` 与 `settings.seven_zip_dir`）

构建：
```powershell
& 'F:\Program\lazarus\lazbuild.exe' --build-mode=Release src\EflayGameSaveManager.Lazarus\GameSaveManagerLite.lpi
```

#### `EflayGameSaveManager.CloudTool`

基于 Core 的小型命令行工具，用于脚本化操作与排障，支持 `status`、`upload-current`、`restore-current`：

```powershell
GameSaveManager.CloudTool.exe --action status --config GameSaveManager.config.json --game MyGame
publishscript\publish-cloudtool-aot-win-x64.bat
```

#### `EflayGameSaveManager.Core.Tests`

Core 层单元测试：
```powershell
dotnet test tests\EflayGameSaveManager.Core.Tests\EflayGameSaveManager.Core.Tests.csproj -c Release
```

### 配置文件与 Zip 模式

程序会在运行目录或父目录查找以下文件：
- `GameSaveManager.config.json`：游戏定义、存档路径、云端后端与设备列表（格式参考上游 [`mcthesw/game-save-manager`](https://github.com/mcthesw/game-save-manager)）
- `GameSaveManager.runtime.json`：本机运行时设置（如 `forced_device_name`、`language`）
- `GameSaveManagerLite.config.json`（可选）：Lazarus Lite 专用覆盖项

**Zip 模式：** 当目标存档本身已保存为单个 `.zip` 文件时，可将存档单元的 `unit_type` 设为 `Zip` 并指向该文件。`Folder` 与 `Zip` 共用 `contents_only` 选项：关闭时保留外层目录名，开启时仅同步目录内容而不递归剥离内部子目录。详见 [`docs/ZIP_FOLDER_LAYOUT.md`](docs/ZIP_FOLDER_LAYOUT.md)。

### 推荐使用方式

1. 桌面端优先使用 **Avalonia** 版，或尝试更轻量的 **AwAUI** 版。
2. 受限环境下桌面端无法运行时，再使用 **Lazarus** 备用版。
3. 移动端按偏好选择 **Kotlin**（体积小、原生启动快）或 **MAUI** 版。
4. 面向维护者与 AI 助手的详细架构与格式说明见 [`docs/AI_DEVELOPMENT_GUIDE.md`](docs/AI_DEVELOPMENT_GUIDE.md)。

---

## English

Eflay Game Save Manager is a cross-platform game save manager that keeps local save paths, local backups, and S3-compatible cloud sync in one shared JSON configuration.

The primary desktop client is **Avalonia**, which can create configurations from scratch, manage games and save units, sync with S3-compatible storage, and export/restore full migration packages. The repository also includes **AwAUI** (a lightweight pure-C# self-drawn desktop UI), **Lazarus** (a lightweight fallback for constrained environments such as some Winlator setups), and two Android clients (**MAUI** and **Kotlin**).

### Projects

#### `EflayGameSaveManager.Core`

Shared business logic reused by desktop apps, the CLI tool, and the MAUI client:

- Reads and writes `GameSaveManager.config.json` and `GameSaveManager.runtime.json`.
- Resolves cross-device path tokens such as `<home>`, `<winDocuments>`, `<winLocalAppData>`, and `<winRoamingAppData>`.
- Supports `Folder`, `File`, `Zip`, and `WinRegistry` save units.
- Creates and restores local save archives (ZIP + `Backups.json` manifests).
- Exports all configured games and settings into a single migration ZIP and restores it with automatic directory creation (keeping a `.before-migration-*.bak` copy of the prior config).
- Uploads, lists, downloads, restores, deletes, and rebuilds manifests on S3-compatible cloud storage.
- Supports editing local and cloud backup descriptions (`describe` field in `Backups.json`) without rewriting archive ZIPs, timestamps, or device heads.

**Archive layout notes:**
- Desktop archives write a basic RGSM v2 zip comment (`RGSM_ARCHIVE_V2` + JSON metadata with `compression:"deflate"`).
- Non-zip units are packed under their stable unit-id directory; `Folder` units include the selected folder name by default (e.g., `0/SAVEDATA/...` for unit `0`).
- Restore remains backward-compatible with older flat or no-comment archives and automatically unwraps duplicate same-named folders.
- When `contents_only: true` is enabled, only the folder contents are synced across devices with different directory names.
- The main cloud-restore action restores the latest backup across all devices and reports its timestamp; selecting a specific history item restores that exact entry.

#### `EflayGameSaveManager.Avalonia`

Primary .NET desktop client (recommended for Windows and Linux gaming systems such as Bazzite and SteamOS):

- Runs with or without an existing `GameSaveManager.config.json`; adding the first game creates a new config file.
- Game list, favorites filter, optional display names and notes, and instant Chinese/English language switching (persisted in `GameSaveManager.runtime.json`).
- Add/edit games and save units (`Folder`, `File`, `Zip`, `WinRegistry`) with path pickers, path tokens, `exclude` patterns, `delete_before_apply`, and `contents_only`.
- Per-device external launch programs, game execution, and folder shortcuts.
- Local and cloud backup management (upload, restore, download ZIP, delete, rebuild index, edit descriptions).
- Full migration package export and restore (treat exported packages as sensitive because they include cloud settings).
- Built-in Settings page for S3-compatible storage and sync options.
- Automatic forward-slash normalization on non-Windows platforms, plus Windows x64 and Linux ARM64 Native AOT publish scripts.

Build & publish:
```powershell
dotnet build src\EflayGameSaveManager.Avalonia\EflayGameSaveManager.Avalonia.csproj -c Release
publishscript\publish-avalonia-aot-win-x64.bat
```

#### `EflayGameSaveManager.AwAUI`

Lightweight pure-C# desktop UI built with AwAUI (`AwAUI` + `AwAUI.Desktop.Windows` + Fluent theme), following the Avalonia layout:

- Reuses `EflayGameSaveManager.Core` with no heavy native rendering dependencies.
- Top header bar with collapsible environment info, cloud refresh, upload-all-to-cloud, migration export/restore, and reload.
- Left 4-button navigation (`Games`, `Favorites`, `Add`, `Settings`) with search and favorites filtering.
- Right single-page per-game card flow: display name/note editing, cloud sync/restore, run game, open folders, editable executable path, external launchers, cloud backups, editable current-device save paths, and local backups.
- Dedicated `Add` and `Settings` views (language switching, S3 backend, and sync options).
- Uses the stable CPU software renderer by default; pass `--gpu` to opt in to GPU rendering.

Build:
```powershell
dotnet build src\EflayGameSaveManager.AwAUI\EflayGameSaveManager.AwAUI.csproj -c Release
```

#### `EflayGameSaveManager.Maui`

.NET MAUI Android client sharing `EflayGameSaveManager.Core`:

- Reuses Core configuration, path resolution, and S3-compatible cloud sync.
- Game list, favorites bar, cloud status, upload/restore, and backup description editing.
- SAF file/folder picker (`content://` to real path resolution) and `MANAGE_EXTERNAL_STORAGE` support.
- Seeds initial configuration from bundled assets on first launch while preserving existing configs on updates.
- Shizuku support (via JNI bridge) for privileged access to restricted paths such as `/Android/data/`.

Build:
```powershell
dotnet build src\EflayGameSaveManager.Maui\EflayGameSaveManager.Maui.csproj -c Debug -f net10.0-android
```

#### `EflayGameSaveManager.Kotlin`

Native Kotlin / Jetpack Compose Android client (standalone implementation fully compatible with Core's JSON config and ZIP archive layout):

- `kotlinx.serialization` models matching C# snake_case JSON while preserving unknown fields and independent save units.
- S3-compatible client using OkHttp + AWS4-HMAC-SHA256 signing and Core-compatible ZIP packing/restoring.
- SAF path resolution, `MANAGE_EXTERNAL_STORAGE`, configuration import/export, and cloud backup description editing.
- Zero-dependency reflection bridge for Shizuku with a header status indicator.

Build:
```bash
cd src/EflayGameSaveManager.Kotlin && ./gradlew assembleDebug
```

#### `EflayGameSaveManager.Lazarus`

Lightweight Lazarus / FreePascal fallback UI for constrained environments where Avalonia cannot run or starts too slowly:

- Lists games, edits current-device save and executable paths, creates local backups, launches games, and opens folders.
- Supports `Folder`, `File`, and `WinRegistry` save units.
- Built-in S3 status, upload, restore, and manifest rebuild (extraction uses external `7zz.exe`, `7za.exe`, or `7z.exe` + `7z.dll`).
- Optional `GameSaveManagerLite.config.json` for `settings.forced_device_name` and `settings.seven_zip_dir`.

Build:
```powershell
& 'F:\Program\lazarus\lazbuild.exe' --build-mode=Release src\EflayGameSaveManager.Lazarus\GameSaveManagerLite.lpi
```

#### `EflayGameSaveManager.CloudTool`

Small Core-based CLI helper for scripting and diagnostics (`status`, `upload-current`, `restore-current`):

```powershell
GameSaveManager.CloudTool.exe --action status --config GameSaveManager.config.json --game MyGame
publishscript\publish-cloudtool-aot-win-x64.bat
```

#### `EflayGameSaveManager.Core.Tests`

Unit tests for Core behavior:
```powershell
dotnet test tests\EflayGameSaveManager.Core.Tests\EflayGameSaveManager.Core.Tests.csproj -c Release
```

### Configuration Files & Zip Mode

The apps look for these files in the working directory or parent directories:
- `GameSaveManager.config.json`: game definitions, save paths, cloud backend, and devices (format based on [`mcthesw/game-save-manager`](https://github.com/mcthesw/game-save-manager)).
- `GameSaveManager.runtime.json`: local runtime settings such as `forced_device_name` and `language`.
- `GameSaveManagerLite.config.json` (optional): Lazarus Lite overrides.

**Zip mode:** Use `Zip` save units when the complete save state is already stored as a single `.zip` file. `Folder` and `Zip` share the `contents_only` option: when disabled, the outer folder name is preserved; when enabled, only the folder's contents are synced without stripping nested subdirectories. See [`docs/ZIP_FOLDER_LAYOUT.md`](docs/ZIP_FOLDER_LAYOUT.md) for layout details.

### Recommended Workflow

1. On desktop, start with **Avalonia**, or try the lighter **AwAUI** version.
2. Use **Lazarus** only as a fallback in constrained environments.
3. On Android, choose **Kotlin** (smaller APK, faster startup) or **MAUI**.
4. For maintainer and AI-assistant implementation details, see [`docs/AI_DEVELOPMENT_GUIDE.md`](docs/AI_DEVELOPMENT_GUIDE.md).
