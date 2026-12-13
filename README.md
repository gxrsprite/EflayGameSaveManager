# Eflay Game Save Manager

Game save manager for keeping local game save paths and cloud backups in one shared configuration.

The recommended app is now the Avalonia desktop version. It can be used independently for normal Windows usage, including creating a new configuration from scratch, adding games, editing save paths, and syncing cloud backups. It also runs on Linux-based gaming systems such as Bazzite and SteamOS (Steam Deck). The Lazarus version is kept as a lightweight fallback to try when Avalonia cannot run in a constrained environment such as some Winlator setups.

## Cult of the Lamb public release

`distribution/cotl` contains a public, credential-free profile with one game, generic `pc`/`android` devices, and separate runtime files selecting PC or Android. Its [configuration guide](distribution/cotl/CONFIG_GUIDE.md) documents the schema, setup steps, AI prompt, Shizuku permissions and save-format limitations (PC 1.5.x MessagePack conversion is not implemented).

On Windows, run `publishscript/publish-cotl-public.ps1` to build a self-contained Windows x64 EXE and Android arm64 APK, verify the public configs including APK assets, scan for known local private identifiers, and create/test a RAR with SHA-256 checksums under `artifacts`. The script requires .NET/MAUI Android tooling, an Android SDK and RAR; SDK/RAR/output paths are parameters. Android retains the normal package ID `com.eflay.gamesavemanager.maui` and app title; only the bundled initial configuration is specialized for this game. Updating an installed app preserves its existing configuration; the public seed is copied only when its app-data files are absent. Builds can select alternative seeds through `BundledConfigPath` and `BundledRuntimePath`; defaults remain the usual local configs.

## Projects

### `EflayGameSaveManager.Core`

Shared business logic.

- Reads and writes `GameSaveManager.config.json`.
- Resolves current-device paths from `GameSaveManager.runtime.json`.
- Resolves path tokens such as `<winDocuments>`, `<winLocalAppData>`, and `<home>`.
- Creates local save archives.
- Exports all configured games into one migration ZIP and restores the package with automatic directory creation.
- Uploads, lists, downloads, restores, and deletes cloud backups through S3-compatible storage.

Most UI projects should reuse this project instead of duplicating save/archive/cloud behavior.

Backup descriptions can be edited after a backup is created. On desktop, select a local or cloud backup, edit its description below the list, and choose **Save description**. On Android, refresh cloud backups, choose an entry, edit its description, and save. Empty text clears the description; multiline text is supported. Cloud edits become visible on other devices after refreshing their backup list. Local and cloud histories have separate descriptions; editing one does not change the other.

Descriptions use the existing `describe` field in `Backups.json`; updating them does not rewrite save ZIPs, change backup timestamps, or move device heads.

Archive layout note:

- Desktop archives created by Core/Avalonia write a basic RGSM v2 zip comment: `RGSM_ARCHIVE_V2` plus JSON metadata using `compression:"deflate"`.
- Non-zip save units are packed under their stable unit-id directory. `Folder` save units also include the selected folder itself, so a path ending in `SAVEDATA` is stored as `0/SAVEDATA/...` for save unit `0`.
- Restore remains backward-compatible with older flat or no-comment archives and automatically unwraps a single same-named folder, so restoring `SAVEDATA/...` or `0/SAVEDATA/...` to a target `SAVEDATA` path does not create `SAVEDATA/SAVEDATA/...`.
- For `contents_only: true` targets, legacy folder archives also unwrap a single differently named source folder (`0/user/...` or `0/shizuku-user/...` into PC `saves/...`). Modern `0/content/...` archives preserve the payload's own subdirectories. Folder mode still preserves a differently named archived folder.
- The desktop main cloud-restore button restores the latest backup across all devices and reports its timestamp. Selecting a particular history entry still restores that exact backup; a PC's older device head must not hide a newer Android upload.

### `EflayGameSaveManager.Avalonia`

Main and recommended desktop UI built with Avalonia.

