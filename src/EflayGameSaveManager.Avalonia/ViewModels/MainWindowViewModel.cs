using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EflayGameSaveManager.Avalonia.Services;
using EflayGameSaveManager.Core.Models;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Avalonia.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly GameSaveManagerConfigurationService _configurationService;
    private readonly GameLibraryService _gameLibraryService;
    private readonly CloudSyncService _cloudSyncService;
    private readonly LocalSaveService _localSaveService;
    private readonly IPathPickerService _pathPickerService;
    private readonly SaveMigrationService _migrationService;
    private readonly NfsMwPersonalSaveEditor _nfsMwPersonalSaveEditor = new();
    private readonly EnvironmentTokenResolver _pathResolver = new();
    private readonly AppRuntimeSettingsService _runtimeSettingsService = new();

    private ManagerConfig? _currentConfig;
    private AppSnapshot? _currentSnapshot;
    private string? _pendingCloudBackupOverwritePath;
    private string? _runtimeSettingsConfigPath;
    private bool _isApplyingLanguage;
    private string _currentLanguage = AppLanguage.Chinese;

    [ObservableProperty]
    private string _configPath = "Loading...";

    [ObservableProperty]
    private string _backupPath = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Loading configuration...";

    [ObservableProperty]
    private string _version = string.Empty;

    [ObservableProperty]
    private string _cloudSummary = "Cloud sync not executed.";

    [ObservableProperty]
    private bool _cloudEnabled;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _currentDeviceName = string.Empty;

    [ObservableProperty]
    private string _logPath = AppLogger.LogFilePath;

    [ObservableProperty]
    private bool _isHeaderExpanded;

    [ObservableProperty]
    private GameListItemViewModel? _selectedGame;

    [ObservableProperty]
    private bool _hasSelectedGame;

    [ObservableProperty]
    private bool _isNfsMwSelected;

    [ObservableProperty]
    private string _nfsProfileAlias = string.Empty;

    [ObservableProperty]
    private string _nfsProfileMoney = string.Empty;

    [ObservableProperty]
    private string _nfsProfileBounty = string.Empty;

    [ObservableProperty]
    private string _nfsProfileBlacklistStage = string.Empty;

    [ObservableProperty]
    private string _nfsProfileStatus = string.Empty;

    [ObservableProperty]
    private bool _canSaveNfsProfile;

    [ObservableProperty]
    private NfsMwPersonalProfile? _selectedNfsSaveChoice;

    [ObservableProperty]
    private bool _isGameListView = true;

    [ObservableProperty]
    private bool _isFavoritesView;

    [ObservableProperty]
    private bool _hasNoFavorites;

    [ObservableProperty]
    private bool _isAddGameView;

    [ObservableProperty]
    private bool _isSettingsView;

    [ObservableProperty]
    private string _selectedGameName = "Select a game";

    [ObservableProperty]
    private string _selectedGameNote = string.Empty;

    [ObservableProperty]
    private bool _hasSelectedGameNote;

    [ObservableProperty]
    private string _editGameChineseName = string.Empty;

    [ObservableProperty]
    private string _editGameNote = string.Empty;

    [ObservableProperty]
    private string _selectedGameStats = string.Empty;

    [ObservableProperty]
    private string _selectedGameSaveSummary = string.Empty;

    [ObservableProperty]
    private string _selectedGameExecutableSummary = string.Empty;

    [ObservableProperty]
    private string _currentDeviceGamePath = string.Empty;

    [ObservableProperty]
    private string _selectedGameCloudState = "Cloud status not loaded.";

    [ObservableProperty]
    private bool _selectedGameCanSync;

    [ObservableProperty]
    private bool _selectedGameCloudAvailable;

    [ObservableProperty]
    private CloudBackupItemViewModel? _selectedCloudBackup;

    [ObservableProperty]
    private bool _hasSelectedCloudBackup;

    [ObservableProperty]
    private LocalBackupItemViewModel? _selectedLocalBackup;

    [ObservableProperty]
    private bool _hasSelectedLocalBackup;

    [ObservableProperty]
    private string _addGameName = string.Empty;

    [ObservableProperty]
    private string _addGameChineseName = string.Empty;

    [ObservableProperty]
    private string _addGameNote = string.Empty;

    [ObservableProperty]
    private string _addGamePath = string.Empty;

    [ObservableProperty]
    private string _s3RootPath = string.Empty;

    [ObservableProperty]
    private string _s3Endpoint = string.Empty;

    [ObservableProperty]
    private string _s3Bucket = string.Empty;

    [ObservableProperty]
    private string _s3Region = string.Empty;

    [ObservableProperty]
    private string _s3AccessKeyId = string.Empty;

    [ObservableProperty]
    private string _s3SecretAccessKey = string.Empty;

    [ObservableProperty]
    private string _s3MaxConcurrency = "1";

    [ObservableProperty]
    private string _s3AutoSyncInterval = "0";

    [ObservableProperty]
    private bool _s3AlwaysSync;

    [ObservableProperty]
    private string _s3SettingsSummary = "Cloud backend is not configured.";

    [ObservableProperty]
    private UiStrings _strings = UiStrings.Create(AppLanguage.Chinese);

    [ObservableProperty]
    private LanguageOptionViewModel? _selectedLanguage;

    public string AddGameTokenHelp =>
        string.Join(
            Environment.NewLine,
            [
                $"<home> = {Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}",
                $"<winDocuments> = {Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)}",
                $"<winAppData> = {Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)}",
                $"<winLocalAppData> = {Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}",
                $"<winLocalAppDataLow> = {Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow")}",
                $"<winCommonAppData> = {Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)}",
                $"<winCommonDocuments> = {Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments)}",
                $"<winDesktop> = {Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)}"
            ]);

    public bool CanCreateGame =>
        !string.IsNullOrWhiteSpace(AddGameName) &&
        AddGameSaveUnits.Any(unit => !string.IsNullOrWhiteSpace(unit.Path));

    public ObservableCollection<GameListItemViewModel> Games { get; } = [];
    public ObservableCollection<GameListItemViewModel> DisplayedGames { get; } = [];
    public bool IsDmcSelected => OperatingSystem.IsWindows() && SelectedGame is not null &&
        (DmcGameIdentity.IsMatch(SelectedGame.Name, CurrentDeviceGamePath) ||
         DmcGameIdentity.IsMatch(SelectedGame.ChineseName, null));
    public bool IsEnglish => _currentLanguage == AppLanguage.English;
    public string DmcTrainerLabel => IsEnglish ? "DmC Trainer" : "DmC 修改器";
    public string SelectedGameFavoriteLabel => SelectedGame?.IsFavorite == true ? Strings.RemoveFavorite : Strings.AddFavorite;
    public ObservableCollection<CurrentSavePathEditorViewModel> CurrentDevicePaths { get; } = [];
    public ObservableCollection<CloudBackupItemViewModel> CloudBackups { get; } = [];
    public ObservableCollection<LocalBackupItemViewModel> LocalBackups { get; } = [];
    public ObservableCollection<AddGameSaveUnitEditorViewModel> AddGameSaveUnits { get; } = [];
    public ObservableCollection<ExternalLauncherEditorViewModel> CurrentDeviceExternalLaunchers { get; } = [];
    public ObservableCollection<NfsMwPersonalProfile> NfsSaveChoices { get; } = [];
    public ObservableCollection<LanguageOptionViewModel> LanguageOptions { get; } =
    [
        new(AppLanguage.Chinese, "中文"),
        new(AppLanguage.English, "English")
    ];

    public MainWindowViewModel(
        GameSaveManagerConfigurationService configurationService,
        GameLibraryService gameLibraryService,
        CloudSyncService cloudSyncService,
        LocalSaveService localSaveService,
        IPathPickerService pathPickerService,
        SaveMigrationService migrationService)
    {
        _configurationService = configurationService;
        _gameLibraryService = gameLibraryService;
        _cloudSyncService = cloudSyncService;
        _localSaveService = localSaveService;
        _pathPickerService = pathPickerService;
        _migrationService = migrationService;
    }

    public Task InitializeAsync() => ReloadAsync();

    partial void OnCurrentDeviceGamePathChanged(string value) => OnPropertyChanged(nameof(IsDmcSelected));

    partial void OnSelectedGameChanged(GameListItemViewModel? value)
    {
        OnPropertyChanged(nameof(SelectedGameFavoriteLabel));
        OnPropertyChanged(nameof(IsDmcSelected));
        _ = HandleSelectedGameChangedAsync(value);
    }

    partial void OnSelectedCloudBackupChanged(CloudBackupItemViewModel? value)
    {
        HasSelectedCloudBackup = value is not null;
        CloudBackupDescription = value?.Describe ?? string.Empty;
        _pendingCloudBackupOverwritePath = null;
    }

    partial void OnSelectedNfsSaveChoiceChanged(NfsMwPersonalProfile? value)
    {
        CanSaveNfsProfile = false;
        NfsProfileAlias = string.Empty;
        NfsProfileMoney = string.Empty;
        NfsProfileBounty = string.Empty;
    }

    partial void OnSelectedLocalBackupChanged(LocalBackupItemViewModel? value)
    {
        HasSelectedLocalBackup = value is not null;
        LocalBackupDescription = value?.Describe ?? string.Empty;
    }

    [ObservableProperty]
    private string _cloudBackupDescription = string.Empty;

    [ObservableProperty]
    private string _localBackupDescription = string.Empty;

    [RelayCommand]
    private async Task SaveCloudBackupDescriptionAsync()
    {
        var backup = SelectedCloudBackup;
        if (backup is null || !TryGetSelectedCloudContext(out var game, out _, out _, out var settings))
            return;
        var description = CloudBackupDescription;
        await RunBusyAsync("Saving cloud backup description...", async () =>
        {
            await _cloudSyncService.UpdateGameBackupDescriptionAsync(game, settings, backup.Date, backup.DeviceId, description);
            if (SelectedGame?.Name == game.Name)
            {
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
                SelectedCloudBackup = CloudBackups.FirstOrDefault(item => item.Date == backup.Date && item.DeviceId == backup.DeviceId);
            }
            StatusMessage = "Cloud backup description saved.";
        });
    }

    [RelayCommand]
    private async Task SaveLocalBackupDescriptionAsync()
    {
        var backup = SelectedLocalBackup;
        var snapshot = _currentSnapshot;
        var gameName = SelectedGame?.Name;
        if (backup is null || snapshot is null || gameName is null)
            return;
        var description = LocalBackupDescription;
        await RunBusyAsync("Saving local backup description...", async () =>
        {
            await _localSaveService.UpdateBackupDescriptionAsync(gameName, snapshot.BackupRoot, backup.Date, backup.DeviceId, description);
            if (SelectedGame?.Name == gameName)
            {
                await RefreshLocalBackupsAsync();
                SelectedLocalBackup = LocalBackups.FirstOrDefault(item => item.Date == backup.Date && item.DeviceId == backup.DeviceId);
            }
            StatusMessage = "Local backup description saved.";
        });
    }

    partial void OnAddGameNameChanged(string value)
    {
        OnPropertyChanged(nameof(CanCreateGame));
    }

    partial void OnSelectedLanguageChanged(LanguageOptionViewModel? value)
    {
        if (value is null)
        {
            return;
        }

        Strings = UiStrings.Create(value.Code);
        _currentLanguage = value.Code;
        OnPropertyChanged(nameof(IsEnglish));
        OnPropertyChanged(nameof(DmcTrainerLabel));
        RefreshGameDisplayNames();
        if (!_isApplyingLanguage && !string.IsNullOrWhiteSpace(_runtimeSettingsConfigPath))
        {
            _ = SaveLanguageAsync(value.Code);
        }
    }

    [RelayCommand]
    private void ToggleHeader()
    {
        IsHeaderExpanded = !IsHeaderExpanded;
    }

    [RelayCommand]
    private void ShowGameList()
    {
        IsFavoritesView = false;
        RefreshDisplayedGames();
        IsGameListView = true;
        IsAddGameView = false;
        IsSettingsView = false;
    }

    [RelayCommand]
    private void ShowFavorites()
    {
        IsFavoritesView = true;
        RefreshDisplayedGames();
        IsGameListView = true;
        IsAddGameView = false;
        IsSettingsView = false;
    }

    [RelayCommand]
    private async Task ToggleSelectedFavoriteAsync()
    {
        if (_currentConfig is null || _currentSnapshot is null || SelectedGame is null) return;
        var game = SelectedGame;
        var original = _currentConfig.Favorites;
        var favorite = !game.IsFavorite;
        _currentConfig.Favorites = FavoriteService.SetFavorite(original, game.Name, favorite);
        try
        {
            await _configurationService.SaveAsync(_currentSnapshot.ConfigPath, _currentConfig);
            game.IsFavorite = favorite;
            OnPropertyChanged(nameof(SelectedGameFavoriteLabel));
            RefreshDisplayedGames();
            StatusMessage = favorite ? $"已收藏 {game.DisplayName}。" : $"已取消收藏 {game.DisplayName}。";
        }
        catch (Exception ex)
        {
            _currentConfig.Favorites = original;
            AppLogger.Error("Failed to save favorites.", ex);
            StatusMessage = $"保存收藏失败：{ex.Message}";
        }
    }

    private void RefreshDisplayedGames()
    {
        var selected = SelectedGame;
        DisplayedGames.Clear();
        foreach (var game in Games.Where(game => !IsFavoritesView || game.IsFavorite)) DisplayedGames.Add(game);
        HasNoFavorites = IsFavoritesView && DisplayedGames.Count == 0;
        if (selected is not null && DisplayedGames.Contains(selected)) SelectedGame = selected;
        else if (IsFavoritesView) SelectedGame = DisplayedGames.FirstOrDefault();
    }

    [RelayCommand]
    private void ShowAddGame()
    {
        IsGameListView = false;
        IsAddGameView = true;
        IsSettingsView = false;
        if (AddGameSaveUnits.Count == 0)
        {
            AddSaveUnitForNewGame(SaveUnitType.Folder);
        }
    }

    [RelayCommand]
    private void ShowSettings()
    {
        IsGameListView = false;
        IsAddGameView = false;
        IsSettingsView = true;
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        await RunBusyAsync(
            "Loading configuration...",
            async () =>
            {
                var configWasCreatedInMemory = false;
                var configPath = _configurationService.GetDefaultConfigPath();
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

                var snapshot = _gameLibraryService.CreateSnapshot(config, configPath, platform: AppPlatform.Current);

                // Record this device's real platform so save-format decisions never rely on
                // path shapes. Persist immediately, otherwise it only lands on the next save.
                if (snapshot.CurrentDevice.PlatformChanged && !configWasCreatedInMemory)
                {
                    await _configurationService.SaveAsync(configPath, config);
                }

                ApplyRuntimeLanguage(configPath);
                ApplySnapshot(config, snapshot);
                StatusMessage = configWasCreatedInMemory
                    ? $"No config found. A new {GameSaveManagerConfigurationService.ConfigFileName} will be created when you add a game."
                    : $"Loaded {Games.Count} games for {snapshot.CurrentDevice.DeviceName}.";
            });
    }

    [RelayCommand]
    private async Task RefreshCloudStatusAsync()
    {
        if (!TryGetCloudContext(out _, out _, out _))
        {
            return;
        }

        await RunBusyAsync(
            "Refreshing selected game cloud status...",
            async () =>
            {
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
            });
    }

    [RelayCommand]
    private async Task UploadAllBackupsToCloudAsync()
    {
        if (!TryGetCloudContext(out var config, out var snapshot, out var cloudSettings))
        {
            return;
        }

        await RunBusyAsync(
            "Uploading all backups to cloud...",
            async () =>
            {
                var result = await _cloudSyncService.UploadAllBackupsAsync(snapshot, cloudSettings);
                CloudSummary =
                    $"Uploaded {result.UploadedObjectCount} objects to {config.Settings.CloudSettings.Backend.Bucket}/{result.RootKey}";
                StatusMessage = "All game backups uploaded.";
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
            });
    }

    [RelayCommand]
    private async Task ExportAllSavesAsync()
    {
        if (_currentConfig is null || _currentSnapshot is null)
        {
            StatusMessage = "Configuration is not loaded yet.";
            return;
        }

        var outputPath = await _pathPickerService.PickMigrationPackageSavePathAsync();
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            return;
        }

        await RunBusyAsync(
            "Exporting all game saves...",
            async () =>
            {
                var result = await _migrationService.CreatePackageAsync(_currentConfig, _currentSnapshot, outputPath);
                StatusMessage = $"Exported {result.ProcessedGames} games to {outputPath}. " +
                                (result.SkippedGames == 0 ? string.Empty : $"{result.SkippedGames} skipped.");
            });
    }

    [RelayCommand]
    private async Task RestoreAllSavesAsync()
    {
        if (string.IsNullOrWhiteSpace(ConfigPath) || ConfigPath == "Loading...")
        {
            StatusMessage = "Configuration is not loaded yet.";
            return;
        }

        var packagePath = await _pathPickerService.PickMigrationPackageOpenPathAsync();
        if (string.IsNullOrWhiteSpace(packagePath))
        {
            return;
        }

        await RunBusyAsync(
            "Restoring all game saves...",
            async () =>
            {
                var result = await _migrationService.RestorePackageAsync(packagePath, ConfigPath);
                await ReloadAsync();
                StatusMessage = $"Restored {result.ProcessedGames} games. " +
                                (result.SkippedGames == 0 ? string.Empty : $"{result.SkippedGames} skipped.");
            });
    }

    [RelayCommand]
    private async Task SaveCurrentDevicePathsAsync()
    {
        if (_currentConfig is null || _currentSnapshot is null || SelectedGame is null)
        {
            return;
        }

        await RunBusyAsync(
            $"Saving current-device paths for {SelectedGame.Name}...",
            async () =>
            {
                var game = _currentConfig.Games.First(item => string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal));
                foreach (var pathEditor in CurrentDevicePaths)
                {
                    var saveUnit = game.SavePaths.First(unit => unit.Id == pathEditor.SaveUnitId);
                    saveUnit.Paths[_currentSnapshot.CurrentDevice.DeviceId] = pathEditor.Path.Trim();
                    saveUnit.Exclude = SavePathFilter.ParsePatterns(pathEditor.ExcludePatterns);
                    saveUnit.ContentsOnly = pathEditor.ContentsOnly;
                    saveUnit.DeleteBeforeApply = pathEditor.DeleteBeforeApply;
                }

                if (!string.IsNullOrWhiteSpace(CurrentDeviceGamePath))
                {
                    game.GamePaths[_currentSnapshot.CurrentDevice.DeviceId] = CurrentDeviceGamePath.Trim();
                }

                var currentDeviceId = _currentSnapshot.CurrentDevice.DeviceId;
                var activeLaunchers = new HashSet<ExternalLauncherDefinition>(
                    CurrentDeviceExternalLaunchers
                        .Where(item => item.Definition is not null)
                        .Select(item => item.Definition!));

                foreach (var launcher in game.ExternalLaunchers
                             .Where(item => item.Paths.ContainsKey(currentDeviceId) && !activeLaunchers.Contains(item)))
                {
                    launcher.Paths.Remove(currentDeviceId);
                }

                foreach (var launcherEditor in CurrentDeviceExternalLaunchers)
                {
                    var category = launcherEditor.Category.Trim();
                    var path = launcherEditor.Path.Trim();
                    if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(path))
                    {
                        continue;
                    }

                    var launcher = launcherEditor.Definition ?? new ExternalLauncherDefinition();
                    launcher.Category = category;
                    launcher.Paths[currentDeviceId] = path;
                    if (launcherEditor.Definition is null)
                    {
                        game.ExternalLaunchers.Add(launcher);
                        launcherEditor.Definition = launcher;
                    }
                }

                game.ExternalLaunchers.RemoveAll(item => item.Paths.Count == 0);

                game.ChineseName = EditGameChineseName.Trim();
                game.Note = EditGameNote.Trim();

                await _configurationService.SaveAsync(_currentSnapshot.ConfigPath, _currentConfig);
                var refreshedSnapshot = _gameLibraryService.CreateSnapshot(_currentConfig, _currentSnapshot.ConfigPath, platform: AppPlatform.Current);
                ApplySnapshot(_currentConfig, refreshedSnapshot, SelectedGame.Name);
                StatusMessage = $"Saved current-device settings for {SelectedGame.Name}.";
            });
    }

    [RelayCommand]
    private void OpenCurrentGameFolder()
    {
        OpenPath(CurrentDeviceGamePath);
    }

    [RelayCommand]
    private async Task ChooseCurrentGamePathAsync()
    {
        if (!HasSelectedGame)
        {
            return;
        }

        var selectedPath = await _pathPickerService.PickGameExecutablePathAsync(CurrentDeviceGamePath);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        CurrentDeviceGamePath = selectedPath;
        await SaveCurrentDevicePathsAsync();
    }

    [RelayCommand]
    private async Task ChooseAddGamePathAsync()
    {
        var selectedPath = await _pathPickerService.PickGameExecutablePathAsync(AddGamePath);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        AddGamePath = selectedPath;
    }

    [RelayCommand]
    private void AddExternalLauncher()
    {
        if (!HasSelectedGame)
        {
            return;
        }

        CurrentDeviceExternalLaunchers.Add(new ExternalLauncherEditorViewModel(
            null,
            "Modifier",
            string.Empty,
            _pathPickerService,
            RunExternalLauncher,
            RemoveExternalLauncher));
    }

    [RelayCommand]
    private void AddFolderSaveUnit()
    {
        AddSaveUnitForNewGame(SaveUnitType.Folder);
    }

    [RelayCommand]
    private void AddFileSaveUnit()
    {
        AddSaveUnitForNewGame(SaveUnitType.File);
    }

    [RelayCommand]
    private void AddRegistrySaveUnit()
    {
        AddSaveUnitForNewGame(SaveUnitType.WinRegistry);
    }

    [RelayCommand]
    private void AddZipSaveUnit()
    {
        AddSaveUnitForNewGame(SaveUnitType.Zip);
    }

    [RelayCommand]
    private async Task CreateGameAsync()
    {
        if (_currentConfig is null || _currentSnapshot is null)
        {
            StatusMessage = "Configuration is not loaded yet.";
            return;
        }

        var gameName = AddGameName.Trim();
        if (string.IsNullOrWhiteSpace(gameName))
        {
            StatusMessage = "Game name is required.";
            return;
        }

        if (_currentConfig.Games.Any(game => string.Equals(game.Name, gameName, StringComparison.OrdinalIgnoreCase)))
        {
            StatusMessage = $"Game already exists: {gameName}";
            return;
        }

        var units = AddGameSaveUnits
            .Where(unit => !string.IsNullOrWhiteSpace(unit.Path))
            .Select((unit, index) => new SaveUnitDefinition
            {
                Id = index,
                UnitType = unit.UnitType,
                DeleteBeforeApply = unit.DeleteBeforeApply,
                Exclude = SavePathFilter.ParsePatterns(unit.ExcludePatterns),
                ContentsOnly = unit.ContentsOnly,
                Paths = new Dictionary<string, string>
                {
                    [_currentSnapshot.CurrentDevice.DeviceId] = unit.Path.Trim()
                }
            })
            .ToList();

        if (units.Count == 0)
        {
            StatusMessage = "Add at least one save path.";
            return;
        }

        await RunBusyAsync(
            $"Adding game {gameName}...",
            async () =>
            {
                var game = new GameDefinition
                {
                    Name = gameName,
                    ChineseName = AddGameChineseName.Trim(),
                    Note = AddGameNote.Trim(),
                    SavePaths = units,
                    GamePaths = string.IsNullOrWhiteSpace(AddGamePath)
                        ? []
                        : new Dictionary<string, string>
                        {
                            [_currentSnapshot.CurrentDevice.DeviceId] = AddGamePath.Trim()
                        },
                    NextSaveUnitId = units.Count,
                    CloudSyncEnabled = true
                };

                _currentConfig.Games.Add(game);
                await _configurationService.SaveAsync(_currentSnapshot.ConfigPath, _currentConfig);
                var refreshedSnapshot = _gameLibraryService.CreateSnapshot(_currentConfig, _currentSnapshot.ConfigPath, platform: AppPlatform.Current);
                ResetAddGameForm();
                ApplySnapshot(_currentConfig, refreshedSnapshot, gameName);
                ShowGameList();
                StatusMessage = $"Added game: {gameName}.";
            });
    }

    [RelayCommand]
    private void ResetAddGame()
    {
        ResetAddGameForm();
    }

    [RelayCommand]
    private async Task SaveS3SettingsAsync()
    {
        if (_currentConfig is null || _currentSnapshot is null)
        {
            StatusMessage = "Configuration is not loaded yet.";
            return;
        }

        if (!int.TryParse(S3MaxConcurrency.Trim(), out var maxConcurrency) || maxConcurrency < 1)
        {
            StatusMessage = "S3 max concurrency must be a positive integer.";
            return;
        }

        if (!int.TryParse(S3AutoSyncInterval.Trim(), out var autoSyncInterval) || autoSyncInterval < 0)
        {
            StatusMessage = "S3 auto sync interval must be 0 or a positive integer.";
            return;
        }

        await RunBusyAsync(
            "Saving S3 settings...",
            async () =>
            {
                _currentConfig.Settings.CloudSettings = new CloudSettings
                {
                    RootPath = S3RootPath.Trim(),
                    AlwaysSync = S3AlwaysSync,
                    AutoSyncInterval = autoSyncInterval,
                    MaxConcurrency = maxConcurrency,
                    Backend = new CloudBackendSettings
                    {
                        Type = "S3",
                        Endpoint = S3Endpoint.Trim(),
                        Bucket = S3Bucket.Trim(),
                        Region = S3Region.Trim(),
                        AccessKeyId = S3AccessKeyId.Trim(),
                        SecretAccessKey = S3SecretAccessKey.Trim()
                    }
                };

                await _configurationService.SaveAsync(_currentSnapshot.ConfigPath, _currentConfig);
                var refreshedSnapshot = _gameLibraryService.CreateSnapshot(_currentConfig, _currentSnapshot.ConfigPath, platform: AppPlatform.Current);
                ApplySnapshot(_currentConfig, refreshedSnapshot, SelectedGame?.Name);
                ShowSettings();
                StatusMessage = IsCloudConfigured(_currentConfig.Settings.CloudSettings)
                    ? "S3 settings saved."
                    : "S3 settings saved, but required fields are still incomplete.";
            });
    }

    [RelayCommand]
    private void RunCurrentGame()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(CurrentDeviceGamePath))
            {
                StatusMessage = "Current device game path is empty.";
                return;
            }

            if (!File.Exists(CurrentDeviceGamePath))
            {
                StatusMessage = $"Game executable not found: {CurrentDeviceGamePath}";
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = CurrentDeviceGamePath,
                WorkingDirectory = Path.GetDirectoryName(CurrentDeviceGamePath) ?? AppContext.BaseDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Failed to run game: {CurrentDeviceGamePath}", ex);
            StatusMessage = $"{ex.Message} | Log: {LogPath}";
        }
    }

    [RelayCommand]
    private async Task UploadSelectedGameCurrentSaveAsync()
    {
        if (!TryGetSelectedCloudContext(out var game, out var config, out var snapshot, out var cloudSettings))
        {
            return;
        }

        await RunBusyAsync(
            $"Uploading current save for {game.Name}...",
            async () =>
            {
                var result = await _cloudSyncService.UploadGameCurrentSaveAsync(game, snapshot.CurrentDevice, cloudSettings);
                CloudSummary =
                    $"Uploaded compressed save to {config.Settings.CloudSettings.Backend.Bucket}/{result.RootKey}";
                StatusMessage = $"Uploaded current compressed save for {game.Name}.";
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
            });
    }

    [RelayCommand]
    private async Task RestoreSelectedGameCurrentSaveAsync()
    {
        if (!TryGetSelectedCloudContext(out var game, out var config, out var snapshot, out var cloudSettings))
        {
            return;
        }
        AppLogger.Info(
            $"UI restore-latest requested: game={game.Name}, device={snapshot.CurrentDevice.DeviceName}[{snapshot.CurrentDevice.DeviceId}], endpoint={cloudSettings.Backend.Endpoint}, bucket={cloudSettings.Backend.Bucket}, root={cloudSettings.RootPath}");

        await RunBusyAsync(
            $"Restoring latest cloud save for {game.Name}...",
            async () =>
            {
                var result = await _cloudSyncService.RestoreGameLatestSaveAsync(game, snapshot.CurrentDevice, cloudSettings);
                CloudSummary =
                    $"Downloaded compressed save from {config.Settings.CloudSettings.Backend.Bucket}/{result.RootKey}";
                StatusMessage = $"Restored latest cloud backup {Path.GetFileNameWithoutExtension(result.RootKey)} for {game.Name}.";
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
            });
    }

    [RelayCommand]
    private void LoadNfsPersonalProfile()
    {
        if (SelectedNfsSaveChoice is null || string.IsNullOrWhiteSpace(SelectedNfsSaveChoice.SavePath))
        {
            NfsProfileStatus = "请先选择个人存档。";
            return;
        }
        var path = SelectedNfsSaveChoice.SavePath;
        CanSaveNfsProfile = false;
        try
        {
            var profile = _nfsMwPersonalSaveEditor.Load(path);
            NfsProfileAlias = profile.Alias;
            NfsProfileMoney = profile.Money.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NfsProfileBounty = profile.TotalBounty.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NfsProfileBlacklistStage = profile.CurrentBlacklistStage is >= 1 and <= 15 ? $"#{profile.CurrentBlacklistStage}" : "未知";
            NfsProfileStatus = $"当前存档：{profile.SavePath}";
            CanSaveNfsProfile = true;
        }
        catch (Exception ex)
        {
            NfsProfileStatus = ex.Message;
            AppLogger.Error($"Failed to read NFS MW profile from {path}", ex);
        }
    }

    [RelayCommand]
    private void SaveNfsPersonalProfile()
    {
        if (!CanSaveNfsProfile || SelectedNfsSaveChoice is null || string.IsNullOrWhiteSpace(SelectedNfsSaveChoice.SavePath)) return;
        var path = SelectedNfsSaveChoice.SavePath;
        if (!uint.TryParse(NfsProfileMoney, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var money))
        {
            NfsProfileStatus = "金钱请输入 0 到 4294967295 之间的整数。";
            return;
        }
        if (!ulong.TryParse(NfsProfileBounty, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var totalBounty))
        {
            NfsProfileStatus = "个人总赏金请输入非负整数。";
            return;
        }
        try
        {
            var profile = _nfsMwPersonalSaveEditor.Save(path, NfsProfileAlias, money, totalBounty);
            SelectedNfsSaveChoice = profile;
            NfsProfileAlias = profile.Alias;
            NfsProfileMoney = profile.Money.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NfsProfileBounty = profile.TotalBounty.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NfsProfileBlacklistStage = profile.CurrentBlacklistStage is >= 1 and <= 15 ? $"#{profile.CurrentBlacklistStage}" : "未知";
            NfsProfileStatus = $"已保存并创建备份：{profile.SavePath}.bak_…";
            StatusMessage = "NFS MW 个人档案已保存，原存档已备份。";
            CanSaveNfsProfile = true;
        }
        catch (Exception ex)
        {
            NfsProfileStatus = ex.Message;
            AppLogger.Error($"Failed to save NFS MW profile to {path}", ex);
        }
    }

    [RelayCommand]
    private void MakeNfsProfileBossReady()
    {
        if (!CanSaveNfsProfile || SelectedNfsSaveChoice is null || string.IsNullOrWhiteSpace(SelectedNfsSaveChoice.SavePath)) return;
        var path = SelectedNfsSaveChoice.SavePath;
        try
        {
            var profile = _nfsMwPersonalSaveEditor.ApplyBossFightReady(path);
            SelectedNfsSaveChoice = profile;
            NfsProfileAlias = profile.Alias;
            NfsProfileMoney = profile.Money.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NfsProfileBounty = profile.TotalBounty.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NfsProfileBlacklistStage = $"#{profile.CurrentBlacklistStage}";
            NfsProfileStatus = $"{Strings.BossReadyApplied} #{profile.CurrentBlacklistStage}；已创建备份。";
            StatusMessage = "NFS MW 黑名单挑战条件已满足，原存档已备份。";
            CanSaveNfsProfile = true;
        }
        catch (Exception ex)
        {
            NfsProfileStatus = ex.Message;
            AppLogger.Error($"Failed to apply NFS MW Boss Ready progress to {path}", ex);
        }
    }

    private bool TryGetNfsMwSavePath(out string path)
    {
        path = string.Empty;
        if (_currentSnapshot is null || SelectedGame is null)
        {
            NfsProfileStatus = "请先选择 NFS MW 游戏。";
            return false;
        }
        var game = _currentSnapshot.Games.FirstOrDefault(item => string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal));
        if (game is null || !IsNfsMwGame(game))
        {
            NfsProfileStatus = "当前所选游戏没有 NFS MW 内置工具。";
            return false;
        }
        var saveUnit = game.CurrentDevicePaths.FirstOrDefault(item => item.UnitType is SaveUnitType.Folder or SaveUnitType.File);
        if (saveUnit is null)
        {
            NfsProfileStatus = "当前设备没有配置 Folder 或 File 类型的存档路径。";
            return false;
        }
        path = saveUnit.Path;
        return true;
    }

    private static bool IsNfsMwGame(GameSnapshot game) =>
        string.Equals(game.Name, "NFS9", StringComparison.OrdinalIgnoreCase) ||
        game.Name.Contains("NFS MW 2005", StringComparison.OrdinalIgnoreCase) ||
        game.Name.Contains("极品飞车9", StringComparison.OrdinalIgnoreCase) ||
        game.ChineseName.Contains("极品飞车9", StringComparison.OrdinalIgnoreCase) ||
        game.ChineseName.Contains("Most Wanted (2005)", StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private async Task DownloadSelectedCloudBackupZipAsync()
    {
        if (!TryGetSelectedCloudContext(out var game, out var config, out _, out var cloudSettings))
        {
            return;
        }

        if (SelectedCloudBackup is null)
        {
            StatusMessage = "No cloud backup is selected.";
            return;
        }

        var backupDate = SelectedCloudBackup.Date;
        var destinationPath = GetCloudBackupZipDownloadPath(game.Name, backupDate);
        if (File.Exists(destinationPath) &&
            !string.Equals(_pendingCloudBackupOverwritePath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            _pendingCloudBackupOverwritePath = destinationPath;
            StatusMessage = $"Zip already exists: {destinationPath}. Click Download Zip again to overwrite.";
            return;
        }

        await RunBusyAsync(
            $"Downloading cloud backup zip {backupDate} for {game.Name}...",
            async () =>
            {
                var result = await _cloudSyncService.DownloadGameBackupArchiveAsync(
                    game,
                    cloudSettings,
                    backupDate,
                    SelectedCloudBackup.DeviceId,
                    destinationPath,
                    overwrite: true);
                CloudSummary =
                    $"Downloaded compressed save from {config.Settings.CloudSettings.Backend.Bucket}/{result.RootKey}";
                StatusMessage = $"Downloaded cloud backup zip to {destinationPath}.";
                _pendingCloudBackupOverwritePath = null;
            });
    }

    [RelayCommand]
    private async Task RestoreSelectedCloudBackupAsync()
    {
        if (!TryGetSelectedCloudContext(out var game, out var config, out var snapshot, out var cloudSettings))
        {
            return;
        }

        if (SelectedCloudBackup is null)
        {
            StatusMessage = "No cloud backup is selected.";
            return;
        }

        var backupDate = SelectedCloudBackup.Date;
        AppLogger.Info(
            $"UI restore-selected-backup requested: game={game.Name}, backupDate={backupDate}, device={snapshot.CurrentDevice.DeviceName}[{snapshot.CurrentDevice.DeviceId}], endpoint={cloudSettings.Backend.Endpoint}, bucket={cloudSettings.Backend.Bucket}, root={cloudSettings.RootPath}");
        await RunBusyAsync(
            $"Restoring cloud backup {backupDate} for {game.Name}...",
            async () =>
            {
                var result = await _cloudSyncService.RestoreGameBackupAsync(
                    game,
                    snapshot.CurrentDevice,
                    cloudSettings,
                    backupDate,
                    SelectedCloudBackup.DeviceId);
                CloudSummary =
                    $"Restored compressed save from {config.Settings.CloudSettings.Backend.Bucket}/{result.RootKey}";
                StatusMessage = $"Restored cloud backup {backupDate} for {game.Name}.";
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
            });
    }

    [RelayCommand]
    private async Task RebuildSelectedGameCloudBackupsManifestAsync()
    {
        if (!TryGetSelectedCloudContext(out var game, out var config, out var snapshot, out var cloudSettings))
        {
            return;
        }

        await RunBusyAsync(
            $"Rebuilding cloud backup index for {game.Name}...",
            async () =>
            {
                var result = await _cloudSyncService.RebuildGameBackupsManifestAsync(
                    game,
                    snapshot.CurrentDevice,
                    cloudSettings);
                CloudSummary =
                    $"Rebuilt Backups.json at {config.Settings.CloudSettings.Backend.Bucket}/{result.RootKey} from {result.BackupCount} zip files";
                StatusMessage = $"Rebuilt cloud backup index for {game.Name}.";
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
            });
    }

    [RelayCommand]
    private async Task DeleteSelectedCloudBackupAsync()
    {
        if (!TryGetSelectedCloudContext(out var game, out _, out var snapshot, out var cloudSettings))
        {
            return;
        }

        if (SelectedCloudBackup is null)
        {
            StatusMessage = "No cloud backup is selected.";
            return;
        }

        var backupDate = SelectedCloudBackup.Date;
        await RunBusyAsync(
            $"Deleting cloud backup {backupDate} for {game.Name}...",
            async () =>
            {
                await _cloudSyncService.DeleteGameBackupAsync(
                    game,
                    snapshot.CurrentDevice,
                    cloudSettings,
                    backupDate,
                    SelectedCloudBackup.DeviceId);
                StatusMessage = $"Deleted cloud backup {backupDate} for {game.Name}.";
                await RefreshSelectedGameCloudStatusAsync(forceReload: true);
            });
    }

    [RelayCommand]
    private async Task BackupLocalAsync()
    {
        if (_currentSnapshot is null || SelectedGame is null)
        {
            StatusMessage = "Select a game first.";
            return;
        }

        var game = _currentSnapshot.Games.First(item => string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal));
        await RunBusyAsync(
            $"Creating local backup for {game.Name}...",
            async () =>
            {
                await _localSaveService.CreateBackupAsync(game, _currentSnapshot.BackupRoot, _currentSnapshot.CurrentDevice);
                StatusMessage = $"Local backup completed for {game.Name}.";
                await RefreshLocalBackupsAsync();
            });
    }

    [RelayCommand]
    private async Task RefreshLocalBackupsAsync()
    {
        if (_currentSnapshot is null || SelectedGame is null)
        {
            LocalBackups.Clear();
            SelectedLocalBackup = null;
            return;
        }

        var game = _currentSnapshot.Games.First(item => string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal));
        var backups = await _localSaveService.ListBackupsAsync(game.Name, _currentSnapshot.BackupRoot, _currentSnapshot.CurrentDevice);
        if (SelectedGame?.Name != game.Name) return;

        LocalBackups.Clear();
        foreach (var backup in backups)
        {
            LocalBackups.Add(new LocalBackupItemViewModel(backup, ResolveDeviceName(backup.DeviceId)));
        }

        SelectedLocalBackup = LocalBackups.FirstOrDefault(item => item.IsCurrentDeviceHead)
                              ?? LocalBackups.FirstOrDefault(item => item.IsDeviceHead)
                              ?? LocalBackups.FirstOrDefault();
    }

    [RelayCommand]
    private async Task RestoreLocalBackupAsync()
    {
        if (_currentSnapshot is null || SelectedGame is null)
        {
            StatusMessage = "Select a game first.";
            return;
        }

        if (SelectedLocalBackup is null)
        {
            StatusMessage = "No local backup is selected.";
            return;
        }

        var game = _currentSnapshot.Games.First(item => string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal));
        var backupDate = SelectedLocalBackup.Date;
        await RunBusyAsync(
            $"Restoring local backup {backupDate} for {game.Name}...",
            async () =>
            {
                await _localSaveService.RestoreBackupAsync(game, _currentSnapshot.BackupRoot, _currentSnapshot.CurrentDevice, backupDate, SelectedLocalBackup.DeviceId);
                StatusMessage = $"Restored local backup {backupDate} for {game.Name}.";
                await RefreshLocalBackupsAsync();
            });
    }

    [RelayCommand]
    private async Task DeleteLocalBackupAsync()
    {
        if (_currentSnapshot is null || SelectedGame is null)
        {
            StatusMessage = "Select a game first.";
            return;
        }

        if (SelectedLocalBackup is null)
        {
            StatusMessage = "No local backup is selected.";
            return;
        }

        var game = _currentSnapshot.Games.First(item => string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal));
        var backupDate = SelectedLocalBackup.Date;
        await RunBusyAsync(
            $"Deleting local backup {backupDate} for {game.Name}...",
            async () =>
            {
                await _localSaveService.DeleteBackupAsync(game.Name, _currentSnapshot.BackupRoot, backupDate, SelectedLocalBackup.DeviceId, _currentSnapshot.CurrentDevice);
                StatusMessage = $"Deleted local backup {backupDate} for {game.Name}.";
                await RefreshLocalBackupsAsync();
            });
    }

    private async Task HandleSelectedGameChangedAsync(GameListItemViewModel? selectedGame)
    {
        CurrentDevicePaths.Clear();
        CloudBackups.Clear();
        SelectedCloudBackup = null;
        LocalBackups.Clear();
        SelectedLocalBackup = null;

        if (_currentSnapshot is null || selectedGame is null)
        {
            HasSelectedGame = false;
            IsNfsMwSelected = false;
            CanSaveNfsProfile = false;
            NfsSaveChoices.Clear();
            SelectedNfsSaveChoice = null;
            NfsProfileAlias = string.Empty;
            NfsProfileMoney = string.Empty;
            NfsProfileBounty = string.Empty;
            NfsProfileBlacklistStage = string.Empty;
            NfsProfileStatus = string.Empty;
            SelectedGameName = Strings.SelectGame;
            SelectedGameNote = string.Empty;
            HasSelectedGameNote = false;
            EditGameChineseName = string.Empty;
            EditGameNote = string.Empty;
            SelectedGameStats = string.Empty;
            SelectedGameSaveSummary = string.Empty;
            SelectedGameExecutableSummary = string.Empty;
            CurrentDeviceGamePath = string.Empty;
            SelectedGameCloudState = "Cloud status not loaded.";
            SelectedGameCanSync = false;
            SelectedGameCloudAvailable = false;
            return;
        }

        var game = _currentSnapshot.Games.First(item => string.Equals(item.Name, selectedGame.Name, StringComparison.Ordinal));
        IsNfsMwSelected = IsNfsMwGame(game);
        CanSaveNfsProfile = false;
        NfsSaveChoices.Clear();
        SelectedNfsSaveChoice = null;
        NfsProfileAlias = string.Empty;
        NfsProfileMoney = string.Empty;
        NfsProfileBounty = string.Empty;
        NfsProfileBlacklistStage = string.Empty;
        NfsProfileStatus = IsNfsMwSelected ? "请选择个人存档，然后读取。" : string.Empty;
        if (IsNfsMwSelected)
        {
            var savePath = game.CurrentDevicePaths.FirstOrDefault(item => item.UnitType is SaveUnitType.Folder or SaveUnitType.File)?.Path;
            if (!string.IsNullOrWhiteSpace(savePath))
            {
                try
                {
                    NfsSaveChoices.Add(new NfsMwPersonalProfile(string.Empty, "请选择个人档案", string.Empty, 0, 0, 0));
                    foreach (var profile in _nfsMwPersonalSaveEditor.ListProfiles(savePath)) NfsSaveChoices.Add(profile);
                    var profileCount = Math.Max(0, NfsSaveChoices.Count - 1);
                    NfsProfileStatus = profileCount == 0
                        ? "当前存档目录中没有找到可识别的 NFS Most Wanted PC 个人存档。"
                        : $"找到 {profileCount} 个个人存档，请选择后读取。";
                }
                catch (Exception ex)
                {
                    NfsProfileStatus = ex.Message;
                }
            }
        }
        ApplySelectedGameSnapshot(game);
        await RefreshSelectedGameCloudStatusAsync(forceReload: false);
        await RefreshLocalBackupsAsync();
    }

    private void ApplySnapshot(ManagerConfig config, AppSnapshot snapshot, string? selectedGameName = null)
    {
        _currentConfig = config;
        _currentSnapshot = snapshot;

        ConfigPath = snapshot.ConfigPath;
        BackupPath = snapshot.BackupRoot;
        Version = config.Version;
        CurrentDeviceName = snapshot.CurrentDevice.DeviceName;
        CloudEnabled = IsCloudConfigured(config.Settings.CloudSettings);
        IsHeaderExpanded = false;
        CloudSummary = CloudEnabled
            ? $"Cloud target: {config.Settings.CloudSettings.Backend.Bucket}/{CloudStoragePathHelper.NormalizeRootPath(config.Settings.CloudSettings.RootPath)}"
            : "Cloud backend is not configured.";
        ApplyCloudSettingsToForm(config.Settings.CloudSettings);

        Games.Clear();
        foreach (var game in snapshot.Games)
        {
            var item = new GameListItemViewModel(game.Name, game.ChineseName, game.Note, game.CloudSyncEnabled);
            item.IsFavorite = FavoriteService.Contains(config.Favorites, game.Name);
            item.RefreshDisplayName(_currentLanguage);
            Games.Add(item);
        }

        RefreshDisplayedGames();
        SelectedGame = DisplayedGames.FirstOrDefault(item =>
                           string.Equals(item.Name, selectedGameName, StringComparison.Ordinal))
                       ?? DisplayedGames.FirstOrDefault();
    }

    private void ApplyRuntimeLanguage(string configPath)
    {
        _runtimeSettingsConfigPath = configPath;
        var settings = _runtimeSettingsService.Load(configPath);
        var language = AppLanguage.Resolve(settings.Language, Environment.MachineName);

        _isApplyingLanguage = true;
        _currentLanguage = language;
        Strings = UiStrings.Create(language);
        OnPropertyChanged(nameof(SelectedGameFavoriteLabel));
        SelectedLanguage = LanguageOptions.First(option =>
            string.Equals(option.Code, language, StringComparison.OrdinalIgnoreCase));
        _isApplyingLanguage = false;
    }

    private void RefreshGameDisplayNames()
    {
        foreach (var item in Games)
        {
            item.RefreshDisplayName(_currentLanguage);
        }

        if (SelectedGame is null || _currentSnapshot is null)
        {
            SelectedGameName = Strings.SelectGame;
            SelectedGameNote = string.Empty;
            HasSelectedGameNote = false;
            return;
        }

        var game = _currentSnapshot.Games.FirstOrDefault(item =>
            string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal));
        if (game is null)
        {
            return;
        }

        SelectedGameName = GameDisplayNames.Resolve(game, _currentLanguage);
        SelectedGameNote = game.Note.Trim();
        HasSelectedGameNote = GameDisplayNames.HasNote(SelectedGameNote);
    }

    private async Task SaveLanguageAsync(string language)
    {
        if (string.IsNullOrWhiteSpace(_runtimeSettingsConfigPath))
        {
            return;
        }

        try
        {
            var settings = _runtimeSettingsService.Load(_runtimeSettingsConfigPath);
            settings.Language = language;
            await _runtimeSettingsService.SaveAsync(_runtimeSettingsConfigPath, settings);
            StatusMessage = Strings.LanguageSaved;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to save interface language.", ex);
            StatusMessage = $"{ex.Message} | Log: {LogPath}";
        }
    }

    private void ApplySelectedGameSnapshot(GameSnapshot game)
    {
        HasSelectedGame = true;
        SelectedGameName = GameDisplayNames.Resolve(game, _currentLanguage);
        SelectedGameNote = game.Note.Trim();
        HasSelectedGameNote = GameDisplayNames.HasNote(SelectedGameNote);
        EditGameChineseName = string.Empty;
        EditGameNote = string.Empty;
        SelectedGameStats = $"Save units: {game.SaveUnits.Count} | Devices: {game.SaveUnits.SelectMany(unit => unit.Paths).Select(path => path.DeviceId).Distinct(StringComparer.OrdinalIgnoreCase).Count()}";
        SelectedGameSaveSummary = string.Join(
            Environment.NewLine,
            game.SaveUnits.SelectMany(unit => unit.Paths.Select(path => $"[{path.DeviceName}] {path.Path}")));
        SelectedGameExecutableSummary = game.GamePaths.Count == 0
            ? "No executable path configured."
            : string.Join(Environment.NewLine, game.GamePaths.Select(path => $"[{path.DeviceName}] {path.Path}"));
        CurrentDeviceGamePath = game.CurrentDeviceGamePath.Path;
        SelectedGameCanSync = CloudEnabled && game.CloudSyncEnabled;
        SelectedGameCloudAvailable = false;
        SelectedGameCloudState = game.CloudSyncEnabled ? "Checking cloud status..." : "Cloud sync disabled.";
        CloudBackups.Clear();
        SelectedCloudBackup = null;

        CurrentDevicePaths.Clear();
        foreach (var currentPath in game.CurrentDevicePaths)
        {
            CurrentDevicePaths.Add(new CurrentSavePathEditorViewModel(
                currentPath.SaveUnitId,
                currentPath.UnitType,
                currentPath.Path,
                SavePathFilter.FormatPatterns(_currentConfig?.Games
                    .FirstOrDefault(item => string.Equals(item.Name, game.Name, StringComparison.Ordinal))?
                    .SavePaths.FirstOrDefault(unit => unit.Id == currentPath.SaveUnitId)?.Exclude),
                _currentConfig?.Games
                    .FirstOrDefault(item => string.Equals(item.Name, game.Name, StringComparison.Ordinal))?
                    .SavePaths.FirstOrDefault(unit => unit.Id == currentPath.SaveUnitId)?.ContentsOnly ?? false,
                currentPath.DeleteBeforeApply,
                OpenPath,
                _pathPickerService,
                async () => await SaveCurrentDevicePathsAsync()));
        }

        CurrentDeviceExternalLaunchers.Clear();
        var gameDefinition = _currentConfig?.Games.FirstOrDefault(item =>
            string.Equals(item.Name, game.Name, StringComparison.Ordinal));
        if (gameDefinition is null || _currentSnapshot is null)
        {
            return;
        }

        EditGameChineseName = gameDefinition.ChineseName;
        EditGameNote = gameDefinition.Note;

        foreach (var launcher in gameDefinition.ExternalLaunchers.Where(item =>
                     item.Paths.TryGetValue(_currentSnapshot.CurrentDevice.DeviceId, out var path) &&
                     !string.IsNullOrWhiteSpace(path)))
        {
            CurrentDeviceExternalLaunchers.Add(new ExternalLauncherEditorViewModel(
                launcher,
                launcher.Category,
                launcher.Paths[_currentSnapshot.CurrentDevice.DeviceId],
                _pathPickerService,
                RunExternalLauncher,
                RemoveExternalLauncher));
        }
    }

    private void RemoveExternalLauncher(ExternalLauncherEditorViewModel launcher)
    {
        CurrentDeviceExternalLaunchers.Remove(launcher);
    }

    private void RunExternalLauncher(string category, string path)
    {
        try
        {
            var resolvedPath = _pathResolver.ResolvePath(path);
            if (string.IsNullOrWhiteSpace(resolvedPath))
            {
                StatusMessage = $"{category} path is empty.";
                return;
            }

            if (!File.Exists(resolvedPath))
            {
                StatusMessage = $"{category} executable not found: {resolvedPath}";
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = resolvedPath,
                WorkingDirectory = Path.GetDirectoryName(resolvedPath) ?? AppContext.BaseDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Failed to run external launcher: {path}", ex);
            StatusMessage = $"{ex.Message} | Log: {LogPath}";
        }
    }

    private void AddSaveUnitForNewGame(SaveUnitType unitType)
    {
        var saveUnit = new AddGameSaveUnitEditorViewModel(
            AddGameSaveUnits.Count,
            unitType,
            string.Empty,
            _pathPickerService,
            RemoveAddGameSaveUnit,
            () => OnPropertyChanged(nameof(CanCreateGame)));
        AddGameSaveUnits.Add(saveUnit);
        OnPropertyChanged(nameof(CanCreateGame));
    }

    private void RemoveAddGameSaveUnit(AddGameSaveUnitEditorViewModel saveUnit)
    {
        AddGameSaveUnits.Remove(saveUnit);
        for (var index = 0; index < AddGameSaveUnits.Count; index++)
        {
            AddGameSaveUnits[index].SaveUnitId = index;
        }

        OnPropertyChanged(nameof(CanCreateGame));
    }

    private void ResetAddGameForm()
    {
        AddGameName = string.Empty;
        AddGameChineseName = string.Empty;
        AddGameNote = string.Empty;
        AddGamePath = string.Empty;
        AddGameSaveUnits.Clear();
        AddSaveUnitForNewGame(SaveUnitType.Folder);
        OnPropertyChanged(nameof(CanCreateGame));
    }

    private void OpenPath(string path)
    {
        try
        {
            var target = path;
            if (string.IsNullOrWhiteSpace(target))
            {
                return;
            }

            if (File.Exists(target))
            {
                target = Path.GetDirectoryName(target) ?? target;
            }

            if (!Directory.Exists(target))
            {
                StatusMessage = $"Directory not found: {target}";
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Failed to open path: {path}", ex);
            StatusMessage = $"{ex.Message} | Log: {LogPath}";
        }
    }

    private async Task RefreshSelectedGameCloudStatusAsync(bool forceReload)
    {
        if (!TryGetSelectedCloudContext(out var game, out _, out var snapshot, out var cloudSettings))
        {
            return;
        }
        AppLogger.Info(
            $"UI refresh-cloud-status: game={game.Name}, forceReload={forceReload}, device={snapshot.CurrentDevice.DeviceName}[{snapshot.CurrentDevice.DeviceId}], endpoint={cloudSettings.Backend.Endpoint}, bucket={cloudSettings.Backend.Bucket}, root={cloudSettings.RootPath}");

        if (!forceReload && !string.Equals(SelectedGameCloudState, "Checking cloud status...", StringComparison.Ordinal))
        {
            SelectedGameCloudState = "Checking cloud status...";
        }

        var status = await _cloudSyncService.GetGameCurrentStatusAsync(game, snapshot.CurrentDevice, cloudSettings);
        var backups = await _cloudSyncService.ListGameBackupsAsync(game, snapshot.CurrentDevice, cloudSettings);
        if (SelectedGame?.Name != game.Name) return;
        SelectedGameCloudAvailable = status.IsAvailable;
        SelectedGameCloudState = status.IsAvailable
            ? $"Cloud backups across devices: {status.BackupCount}, current device head: {status.CurrentHead ?? "not found"}"
            : "Cloud backups: 0";

        CloudBackups.Clear();
        foreach (var backup in backups)
        {
            CloudBackups.Add(new CloudBackupItemViewModel(backup, ResolveDeviceName(backup.DeviceId)));
        }

        SelectedCloudBackup = CloudBackups.FirstOrDefault(item => item.IsCurrentDeviceHead)
                              ?? CloudBackups.FirstOrDefault(item => item.IsDeviceHead)
                              ?? CloudBackups.FirstOrDefault();

        var listItem = Games.FirstOrDefault(item => string.Equals(item.Name, status.GameName, StringComparison.Ordinal));
        listItem?.SetCloudStatus(status);
    }

    private static string GetCloudBackupZipDownloadPath(string gameName, string backupDate)
    {
        var safeGameName = SanitizeFileName(gameName);
        var safeBackupDate = SanitizeFileName(backupDate);
        return Path.Combine(AppContext.BaseDirectory, "save_data", safeGameName, $"{safeBackupDate}.zip");
    }

    private static string SanitizeFileName(string value)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var chars = value
            .Select(character => invalidChars.Contains(character) ? '_' : character)
            .ToArray();
        var result = new string(chars).Trim();
        return string.IsNullOrWhiteSpace(result) ? "_" : result;
    }

    private bool TryGetSelectedCloudContext(
        out GameSnapshot game,
        out ManagerConfig config,
        out AppSnapshot snapshot,
        out CloudSettings cloudSettings)
    {
        game = default!;
        config = _currentConfig!;
        snapshot = _currentSnapshot!;
        cloudSettings = config?.Settings.CloudSettings ?? new CloudSettings();

        if (!TryGetCloudContext(out config, out snapshot, out cloudSettings))
        {
            return false;
        }

        if (SelectedGame is null)
        {
            StatusMessage = "No game is selected.";
            return false;
        }

        game = snapshot.Games.FirstOrDefault(item => string.Equals(item.Name, SelectedGame.Name, StringComparison.Ordinal))!;
        if (game is null)
        {
            StatusMessage = $"Game not found: {SelectedGame.Name}";
            return false;
        }

        return true;
    }

    private bool TryGetCloudContext(
        out ManagerConfig config,
        out AppSnapshot snapshot,
        out CloudSettings cloudSettings)
    {
        config = _currentConfig!;
        snapshot = _currentSnapshot!;
        cloudSettings = config?.Settings.CloudSettings ?? new CloudSettings();

        if (_currentConfig is null || _currentSnapshot is null)
        {
            StatusMessage = "Configuration is not loaded yet.";
            return false;
        }

        if (!CloudEnabled)
        {
            StatusMessage = "Cloud backend is not configured.";
            return false;
        }

        config = _currentConfig;
        snapshot = _currentSnapshot;
        cloudSettings = _currentConfig.Settings.CloudSettings;
        return true;
    }

    private async Task RunBusyAsync(string busyMessage, Func<Task> action)
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            StatusMessage = busyMessage;
            await action();
        }
        catch (Exception ex)
        {
            AppLogger.Error($"UI operation failed: {busyMessage}", ex);
            StatusMessage = $"{ex.Message} | Log: {LogPath}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string ResolveDeviceName(string deviceId)
    {
        if (_currentSnapshot?.Devices.TryGetValue(deviceId, out var device) == true && !string.IsNullOrWhiteSpace(device.Name))
        {
            return device.Name;
        }

        return deviceId;
    }

    private static bool IsCloudConfigured(CloudSettings cloudSettings)
    {
        return string.Equals(cloudSettings.Backend.Type, "S3", StringComparison.OrdinalIgnoreCase) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.Endpoint) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.Bucket) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.AccessKeyId) &&
               !string.IsNullOrWhiteSpace(cloudSettings.Backend.SecretAccessKey);
    }

    private void ApplyCloudSettingsToForm(CloudSettings cloudSettings)
    {
        S3RootPath = cloudSettings.RootPath;
        S3Endpoint = cloudSettings.Backend.Endpoint;
        S3Bucket = cloudSettings.Backend.Bucket;
        S3Region = cloudSettings.Backend.Region;
        S3AccessKeyId = cloudSettings.Backend.AccessKeyId;
        S3SecretAccessKey = cloudSettings.Backend.SecretAccessKey;
        S3MaxConcurrency = cloudSettings.MaxConcurrency <= 0 ? "1" : cloudSettings.MaxConcurrency.ToString();
        S3AutoSyncInterval = cloudSettings.AutoSyncInterval < 0 ? "0" : cloudSettings.AutoSyncInterval.ToString();
        S3AlwaysSync = cloudSettings.AlwaysSync;
        S3SettingsSummary = IsCloudConfigured(cloudSettings)
            ? $"S3 target: {cloudSettings.Backend.Bucket}/{CloudStoragePathHelper.NormalizeRootPath(cloudSettings.RootPath)}"
            : "S3 backend is not fully configured.";
    }
}

