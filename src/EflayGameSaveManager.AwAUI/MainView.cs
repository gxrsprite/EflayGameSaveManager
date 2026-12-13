using System.Diagnostics;
using AwAUI.Controls;
using AwAUI.Platform;
using AwAUI.UI;
using EflayGameSaveManager.Core.Models;
using EflayGameSaveManager.Core.Services;
using Button = AwAUI.Controls.Button;
using TextBlock = AwAUI.Controls.TextBlock;

namespace EflayGameSaveManager.AwAUI;

internal sealed class MainView : Component
{
    private enum NavPage
    {
        Games = 0,
        Favorites = 1,
        AddGame = 2,
        Settings = 3
    }

    private sealed class EditableSaveUnit
    {
        public int SaveUnitId { get; init; }
        public SaveUnitType UnitType { get; init; }
        public string Path { get; set; } = string.Empty;
        public string ExcludePatterns { get; set; } = string.Empty;
        public bool DeleteBeforeApply { get; set; }
        public bool ContentsOnly { get; set; }
    }

    private sealed class EditableExternalLauncher
    {
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public string Category { get; set; } = "Modifier";
        public string Path { get; set; } = string.Empty;
    }

    private sealed class AddUnitDraft
    {
        public int SaveUnitId { get; init; }
        public SaveUnitType UnitType { get; init; }
        public string Path { get; set; } = string.Empty;
        public string ExcludePatterns { get; set; } = string.Empty;
        public bool DeleteBeforeApply { get; set; }
        public bool ContentsOnly { get; set; }
    }

    private readonly GameSaveManagerConfigurationService _configurationService = new();
    private readonly AppRuntimeSettingsService _runtimeSettingsService = new();
    private readonly GameLibraryService _gameLibraryService = new(
        new EnvironmentTokenResolver(),
        new CurrentDeviceService(),
        new AppRuntimeSettingsService());
    private readonly LocalSaveService _localSaveService = new();
    private readonly CloudSyncService _cloudSyncService = new(
        new S3CompatibleCloudStorageClient(),
        new SaveBackupService(),
        new ArchiveTransferService());
    private readonly SaveMigrationService _migrationService;

    public MainView()
    {
        _migrationService = new SaveMigrationService(new ArchiveTransferService(), _configurationService, _gameLibraryService);
    }

    private readonly State<string> _language = new(AppLanguage.Chinese);
    private readonly State<ManagerConfig?> _config = new((ManagerConfig?)null);
    private readonly State<AppSnapshot?> _snapshot = new((AppSnapshot?)null);
    private readonly State<NavPage> _navPage = new(NavPage.Games);
    private readonly State<bool> _isHeaderExpanded = new(false);
    private readonly State<string> _searchText = new(string.Empty);
    private readonly State<string?> _selectedGameName = new((string?)null);

    private readonly State<bool> _isBusy = new(false);
    private readonly State<bool> _statusIsError = new(false);
    private readonly State<string> _statusMessage = new("正在加载配置...");

    // Per-game editable fields (matching Avalonia MainWindow)
    private readonly State<string> _editChineseName = new(string.Empty);
    private readonly State<string> _editNote = new(string.Empty);
    private readonly State<string> _editGamePath = new(string.Empty);
    private readonly State<List<EditableSaveUnit>> _editSaveUnits = new([]);
    private readonly State<List<EditableExternalLauncher>> _editLaunchers = new([]);

    // Cloud & local backups for selected game
    private readonly State<GameCloudStatus?> _cloudStatus = new((GameCloudStatus?)null);
    private readonly State<IReadOnlyList<CloudGameBackup>> _cloudBackups = new(Array.Empty<CloudGameBackup>());
    private readonly State<string?> _selectedCloudBackupKey = new((string?)null);
    private readonly State<string> _cloudDescriptionDraft = new(string.Empty);

    private readonly State<IReadOnlyList<LocalGameBackup>> _localBackups = new(Array.Empty<LocalGameBackup>());
    private readonly State<string?> _selectedLocalBackupKey = new((string?)null);
    private readonly State<string> _localDescriptionDraft = new(string.Empty);

    // Add Game page fields
    private readonly State<string> _addGameName = new(string.Empty);
    private readonly State<string> _addGameChineseName = new(string.Empty);
    private readonly State<string> _addGameNote = new(string.Empty);
    private readonly State<string> _addGamePath = new(string.Empty);
    private readonly State<List<AddUnitDraft>> _addUnits = new([new AddUnitDraft { SaveUnitId = 0, UnitType = SaveUnitType.Folder }]);

    // Settings page fields
    private readonly State<string> _s3Endpoint = new(string.Empty);
    private readonly State<string> _s3Bucket = new(string.Empty);
    private readonly State<string> _s3Region = new(string.Empty);
    private readonly State<string> _s3RootPath = new(string.Empty);
    private readonly State<string> _s3AccessKey = new(string.Empty);
    private readonly State<string> _s3SecretKey = new(string.Empty);
    private readonly State<string> _s3MaxConcurrency = new("1");
    private readonly State<string> _s3AutoSyncInterval = new("0");
    private readonly State<bool> _s3AlwaysSync = new(false);

    protected override void OnMount()
    {
        base.OnMount();
        _ = ReloadAsync();
    }

    protected override Node Build()
    {
        var s = new UiStrings(_language.Value);
        var config = _config.Value;
        var snapshot = _snapshot.Value;
        var page = _navPage.Value;
        var selectedGame = GetSelectedGame(snapshot, _selectedGameName.Value);
        var busy = _isBusy.Value;

        return new Div
        {
            Class = "app-shell",
            Children =
            {
                BuildHeaderCard(s, config, snapshot, busy),
                new Div
                {
                    Class = "main-columns",
                    Children =
                    {
                        BuildLeftPanel(s, config, snapshot, page, selectedGame, busy),
                        BuildRightPanel(s, config, snapshot, page, selectedGame, busy)
                    }
                }
            }
        };
    }

    private Node BuildHeaderCard(UiStrings s, ManagerConfig? config, AppSnapshot? snapshot, bool busy)
    {
        var card = new Div
        {
            Class = "panel-card",
            Children =
            {
                new Div
                {
                    Class = "header-row",
                    Children =
                    {
                        new Div
                        {
                            Class = "header-title-block",
                            Children =
                            {
                                new TextBlock { Class = "app-title", Text = "Eflay Game Save Manager" },
                                new TextBlock
                                {
                                    Class = _statusIsError.Value ? "status-text error" : "status-text",
                                    Text = _statusMessage.Value
                                }
                            }
                        },
                        new Div
                        {
                            Class = "header-actions",
                            Children =
                            {
                                MakeButton(
                                    _isHeaderExpanded.Value ? s.T("收起信息", "Hide Info") : s.T("信息", "Info"),
                                    () => _isHeaderExpanded.Value = !_isHeaderExpanded.Value),
                                MakeButton(s.T("刷新云状态", "Refresh Cloud"), () => _ = RefreshCloudAsync(), !busy),
                                MakeButton(s.T("全部备份到云端", "Upload All Cloud"), () => _ = UploadAllToCloudAsync(), !busy),
                                MakeButton(s.T("全量备份", "Export All Saves"), () => _ = ExportAllSavesAsync(), !busy),
                                MakeButton(s.T("全量恢复", "Restore All Saves"), () => _ = RestoreAllSavesAsync(), !busy),
                                MakeButton(s.T("重新加载", "Reload"), () => _ = ReloadAsync(), !busy)
                            }
                        }
                    }
                }
            }
        };

        if (_isHeaderExpanded.Value)
        {
            var cloud = config?.Settings.CloudSettings;
            var cloudSummary = cloud is null || string.IsNullOrWhiteSpace(cloud.Backend.Endpoint)
                ? s.T("云存储: 未配置", "Cloud: not configured")
                : $"S3: {cloud.Backend.Endpoint} / {cloud.Backend.Bucket} ({cloud.RootPath})";

            card.Children.Add(new Div
            {
                Class = "info-box",
                Children =
                {
                    new TextBlock { Text = $"{s.T("配置版本", "Config version")}: {config?.Version ?? "-"}" },
                    new TextBlock { Text = $"{s.T("当前设备", "Current device")}: {(snapshot is null ? "-" : $"{snapshot.CurrentDevice.DeviceName} [{snapshot.CurrentDevice.DeviceId}]")}" },
                    new TextBlock { Text = $"{s.T("配置文件", "Config")}: {snapshot?.ConfigPath ?? "-"}" },
                    new TextBlock { Text = $"{s.T("本地备份目录", "Backup root")}: {snapshot?.BackupRoot ?? "-"}" },
                    new TextBlock { Text = $"{s.T("日志文件", "Log")}: {AppLogger.LogFilePath}" },
                    new TextBlock { Text = cloudSummary }
                }
            });
        }

        return card;
    }

