using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Avalonia.Views;

public sealed class DmcTrainerWindow : Window
{
    private readonly Func<string> _gamePathProvider;
    private readonly bool _english;
    private readonly TextBlock _status = new() { Name = "TrainerStatus", TextWrapping = TextWrapping.Wrap };
    private readonly Button _attach;
    private readonly Dictionary<string, Button> _buttons = [];
    private readonly Button _saveLocation = new();
    private readonly Button _teleport = new();
    private readonly Button _undoTeleport = new();
    private readonly Button _superJump = new();
    private readonly Button _slowPlayer = new();
    private readonly Button _normalPlayer = new();
    private readonly Button _fastPlayer = new();
    private readonly Button _bulletTime = new();
    private readonly Button _airJumps = new();
    private readonly Button _lowGravity = new();
    private readonly Button _enemySlow = new();
    private readonly NumericUpDown _redAmount = new() { Minimum = 0, Maximum = 999999, Value = 999999, Increment = 1, MinWidth = 150, MinHeight = 46, FormatString = "N0" };
    private readonly Button _readRed = new();
    private readonly Button _setRed = new();
    private readonly NumericUpDown _skillAmount = new() { Minimum = 0, Maximum = 999999, Value = 999, Increment = 1, MinWidth = 150, MinHeight = 46, FormatString = "N0" };
    private readonly Button _readSkill = new();
    private readonly Button _setSkill = new();
    private readonly NumericUpDown _goldAmount = new() { Minimum = 0, Maximum = 999, Value = 3, MinWidth = 100, MinHeight = 46, FormatString = "N0" };
    private readonly NumericUpDown _specialGoldAmount = new() { Minimum = 0, Maximum = 999, Value = 3, MinWidth = 100, MinHeight = 46, FormatString = "N0" };
    private readonly Button _readGold = new();
    private readonly Button _setGold = new();
    private readonly Button _readSpecialGold = new();
    private readonly Button _setSpecialGold = new();
    private readonly Button _goldCapacity = new();
    private readonly Dictionary<DmcKeyType, (NumericUpDown Amount, Button Read, Button Set)> _keyRows = [];
    private readonly Dictionary<DmcItemType, (NumericUpDown Amount, Button Read, Button Set)> _itemRows = [];
    private readonly List<Button> _amountAdjusters = [];
    private DmcGameTrainer? _trainer;
    private bool _busy;
    private readonly DispatcherTimer _enemyErrorTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private string? _reportedEnemyError;
    private bool _reportedGameExit;

    public DmcTrainerWindow(string gamePath, bool english) : this(() => gamePath, english) { }