public sealed partial class GameListItemViewModel : ObservableObject
{
    public GameListItemViewModel(string name, string chineseName, string note, bool cloudSyncEnabled)
    {
        Name = name;
        ChineseName = chineseName ?? string.Empty;
        CloudSyncEnabled = cloudSyncEnabled;
        DisplayName = name;
        Note = (note ?? string.Empty).Trim();
        HasNote = GameDisplayNames.HasNote(Note);
    }

    [ObservableProperty]
    private bool _isFavorite;

    [ObservableProperty]
    private bool _cloudSaveAvailable;

    [ObservableProperty]
    private string _cloudBadge = "Cloud: ?";

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private string _note = string.Empty;

    [ObservableProperty]
    private bool _hasNote;

    public string Name { get; }

    public string ChineseName { get; }

    public bool CloudSyncEnabled { get; }

    public void RefreshDisplayName(string? language)
    {
        DisplayName = GameDisplayNames.Resolve(Name, ChineseName, language);
    }

    public void SetCloudStatus(GameCloudStatus status)
    {
        CloudSaveAvailable = status.IsAvailable;
        CloudBadge = status.IsAvailable ? "Cloud: Ready" : "Cloud: Empty";
    }
}

public sealed partial class AddGameSaveUnitEditorViewModel : ObservableObject
{
    private readonly IPathPickerService _pathPickerService;
    private readonly Action<AddGameSaveUnitEditorViewModel> _remove;
    private readonly Action _pathChanged;