- Standalone .NET desktop front end for normal Windows use.
- Can start without an existing `GameSaveManager.config.json`; adding a game writes a new config file.
- Lists games, save units, current-device paths, executable paths, cloud status, and cloud backup history.
- Supports per-device external launch programs for each game. Each entry stores a category (for example `Modifier`) and a full executable path.
- On Windows, select the `DMC Devil May Cry` save entry and open **DmC Trainer**. Start the supported game first, then connect; the panel reads the current device's configured game executable or game directory. The supported 32-bit executable has SHA-256 `C36516FDFC927A062DE6676745D6419DEFD20F0E1453D30512C944A62ED5B409`. Buttons and numeric step controls can be used without trainer hotkeys.
- The panel includes code-patch toggles, speed and jump controls, save/teleport/undo position, and count controls for red orbs, skill points, regular and special gold orbs, keys, blue/purple fragments, and vital/devil stars. Most features beyond the previously observed health, red-orb and position memory operations are **not yet verified in gameplay**, and even those operations need retesting after later changes. See [the reverse-engineering notes](docs/dmc-trainer-analysis.md) for the evidence and current limitations.
- Infinite red orbs targets the current red-orb counter when the game increases it. If it stops working after a level change, turn it off and on to resolve the counter again. Setting a count changes live game data; closing the panel does not undo it. The game may restore consumables from its own saved counters, and writing a fragment count does not itself invoke pickup or conversion. Reducing skill points below the experience-earned portion uses a negative bonus value whose saving and subsequent upgrade behavior have not been verified. Infinite skill points must be turned off before changing the count or exiting the game so the tool can attempt to synchronize the acquired-points statistic.
- Closing the trainer attempts to restore its toggles and speed changes; restoration can fail if the game exits or changes the underlying objects. The tool verifies the game executable and relevant runtime bytes before patching and reports failures in the fixed status area. One-hit kills also enables infinite health when necessary.
- For a game entry named `NFS9` / `极品飞车9`, shows a built-in **Personal** save editor for the NFS Most Wanted (2005) PC save: choose a profile from the save directory, then edit its alias, money, and total bounty. Total bounty follows the reference editor's formula (active garage records plus sold-car history); editing it adjusts the sold-history component and preserves each active car's bounty. The editor can also apply the reference editor's Boss Ready progression for the save's current Blacklist stage, updating its race and milestone conditions while preserving profile identity, money, garage contents, and higher earned bounty. Both save actions create a timestamped copy of the original file and repair the save checksums; the NFS17 entry is not treated as NFS9.
- Supports instant Chinese/English interface switching. The selection is stored in `GameSaveManager.runtime.json` as `language`; Chinese is the default, except `LOCALHOST` and `GameSir` emulator machine names default to English.
- Adds new games from the UI.
- Supports folder saves, file saves, zip saves (`Zip`), and Windows registry saves (`WinRegistry`).
- Lets users select file/folder paths or edit paths manually, including token paths such as `<home>` and `<winLocalAppData>`.
- Provides a Settings page for editing the S3-compatible cloud backend.
- Creates local backups (zip archives with `Backups.json` manifests).
- Lists local backups with device name, size, and date; restores or deletes selected local backups.
- Uploads current saves to S3-compatible cloud storage.
- Restores current cloud saves and selected cloud backup zip entries.
- Exports all game saves to one migration package before reinstalling Windows, including the game configuration and one archive per game.
- Restores a migration package after reinstalling Windows, automatically reconstructing configured device paths and directories before applying each game's save.
- Downloads, deletes, and rebuilds cloud backup indexes.
- Can run the configured game executable and open related folders.
- Can run in Winlator and GameSir environments, but startup is a little slower there.
- Can run on Linux-based gaming systems such as Bazzite and SteamOS (Steam Deck); path separators are automatically normalized to forward slashes on non-Windows platforms.
- A Linux ARM64 AOT publish script is available at `publishscript/publish-avalonia-aot-linux-arm.sh`.
- Uses the shared Core project for config, save path handling, and cloud sync.

Migration package:

The Avalonia header buttons export all available game saves to EflayGameSaveManager-migration.zip and restore that ZIP after reinstalling Windows. The package contains migration-manifest.json, the complete GameSaveManager.config.json, and a separate ZIP for every game with available save data. Treat it as sensitive because the configuration may contain cloud settings. Restore keeps a timestamped .before-migration-*.bak copy of the current configuration.

Build:

```powershell
dotnet build src\EflayGameSaveManager.Avalonia\EflayGameSaveManager.Avalonia.csproj -c Release
```