    public DmcTrainerWindow(Func<string> gamePathProvider, bool english)
    {
        _gamePathProvider = gamePathProvider ?? throw new ArgumentNullException(nameof(gamePathProvider));
        _english = english;
        Title = T("DmC 修改器", "DmC Trainer");
        Width = 620; Height = 620; MinWidth = 340; MinHeight = 350;
        var content = new StackPanel { Spacing = 12, Margin = new Thickness(18) };
        content.Children.Add(new TextBlock { Text = Title, FontSize = 22, FontWeight = FontWeight.Bold });
        content.Children.Add(new TextBlock { Text = T("先启动游戏，再连接游戏。点击功能可开启或关闭；关闭面板时尝试恢复开关类修改和速度。数量修改和位置操作会保留在游戏中。一击必杀会自动启用无限生命；切换角色类型后请关闭并重新开启。", "Start the game, then connect. Tap a feature to turn it on or off. Closing this panel attempts to restore toggles and speed; amount and position changes remain in the game. One-hit kills also enables infinite health; turn it off and on after changing character type."), TextWrapping = TextWrapping.Wrap });
        _attach = new Button { Content = T("连接游戏", "Connect to game"), MinHeight = 46, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        _attach.Click += async (_, _) => await AttachAsync();
        content.Children.Add(_attach);
        _status.Text = T("尚未连接游戏。", "Not connected to the game.");
        content.Children.Add(new TextBlock { Text = T("红魂数量", "Red orbs"), FontWeight = FontWeight.SemiBold });
        var redActions = new WrapPanel();
        _redAmount.Margin = new Thickness(0, 0, 8, 8);
        _readRed.Content = T("读取", "Read");
        _setRed.Content = T("设置数量", "Set amount");
        _readRed.Click += async (_, _) => await RedActionAsync(false);
        _setRed.Click += async (_, _) => await RedActionAsync(true);
        redActions.Children.Add(_redAmount);
        AddAmountAdjusters(redActions, _redAmount);
        foreach (var button in new[] { _readRed, _setRed }) { button.MinHeight = 46; button.Margin = new Thickness(0, 0, 8, 8); redActions.Children.Add(button); }
        content.Children.Add(redActions);
        content.Children.Add(new TextBlock { Text = T("无限红魂与无限消耗品针对当前计数器；换关后如果不生效，请关闭后重新开启。", "Infinite red orbs and items target current counters; turn them off and on again if they stop working after a level change."), TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = T("可用技能点（待游戏内验证）", "Available upgrade points (not yet verified in game)"), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        var skillActions = new WrapPanel();
        _skillAmount.Margin = new Thickness(0, 0, 8, 8);
        _readSkill.Content = T("读取", "Read");
        _setSkill.Content = T("设置数量（待验证）", "Set amount (unverified)");
        _readSkill.Click += async (_, _) => await SkillActionAsync(false);
        _setSkill.Click += async (_, _) => await SkillActionAsync(true);
        skillActions.Children.Add(_skillAmount);
        AddAmountAdjusters(skillActions, _skillAmount);
        foreach (var button in new[] { _readSkill, _setSkill }) { button.MinHeight = 46; button.Margin = new Thickness(0, 0, 8, 8); skillActions.Children.Add(button); }
        content.Children.Add(skillActions);
        content.Children.Add(new TextBlock { Text = T("减少到经验所得点数以下时会使用负的额外点数；该方式的保存和后续升级效果尚未验证。", "Reducing below earned experience points uses a negative bonus; saving and later upgrades are not yet verified."), TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = T("无限技能点会尝试追加点数，关闭时同步统计；关闭后点数保留。请在退出游戏前关闭，并先关闭再设置自定义数量。", "Infinite points attempts to add points and synchronizes statistics when turned off. Added points remain; turn it off before exiting the game or setting a custom amount."), TextWrapping = TextWrapping.Wrap });
        AddGoldRow(content, T("金魔魂石（待游戏内验证）", "Gold orbs (not yet verified in game)"), _goldAmount, _readGold, _setGold, false);
        _goldCapacity.MinHeight = 46;
        _goldCapacity.HorizontalAlignment = HorizontalAlignment.Stretch;
        _goldCapacity.Click += async (_, _) => await GoldCapacityAsync();
        content.Children.Add(_goldCapacity);
        AddGoldRow(content, T("特殊金魔魂石（待游戏内验证）", "Special gold orbs (not yet verified in game)"), _specialGoldAmount, _readSpecialGold, _setSpecialGold, true);
        content.Children.Add(new TextBlock { Text = T("钥匙数量（待游戏内验证）", "Keys (not yet verified in game)"), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        AddKeyRow(content, DmcKeyType.Bronze, T("铜钥匙", "Bronze key"));
        AddKeyRow(content, DmcKeyType.Silver, T("银钥匙", "Silver key"));
        AddKeyRow(content, DmcKeyType.Gold, T("金钥匙", "Gold key"));
        AddKeyRow(content, DmcKeyType.Ivory, T("象牙钥匙", "Ivory key"));
        content.Children.Add(new TextBlock { Text = T("宝珠碎片与消耗品（待游戏内验证）", "Orb fragments and items (not yet verified in game)"), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = T("生命之星、魔力之星和普通金魔魂石可能被游戏恢复的消耗品记录覆盖；修改后请在游戏中保存并核对。", "Vital stars, devil stars and regular gold orbs may be overwritten when the game restores consumables. Save and verify in game."), TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = T("游戏默认每 4 个碎片对应 1 颗宝珠。直接设置只改计数，不会主动触发拾取或兑换；请在游戏中核对。", "By default, 4 fragments correspond to 1 orb. Setting a count does not trigger pickup or conversion; verify in game."), TextWrapping = TextWrapping.Wrap });
        AddItemRow(content, DmcItemType.BlueOrbFragment, T("蓝宝珠碎片", "Blue orb fragment"));
        AddItemRow(content, DmcItemType.PurpleOrbFragment, T("紫宝珠碎片", "Purple orb fragment"));
        AddItemRow(content, DmcItemType.SmallVitalStar, T("小生命之星", "Small vital star"));
        AddItemRow(content, DmcItemType.LargeVitalStar, T("大生命之星", "Large vital star"));
        AddItemRow(content, DmcItemType.SmallDevilStar, T("小魔力之星", "Small devil star"));
        AddItemRow(content, DmcItemType.LargeDevilStar, T("大魔力之星", "Large devil star"));
        content.Children.Add(new TextBlock { Text = T("主角速度（待游戏内验证）", "Player speed (not yet verified in game)"), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        var speedActions = new WrapPanel();
        _slowPlayer.Content = T("慢动作", "Slow");
        _normalPlayer.Content = T("正常速度", "Normal");
        _fastPlayer.Content = T("快速动作", "Fast");
        _slowPlayer.Click += async (_, _) => await PlayerSpeedAsync(0.3375f);
        _normalPlayer.Click += async (_, _) => await PlayerSpeedAsync(1f);
        _fastPlayer.Click += async (_, _) => await PlayerSpeedAsync(3f);
        foreach (var button in new[] { _slowPlayer, _normalPlayer, _fastPlayer }) { button.MinHeight = 46; button.Margin = new Thickness(0, 0, 8, 8); speedActions.Children.Add(button); }
        _bulletTime.MinHeight = 46;
        _bulletTime.Margin = new Thickness(0, 0, 8, 8);
        _bulletTime.Click += async (_, _) => await BulletTimeAsync();
        speedActions.Children.Add(_bulletTime);
        content.Children.Add(speedActions);
        var actions = new WrapPanel();
        (string id, string zh, string en)[] definitions = [
            ("skill_freeze", "无限技能点（待验证）", "Infinite upgrade points (unverified)"),
            ("health", "无限生命", "Infinite health"), ("sss", "即时 SSS 评价", "SSS rating"),
            ("score", "最大分数", "Maximum score"), ("red_orbs", "无限红魂（获得时生效）", "Infinite red orbs (on gain)"), ("items", "无限消耗品", "Infinite items"),
            ("devil_trigger", "无限魔化", "Infinite Devil Trigger"), ("mission_timer", "停止常规任务时间", "Freeze mission timer"),
            ("secret_timer", "停止小任务时间", "Freeze secret timer"), ("one_hit", "一击必杀", "One-hit kills")
        ];
        foreach (var (id, zh, en) in definitions)
        {
            var button = new Button { Tag = (id, T(zh, en)), MinHeight = 50, MinWidth = 170, Margin = new Thickness(0, 0, 8, 8), IsEnabled = false };
            button.Click += async (_, _) => await ToggleAsync(id);
            _buttons[id] = button;
            actions.Children.Add(button);
        }
        _airJumps.MinHeight = 50;
        _airJumps.MinWidth = 170;
        _airJumps.Margin = new Thickness(0, 0, 8, 8);
        _airJumps.Click += async (_, _) => await AirJumpsAsync();
        actions.Children.Add(_airJumps);
        _lowGravity.MinHeight = 50;
        _lowGravity.MinWidth = 170;
        _lowGravity.Margin = new Thickness(0, 0, 8, 8);
        _lowGravity.Click += async (_, _) => await LowGravityAsync();
        actions.Children.Add(_lowGravity);
        _enemySlow.MinHeight = 50;
        _enemySlow.MinWidth = 170;
        _enemySlow.Margin = new Thickness(0, 0, 8, 8);
        _enemySlow.Click += async (_, _) => await EnemySlowAsync();
        actions.Children.Add(_enemySlow);
        content.Children.Add(actions);
        content.Children.Add(new TextBlock { Text = T("位置传送", "Teleport"), FontWeight = FontWeight.SemiBold });
        var teleportActions = new WrapPanel();
        _saveLocation.Content = T("保存当前位置", "Save location");
        _teleport.Content = T("传送到保存位置", "Teleport to saved location");
        _undoTeleport.Content = T("撤销传送", "Undo teleport");
        _saveLocation.Click += async (_, _) => await PositionActionAsync("save");
        _teleport.Click += async (_, _) => await PositionActionAsync("teleport");
        _undoTeleport.Click += async (_, _) => await PositionActionAsync("undo");
        _superJump.Content = T("向上移动 600", "Move up 600");
        _superJump.Click += async (_, _) => await PositionActionAsync("jump");
        foreach (var button in new[] { _saveLocation, _teleport, _undoTeleport, _superJump })
        {
            button.MinHeight = 48; button.Margin = new Thickness(0, 0, 8, 8);
            teleportActions.Children.Add(button);
        }
        content.Children.Add(teleportActions);
        content.Children.Add(new TextBlock { Text = T("更多功能仍在开发中。", "More features are in development."), TextWrapping = TextWrapping.Wrap });
        var layout = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        var scroll = new ScrollViewer { Content = content };
        var statusPanel = new ScrollViewer
        {
            Content = _status,
            MaxHeight = 90,
            Padding = new Thickness(18, 8),
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };
        Grid.SetRow(statusPanel, 1);
        layout.Children.Add(scroll);
        layout.Children.Add(statusPanel);
        Content = layout;
        RefreshButtons();
        _enemyErrorTimer.Tick += (_, _) =>
        {
            if (_trainer is { IsAlive: false } && !_busy)
            {
                if (!_reportedGameExit)
                {
                    _reportedGameExit = true;
                    _status.Text = T("游戏已退出，请重新连接。", "The game has exited; reconnect to continue.");
                    RefreshButtons();
                }
                return;
            }
            if (_trainer?.IsAlive == true) _reportedGameExit = false;
            var error = _trainer?.EnemySlowError;
            if (error is not null && error != _reportedEnemyError)
            {
                _reportedEnemyError = error;
                _status.Text = T($"敌人慢动作扫描已停止：{error}", $"Enemy slow scan stopped: {error}");
            }
            else if (error is null) _reportedEnemyError = null;
        };
        _enemyErrorTimer.Start();
        Closed += (_, _) => _enemyErrorTimer.Stop();
        Closing += (_, e) =>
        {
            if (_busy) { e.Cancel = true; return; }
            try { _trainer?.Dispose(); }
            catch (Exception ex)
            {
                _trainer = null;
                _status.Text = ex.Message;
                RefreshButtons();
                e.Cancel = true;
                return;
            }
            _trainer = null;
        };
    }

    private string T(string zh, string en) => _english ? en : zh;

    private void AddGoldRow(StackPanel content, string label, NumericUpDown amount, Button read, Button set, bool special)
    {
        content.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        var row = new WrapPanel();
        amount.Margin = new Thickness(0, 0, 8, 8);
        read.Content = T("读取", "Read");
        set.Content = T("设置数量", "Set amount");
        read.Click += async (_, _) => await GoldActionAsync(special, false);
        set.Click += async (_, _) => await GoldActionAsync(special, true);
        row.Children.Add(amount);
        AddAmountAdjusters(row, amount);
        foreach (var button in new[] { read, set }) { button.MinHeight = 46; button.Margin = new Thickness(0, 0, 8, 8); row.Children.Add(button); }
        content.Children.Add(row);
    }

    private void AddKeyRow(StackPanel content, DmcKeyType type, string label)
    {
        var amount = new NumericUpDown { Minimum = 0, Maximum = 999, Value = 0, MinWidth = 100, MinHeight = 46, FormatString = "N0", Margin = new Thickness(0, 0, 8, 8) };
        var read = new Button { Content = T("读取", "Read"), MinHeight = 46, Margin = new Thickness(0, 0, 8, 8) };
        var set = new Button { Content = T("设置", "Set"), MinHeight = 46, Margin = new Thickness(0, 0, 8, 8) };
        _keyRows.Add(type, (amount, read, set));
        read.Click += async (_, _) => await KeyActionAsync(type, false);
        set.Click += async (_, _) => await KeyActionAsync(type, true);
        var row = new WrapPanel();
        row.Children.Add(new TextBlock { Text = label, MinWidth = 90, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 8) });
        row.Children.Add(amount); AddAmountAdjusters(row, amount); row.Children.Add(read); row.Children.Add(set);
        content.Children.Add(row);
    }

    private void AddItemRow(StackPanel content, DmcItemType type, string label)
    {
        var amount = new NumericUpDown { Minimum = 0, Maximum = 999, Value = 0, MinWidth = 100, MinHeight = 46, FormatString = "N0", Margin = new Thickness(0, 0, 8, 8) };
        var read = new Button { Content = T("读取", "Read"), MinHeight = 46, Margin = new Thickness(0, 0, 8, 8) };
        var set = new Button { Content = T("设置", "Set"), MinHeight = 46, Margin = new Thickness(0, 0, 8, 8) };
        _itemRows.Add(type, (amount, read, set));
        read.Click += async (_, _) => await ItemActionAsync(type, false);
        set.Click += async (_, _) => await ItemActionAsync(type, true);
        var row = new WrapPanel();
        row.Children.Add(new TextBlock { Text = label, MinWidth = 90, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 8) });
        row.Children.Add(amount); AddAmountAdjusters(row, amount); row.Children.Add(read); row.Children.Add(set);
        content.Children.Add(row);
    }

    private void AddAmountAdjusters(WrapPanel row, NumericUpDown amount)
    {
        var adjustments = new List<(string Label, decimal Delta, bool Maximum)>
        {
            ("−1", -1m, false), ("+1", 1m, false), ("−10", -10m, false), ("+10", 10m, false),
            ("−100", -100m, false), ("+100", 100m, false)
        };
        if (ReferenceEquals(amount, _redAmount))
        {
            adjustments.Add(("−1000", -1000m, false));
            adjustments.Add(("+1000", 1000m, false));
            adjustments.Add(("−10000", -10000m, false));
            adjustments.Add(("+10000", 10000m, false));
        }
        adjustments.Add((T("最大", "Max"), 0m, true));
        foreach (var (label, delta, setMaximum) in adjustments)
        {
            var button = new Button { Content = label, MinHeight = 46, MinWidth = 56, Margin = new Thickness(0, 0, 8, 8) };
            button.Click += (_, _) =>
            {
                var value = setMaximum ? amount.Maximum : Math.Clamp((amount.Value ?? 0m) + delta, amount.Minimum, amount.Maximum);
                amount.Value = value;
            };
            _amountAdjusters.Add(button);
            row.Children.Add(button);
        }
    }

    private async Task AttachAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            var gamePath = new EnvironmentTokenResolver().ResolvePath(_gamePathProvider());
            var previousTrainer = _trainer;
            _trainer = null;
            previousTrainer?.Dispose();
            _trainer = await Task.Run(() => DmcGameTrainer.Attach(gamePath));
            _reportedGameExit = false;
            _status.Text = T($"已连接游戏（进程 {_trainer.ProcessId}）。", $"Connected to game (process {_trainer.ProcessId}).");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task ToggleAsync(string id)
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            var enabled = !trainer.IsEnabled(id);
            await Task.Run(() => trainer.SetEnabled(id, enabled));
            _status.Text = id == "items" && enabled
                ? T($"无限消耗品已覆盖 {trainer.ConsumableTargetCount}/6 类；新种类出现后请关闭再开启。", $"Infinite items covers {trainer.ConsumableTargetCount}/6 types; turn it off and on after new types appear.")
                : T("修改已写入游戏内存。", "The game memory patch was applied.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task PositionActionAsync(string action)
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            await Task.Run(() =>
            {
                if (action == "save") trainer.SaveLocation();
                else if (action == "teleport") trainer.Teleport();
                else if (action == "jump") trainer.SuperJump();
                else trainer.UndoTeleport();
            });
            _status.Text = action switch
            {
                "save" => T("已保存当前位置。", "Location saved."),
                "teleport" => T("已传送到保存位置。", "Teleported to the saved location."),
                "jump" => T("已向上移动角色。", "Character moved upward."),
                _ => T("已撤销传送。", "Teleport undone.")
            };
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task RedActionAsync(bool write)
    {
        if (_busy || _trainer is null) return;
        var amount = _redAmount.Value;
        if (write && amount is null) { _status.Text = T("请输入红魂数量。", "Enter a red orb amount."); return; }
        if (write && (amount < 0 || amount > 999999 || decimal.Truncate(amount!.Value) != amount))
        { _status.Text = T("请输入 0 到 999999 之间的整数。", "Enter an integer between 0 and 999999."); return; }
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            if (write)
            {
                await Task.Run(() => trainer.SetRedOrbs(decimal.ToUInt32(amount!.Value)));
                _status.Text = T("红魂数量已设置；重新打开商店可刷新显示。", "Red orbs set; reopen the shop to refresh the display.");
            }
            else
            {
                _redAmount.Value = await Task.Run(trainer.ReadRedOrbs);
                _status.Text = T("已读取红魂数量。", "Red orb amount read.");
            }
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task SkillActionAsync(bool write)
    {
        if (_busy || _trainer is null) return;
        var amount = _skillAmount.Value;
        if (write && (amount is null || amount < 0 || amount > 999999 || decimal.Truncate(amount.Value) != amount))
        { _status.Text = T("请输入 0 到 999999 之间的整数。", "Enter an integer between 0 and 999999."); return; }
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            if (write)
            {
                await Task.Run(() => trainer.SetSkillPoints(decimal.ToInt32(amount!.Value)));
                _status.Text = T("技能点已写入；请在游戏中核对数量和保存结果。", "Points written; verify the amount and save in the game.");
            }
            else
            {
                _skillAmount.Value = await Task.Run(trainer.ReadSkillPoints);
                _status.Text = T("已读取可用技能点。", "Available upgrade points read.");
            }
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task GoldActionAsync(bool special, bool write)
    {
        if (_busy || _trainer is null) return;
        var control = special ? _specialGoldAmount : _goldAmount;
        var amount = control.Value;
        if (write && (amount is null || amount < 0 || amount > 999 || decimal.Truncate(amount.Value) != amount))
        { _status.Text = T("请输入 0 到 999 之间的整数。", "Enter an integer between 0 and 999."); return; }
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            if (write)
            {
                await Task.Run(() => { if (special) trainer.SetSpecialGoldOrbs(decimal.ToUInt32(amount!.Value)); else trainer.SetGoldOrbs(decimal.ToUInt32(amount!.Value)); });
                _status.Text = T("金魔魂石已写入；超过游戏默认上限的数量可能被限制，请重新打开商店核对。", "Gold orbs written; amounts over the game's default limit may be capped. Reopen the shop to verify.");
            }
            else
            {
                control.Value = await Task.Run(() => special ? trainer.ReadSpecialGoldOrbs() : trainer.ReadGoldOrbs());
                _status.Text = T("已读取金魔魂石数量。", "Gold orb amount read.");
            }
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task PlayerSpeedAsync(float multiplier)
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            await Task.Run(() => trainer.SetPlayerSpeed(multiplier));
            _status.Text = T("主角速度已写入；请在游戏中核对效果。", "Player speed written; verify the effect in game.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task KeyActionAsync(DmcKeyType type, bool write)
    {
        if (_busy || _trainer is null) return;
        var control = _keyRows[type].Amount;
        var amount = control.Value;
        if (write && (amount is null || amount < 0 || amount > 999 || decimal.Truncate(amount.Value) != amount))
        { _status.Text = T("请输入 0 到 999 之间的整数。", "Enter an integer between 0 and 999."); return; }
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            if (write)
            {
                await Task.Run(() => trainer.SetKeyCount(type, decimal.ToUInt32(amount!.Value)));
                _status.Text = T("钥匙数量已写入；请在游戏中核对显示和保存结果。", "Key count written; verify display and saving in game.");
            }
            else
            {
                control.Value = await Task.Run(() => trainer.ReadKeyCount(type));
                _status.Text = T("已读取钥匙数量。", "Key count read.");
            }
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task ItemActionAsync(DmcItemType type, bool write)
    {
        if (_busy || _trainer is null) return;
        var control = _itemRows[type].Amount;
        var amount = control.Value;
        if (write && (amount is null || amount < 0 || amount > 999 || decimal.Truncate(amount.Value) != amount))
        { _status.Text = T("请输入 0 到 999 之间的整数。", "Enter an integer between 0 and 999."); return; }
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            if (write)
            {
                await Task.Run(() => trainer.SetItemCount(type, decimal.ToUInt32(amount!.Value)));
                _status.Text = T("道具数量已写入；请在游戏中核对显示和保存结果。", "Item count written; verify display and saving in game.");
            }
            else
            {
                control.Value = await Task.Run(() => trainer.ReadItemCount(type));
                _status.Text = T("已读取道具数量。", "Item count read.");
            }
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task GoldCapacityAsync()
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            await Task.Run(() => trainer.SetGoldCapacityEnabled(!trainer.GoldCapacityEnabled));
            _status.Text = T("库存上限已更新；请在游戏中核对效果。", "Inventory limit updated; verify the effect in game.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task EnemySlowAsync()
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            await Task.Run(() => trainer.SetEnemySlowEnabled(!trainer.EnemySlowEnabled));
            _status.Text = T("敌人速度开关已更新；请在游戏中验证效果。", "Enemy speed toggle updated; verify the effect in game.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task LowGravityAsync()
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            await Task.Run(() => trainer.SetLowGravityEnabled(!trainer.LowGravityEnabled));
            _status.Text = T("低重力参数已更新；请在游戏中验证效果。", "Low-gravity parameters updated; verify in game.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task AirJumpsAsync()
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            await Task.Run(() => trainer.SetAirJumpsEnabled(!trainer.AirJumpsEnabled));
            _status.Text = T("跳跃次数上限已更新；请在游戏中验证效果。", "Jump limit updated; verify the effect in game.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task BulletTimeAsync()
    {
        if (_busy || _trainer is null) return;
        SetBusy(true);
        try
        {
            var trainer = _trainer;
            await Task.Run(() => trainer.SetBulletTime(!trainer.BulletTimeEnabled));
            _status.Text = T("世界速度已修改；请在游戏中核对效果。", "World speed changed; verify the effect in game.");
        }
        catch (Exception ex) { _status.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _attach.IsEnabled = !busy;
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        var connected = _trainer?.IsAlive == true;
        foreach (var button in _amountAdjusters) button.IsEnabled = connected && !_busy;
        _redAmount.IsEnabled = _readRed.IsEnabled = _setRed.IsEnabled = connected && !_busy;
        _skillAmount.IsEnabled = _readSkill.IsEnabled = _setSkill.IsEnabled = connected && !_busy;
        _goldAmount.IsEnabled = _readGold.IsEnabled = _setGold.IsEnabled = connected && !_busy;
        _specialGoldAmount.IsEnabled = _readSpecialGold.IsEnabled = _setSpecialGold.IsEnabled = connected && !_busy;
        _goldCapacity.Content = T($"黄金宝珠库存上限 999（待验证） · {(_trainer?.GoldCapacityEnabled == true ? "已开" : "已关")}", $"Gold orb limit 999 (unverified) · {(_trainer?.GoldCapacityEnabled == true ? "On" : "Off")}");
        _goldCapacity.IsEnabled = connected && !_busy;
        foreach (var (_, row) in _keyRows) row.Amount.IsEnabled = row.Read.IsEnabled = row.Set.IsEnabled = connected && !_busy;
        foreach (var (_, row) in _itemRows) row.Amount.IsEnabled = row.Read.IsEnabled = row.Set.IsEnabled = connected && !_busy;
        _slowPlayer.IsEnabled = _normalPlayer.IsEnabled = _fastPlayer.IsEnabled = connected && !_busy;
        _bulletTime.Content = T($"子弹时间（待验证） · {(_trainer?.BulletTimeEnabled == true ? "已开" : "已关")}", $"Bullet time (unverified) · {(_trainer?.BulletTimeEnabled == true ? "On" : "Off")}");
        _bulletTime.IsEnabled = connected && !_busy;
        _airJumps.Content = T($"空中跳跃次数上限（待验证） · {(_trainer?.AirJumpsEnabled == true ? "已开" : "已关")}", $"Air jump limit (unverified) · {(_trainer?.AirJumpsEnabled == true ? "On" : "Off")}");
        _airJumps.IsEnabled = connected && !_busy;
        _lowGravity.Content = T($"低重力跳跃（待验证） · {(_trainer?.LowGravityEnabled == true ? "已开" : "已关")}", $"Low-gravity jump (unverified) · {(_trainer?.LowGravityEnabled == true ? "On" : "Off")}");
        _lowGravity.IsEnabled = connected && !_busy;
        _enemySlow.Content = T($"敌人慢动作（待验证） · {(_trainer?.EnemySlowEnabled == true ? "已开" : "已关")}", $"Slow enemies (unverified) · {(_trainer?.EnemySlowEnabled == true ? "On" : "Off")}");
        _enemySlow.IsEnabled = connected && !_busy;
        _saveLocation.IsEnabled = connected && !_busy;
        _superJump.IsEnabled = connected && !_busy;
        _teleport.IsEnabled = connected && !_busy && _trainer!.HasSavedLocation;
        _undoTeleport.IsEnabled = connected && !_busy && _trainer!.CanUndoTeleport;
        foreach (var (id, button) in _buttons)
        {
            var (_, name) = ((string, string))button.Tag!;
            var enabled = connected && _trainer!.IsEnabled(id);
            button.Content = $"{name}  ·  {T(enabled ? "已开" : "已关", enabled ? "On" : "Off")}";
            button.IsEnabled = connected && !_busy;
        }
    }
}