    public AddGameSaveUnitEditorViewModel(
        int saveUnitId,
        SaveUnitType unitType,
        string path,
        IPathPickerService pathPickerService,
        Action<AddGameSaveUnitEditorViewModel> remove,
        Action pathChanged)
    {
        SaveUnitId = saveUnitId;
        UnitType = unitType;
        this.path = path;
        _pathPickerService = pathPickerService;
        _remove = remove;
        _pathChanged = pathChanged;
        ChoosePathCommand = new AsyncRelayCommand(ChoosePathAsync);
        RemoveCommand = new RelayCommand(() => _remove(this));
    }

    [ObservableProperty]
    private int _saveUnitId;

    public SaveUnitType UnitType { get; }

    public string UnitTypeText => UnitType switch
    {
        SaveUnitType.Folder => "Folder",
        SaveUnitType.File => "File",
        SaveUnitType.WinRegistry => "WinRegistry",
        _ => UnitType.ToString()
    };

    public string PathWatermark => UnitType switch
    {
        SaveUnitType.WinRegistry => @"HKEY_CURRENT_USER\Software\GameName",
        SaveUnitType.Zip => @"<home>\Downloads\GameSave.zip",
        SaveUnitType.File => @"<winLocalAppData>\GameName\save.dat",
        _ => @"<home>\Saved Games\GameName"
    };