Native AOT publish script:

```powershell
publishscript\publish-avalonia-aot-win-x64.bat
```

The AOT publish scripts remove debug symbol files from the publish output automatically.

### `EflayGameSaveManager.Lazarus`

Lightweight Lazarus/FreePascal fallback UI.

- Intended as a fallback when the Avalonia app cannot run or starts too slowly in a constrained environment.
- Reads the existing `GameSaveManager.config.json`.
- Lists games and current-device save paths.
- Edits current-device save path and game executable path.
- Provides local backup, run game, and open folder actions.
- Supports folder, file, and Windows registry save units.
- Provides cloud status, upload, restore, and manifest rebuild actions.
- Implements cloud status/upload/restore directly in Lazarus (S3-compatible requests and signing).
- Uses external 7-Zip for cloud restore extraction:
  - `7zz.exe` (recommended), or
  - `7za.exe`, or
  - `7z.exe` + `7z.dll`.
- Supports Lite-only config file `GameSaveManagerLite.config.json`:
  - `settings.forced_device_name` for Lite current-device override (higher priority than runtime file).
  - `settings.seven_zip_dir` to override the 7-Zip directory.
  - If omitted, 7-Zip is resolved from the same directory as `GameSaveManagerLite.exe`.

The deployable files are expected to sit together in:

```text
src\EflayGameSaveManager.Lazarus\bin
```

Build:

```powershell
& 'F:\Program\lazarus\lazbuild.exe' --build-mode=Release src\EflayGameSaveManager.Lazarus\GameSaveManagerLite.lpi
```

### `EflayGameSaveManager.CloudTool`

Small command-line helper for scripting and diagnostics.

- Reuses `EflayGameSaveManager.Core`.
- Keeps S3 signing, archive creation, and restore behavior in one .NET implementation.
- Supports:
  - `status`
  - `upload-current`
  - `restore-current`

Example:

```powershell
src\EflayGameSaveManager.Lazarus\bin\GameSaveManager.CloudTool.exe --action status --config GameSaveManager.config.json --game WRCG
```

Native AOT publish script:

```powershell
publishscript\publish-cloudtool-aot-win-x64.bat
```

### `EflayGameSaveManager.Maui`

.NET MAUI Android 客户端，共享 `EflayGameSaveManager.Core` 业务逻辑。

当前功能：
- 复用 Core 的配置管理、路径解析和 S3 云端同步
- 游戏列表 + 收藏栏，查看云状态，上传/恢复当前存档
- SAF 文件/文件夹选择器，支持 `content://` → 真实路径解析
- 首次启动从 assets 种子 `GameSaveManager.config.json` + `GameSaveManager.runtime.json`
- 启动时配置标准化（合并重复存档单元、旧 config 清理）
- `MANAGE_EXTERNAL_STORAGE` 权限请求（API 30+），cleartext HTTP
- **Shizuku 支持**：通过 JNI 桥接 Shizuku API，为 `/Android/data/` 等受限路径提供特权文件访问。上传时自动将受限文件暂存到 temp，恢复后写回。全部逻辑在 `#if ANDROID` ViewModel 层，Core 保持桌面纯净

构建 & 部署：
```powershell
dotnet build src\EflayGameSaveManager.Maui\EflayGameSaveManager.Maui.csproj -c Debug -f net10.0-android
adb install -r bin\Debug\net10.0-android\com.eflay.gamesavemanager.maui-Signed.apk
```

### `EflayGameSaveManager.Kotlin`

原生 Kotlin / Jetpack Compose Android 客户端，独立实现不依赖 Core。