    private Node BuildLeftPanel(UiStrings s, ManagerConfig? config, AppSnapshot? snapshot, NavPage page, GameSnapshot? selectedGame, bool busy)
    {
        var panel = new Div
        {
            Class = "left-panel",
            Children =
            {
                new Div
                {
                    Class = "nav-grid",
                    Children =
                    {
                        MakeNavButton(s.T("游戏", "Games"), "games", page == NavPage.Games, () => _navPage.Value = NavPage.Games),
                        MakeNavButton(s.T("收藏", "Fav"), "favorites", page == NavPage.Favorites, () => _navPage.Value = NavPage.Favorites),
                        MakeNavButton(s.T("添加", "Add"), "add", page == NavPage.AddGame, () => _navPage.Value = NavPage.AddGame),
                        MakeNavButton(s.T("设置", "Set"), "settings", page == NavPage.Settings, () => _navPage.Value = NavPage.Settings)
                    }
                }
            }
        };

        if (page is NavPage.Games or NavPage.Favorites)
        {
            var favorites = config?.Favorites ?? [];
            var games = snapshot?.Games ?? Array.Empty<GameSnapshot>();
            var query = _searchText.Value.Trim();

            var displayed = games
                .Where(g => page != NavPage.Favorites || FavoriteService.Contains(favorites, g.Name))
                .Where(g => string.IsNullOrEmpty(query) ||
                            g.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            GameDisplayNames.Resolve(g, _language.Value).Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var headerTitle = page == NavPage.Favorites
                ? $"{s.T("收藏", "Favorites")} ({displayed.Count})"
                : $"{s.T("游戏", "Games")} ({displayed.Count})";

            panel.Children.Add(new TextBlock { Class = "section-title", Text = headerTitle });
            panel.Children.Add(new TextBox
            {
                Text = _searchText.Value,
                Watermark = s.T("搜索游戏...", "Search games..."),
                TextChanged = v => _searchText.Value = v ?? string.Empty
            });

            var list = new Div { Class = "game-list" };
            if (displayed.Count == 0)
            {
                list.Children.Add(new TextBlock
                {
                    Class = "muted",
                    Text = page == NavPage.Favorites
                        ? s.T("暂无收藏游戏。可在游戏详情右上角点击收藏。", "No favorite games yet.")
                        : s.T("暂无匹配游戏。", "No games found.")
                });
            }
            else
            {
                foreach (var game in displayed)
                {
                    var gameName = game.Name;
                    var isSelected = selectedGame is not null && string.Equals(selectedGame.Name, gameName, StringComparison.Ordinal);
                    var isFav = FavoriteService.Contains(favorites, gameName);

                    var topRow = new Div
                    {
                        Class = "game-card-top",
                        Children =
                        {
                            new TextBlock
                            {
                                Class = "game-card-name",
                                Text = GameDisplayNames.Resolve(game, _language.Value)
                            }
                        }
                    };
                    if (isFav)
                    {
                        topRow.Children.Add(new TextBlock { Class = "star-text", Text = "★" });
                    }

                    var itemCard = new Div
                    {
                        Key = gameName,
                        Class = isSelected ? "game-card selected" : "game-card",
                        OnClick = e => SafeUiAction(() => SelectGame(gameName)),
                        Children = { topRow }
                    };

                    if (GameDisplayNames.HasNote(game.Note))
                    {
                        itemCard.Children.Add(new TextBlock { Class = "muted", Text = game.Note });
                    }

                    itemCard.Children.Add(new TextBlock
                    {
                        Class = "muted",
                        Text = s.T($"{game.CurrentDevicePaths.Count} 个存档单元 · {(game.CloudSyncEnabled ? "云同步开" : "云同步关")}",
                                   $"{game.CurrentDevicePaths.Count} save unit(s) · {(game.CloudSyncEnabled ? "Cloud ON" : "Cloud OFF")}")
                    });

                    list.Children.Add(itemCard);
                }
            }

            panel.Children.Add(new Div { Class = "left-scroll", Children = { list } });
        }
        else if (page == NavPage.AddGame)
        {
            panel.Children.Add(new TextBlock { Class = "section-title", Text = s.T("添加游戏", "Add Game") });
            panel.Children.Add(new TextBlock
            {
                Class = "muted",
                Text = s.T("在右侧填写游戏名称和存档路径，也可以从这里快速增加存档单元。", "Fill in the game details on the right or quickly append save units here.")
            });
            panel.Children.Add(MakeButton(s.T("+ 文件夹存档", "+ Folder Save"), () => AppendAddUnit(SaveUnitType.Folder), !busy));
            panel.Children.Add(MakeButton(s.T("+ 文件存档", "+ File Save"), () => AppendAddUnit(SaveUnitType.File), !busy));
            panel.Children.Add(MakeButton(s.T("+ 注册表存档", "+ Registry Save"), () => AppendAddUnit(SaveUnitType.WinRegistry), !busy));
            panel.Children.Add(MakeButton(s.T("+ Zip 存档", "+ Zip Save"), () => AppendAddUnit(SaveUnitType.Zip), !busy));
            panel.Children.Add(MakeButton(s.T("重置表单", "Reset Form"), ResetAddGameForm, !busy));
        }
        else
        {
            panel.Children.Add(new TextBlock { Class = "section-title", Text = s.T("设置", "Settings") });
            panel.Children.Add(new TextBlock
            {
                Class = "muted",
                Text = s.T("在右侧修改界面语言、S3 兼容云存储参数和同步选项。", "Configure interface language, S3-compatible cloud storage, and sync options on the right.")
            });
            panel.Children.Add(MakeButton(s.T("返回游戏列表", "Back to Games"), () => _navPage.Value = NavPage.Games));
        }

        return panel;
    }

    private Node BuildRightPanel(UiStrings s, ManagerConfig? config, AppSnapshot? snapshot, NavPage page, GameSnapshot? selectedGame, bool busy)
    {
        Node content = page switch
        {
            NavPage.AddGame => BuildAddGamePage(s, busy),
            NavPage.Settings => BuildSettingsPage(s, busy),
            _ => BuildGameDetailPage(s, config, snapshot, selectedGame, busy)
        };

        return new Div
        {
            Class = "right-panel",
            Children =
            {
                new Div
                {
                    Class = "right-scroll",
                    Children = { content }
                }
            }
        };
    }

    private Node BuildGameDetailPage(UiStrings s, ManagerConfig? config, AppSnapshot? snapshot, GameSnapshot? game, bool busy)
    {
        var stack = new Div { Class = "detail-stack" };
        if (game is null)
        {
            stack.Children.Add(new TextBlock
            {
                Class = "muted",
                Text = s.T("请从左侧列表选择一个游戏。", "Select a game from the left list.")
            });
            return stack;
        }

        var isFav = config is not null && FavoriteService.Contains(config.Favorites, game.Name);
        var cloudStatus = _cloudStatus.Value;
        var cloudStateText = cloudStatus is null
            ? s.T("云状态: 未加载（可点击顶部“刷新云状态”）", "Cloud: not loaded (click Refresh Cloud)")
            : s.T($"云状态: {(cloudStatus.IsAvailable ? "有云端数据" : "暂无云端数据")} · 当前头 {DisplayValue(cloudStatus.CurrentHead)} · 共 {cloudStatus.BackupCount} 条备份",
                  $"Cloud: {(cloudStatus.IsAvailable ? "Available" : "None")} · Head {DisplayValue(cloudStatus.CurrentHead)} · {cloudStatus.BackupCount} backup(s)");

        // 1. Game Title + Favorite + Stats
        var headerBlock = new Div
        {
            Class = "detail-stack",
            Children =
            {
                new Div
                {
                    Class = "row-between",
                    Children =
                    {
                        new TextBlock { Class = "page-title", Text = GameDisplayNames.Resolve(game, _language.Value) },
                        MakeButton(
                            isFav ? s.T("★ 已收藏", "★ Favorited") : s.T("☆ 收藏", "☆ Favorite"),
                            () => _ = ToggleFavoriteAsync(),
                            !busy)
                    }
                }
            }
        };
        if (GameDisplayNames.HasNote(game.Note))
        {
            headerBlock.Children.Add(new TextBlock { Class = "muted", Text = game.Note });
        }
        headerBlock.Children.Add(new TextBlock
        {
            Class = "muted",
            Text = s.T($"标识: {game.Name} · 存档单元: {game.SaveUnits.Count} · 当前设备路径: {game.CurrentDevicePaths.Count}",
                       $"Key: {game.Name} · Save units: {game.SaveUnits.Count} · Current device paths: {game.CurrentDevicePaths.Count}")
        });
        headerBlock.Children.Add(new TextBlock { Class = "muted", Text = cloudStateText });
        stack.Children.Add(headerBlock);

        // 2. Game Chinese Name & Note Card
        stack.Children.Add(new Div
        {
            Class = "sub-card",
            Children =
            {
                new TextBlock { Class = "muted", Text = s.T("中文名仅用于界面显示，不影响配置主键与云端目录；修改后点击下方“保存当前设备设置”。", "Chinese name is display-only; click Save Device Settings below to persist.") },
                new Div
                {
                    Class = "row-line",
                    Children =
                    {
                        new TextBlock { Class = "label-short", Text = s.T("中文名", "Chinese Name") },
                        new TextBox
                        {
                            Class = "flex-1",
                            Text = _editChineseName.Value,
                            Watermark = s.T("可选中文显示名称", "Optional Chinese display name"),
                            TextChanged = v => _editChineseName.Value = v ?? string.Empty
                        }
                    }
                },
                new Div
                {
                    Class = "row-line",
                    Children =
                    {
                        new TextBlock { Class = "label-short", Text = s.T("游戏备注", "Note") },
                        new TextBox
                        {
                            Class = "flex-1",
                            Text = _editNote.Value,
                            Watermark = s.T("可选备注信息", "Optional note"),
                            TextChanged = v => _editNote.Value = v ?? string.Empty
                        }
                    }
                }
            }
        });

        // 3. Action Wrap Bar (matching Avalonia)
        stack.Children.Add(new Div
        {
            Class = "row-wrap",
            Children =
            {
                MakeButton(s.T("上传当前存档", "Sync Current Save"), () => _ = UploadCurrentSaveAsync(), !busy, isAccent: true),
                MakeButton(s.T("从云端恢复", "Restore From Cloud"), () => _ = RestoreLatestCloudSaveAsync(), !busy),
                MakeButton(s.T("启动游戏", "Run Game"), () => SafeUiAction(RunSelectedGame)),
                MakeButton(s.T("打开游戏目录", "Open Game Folder"), () => SafeUiAction(OpenSelectedGameFolder)),
                MakeButton(s.T("保存当前设备设置", "Save Device Settings"), () => _ = SaveCurrentDeviceSettingsAsync(), !busy, isAccent: true)
            }
        });

        // 4. Two-Column Summary Cards (Save Paths | Executables)
        var saveSummary = game.CurrentDevicePaths.Count == 0
            ? s.T("当前设备未配置存档路径", "No save paths on current device")
            : string.Join("\n", game.CurrentDevicePaths.Select(p => $"#{p.SaveUnitId} [{p.UnitType}] {DisplayValue(p.Path)}"));
        var exeSummary = DisplayValue(game.CurrentDeviceGamePath.Path);

        stack.Children.Add(new Div
        {
            Class = "two-col",
            Children =
            {
                new Div
                {
                    Class = "sub-card col-half",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T("存档路径", "Save Paths") },
                        new TextBlock { Class = "muted", Text = saveSummary }
                    }
                },
                new Div
                {
                    Class = "sub-card col-half",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T("可执行程序", "Executables") },
                        new TextBlock { Class = "muted", Text = exeSummary }
                    }
                }
            }
        });

        // 5. Current Game Executable Editor Card
        stack.Children.Add(new Div
        {
            Class = "sub-card",
            Children =
            {
                new TextBlock { Class = "section-title", Text = s.T("当前设备游戏程序", "Current Game Executable") },
                new Div
                {
                    Class = "row-line",
                    Children =
                    {
                        new TextBox
                        {
                            Class = "flex-1",
                            Text = _editGamePath.Value,
                            Watermark = s.T("输入或选择当前设备的游戏可执行文件路径", "Enter or select game executable path"),
                            TextChanged = v => _editGamePath.Value = v ?? string.Empty
                        },
                        MakeButton(s.T("打开目录", "Open Folder"), () => SafeUiAction(OpenSelectedGameFolder)),
                        MakeButton(s.T("选择路径", "Select Path"), () => _ = BrowseFileIntoAsync(p => _editGamePath.Value = p), !busy)
                    }
                }
            }
        });

        // 6. External Launchers Card (Indigo)
        stack.Children.Add(BuildExternalLaunchersCard(s, busy));

        // 7. Cloud Backups Card (Sky)
        stack.Children.Add(BuildCloudBackupsCard(s, busy));

        // 8. Current Device Save Paths Editor Card (Amber)
        stack.Children.Add(BuildCurrentDeviceSavePathsCard(s, busy));

        // 9. Local Backups Card (Mint)
        stack.Children.Add(BuildLocalBackupsCard(s, busy));

        return stack;
    }

    private Node BuildExternalLaunchersCard(UiStrings s, bool busy)
    {
        var launchers = _editLaunchers.Value;
        var card = new Div
        {
            Class = "sub-card indigo",
            Children =
            {
                new Div
                {
                    Class = "row-between",
                    Children =
                    {
                        new Div
                        {
                            Children =
                            {
                                new TextBlock { Class = "section-title", Text = s.T("外部启动程序", "External Launchers") },
                                new TextBlock { Class = "muted", Text = s.T("可配置修改器、模组管理器等外部工具，保存当前设备设置后生效。", "Configure trainers or helper tools per device; click Save Device Settings to persist.") }
                            }
                        },
                        MakeButton(s.T("添加外部程序", "Add External Program"), () =>
                        {
                            var updated = new List<EditableExternalLauncher>(_editLaunchers.Value)
                            {
                                new EditableExternalLauncher { Category = "Modifier", Path = string.Empty }
                            };
                            _editLaunchers.Value = updated;
                        }, !busy)
                    }
                }
            }
        };

        foreach (var launcher in launchers)
        {
            var item = launcher;
            card.Children.Add(new Div
            {
                Key = item.Id,
                Class = "row-line",
                Children =
                {
                    new TextBox
                    {
                        Class = "category-input",
                        Text = item.Category,
                        Watermark = s.T("分类 (如 Modifier)", "Category"),
                        TextChanged = v => item.Category = v ?? string.Empty
                    },
                    new TextBox
                    {
                        Class = "flex-1",
                        Text = item.Path,
                        Watermark = s.T("外部程序完整路径", "Full path to external program"),
                        TextChanged = v => item.Path = v ?? string.Empty
                    },
                    MakeButton(s.T("运行", "Run"), () => SafeUiAction(() => RunExecutable(item.Path))),
                    MakeButton(s.T("选择路径", "Select"), () => _ = BrowseFileIntoAsync(p =>
                    {
                        item.Path = p;
                        Invalidate();
                    }), !busy),
                    MakeButton(s.T("移除", "Remove"), () =>
                    {
                        _editLaunchers.Value = _editLaunchers.Value.Where(x => x.Id != item.Id).ToList();
                    })
                }
            });
        }

        return card;
    }

    private Node BuildCloudBackupsCard(UiStrings s, bool busy)
    {
        var backups = _cloudBackups.Value;
        var selectedKey = _selectedCloudBackupKey.Value;
        var selected = backups.FirstOrDefault(b => MakeBackupKey(b.Date, b.DeviceId) == selectedKey);

        var card = new Div
        {
            Class = "sub-card sky",
            Children =
            {
                new Div
                {
                    Class = "row-between",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T($"云端备份: {backups.Count}", $"Cloud Backups: {backups.Count}") },
                        new Div
                        {
                            Class = "row-wrap",
                            Children =
                            {
                                MakeButton(s.T("重建索引", "Rebuild Index"), () => _ = RebuildCloudManifestAsync(), !busy),
                                MakeButton(s.T("下载 ZIP", "Download ZIP"), () => { if (selected is not null) _ = DownloadCloudBackupZipAsync(selected); }, !busy && selected is not null),
                                MakeButton(s.T("恢复选中", "Restore Selected"), () => { if (selected is not null) _ = RestoreCloudBackupAsync(selected); }, !busy && selected is not null),
                                MakeButton(s.T("删除选中", "Delete Selected"), () => { if (selected is not null) _ = DeleteCloudBackupAsync(selected); }, !busy && selected is not null)
                            }
                        }
                    }
                }
            }
        };

        var listBox = new Div { Class = "backup-list-box" };
        if (backups.Count == 0)
        {
            listBox.Children.Add(new TextBlock { Class = "muted", Text = s.T("暂无云端备份（可点击顶部“刷新云状态”拉取）。", "No cloud backups loaded. Click Refresh Cloud above.") });
        }
        else
        {
            foreach (var b in backups)
            {
                var key = MakeBackupKey(b.Date, b.DeviceId);
                var isSelected = key == selectedKey;
                var headBadge = b.IsCurrentDeviceHead
                    ? s.T("当前设备头", "Current Head")
                    : b.IsDeviceHead ? s.T("设备头", "Device Head") : string.Empty;

                var item = new Div
                {
                    Key = key,
                    Class = isSelected ? "backup-item selected" : "backup-item",
                    OnClick = e => SafeUiAction(() =>
                    {
                        _selectedCloudBackupKey.Value = key;
                        _cloudDescriptionDraft.Value = b.Describe ?? string.Empty;
                    }),
                    Children =
                    {
                        new Div
                        {
                            Class = "row-between",
                            Children =
                            {
                                new TextBlock { Text = $"{b.Date} · {FormatSize(b.Size)} · {b.DeviceId}" },
                                new TextBlock { Class = "head-badge", Text = headBadge }
                            }
                        },
                        new TextBlock { Class = "muted", Text = $"{s.T("备注", "Describe")}: {DisplayValue(b.Describe)}" }
                    }
                };
                listBox.Children.Add(item);
            }
        }
        card.Children.Add(listBox);

        if (selected is not null)
        {
            card.Children.Add(new Div
            {
                Class = "detail-stack",
                Children =
                {
                    new TextBlock { Class = "muted", Text = s.T("备份备注", "Backup Description") },
                    new TextBox
                    {
                        Text = _cloudDescriptionDraft.Value,
                        AcceptsReturn = true,
                        Watermark = s.T("输入云端备份备注...", "Enter cloud backup description..."),
                        TextChanged = v => _cloudDescriptionDraft.Value = v ?? string.Empty
                    },
                    MakeButton(s.T("保存备注", "Save Description"), () => _ = SaveCloudBackupDescriptionAsync(selected), !busy)
                }
            });
        }

        return card;
    }

    private Node BuildCurrentDeviceSavePathsCard(UiStrings s, bool busy)
    {
        var units = _editSaveUnits.Value;
        var card = new Div
        {
            Class = "sub-card amber",
            Children =
            {
                new TextBlock { Class = "section-title", Text = s.T("当前设备存档路径", "Current Device Save Paths") }
            }
        };

        if (units.Count == 0)
        {
            card.Children.Add(new TextBlock { Class = "muted", Text = s.T("该游戏暂无存档单元。", "No save units configured.") });
            return card;
        }

        foreach (var unit in units)
        {
            var u = unit;
            var box = new Div
            {
                Key = $"unit-{u.SaveUnitId}",
                Class = "unit-box",
                Children =
                {
                    new TextBlock { Class = "section-title", Text = $"Save unit {u.SaveUnitId} · {u.UnitType}" },
                    new Div
                    {
                        Class = "row-line",
                        Children =
                        {
                            new TextBox
                            {
                                Class = "flex-1",
                                Text = u.Path,
                                Watermark = s.T("输入当前设备存档路径", "Enter current device save path"),
                                TextChanged = v => u.Path = v ?? string.Empty
                            },
                            MakeButton(s.T("打开目录", "Open Folder"), () => SafeUiAction(() => OpenSaveUnitPath(u.Path))),
                            MakeButton(s.T("选择路径", "Select Path"), () => _ = BrowseSaveUnitPathAsync(u.UnitType, p =>
                            {
                                u.Path = p;
                                Invalidate();
                            }), !busy && u.UnitType != SaveUnitType.WinRegistry)
                        }
                    },
                    new Div
                    {
                        Class = "row-line",
                        Children =
                        {
                            new TextBlock { Class = "label-short", Text = s.T("排除规则", "Exclude") },
                            new TextBox
                            {
                                Class = "flex-1",
                                Text = u.ExcludePatterns,
                                Watermark = s.T("逗号分隔通配符，如 settings*, *.log", "Comma-separated wildcards, e.g. settings*"),
                                TextChanged = v => u.ExcludePatterns = v ?? string.Empty
                            }
                        }
                    }
                }
            };

            if (u.UnitType == SaveUnitType.Folder)
            {
                box.Children.Add(new CheckBox
                {
                    IsChecked = u.DeleteBeforeApply,
                    IsCheckedChanged = v => { u.DeleteBeforeApply = v == true; Invalidate(); },
                    Children = new NodeList { s.T("恢复前清空目标目录 (delete_before_apply)", "Delete target folder before apply") }
                });
            }

            box.Children.Add(new CheckBox
            {
                IsChecked = u.ContentsOnly,
                IsCheckedChanged = v => { u.ContentsOnly = v == true; Invalidate(); },
                Children = new NodeList { s.T("仅同步目录内容 (contents_only)", "Sync contents only (contents_only)") }
            });

            card.Children.Add(box);
        }

        return card;
    }

    private Node BuildLocalBackupsCard(UiStrings s, bool busy)
    {
        var backups = _localBackups.Value;
        var selectedKey = _selectedLocalBackupKey.Value;
        var selected = backups.FirstOrDefault(b => MakeBackupKey(b.Date, b.DeviceId) == selectedKey);

        var card = new Div
        {
            Class = "sub-card mint",
            Children =
            {
                new Div
                {
                    Class = "row-between",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T($"本地备份: {backups.Count}", $"Local Backups: {backups.Count}") },
                        new Div
                        {
                            Class = "row-wrap",
                            Children =
                            {
                                MakeButton(s.T("本地备份", "Backup Local"), () => _ = CreateLocalBackupAsync(), !busy, isAccent: true),
                                MakeButton(s.T("恢复选中", "Restore Selected"), () => { if (selected is not null) _ = RestoreLocalBackupAsync(selected); }, !busy && selected is not null),
                                MakeButton(s.T("删除选中", "Delete Selected"), () => { if (selected is not null) _ = DeleteLocalBackupAsync(selected); }, !busy && selected is not null)
                            }
                        }
                    }
                }
            }
        };

        var listBox = new Div { Class = "backup-list-box" };
        if (backups.Count == 0)
        {
            listBox.Children.Add(new TextBlock { Class = "muted", Text = s.T("暂无本地备份。", "No local backups yet.") });
        }
        else
        {
            foreach (var b in backups)
            {
                var key = MakeBackupKey(b.Date, b.DeviceId);
                var isSelected = key == selectedKey;
                var headBadge = b.IsCurrentDeviceHead ? s.T("当前头", "Current") : string.Empty;

                listBox.Children.Add(new Div
                {
                    Key = key,
                    Class = isSelected ? "backup-item selected" : "backup-item",
                    OnClick = e => SafeUiAction(() =>
                    {
                        _selectedLocalBackupKey.Value = key;
                        _localDescriptionDraft.Value = b.Describe ?? string.Empty;
                    }),
                    Children =
                    {
                        new Div
                        {
                            Class = "row-between",
                            Children =
                            {
                                new TextBlock { Text = $"{b.Date} · {FormatSize(b.Size)} · {b.DeviceId}" },
                                new TextBlock { Class = "head-badge", Text = headBadge }
                            }
                        },
                        new TextBlock { Class = "muted", Text = b.Path },
                        new TextBlock { Class = "muted", Text = $"{s.T("备注", "Describe")}: {DisplayValue(b.Describe)}" }
                    }
                });
            }
        }
        card.Children.Add(listBox);

        if (selected is not null)
        {
            card.Children.Add(new Div
            {
                Class = "detail-stack",
                Children =
                {
                    new TextBlock { Class = "muted", Text = s.T("备份备注", "Backup Description") },
                    new TextBox
                    {
                        Text = _localDescriptionDraft.Value,
                        AcceptsReturn = true,
                        Watermark = s.T("输入本地备份备注...", "Enter local backup description..."),
                        TextChanged = v => _localDescriptionDraft.Value = v ?? string.Empty
                    },
                    MakeButton(s.T("保存备注", "Save Description"), () => _ = SaveLocalBackupDescriptionAsync(selected), !busy)
                }
            });
        }

        return card;
    }

    private Node BuildAddGamePage(UiStrings s, bool busy)
    {
        var units = _addUnits.Value;
        var unitsCard = new Div
        {
            Class = "sub-card amber",
            Children =
            {
                new Div
                {
                    Class = "row-between",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T($"存档单元: {units.Count}", $"Save Units: {units.Count}") },
                        new Div
                        {
                            Class = "row-wrap",
                            Children =
                            {
                                MakeButton(s.T("文件夹", "Folder"), () => AppendAddUnit(SaveUnitType.Folder), !busy),
                                MakeButton(s.T("文件", "File"), () => AppendAddUnit(SaveUnitType.File), !busy),
                                MakeButton(s.T("注册表", "Registry"), () => AppendAddUnit(SaveUnitType.WinRegistry), !busy),
                                MakeButton("Zip", () => AppendAddUnit(SaveUnitType.Zip), !busy)
                            }
                        }
                    }
                }
            }
        };

        foreach (var unit in units)
        {
            var u = unit;
            var box = new Div
            {
                Key = $"add-unit-{u.SaveUnitId}",
                Class = "unit-box",
                Children =
                {
                    new Div
                    {
                        Class = "row-between",
                        Children =
                        {
                            new TextBlock { Class = "section-title", Text = $"Unit {u.SaveUnitId} · {u.UnitType}" },
                            MakeButton(s.T("移除", "Remove"), () =>
                            {
                                _addUnits.Value = _addUnits.Value.Where(x => x.SaveUnitId != u.SaveUnitId).ToList();
                            }, units.Count > 1)
                        }
                    },
                    new Div
                    {
                        Class = "row-line",
                        Children =
                        {
                            new TextBox
                            {
                                Class = "flex-1",
                                Text = u.Path,
                                Watermark = u.UnitType == SaveUnitType.WinRegistry
                                    ? @"HKEY_CURRENT_USER\Software\..."
                                    : s.T("输入或选择存档路径", "Enter or select save path"),
                                TextChanged = v => u.Path = v ?? string.Empty
                            },
                            MakeButton(s.T("选择路径", "Select Path"), () => _ = BrowseSaveUnitPathAsync(u.UnitType, p =>
                            {
                                u.Path = p;
                                Invalidate();
                            }), !busy && u.UnitType != SaveUnitType.WinRegistry)
                        }
                    },
                    new Div
                    {
                        Class = "row-line",
                        Children =
                        {
                            new TextBlock { Class = "label-short", Text = s.T("排除规则", "Exclude") },
                            new TextBox
                            {
                                Class = "flex-1",
                                Text = u.ExcludePatterns,
                                Watermark = "settings*, *.log",
                                TextChanged = v => u.ExcludePatterns = v ?? string.Empty
                            }
                        }
                    }
                }
            };

            if (u.UnitType == SaveUnitType.Folder)
            {
                box.Children.Add(new CheckBox
                {
                    IsChecked = u.DeleteBeforeApply,
                    IsCheckedChanged = v => { u.DeleteBeforeApply = v == true; Invalidate(); },
                    Children = new NodeList { s.T("恢复前清空目标目录 (delete_before_apply)", "Delete target folder before apply") }
                });
            }

            box.Children.Add(new CheckBox
            {
                IsChecked = u.ContentsOnly,
                IsCheckedChanged = v => { u.ContentsOnly = v == true; Invalidate(); },
                Children = new NodeList { s.T("仅同步目录内容 (contents_only)", "Sync contents only (contents_only)") }
            });

            unitsCard.Children.Add(box);
        }

        return new Div
        {
            Class = "detail-stack",
            Children =
            {
                new TextBlock { Class = "page-title", Text = s.T("添加游戏", "Add Game") },
                new TextBlock { Class = "muted", Text = s.T("配置新游戏的名称、可执行程序路径以及一个或多个存档单元。", "Configure a new game with one or more save units.") },
                new Div
                {
                    Class = "sub-card",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T("游戏信息", "Game") },
                        new TextBox { Text = _addGameName.Value, Watermark = s.T("游戏名称（唯一标识）", "Game name (unique key)"), TextChanged = v => _addGameName.Value = v ?? string.Empty },
                        new TextBox { Text = _addGameChineseName.Value, Watermark = s.T("中文名（可选）", "Chinese name (optional)"), TextChanged = v => _addGameChineseName.Value = v ?? string.Empty },
                        new TextBox { Text = _addGameNote.Value, Watermark = s.T("备注（可选）", "Note (optional)"), TextChanged = v => _addGameNote.Value = v ?? string.Empty },
                        new Div
                        {
                            Class = "row-line",
                            Children =
                            {
                                new TextBox { Class = "flex-1", Text = _addGamePath.Value, Watermark = s.T("游戏可执行路径（可选）", "Game executable path (optional)"), TextChanged = v => _addGamePath.Value = v ?? string.Empty },
                                MakeButton(s.T("选择路径", "Select Path"), () => _ = BrowseFileIntoAsync(p => _addGamePath.Value = p), !busy)
                            }
                        }
                    }
                },
                unitsCard,
                new Div
                {
                    Class = "sub-card sky",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T("路径 Token 说明", "Path Tokens") },
                        new TextBlock { Class = "muted", Text = "<home>  <winDocuments>  <winLocalAppData>  <winRoamingAppData>  <winProgramData>  <winPublicDocuments>" }
                    }
                },
                new Div
                {
                    Class = "row-wrap",
                    Children =
                    {
                        MakeButton(s.T("创建游戏", "Create Game"), () => _ = CreateGameAsync(), !busy, isAccent: true),
                        MakeButton(s.T("重置", "Reset"), ResetAddGameForm, !busy),
                        MakeButton(s.T("返回游戏列表", "Back to Games"), () => _navPage.Value = NavPage.Games)
                    }
                }
            }
        };
    }

    private Node BuildSettingsPage(UiStrings s, bool busy)
    {
        var isZh = GameDisplayNames.IsChinese(_language.Value);

        return new Div
        {
            Class = "detail-stack",
            Children =
            {
                new TextBlock { Class = "page-title", Text = s.T("设置", "Settings") },
                new TextBlock { Class = "muted", Text = s.T("界面语言保存在 GameSaveManager.runtime.json；云端存储配置保存在 GameSaveManager.config.json。", "Language is stored in runtime.json; cloud settings are stored in config.json.") },
                new Div
                {
                    Class = "sub-card indigo",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T("界面语言", "Interface Language") },
                        new Div
                        {
                            Class = "row-wrap",
                            Children =
                            {
                                MakeButton("简体中文", () => _ = SetLanguageAsync(AppLanguage.Chinese), !busy, isAccent: isZh),
                                MakeButton("English", () => _ = SetLanguageAsync(AppLanguage.English), !busy, isAccent: !isZh)
                            }
                        }
                    }
                },
                new Div
                {
                    Class = "sub-card",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T("S3 兼容云存储", "S3 Storage") },
                        BuildLabeledInput("Endpoint", _s3Endpoint.Value, "https://s3.example.com", v => _s3Endpoint.Value = v),
                        BuildLabeledInput("Bucket", _s3Bucket.Value, "game-saves", v => _s3Bucket.Value = v),
                        BuildLabeledInput("Region", _s3Region.Value, "auto", v => _s3Region.Value = v),
                        BuildLabeledInput(s.T("云端根目录", "Root Path"), _s3RootPath.Value, "GameSaveManager", v => _s3RootPath.Value = v),
                        BuildLabeledInput("Access Key ID", _s3AccessKey.Value, string.Empty, v => _s3AccessKey.Value = v),
                        BuildLabeledInput("Secret Access Key", _s3SecretKey.Value, string.Empty, v => _s3SecretKey.Value = v, isPassword: true)
                    }
                },
                new Div
                {
                    Class = "sub-card",
                    Children =
                    {
                        new TextBlock { Class = "section-title", Text = s.T("同步选项", "Sync Options") },
                        BuildLabeledInput(s.T("最大并发数", "Max Concurrency"), _s3MaxConcurrency.Value, "1", v => _s3MaxConcurrency.Value = v),
                        BuildLabeledInput(s.T("自动同步间隔", "Auto Sync Interval"), _s3AutoSyncInterval.Value, "0", v => _s3AutoSyncInterval.Value = v),
                        new CheckBox
                        {
                            IsChecked = _s3AlwaysSync.Value,
                            IsCheckedChanged = v => _s3AlwaysSync.Value = v == true,
                            Children = new NodeList { s.T("始终同步 (always_sync)", "Always Sync") }
                        }
                    }
                },
                new Div
                {
                    Class = "row-wrap",
                    Children =
                    {
                        MakeButton(s.T("保存云端设置", "Save Cloud Settings"), () => _ = SaveCloudSettingsAsync(), !busy, isAccent: true),
                        MakeButton(s.T("返回游戏列表", "Back to Games"), () => _navPage.Value = NavPage.Games)
                    }
                }
            }
        };
    }

    private Node MakeNavButton(string label, string variant, bool active, Action onClick)
    {
        return new Div
        {
            Class = active ? $"nav-btn {variant} active" : $"nav-btn {variant}",
            OnClick = e => SafeUiAction(onClick),
            Children = { label }
        };
    }

    private Button MakeButton(string label, Action onClick, bool isEnabled = true, bool isAccent = false)
    {
        return new Button
        {
            IsEnabled = isEnabled,
            IsAccent = isAccent,
            OnClick = e => SafeUiAction(onClick),
            Children = new NodeList { label }
        };
    }

    private static Node BuildLabeledInput(string label, string value, string watermark, Action<string> onChanged, bool isPassword = false)
    {
        return new Div
        {
            Class = "row-line",
            Children =
            {
                new TextBlock { Class = "label-fixed", Text = label },
                new TextBox
                {
                    Class = "flex-1",
                    Text = value,
                    Watermark = watermark,
                    IsPassword = isPassword,
                    TextChanged = v => onChanged(v ?? string.Empty)
                }
            }
        };
    }

    private void SelectGame(string gameName)
    {
        _selectedGameName.Value = gameName;
        LoadSelectedGameEditors(_config.Value, _snapshot.Value, gameName);
        _cloudStatus.Value = null;
        _cloudBackups.Value = Array.Empty<CloudGameBackup>();
        _selectedCloudBackupKey.Value = null;
        _cloudDescriptionDraft.Value = string.Empty;
        _selectedLocalBackupKey.Value = null;
        _localDescriptionDraft.Value = string.Empty;
        _ = RefreshLocalBackupsAsync();
    }

    private void LoadSelectedGameEditors(ManagerConfig? config, AppSnapshot? snapshot, string? gameName)
    {
        if (config is null || snapshot is null || string.IsNullOrWhiteSpace(gameName))
        {
            _editChineseName.Value = string.Empty;
            _editNote.Value = string.Empty;
            _editGamePath.Value = string.Empty;
            _editSaveUnits.Value = [];
            _editLaunchers.Value = [];
            return;
        }

        var def = config.Games.FirstOrDefault(g => string.Equals(g.Name, gameName, StringComparison.Ordinal));
        var snap = snapshot.Games.FirstOrDefault(g => string.Equals(g.Name, gameName, StringComparison.Ordinal));
        var deviceId = snapshot.CurrentDevice.DeviceId;
        if (def is null)
        {
            return;
        }

        _editChineseName.Value = def.ChineseName ?? string.Empty;
        _editNote.Value = def.Note ?? string.Empty;
        _editGamePath.Value = TryGetDevicePath(def.GamePaths, deviceId)
                              ?? snap?.CurrentDeviceGamePath.Path
                              ?? string.Empty;

        _editSaveUnits.Value = def.SavePaths.Select(u => new EditableSaveUnit
        {
            SaveUnitId = u.Id,
            UnitType = u.UnitType,
            Path = TryGetDevicePath(u.Paths, deviceId)
                   ?? snap?.CurrentDevicePaths.FirstOrDefault(sp => sp.SaveUnitId == u.Id)?.Path
                   ?? string.Empty,
            ExcludePatterns = string.Join(", ", u.Exclude ?? []),
            DeleteBeforeApply = u.DeleteBeforeApply,
            ContentsOnly = u.ContentsOnly
        }).ToList();

        _editLaunchers.Value = def.ExternalLaunchers.Select(l => new EditableExternalLauncher
        {
            Category = string.IsNullOrWhiteSpace(l.Category) ? "Modifier" : l.Category,
            Path = TryGetDevicePath(l.Paths, deviceId) ?? string.Empty
        }).ToList();
    }

    private async Task ReloadAsync(string? preferredGameName = null)
    {
        await RunBusyAsync(
            T("正在加载配置...", "Loading configuration..."),
            async () =>
            {
                var configPath = _configurationService.GetDefaultConfigPath();
                var configWasCreatedInMemory = false;
                ManagerConfig config;

                try
                {
                    configPath = _configurationService.FindConfigPath();
                    config = await _configurationService.LoadAsync(configPath);
                }
                catch (FileNotFoundException)
                {
                    config = _configurationService.CreateDefault();
                    configWasCreatedInMemory = true;
                }

                var runtimeSettings = _runtimeSettingsService.Load(configPath);
                var language = AppLanguage.Resolve(runtimeSettings.Language, Environment.MachineName);
                var snapshot = _gameLibraryService.CreateSnapshot(config, configPath);

                var targetName = string.IsNullOrWhiteSpace(preferredGameName)
                    ? _selectedGameName.Value
                    : preferredGameName;
                var resolvedGame = snapshot.Games.FirstOrDefault(g => string.Equals(g.Name, targetName, StringComparison.Ordinal))
                                   ?? snapshot.Games.FirstOrDefault();

                IReadOnlyList<LocalGameBackup> localBackups = Array.Empty<LocalGameBackup>();
                if (resolvedGame is not null)
                {
                    localBackups = await _localSaveService.ListBackupsAsync(resolvedGame.Name, snapshot.BackupRoot, snapshot.CurrentDevice);
                }

                var s3 = config.Settings.CloudSettings;
                PostToUi(() =>
                {
                    _language.Value = language;
                    _config.Value = config;
                    _snapshot.Value = snapshot;
                    _selectedGameName.Value = resolvedGame?.Name;
                    LoadSelectedGameEditors(config, snapshot, resolvedGame?.Name);
                    _localBackups.Value = localBackups;
                    _selectedLocalBackupKey.Value = null;
                    _localDescriptionDraft.Value = string.Empty;
                    _cloudStatus.Value = null;
                    _cloudBackups.Value = Array.Empty<CloudGameBackup>();
                    _selectedCloudBackupKey.Value = null;
                    _cloudDescriptionDraft.Value = string.Empty;

                    _s3Endpoint.Value = s3.Backend.Endpoint ?? string.Empty;
                    _s3Bucket.Value = s3.Backend.Bucket ?? string.Empty;
                    _s3Region.Value = s3.Backend.Region ?? string.Empty;
                    _s3RootPath.Value = s3.RootPath ?? string.Empty;
                    _s3AccessKey.Value = s3.Backend.AccessKeyId ?? string.Empty;
                    _s3SecretKey.Value = s3.Backend.SecretAccessKey ?? string.Empty;
                    _s3MaxConcurrency.Value = (s3.MaxConcurrency <= 0 ? 1 : s3.MaxConcurrency).ToString();
                    _s3AutoSyncInterval.Value = s3.AutoSyncInterval.ToString();
                    _s3AlwaysSync.Value = s3.AlwaysSync;

                    var ui = new UiStrings(language);
                    SetStatus(
                        configWasCreatedInMemory
                            ? ui.T($"未找到配置文件，添加游戏后将创建 {GameSaveManagerConfigurationService.ConfigFileName}。",
                                   $"No config found. Adding a game will create {GameSaveManagerConfigurationService.ConfigFileName}.")
                            : ui.T($"已加载 {snapshot.Games.Count} 个游戏（当前设备: {snapshot.CurrentDevice.DeviceName}）。",
                                   $"Loaded {snapshot.Games.Count} games for {snapshot.CurrentDevice.DeviceName}."));
                });
            });
    }

    private async Task SaveCurrentDeviceSettingsAsync()
    {
        var config = _config.Value;
        var snapshot = _snapshot.Value;
        var gameName = _selectedGameName.Value;
        if (config is null || snapshot is null || string.IsNullOrWhiteSpace(gameName))
        {
            return;
        }

        var def = config.Games.FirstOrDefault(g => string.Equals(g.Name, gameName, StringComparison.Ordinal));
        if (def is null)
        {
            return;
        }

        var deviceId = snapshot.CurrentDevice.DeviceId;
        var chineseName = _editChineseName.Value.Trim();
        var note = _editNote.Value.Trim();
        var gamePath = _editGamePath.Value.Trim();
        var units = _editSaveUnits.Value.ToList();
        var launchers = _editLaunchers.Value.ToList();

        await RunBusyAsync(
            T("正在保存当前设备设置...", "Saving current device settings..."),
            async () =>
            {
                def.ChineseName = chineseName;
                def.Note = note;

                if (string.IsNullOrWhiteSpace(gamePath))
                {
                    def.GamePaths.Remove(deviceId);
                }
                else
                {
                    def.GamePaths[deviceId] = gamePath;
                }

                foreach (var edited in units)
                {
                    var targetUnit = def.SavePaths.FirstOrDefault(u => u.Id == edited.SaveUnitId);
                    if (targetUnit is null) continue;

                    var trimmedPath = edited.Path.Trim();
                    if (string.IsNullOrWhiteSpace(trimmedPath))
                    {
                        targetUnit.Paths.Remove(deviceId);
                    }
                    else
                    {
                        targetUnit.Paths[deviceId] = trimmedPath;
                    }

                    targetUnit.DeleteBeforeApply = edited.DeleteBeforeApply;
                    targetUnit.ContentsOnly = edited.ContentsOnly;
                    targetUnit.Exclude = ParseExcludePatterns(edited.ExcludePatterns);
                }

                // Update current device paths for external launchers
                var updatedLaunchers = new List<ExternalLauncherDefinition>();
                for (var i = 0; i < launchers.Count; i++)
                {
                    var edited = launchers[i];
                    var existing = i < def.ExternalLaunchers.Count
                        ? new Dictionary<string, string>(def.ExternalLaunchers[i].Paths)
                        : new Dictionary<string, string>();
                    var lp = edited.Path.Trim();
                    if (string.IsNullOrWhiteSpace(lp))
                    {
                        existing.Remove(deviceId);
                    }
                    else
                    {
                        existing[deviceId] = lp;
                    }

                    if (existing.Count > 0)
                    {
                        updatedLaunchers.Add(new ExternalLauncherDefinition
                        {
                            Category = string.IsNullOrWhiteSpace(edited.Category) ? "Modifier" : edited.Category.Trim(),
                            Paths = existing
                        });
                    }
                }
                def.ExternalLaunchers = updatedLaunchers;

                await _configurationService.SaveAsync(snapshot.ConfigPath, config);
                var refreshed = _gameLibraryService.CreateSnapshot(config, snapshot.ConfigPath);
                PostToUi(() =>
                {
                    _config.Value = config;
                    _snapshot.Value = refreshed;
                    LoadSelectedGameEditors(config, refreshed, gameName);
                    SetStatus(T($"已保存 {gameName} 的当前设备设置。", $"Saved current device settings for {gameName}."));
                });
            });
    }

    private async Task SetLanguageAsync(string lang)
    {
        _language.Value = lang;
        var snapshot = _snapshot.Value;
        if (snapshot is not null)
        {
            try
            {
                var runtime = _runtimeSettingsService.Load(snapshot.ConfigPath);
                runtime.Language = lang;
                await _runtimeSettingsService.SaveAsync(snapshot.ConfigPath, runtime);
            }
            catch (Exception ex)
            {
                AppLogger.Error("Failed to save language setting.", ex);
            }
        }
    }

    private async Task ToggleFavoriteAsync()
    {
        var config = _config.Value;
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (config is null || snapshot is null || game is null) return;

        await RunBusyAsync(
            T("正在更新收藏...", "Updating favorites..."),
            async () =>
            {
                var isFav = FavoriteService.Contains(config.Favorites, game.Name);
                config.Favorites = FavoriteService.SetFavorite(config.Favorites, game.Name, !isFav);
                await _configurationService.SaveAsync(snapshot.ConfigPath, config);
                PostToUi(() =>
                {
                    _config.Value = config;
                    Invalidate();
                    SetStatus(isFav ? T($"已取消收藏: {game.Name}", $"Unfavorited: {game.Name}") : T($"已收藏: {game.Name}", $"Favorited: {game.Name}"));
                });
            });
    }

    private async Task RefreshLocalBackupsAsync()
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null)
        {
            PostToUi(() => _localBackups.Value = Array.Empty<LocalGameBackup>());
            return;
        }

        try
        {
            var backups = await _localSaveService.ListBackupsAsync(game.Name, snapshot.BackupRoot, snapshot.CurrentDevice);
            PostToUi(() => _localBackups.Value = backups);
        }
        catch (Exception ex)
        {
            AppLogger.Error("RefreshLocalBackupsAsync failed.", ex);
            PostToUi(() => SetStatus(ex.Message, isError: true));
        }
    }

    private async Task CreateLocalBackupAsync()
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null) return;

        await RunBusyAsync(
            T($"正在为 {game.Name} 创建本地备份...", $"Creating local backup for {game.Name}..."),
            async () =>
            {
                await _localSaveService.CreateBackupAsync(game, snapshot.BackupRoot, snapshot.CurrentDevice);
                var backups = await _localSaveService.ListBackupsAsync(game.Name, snapshot.BackupRoot, snapshot.CurrentDevice);
                PostToUi(() =>
                {
                    _localBackups.Value = backups;
                    SetStatus(T($"已创建 {game.Name} 的本地备份。", $"Created local backup for {game.Name}."));
                });
            });
    }

    private async Task RestoreLocalBackupAsync(LocalGameBackup backup)
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null) return;

        await RunBusyAsync(
            T($"正在恢复本地备份 {backup.Date}...", $"Restoring local backup {backup.Date}..."),
            async () =>
            {
                await _localSaveService.RestoreBackupAsync(game, snapshot.BackupRoot, snapshot.CurrentDevice, backup.Date, backup.DeviceId);
                PostToUi(() => SetStatus(T($"已恢复本地备份 {backup.Date}。", $"Restored local backup {backup.Date}.")));
            });
    }

    private async Task DeleteLocalBackupAsync(LocalGameBackup backup)
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null) return;

        await RunBusyAsync(
            T($"正在删除本地备份 {backup.Date}...", $"Deleting local backup {backup.Date}..."),
            async () =>
            {
                await _localSaveService.DeleteBackupAsync(game.Name, snapshot.BackupRoot, backup.Date, backup.DeviceId, snapshot.CurrentDevice);
                var backups = await _localSaveService.ListBackupsAsync(game.Name, snapshot.BackupRoot, snapshot.CurrentDevice);
                PostToUi(() =>
                {
                    _localBackups.Value = backups;
                    _selectedLocalBackupKey.Value = null;
                    _localDescriptionDraft.Value = string.Empty;
                    SetStatus(T($"已删除本地备份 {backup.Date}。", $"Deleted local backup {backup.Date}."));
                });
            });
    }

    private async Task SaveLocalBackupDescriptionAsync(LocalGameBackup backup)
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null) return;

        var desc = _localDescriptionDraft.Value;
        await RunBusyAsync(
            T("正在保存本地备份备注...", "Saving local backup description..."),
            async () =>
            {
                await _localSaveService.UpdateBackupDescriptionAsync(game.Name, snapshot.BackupRoot, backup.Date, backup.DeviceId, desc);
                var backups = await _localSaveService.ListBackupsAsync(game.Name, snapshot.BackupRoot, snapshot.CurrentDevice);
                PostToUi(() =>
                {
                    _localBackups.Value = backups;
                    SetStatus(T("本地备份备注已保存。", "Local backup description saved."));
                });
            });
    }

    private async Task RefreshCloudAsync()
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null)
        {
            SetStatus(T("请先选择一个游戏。", "Select a game first."));
            return;
        }
        if (!TryGetCloudSettings(out var cloudSettings))
        {
            SetStatus(T("云存储配置不完整，请先在“设置”中填写。", "Cloud settings are incomplete."), isError: true);
            return;
        }

        await RunBusyAsync(
            T($"正在刷新 {game.Name} 的云端状态...", $"Refreshing cloud status for {game.Name}..."),
            async () =>
            {
                var status = await _cloudSyncService.GetGameCurrentStatusAsync(game, snapshot.CurrentDevice, cloudSettings);
                var backups = await _cloudSyncService.ListGameBackupsAsync(game, snapshot.CurrentDevice, cloudSettings);
                PostToUi(() =>
                {
                    _cloudStatus.Value = status;
                    _cloudBackups.Value = backups;
                    _selectedCloudBackupKey.Value = null;
                    _cloudDescriptionDraft.Value = string.Empty;
                    SetStatus(T($"已刷新 {game.Name} 云状态（{backups.Count} 条备份）。", $"Cloud status refreshed ({backups.Count} backups)."));
                });
            });
    }

    private async Task UploadCurrentSaveAsync()
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null || !TryGetCloudSettings(out var cloudSettings))
        {
            SetStatus(T("请先选择游戏并确保云端设置完整。", "Select a game and check cloud settings."), isError: true);
            return;
        }

        await RunBusyAsync(
            T($"正在上传 {game.Name} 当前存档...", $"Uploading {game.Name} current save..."),
            async () =>
            {
                var result = await _cloudSyncService.UploadGameCurrentSaveAsync(game, snapshot.CurrentDevice, cloudSettings);
                var status = await _cloudSyncService.GetGameCurrentStatusAsync(game, snapshot.CurrentDevice, cloudSettings);
                var backups = await _cloudSyncService.ListGameBackupsAsync(game, snapshot.CurrentDevice, cloudSettings);
                PostToUi(() =>
                {
                    _cloudStatus.Value = status;
                    _cloudBackups.Value = backups;
                    SetStatus(T($"上传成功: {result.RootKey}", $"Uploaded: {result.RootKey}"));
                });
            });
    }

    private async Task RestoreLatestCloudSaveAsync()
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null || !TryGetCloudSettings(out var cloudSettings))
        {
            SetStatus(T("请先选择游戏并确保云端设置完整。", "Select a game and check cloud settings."), isError: true);
            return;
        }

        await RunBusyAsync(
            T($"正在恢复 {game.Name} 最新云存档...", $"Restoring latest cloud save for {game.Name}..."),
            async () =>
            {
                var result = await _cloudSyncService.RestoreGameLatestSaveAsync(game, snapshot.CurrentDevice, cloudSettings);
                PostToUi(() => SetStatus(T($"已恢复最新云存档: {result.RootKey}", $"Restored latest cloud save: {result.RootKey}")));
            });
    }

    private async Task RestoreCloudBackupAsync(CloudGameBackup backup)
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null || !TryGetCloudSettings(out var cloudSettings)) return;

        await RunBusyAsync(
            T($"正在恢复云端备份 {backup.Date}...", $"Restoring cloud backup {backup.Date}..."),
            async () =>
            {
                var result = await _cloudSyncService.RestoreGameBackupAsync(game, snapshot.CurrentDevice, cloudSettings, backup.Date, backup.DeviceId);
                PostToUi(() => SetStatus(T($"已恢复云端备份: {result.RootKey}", $"Restored cloud backup: {result.RootKey}")));
            });
    }

    private async Task DownloadCloudBackupZipAsync(CloudGameBackup backup)
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        var provider = Root?.StorageProvider;
        if (snapshot is null || game is null || provider is null || !TryGetCloudSettings(out var cloudSettings)) return;

        var saved = await provider.SaveFileAsync(new FilePickerOptions
        {
            Title = T("保存云端备份 ZIP", "Save Cloud Backup ZIP"),
            SuggestedFileName = $"{CloudStoragePathHelper.SanitizeSegment(game.Name)}-{backup.Date}.zip",
            DefaultExtension = ".zip"
        });
        if (string.IsNullOrWhiteSpace(saved?.Path)) return;

        await RunBusyAsync(
            T($"正在下载云端备份 {backup.Date}...", $"Downloading cloud backup {backup.Date}..."),
            async () =>
            {
                await _cloudSyncService.DownloadGameBackupArchiveAsync(game, cloudSettings, backup.Date, backup.DeviceId, saved.Path, overwrite: true);
                PostToUi(() => SetStatus(T($"已下载到: {saved.Path}", $"Downloaded to: {saved.Path}")));
            });
    }

    private async Task DeleteCloudBackupAsync(CloudGameBackup backup)
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null || !TryGetCloudSettings(out var cloudSettings)) return;

        await RunBusyAsync(
            T($"正在删除云端备份 {backup.Date}...", $"Deleting cloud backup {backup.Date}..."),
            async () =>
            {
                await _cloudSyncService.DeleteGameBackupAsync(game, snapshot.CurrentDevice, cloudSettings, backup.Date, backup.DeviceId);
                var status = await _cloudSyncService.GetGameCurrentStatusAsync(game, snapshot.CurrentDevice, cloudSettings);
                var backups = await _cloudSyncService.ListGameBackupsAsync(game, snapshot.CurrentDevice, cloudSettings);
                PostToUi(() =>
                {
                    _cloudStatus.Value = status;
                    _cloudBackups.Value = backups;
                    _selectedCloudBackupKey.Value = null;
                    _cloudDescriptionDraft.Value = string.Empty;
                    SetStatus(T($"已删除云端备份 {backup.Date}。", $"Deleted cloud backup {backup.Date}."));
                });
            });
    }

    private async Task SaveCloudBackupDescriptionAsync(CloudGameBackup backup)
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null || !TryGetCloudSettings(out var cloudSettings)) return;

        var desc = _cloudDescriptionDraft.Value;
        await RunBusyAsync(
            T("正在保存云端备份备注...", "Saving cloud backup description..."),
            async () =>
            {
                await _cloudSyncService.UpdateGameBackupDescriptionAsync(game, cloudSettings, backup.Date, backup.DeviceId, desc);
                var backups = await _cloudSyncService.ListGameBackupsAsync(game, snapshot.CurrentDevice, cloudSettings);
                PostToUi(() =>
                {
                    _cloudBackups.Value = backups;
                    SetStatus(T("云端备份备注已保存。", "Cloud backup description saved."));
                });
            });
    }

    private async Task RebuildCloudManifestAsync()
    {
        var snapshot = _snapshot.Value;
        var game = GetSelectedGame(snapshot, _selectedGameName.Value);
        if (snapshot is null || game is null || !TryGetCloudSettings(out var cloudSettings)) return;

        await RunBusyAsync(
            T($"正在重建 {game.Name} 云端索引...", $"Rebuilding cloud manifest for {game.Name}..."),
            async () =>
            {
                var result = await _cloudSyncService.RebuildGameBackupsManifestAsync(game, snapshot.CurrentDevice, cloudSettings);
                var status = await _cloudSyncService.GetGameCurrentStatusAsync(game, snapshot.CurrentDevice, cloudSettings);
                var backups = await _cloudSyncService.ListGameBackupsAsync(game, snapshot.CurrentDevice, cloudSettings);
                PostToUi(() =>
                {
                    _cloudStatus.Value = status;
                    _cloudBackups.Value = backups;
                    SetStatus(T($"云端索引已重建（{result.BackupCount} 条）。", $"Cloud manifest rebuilt ({result.BackupCount} entries)."));
                });
            });
    }

    private async Task UploadAllToCloudAsync()
    {
        var snapshot = _snapshot.Value;
        if (snapshot is null || !TryGetCloudSettings(out var cloudSettings))
        {
            SetStatus(T("云存储配置不完整。", "Cloud settings are incomplete."), isError: true);
            return;
        }

        await RunBusyAsync(
            T("正在上传所有本地备份到云端...", "Uploading all local backups to cloud..."),
            async () =>
            {
                var result = await _cloudSyncService.UploadAllBackupsAsync(snapshot, cloudSettings);
                PostToUi(() => SetStatus(T($"全部上传完成，共 {result.UploadedObjectCount} 个对象。", $"Uploaded {result.UploadedObjectCount} objects.")));
            });
    }

    private async Task ExportAllSavesAsync()
    {
        var config = _config.Value;
        var snapshot = _snapshot.Value;
        var provider = Root?.StorageProvider;
        if (config is null || snapshot is null || provider is null) return;

        var saved = await provider.SaveFileAsync(new FilePickerOptions
        {
            Title = T("导出全量迁移包", "Export Migration Package"),
            SuggestedFileName = "EflayGameSaveManager-migration.zip",
            DefaultExtension = ".zip"
        });
        if (string.IsNullOrWhiteSpace(saved?.Path)) return;

        await RunBusyAsync(
            T("正在导出全量迁移包...", "Exporting migration package..."),
            async () =>
            {
                var result = await _migrationService.CreatePackageAsync(config, snapshot, saved.Path);
                PostToUi(() => SetStatus(T($"迁移包导出完成（处理 {result.ProcessedGames}，跳过 {result.SkippedGames}）。",
                                            $"Exported migration package ({result.ProcessedGames} processed, {result.SkippedGames} skipped).")));
            });
    }

    private async Task RestoreAllSavesAsync()
    {
        var snapshot = _snapshot.Value;
        var provider = Root?.StorageProvider;
        if (snapshot is null || provider is null) return;

        var file = await provider.OpenFileAsync(new FilePickerOptions
        {
            Title = T("选择迁移包 ZIP", "Select Migration Package ZIP")
        });
        if (string.IsNullOrWhiteSpace(file?.Path)) return;

        await RunBusyAsync(
            T("正在从迁移包恢复...", "Restoring from migration package..."),
            async () =>
            {
                var result = await _migrationService.RestorePackageAsync(file.Path, snapshot.ConfigPath);
                PostToUi(() => SetStatus(T($"迁移包恢复完成（处理 {result.ProcessedGames}，跳过 {result.SkippedGames}）。",
                                            $"Restored migration package ({result.ProcessedGames} processed, {result.SkippedGames} skipped).")));
            });

        await ReloadAsync();
    }

    private void AppendAddUnit(SaveUnitType unitType)
    {
        var current = _addUnits.Value;
        var nextId = current.Count == 0 ? 0 : current.Max(u => u.SaveUnitId) + 1;
        _addUnits.Value = [.. current, new AddUnitDraft { SaveUnitId = nextId, UnitType = unitType }];
    }

    private void ResetAddGameForm()
    {
        _addGameName.Value = string.Empty;
        _addGameChineseName.Value = string.Empty;
        _addGameNote.Value = string.Empty;
        _addGamePath.Value = string.Empty;
        _addUnits.Value = [new AddUnitDraft { SaveUnitId = 0, UnitType = SaveUnitType.Folder }];
    }

    private async Task CreateGameAsync()
    {
        var config = _config.Value;
        var snapshot = _snapshot.Value;
        if (config is null || snapshot is null) return;

        var gameName = _addGameName.Value.Trim();
        var units = _addUnits.Value.Where(u => !string.IsNullOrWhiteSpace(u.Path)).ToList();
        if (string.IsNullOrWhiteSpace(gameName))
        {
            SetStatus(T("请输入游戏名称。", "Game name is required."), isError: true);
            return;
        }
        if (units.Count == 0)
        {
            SetStatus(T("请至少填写一个存档路径。", "At least one save path is required."), isError: true);
            return;
        }
        if (config.Games.Any(g => string.Equals(g.Name, gameName, StringComparison.OrdinalIgnoreCase)))
        {
            SetStatus(T($"游戏已存在: {gameName}", $"Game already exists: {gameName}"), isError: true);
            return;
        }

        var chineseName = _addGameChineseName.Value.Trim();
        var note = _addGameNote.Value.Trim();
        var gamePath = _addGamePath.Value.Trim();
        var deviceId = snapshot.CurrentDevice.DeviceId;

        await RunBusyAsync(
            T($"正在添加游戏 {gameName}...", $"Creating game {gameName}..."),
            async () =>
            {
                var saveUnitDefs = units.Select((u, idx) => new SaveUnitDefinition
                {
                    Id = idx,
                    UnitType = u.UnitType,
                    DeleteBeforeApply = u.DeleteBeforeApply,
                    ContentsOnly = u.ContentsOnly,
                    Exclude = ParseExcludePatterns(u.ExcludePatterns),
                    Paths = new Dictionary<string, string> { [deviceId] = u.Path.Trim() }
                }).ToList();

                config.Games.Add(new GameDefinition
                {
                    Name = gameName,
                    ChineseName = chineseName,
                    Note = note,
                    SavePaths = saveUnitDefs,
                    GamePaths = string.IsNullOrWhiteSpace(gamePath) ? [] : new Dictionary<string, string> { [deviceId] = gamePath },
                    NextSaveUnitId = saveUnitDefs.Count,
                    CloudSyncEnabled = true
                });

                await _configurationService.SaveAsync(snapshot.ConfigPath, config);
                var refreshed = _gameLibraryService.CreateSnapshot(config, snapshot.ConfigPath);
                PostToUi(() =>
                {
                    ResetAddGameForm();
                    _config.Value = config;
                    _snapshot.Value = refreshed;
                    _selectedGameName.Value = gameName;
                    _navPage.Value = NavPage.Games;
                    LoadSelectedGameEditors(config, refreshed, gameName);
                    _localBackups.Value = Array.Empty<LocalGameBackup>();
                    SetStatus(T($"已创建游戏: {gameName}", $"Created game: {gameName}"));
                });
            });
    }

    private async Task SaveCloudSettingsAsync()
    {
        var config = _config.Value;
        var snapshot = _snapshot.Value;
        if (config is null || snapshot is null) return;

        await RunBusyAsync(
            T("正在保存云端设置...", "Saving cloud settings..."),
            async () =>
            {
                var cloud = config.Settings.CloudSettings;
                cloud.Backend.Type = "S3";
                cloud.Backend.Endpoint = _s3Endpoint.Value.Trim();
                cloud.Backend.Bucket = _s3Bucket.Value.Trim();
                cloud.Backend.Region = _s3Region.Value.Trim();
                cloud.Backend.AccessKeyId = _s3AccessKey.Value.Trim();
                cloud.Backend.SecretAccessKey = _s3SecretKey.Value.Trim();
                cloud.RootPath = _s3RootPath.Value.Trim();
                cloud.AlwaysSync = _s3AlwaysSync.Value;
                if (int.TryParse(_s3MaxConcurrency.Value.Trim(), out var conc) && conc > 0) cloud.MaxConcurrency = conc;
                if (int.TryParse(_s3AutoSyncInterval.Value.Trim(), out var interval) && interval >= 0) cloud.AutoSyncInterval = interval;

                await _configurationService.SaveAsync(snapshot.ConfigPath, config);
                PostToUi(() => SetStatus(T("云端设置已保存。", "Cloud settings saved.")));
            });
    }

    private async Task BrowseSaveUnitPathAsync(SaveUnitType unitType, Action<string> onPicked)
    {
        var provider = Root?.StorageProvider;
        if (provider is null) return;

        try
        {
            if (unitType == SaveUnitType.Folder)
            {
                var folder = await provider.OpenFolderAsync(new FilePickerOptions { Title = T("选择存档文件夹", "Select Save Folder") });
                if (!string.IsNullOrWhiteSpace(folder?.Path)) PostToUi(() => onPicked(folder.Path));
            }
            else
            {
                var file = await provider.OpenFileAsync(new FilePickerOptions { Title = T("选择存档文件", "Select Save File") });
                if (!string.IsNullOrWhiteSpace(file?.Path)) PostToUi(() => onPicked(file.Path));
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("BrowseSaveUnitPathAsync failed.", ex);
            PostToUi(() => SetStatus(ex.Message, isError: true));
        }
    }

    private async Task BrowseFileIntoAsync(Action<string> onPicked)
    {
        var provider = Root?.StorageProvider;
        if (provider is null) return;

        try
        {
            var file = await provider.OpenFileAsync(new FilePickerOptions { Title = T("选择文件", "Select File") });
            if (!string.IsNullOrWhiteSpace(file?.Path)) PostToUi(() => onPicked(file.Path));
        }
        catch (Exception ex)
        {
            AppLogger.Error("BrowseFileIntoAsync failed.", ex);
            PostToUi(() => SetStatus(ex.Message, isError: true));
        }
    }

    private async Task RunBusyAsync(string statusMessage, Func<Task> action)
    {
        if (_isBusy.Value)
        {
            SetStatus(T("当前有其他操作正在执行，请稍候。", "Another operation is still running."));
            return;
        }

        PostToUi(() =>
        {
            _isBusy.Value = true;
            SetStatus(statusMessage);
        });

        try
        {
            await Task.Run(action);
        }
        catch (Exception ex)
        {
            AppLogger.Error(statusMessage, ex);
            PostToUi(() => SetStatus(ex.Message, isError: true));
        }
        finally
        {
            PostToUi(() => _isBusy.Value = false);
        }
    }

    private void SafeUiAction(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            AppLogger.Error("UI action failed.", ex);
            SetStatus(ex.Message, isError: true);
        }
    }

    private bool TryGetCloudSettings(out CloudSettings cloudSettings)
    {
        cloudSettings = _config.Value?.Settings.CloudSettings ?? new CloudSettings();
        return string.Equals(cloudSettings.Backend.Type, "S3", StringComparison.OrdinalIgnoreCase) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.Endpoint) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.Bucket) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.AccessKeyId) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.SecretAccessKey);
    }

    private void OpenSaveUnitPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            SetStatus(T("存档路径为空。", "Save path is empty."));
            return;
        }
        if (path.StartsWith("HKEY_", StringComparison.OrdinalIgnoreCase))
        {
            SetStatus(T("注册表路径无法在资源管理器中打开。", "Registry paths cannot be opened in Explorer."));
            return;
        }
        var target = File.Exists(path) ? Path.GetDirectoryName(path) : path;
        OpenPath(target);
    }

    private void OpenSelectedGameFolder()
    {
        var gamePath = _editGamePath.Value.Trim();
        if (string.IsNullOrWhiteSpace(gamePath))
        {
            gamePath = GetSelectedGame(_snapshot.Value, _selectedGameName.Value)?.CurrentDeviceGamePath.Path ?? string.Empty;
        }
        var dir = File.Exists(gamePath) ? Path.GetDirectoryName(gamePath) : gamePath;
        OpenPath(dir);
    }

    private void RunSelectedGame()
    {
        var gamePath = _editGamePath.Value.Trim();
        if (string.IsNullOrWhiteSpace(gamePath))
        {
            gamePath = GetSelectedGame(_snapshot.Value, _selectedGameName.Value)?.CurrentDeviceGamePath.Path ?? string.Empty;
        }
        RunExecutable(gamePath);
    }

    private void RunExecutable(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
        {
            SetStatus(T($"找不到可执行文件: {exePath}", $"Executable not found: {exePath}"), isError: true);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = exePath,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory,
            UseShellExecute = true
        });
        SetStatus(T($"已启动: {Path.GetFileName(exePath)}", $"Started: {Path.GetFileName(exePath)}"));
    }

    private void OpenPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
        {
            SetStatus(T($"路径不存在: {path}", $"Path not found: {path}"), isError: true);
            return;
        }

        Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }

    private void PostToUi(Action action)
    {
        var dispatcher = Root?.Host?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.Post(action);
        }
    }

    private void SetStatus(string message, bool isError = false)
    {
        _statusIsError.Value = isError;
        _statusMessage.Value = message;
    }

    private string T(string zh, string en) => GameDisplayNames.IsChinese(_language.Value) ? zh : en;

    private static List<string> ParseExcludePatterns(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return [];
        return raw.Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static GameSnapshot? GetSelectedGame(AppSnapshot? snapshot, string? name) =>
        snapshot is null || string.IsNullOrWhiteSpace(name)
            ? null
            : snapshot.Games.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.Ordinal));

    private static string? TryGetDevicePath(Dictionary<string, string> paths, string deviceId)
    {
        if (paths.TryGetValue(deviceId, out var exact) && !string.IsNullOrWhiteSpace(exact))
        {
            return exact;
        }

        foreach (var kv in paths)
        {
            if (string.Equals(kv.Key, deviceId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(kv.Value))
            {
                return kv.Value;
            }
        }

        return null;
    }

    private static string MakeBackupKey(string date, string deviceId) => $"{date}|{deviceId}";

    private static string DisplayValue(string? value) => string.IsNullOrWhiteSpace(value) ? "(empty)" : value;

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024d:0.0} KB";
        return $"{bytes / (1024d * 1024d):0.00} MB";
    }
}