    public bool IsFolder => UnitType == SaveUnitType.Folder;

    public bool CanChoosePath => UnitType != SaveUnitType.WinRegistry;

    public IAsyncRelayCommand ChoosePathCommand { get; }

    public IRelayCommand RemoveCommand { get; }

    [ObservableProperty]
    private string path;

    /// <summary>Semicolon- or comma-separated exclusion patterns for this unit.</summary>
    [ObservableProperty]
    private string excludePatterns = string.Empty;

    /// <summary>Folder units only: sync the folder's contents and ignore its own name.</summary>
    [ObservableProperty]
    private bool contentsOnly;

    [ObservableProperty]
    private bool deleteBeforeApply;

    partial void OnPathChanged(string value)
    {
        _pathChanged();
    }

    private async Task ChoosePathAsync()
    {
        if (!CanChoosePath)
        {
            return;
        }

        var selectedPath = await _pathPickerService.PickSavePathAsync(UnitType, Path);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        Path = selectedPath;
    }
}

public sealed partial class CurrentSavePathEditorViewModel : ObservableObject
{
    private readonly IPathPickerService _pathPickerService;
    private readonly Func<Task> _savePathsAsync;

    public CurrentSavePathEditorViewModel(
        int saveUnitId,
        SaveUnitType unitType,
        string path,
        string excludePatterns,
        bool contentsOnly,
        bool deleteBeforeApply,
        Action<string> openPath,
        IPathPickerService pathPickerService,
        Func<Task> savePathsAsync)
    {
        SaveUnitId = saveUnitId;
        UnitType = unitType;
        this.path = path;
        this.excludePatterns = excludePatterns;
        this.contentsOnly = contentsOnly;
        this.deleteBeforeApply = deleteBeforeApply;
        _pathPickerService = pathPickerService;
        _savePathsAsync = savePathsAsync;
        OpenPathCommand = new RelayCommand(() => openPath(Path));
        ChoosePathCommand = new AsyncRelayCommand(ChoosePathAsync);
    }