当前功能：
- 完整复刻 MAUI 版的游戏存档管理流程
- `kotlinx.serialization` 数据模型，`@SerialName` 匹配 C# snake_case JSON
- S3 兼容云存储 + AWS4-HMAC-SHA256 签名（OkHttp）
- zip 归档/恢复，兼容 C# `ArchiveTransferService` 格式
- 收藏与设备 ID 解析；启动时保留已有存档单元，不按类型自动合并
- SAF 选择器 → `StoragePathResolver` 解析为真实路径
- `MANAGE_EXTERNAL_STORAGE` + cleartext HTTP
- **Shizuku 支持**：零外部依赖的反射桥接，`ArchiveService` 内建受限路径自动接管。Header 栏彩色指示器显示 Shizuku 状态（未安装 / 无权限 / ADB / root）
- 默认内置配置从 MAUI 项目的 `GameSaveManager.config.json` 构建。已有安装保留自己的配置；可在 MAUI 配置页导出当前配置，再通过 Kotlin 配置页导入，或在有 root Shizuku 权限时直接从已安装的 MAUI 版导入。导入前备份 Kotlin 原配置。写入配置时保留 Kotlin 模型不认识的字段和独立存档单元。
- 云端存档列表显示时间、设备、大小、描述与当前设备标记；选择条目后可修改或清空描述。
- NFS9 的个人存档工具支持选择 PC 格式的个人存档，编辑档案名、金钱、个人总赏金和当前黑名单阶段的比赛/里程碑条件。保存前请退出游戏；普通路径及 Shizuku 受限路径都会先备份原存档。

构建 & 部署：
```bash
export ANDROID_HOME="$HOME/AppData/Local/Android/Sdk"
export JAVA_HOME="F:/Program Files/Android/Android Studio/jbr"
cd src/EflayGameSaveManager.Kotlin
./gradlew assembleDebug
adb install -r app/build/outputs/apk/debug/app-debug.apk
```

APK ~17MB，增量编译 ~30s。用 Android Studio 打开 `src/EflayGameSaveManager.Kotlin` 目录即可 IDE 开发。

### `EflayGameSaveManager.AwAUI`

Lightweight pure-C# desktop UI built with AwAUI (`AwAUI` + `AwAUI.Desktop.Windows` + `AwAUI.Themes.Fluent`), following the Avalonia desktop layout.

Current scope:

- Reuses `EflayGameSaveManager.Core` for configuration loading, save snapshot resolution, local backups, migration packages, and S3-compatible cloud sync.
- Top header bar with collapsible environment info, cloud status refresh, upload-all-to-cloud, full migration package export/restore, and reload.
- Left 4-button navigation (`Games`, `Favorites`, `Add`, `Settings`) with game search and favorites filtering.
- Single-page per-game management matching the Avalonia layout: Chinese name/note editing, game executable path, external launchers (add/run/select/remove), editable current-device save paths (`exclude`, `delete_before_apply`, `contents_only`), cloud backups (rebuild index, download ZIP, restore, delete, description editing), and local backups (create, restore, delete, description editing).
- Dedicated `Add` page (multiple `Folder`, `File`, `WinRegistry`, `Zip` save units with native picker) and `Settings` page (instant Chinese/English language switch, S3 storage settings, and sync options).
- Uses the stable CPU software renderer by default; pass `--gpu` to opt in to GPU rendering.

Build:

```powershell
dotnet build src\EflayGameSaveManager.AwAUI\EflayGameSaveManager.AwAUI.csproj -c Release
```

### `EflayGameSaveManager.Core.Tests`

Unit tests for Core behavior.

Build/test:

```powershell
dotnet test tests\EflayGameSaveManager.Core.Tests\EflayGameSaveManager.Core.Tests.csproj -c Release
```

## Configuration Files

The app expects these files near the working directory or a parent directory:

- `GameSaveManager.config.json`: game definitions, save paths, cloud backend, devices.
- `GameSaveManager.runtime.json`: local runtime settings, currently used for `forced_device_name`.
- `GameSaveManagerLite.config.json` (Lazarus optional): Lite-only overrides such as `settings.forced_device_name` and `settings.seven_zip_dir`.

Save units support `Folder`, `File`, `Zip`, and Windows registry keys via `WinRegistry`.

The cloud backend is configured under `settings.cloud_settings` in `GameSaveManager.config.json`.
The Avalonia app can edit the S3 endpoint, bucket, region, root path, access key, secret key, and sync options from `Settings`.

## Zip Mode

Use `Zip` save units when the complete save state already exists as a single `.zip` file.

- Add a save unit with `unit_type` set to `Zip`.
- Set the current-device path to the `.zip` file.
- Local backup and cloud upload copy that zip directly instead of repacking its contents.
- Restore writes the downloaded or selected backup zip back to the configured zip path.
- Prefer keeping a Zip-mode game to Zip units only; mixing Zip with `Folder`, `File`, or `WinRegistry` units should be reserved for compatibility cases.