    public int SaveUnitId { get; }

    public SaveUnitType UnitType { get; }

    public bool IsFolder => UnitType == SaveUnitType.Folder;

    public IRelayCommand OpenPathCommand { get; }

    public IAsyncRelayCommand ChoosePathCommand { get; }

    [ObservableProperty]
    private string path;

    /// <summary>Semicolon- or comma-separated exclusion patterns, e.g. <c>settings*; Prefs.dict</c>.</summary>
    [ObservableProperty]
    private string excludePatterns;

    /// <summary>Folder units only: sync the folder's contents and ignore its own name.</summary>
    [ObservableProperty]
    private bool contentsOnly;

    [ObservableProperty]
    private bool deleteBeforeApply;

    private async Task ChoosePathAsync()
    {
        var selectedPath = await _pathPickerService.PickSavePathAsync(UnitType, Path);
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return;
        }

        Path = selectedPath;
        await _savePathsAsync();
    }
}

public sealed partial class ExternalLauncherEditorViewModel : ObservableObject
{
    private readonly IPathPickerService _pathPickerService;
    private readonly Action<string, string> _runLauncher;
    private readonly Action<ExternalLauncherEditorViewModel> _remove;

    public ExternalLauncherEditorViewModel(
        ExternalLauncherDefinition? definition,
        string category,
        string path,
        IPathPickerService pathPickerService,
        Action<string, string> runLauncher,
        Action<ExternalLauncherEditorViewModel> remove)
    {
        Definition = definition;
        this.category = category;
        this.path = path;
        _pathPickerService = pathPickerService;
        _runLauncher = runLauncher;
        _remove = remove;
        ChoosePathCommand = new AsyncRelayCommand(ChoosePathAsync);
        RunCommand = new RelayCommand(() => _runLauncher(Category, Path));
        RemoveCommand = new RelayCommand(() => _remove(this));
    }

    public ExternalLauncherDefinition? Definition { get; set; }

    public IAsyncRelayCommand ChoosePathCommand { get; }

    public IRelayCommand RunCommand { get; }

    public IRelayCommand RemoveCommand { get; }

    [ObservableProperty]
    private string category;

    [ObservableProperty]
    private string path;

    private async Task ChoosePathAsync()
    {
        var selectedPath = await _pathPickerService.PickGameExecutablePathAsync(Path);
        if (!string.IsNullOrWhiteSpace(selectedPath))
        {
            Path = selectedPath;
        }
    }
}

public sealed class CloudBackupItemViewModel
{
    public CloudBackupItemViewModel(CloudGameBackup backup, string deviceName)
    {
        Date = backup.Date;
        Describe = backup.Describe ?? string.Empty;
        Path = backup.Path;
        DeviceId = backup.DeviceId;
        DeviceName = deviceName;
        Parent = backup.Parent ?? "-";
        SizeText = FormatSize(backup.Size);
        IsCurrentDeviceHead = backup.IsCurrentDeviceHead;
        IsDeviceHead = backup.IsDeviceHead;
        Summary = string.IsNullOrWhiteSpace(deviceName)
            ? $"{Date} | {SizeText} | device: {DeviceId}"
            : $"{Date} | {SizeText} | {deviceName}";
        HeadBadge = backup.IsCurrentDeviceHead
            ? "Current Device Head"
            : backup.IsDeviceHead
                ? "Device Head"
                : string.Empty;
    }