The configuration file format is based on the upstream [`mcthesw/game-save-manager`](https://github.com/mcthesw/game-save-manager) project.

For an implementation-oriented guide intended for AI coding assistants and future maintainers, see [`docs/AI_DEVELOPMENT_GUIDE.md`](docs/AI_DEVELOPMENT_GUIDE.md).

## Current Recommended Workflow

Use the Avalonia app first. It is the main version and can create and maintain `GameSaveManager.config.json` on its own.

Run Avalonia after building:

```text
src\EflayGameSaveManager.Avalonia\bin\Release\net10.0\GameSaveManager.exe
```

Use the Lazarus Lite UI only as a fallback when Avalonia cannot run in the target environment. For Lazarus cloud restore, place a supported 7-Zip executable in `src\EflayGameSaveManager.Lazarus\bin` (or configure `settings.seven_zip_dir` in `GameSaveManagerLite.config.json`):

```powershell
& 'F:\Program\lazarus\lazbuild.exe' --build-mode=Release src\EflayGameSaveManager.Lazarus\GameSaveManagerLite.lpi
```

Then run the fallback UI:

```text
src\EflayGameSaveManager.Lazarus\bin\GameSaveManagerLite.exe
```

---

# Eflay Game Save Manager 中文说明

这是一个游戏存档管理工具，用同一份配置维护本地游戏存档路径和云端备份。
当前主推版本是 Avalonia 桌面版。它可以独立使用，支持从零创建配置、添加游戏、编辑存档路径和云同步。同时支持在 Bazzite、SteamOS（Steam Deck）等 Linux 游戏系统上运行。Lazarus 轻量版保留为备用方案，主要用于 Avalonia 在某些 Winlator 等受限环境中无法运行或启动过慢时尝试。

## 项目说明

### `EflayGameSaveManager.Core`

共享业务逻辑：
- 读写 `GameSaveManager.config.json`
- 解析 `GameSaveManager.runtime.json`
- 解析 `<winDocuments>`、`<winLocalAppData>`、`<home>` 等路径 token
- 创建本地存档压缩包
- 通过 S3 兼容存储进行上传、列表、下载、恢复、删除

归档格式说明：
- Core/Avalonia 创建的桌面压缩包会写入基础 RGSM v2 zip comment：`RGSM_ARCHIVE_V2` 加 JSON 元数据，压缩方式标记为 `compression:"deflate"`。
- 非 Zip 存档单元都会先使用稳定的 unit id 目录；`Folder` 存档单元还会保留所选文件夹本身。例如 unit `0` 的路径末尾是 `SAVEDATA` 时，zip 内保存为 `0/SAVEDATA/...`。
- 恢复时继续兼容旧的扁平布局或无 comment 压缩包，并会自动拆掉一层同名目录，避免把 `SAVEDATA/...` 或 `0/SAVEDATA/...` 恢复成 `SAVEDATA/SAVEDATA/...`。

### `EflayGameSaveManager.Avalonia`

主力 .NET 桌面版（推荐优先使用）。

当前功能：
- 无需预先存在 `GameSaveManager.config.json`，首次添加游戏后会自动生成配置文件
- 查看游戏列表、当前设备、存档路径、游戏路径、云状态和云备份历史
- 在界面中添加新游戏
- 支持文件夹存档、单文件存档、zip 存档（`Zip`）、Windows 注册表存档（`WinRegistry`）
- 路径可通过选择器选择，也可以手动编辑并使用 `<home>`、`<winLocalAppData>` 等 token
- 提供 Settings 页面，可在界面中配置 S3 兼容云存储
- 创建本地备份（zip 压缩包 + Backups.json 清单）
- 查看本地备份列表（显示设备名、大小、日期），恢复或删除选中的本地备份
- 上传当前存档到 S3 兼容云存储
- 从当前云存档或指定云备份恢复
- 下载、删除云备份，重建云备份索引
- 运行配置的游戏可执行文件，打开游戏目录或存档目录
- 可在 Winlator 和 GameSir 环境中运行，但启动速度稍慢
- 可在 Bazzite、SteamOS（Steam Deck）等 Linux 游戏系统上运行；非 Windows 平台自动将路径分隔符规范化为正斜杠
- 主界面提供“导出全部存档”和“恢复全部存档”按钮。导出会把所有有实际存档的游戏、完整 GameSaveManager.config.json 和每个游戏独立的 ZIP 放入一个迁移包；恢复时会自动构造当前设备配置的文件夹并逐个还原。
- 恢复前会把当前配置保留为带时间戳的 .before-migration-*.bak 文件。迁移包可能包含云端密钥等敏感配置，请妥善保管。
- Linux ARM64 AOT 发布脚本位于 `publishscript/publish-avalonia-aot-linux-arm.sh`

构建：
```powershell
dotnet build src\EflayGameSaveManager.Avalonia\EflayGameSaveManager.Avalonia.csproj -c Release
```

### `EflayGameSaveManager.Maui`

.NET MAUI Android 客户端，共享 Core 业务逻辑。

当前功能：
- 游戏列表 + 收藏栏，云状态刷新，上传/恢复当前存档
- SAF 文件/文件夹选择器，`content://` → 真实路径解析
- 首次启动种子配置，启动时标准化（合并重复单元）
- `MANAGE_EXTERNAL_STORAGE` + cleartext HTTP
- **Shizuku 支持**：JNI 桥接 Shizuku API，受限路径自动暂存/恢复，全部在 `#if ANDROID` ViewModel 层处理

构建：
```powershell
dotnet build src\EflayGameSaveManager.Maui\EflayGameSaveManager.Maui.csproj -c Debug -f net10.0-android
```

### `EflayGameSaveManager.Kotlin`

原生 Kotlin / Jetpack Compose Android 客户端，独立实现。

当前功能：
- 完整复刻存档管理流程：S3 云同步、zip 归档、收藏、配置标准化
- `kotlinx.serialization` + `@SerialName` 匹配 C# snake_case JSON
- S3 AWS4-HMAC-SHA256 签名（OkHttp），zip 格式兼容 C# `ArchiveTransferService`
- SAF → 真实路径解析，`MANAGE_EXTERNAL_STORAGE`
- **Shizuku 支持**：反射桥接 `newProcess`，`ArchiveService` 内建受限路径接管。Header 状态指示器

构建：
```bash
cd src/EflayGameSaveManager.Kotlin && ./gradlew assembleDebug
```

APK ~17MB，Android Studio 直接打开 `src/EflayGameSaveManager.Kotlin` 即可开发。

### `EflayGameSaveManager.AwAUI`

基于 AwAUI（纯 C# 自绘 UI 引擎，`AwAUI` + `AwAUI.Desktop.Windows` + Fluent 主题）的轻量桌面版，界面布局对齐 Avalonia 主版。

当前功能：
- 复用 `EflayGameSaveManager.Core` 的配置读取、路径解析、本地备份、全量迁移包和 S3 兼容云同步
- 顶部全局操作栏：折叠环境信息、刷新云状态、全部备份到云端、全量备份/全量恢复、重新加载
- 左侧四色导航（游戏 / 收藏 / 添加 / 设置），支持游戏搜索与收藏筛选
- 右侧单游戏卡片流：编辑中文名与备注、上传/恢复云存档、启动游戏、打开目录、编辑当前设备可执行路径、外部启动程序管理、云端备份列表（重建索引 / 下载 ZIP / 恢复 / 删除 / 备注编辑）、当前设备存档单元路径与选项编辑（排除规则 / `delete_before_apply` / `contents_only`）、本地备份管理
- 独立的“添加游戏”页（支持多存档单元：`Folder` / `File` / `WinRegistry` / `Zip`，含原生目录/文件选择器）与“设置”页（中英文切换、S3 存储与同步选项）
- 默认使用稳定的 CPU 软件渲染；如需启用 GPU 渲染可传 `--gpu`

构建：
```powershell
dotnet build src\EflayGameSaveManager.AwAUI\EflayGameSaveManager.AwAUI.csproj -c Release
```

### `EflayGameSaveManager.Lazarus`

轻量 Lazarus/FreePascal 备用界面。

当前状态：
- 用于 Avalonia 无法运行或启动过慢时尝试
- 支持本地路径编辑、备份、运行游戏、打开目录
- 支持文件夹、文件、注册表存档单元
- 云状态/上传/恢复已在 Lazarus 内置实现（不再依赖 CloudTool）
- 支持重建云备份索引
- 云恢复解压依赖外部 7-Zip

7-Zip 支持顺序：
- `7zz.exe`（推荐）
- `7za.exe`
- `7z.exe` + `7z.dll`（同目录且位数匹配）

Lite 独立配置文件：
- 文件名：`GameSaveManagerLite.config.json`
- 配置项：
  - `settings.forced_device_name`：Lazarus 当前设备名覆盖
  - `settings.seven_zip_dir`：7-Zip 所在目录（可选）

示例：
```json
{
  "settings": {
    "forced_device_name": "MyWinlatorDevice",
    "seven_zip_dir": ".\\tools\\7zip"
  }
}
```

构建：
```powershell
& 'F:\Program\lazarus\lazbuild.exe' --build-mode=Release src\EflayGameSaveManager.Lazarus\GameSaveManagerLite.lpi
```

### `EflayGameSaveManager.CloudTool`

命令行工具，主要用于脚本化操作和排障（Lazarus 日常云流程不再依赖它）。

## 配置文件

程序会在当前目录或父目录查找：
- `GameSaveManager.config.json`：游戏定义、存档路径、云端后端、设备信息
- `GameSaveManager.runtime.json`：运行时设置（如 `forced_device_name`）
- `GameSaveManagerLite.config.json`（Lazarus 可选）：Lite 专用覆盖项（`forced_device_name`、`seven_zip_dir`）

存档单元支持 `Folder`、`File`、`Zip`，以及用 `WinRegistry` 表示的 Windows 注册表键。

云端后端配置位于 `GameSaveManager.config.json` 的 `settings.cloud_settings`。Avalonia 版本可以在 `Settings` 页面配置 S3 endpoint、bucket、region、root path、access key、secret key 和同步选项。

## Zip 模式

当游戏、模拟器、Android 客户端或外部工具已经把完整存档保存成单个 `.zip` 文件时，使用 `Zip` 存档单元。

- 新增或编辑存档单元时，将 `unit_type` 设置为 `Zip`。
- 当前设备路径填写对应的 `.zip` 文件路径。
- Folder 和 Zip 共用 `contents_only`：关闭时保留原有最外层文件夹名，开启时只使用这一层里的内容；不递归剥离业务子目录。
- ZIP 上传、本地备份和恢复均按此开关整理层级，文件内容保持不变。恢复到 ZIP 时不保留内部存档单元编号或 `content` 包装。
- 恢复时把整理后的 ZIP 写回配置路径。程序导出的 ZIP 保留布局信息，反复同步不会逐层剥掉 `1` 等游戏业务目录；切换开关也可以恢复原文件夹名。
- 每台设备使用 ZIP 时只配置一个 ZIP 单元。其他设备可以使用关联的 Folder 单元；关联单元不会回退使用另一设备的路径。
- 布局规则及旧备份兼容说明见 [`docs/ZIP_FOLDER_LAYOUT.md`](docs/ZIP_FOLDER_LAYOUT.md)。

面向 AI 编程助手和后续维护者的实现说明见 [`docs/AI_DEVELOPMENT_GUIDE.md`](docs/AI_DEVELOPMENT_GUIDE.md)。

## 推荐用法

咩咩启示录旧版 PC 游戏可能不写入 `meta_N` 的 `SaveDate`，安卓游戏因此显示 0001 年。
格式插件会在备份和恢复时，仅为缺失、无效或年份为 0001 的日期补入来源文件修改时间，
保留已有有效日期和全部游戏进度。临时复制、格式转换和解压须保留文件时间；Android
Shizuku 使用 `cp --preserve=timestamps`，避免把恢复时间误当成保存时间。

- 优先使用 Avalonia 版本，它是当前主推版本，可独立创建和维护配置。
- 只有当 Avalonia 无法运行或在目标环境启动过慢时，再尝试 Lazarus 版本。
- Lazarus 云恢复需要可用的 7-Zip 可执行文件在 `bin` 目录或 `settings.seven_zip_dir` 指定目录。

运行：
```text
src\EflayGameSaveManager.Avalonia\bin\Release\net10.0\GameSaveManager.exe
```