    public string Date { get; }

    public string Describe { get; }

    public string Path { get; }

    public string DeviceId { get; }

    public string DeviceName { get; }

    public string Parent { get; }

    public string SizeText { get; }

    public bool IsCurrentDeviceHead { get; }

    public bool IsDeviceHead { get; }

    public string Summary { get; }

    public string HeadBadge { get; }

    private static string FormatSize(long size)
    {
        if (size < 1024)
        {
            return $"{size} B";
        }

        if (size < 1024 * 1024)
        {
            return $"{size / 1024d:0.0} KB";
        }

        return $"{size / 1024d / 1024d:0.0} MB";
    }
}

public sealed class LocalBackupItemViewModel
{
    public LocalBackupItemViewModel(LocalGameBackup backup, string deviceName)
    {
        Date = backup.Date;
        Describe = backup.Describe ?? string.Empty;
        Path = backup.Path;
        DeviceId = backup.DeviceId;
        DeviceName = deviceName;
        Parent = backup.Parent ?? "-";
        SizeText = FormatSize(backup.Size);
        IsCurrentDeviceHead = backup.IsCurrentDeviceHead;
        IsDeviceHead = backup.IsDeviceHead;
        Summary = string.IsNullOrWhiteSpace(deviceName)
            ? $"{Date} | {SizeText} | device: {DeviceId}"
            : $"{Date} | {SizeText} | {deviceName}";
        HeadBadge = backup.IsCurrentDeviceHead
            ? "Current Device Head"
            : backup.IsDeviceHead
                ? "Device Head"
                : string.Empty;
    }

    public string Date { get; }

    public string Describe { get; }

    public string Path { get; }

    public string DeviceId { get; }

    public string DeviceName { get; }

    public string Parent { get; }

    public string SizeText { get; }

    public bool IsCurrentDeviceHead { get; }

    public bool IsDeviceHead { get; }

    public string Summary { get; }

    public string HeadBadge { get; }

    private static string FormatSize(long size)
    {
        if (size < 1024)
        {
            return $"{size} B";
        }

        if (size < 1024 * 1024)
        {
            return $"{size / 1024d:0.0} KB";
        }

        return $"{size / 1024d / 1024d:0.0} MB";
    }
}
