using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.Themes.Fluent;
using EflayGameSaveManager.Avalonia.Views;
using EflayGameSaveManager.Avalonia.ViewModels;
using Xunit;

namespace EflayGameSaveManager.Avalonia.Tests;

public sealed class DmcTrainerWindowTests
{
    [Fact]
    public void HandheldWindowShowsDisabledTrainerActionsBeforeConnection()
    {
        AppBuilder.Configure<Application>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        foreach (var (english, labels, connect) in new[]
        {
            (false, new[] { "无限技能点", "空中跳跃次数上限", "低重力跳跃", "敌人慢动作" }, "连接游戏"),
            (true, new[] { "Infinite upgrade points", "Air jump limit", "Low-gravity jump", "Slow enemies" }, "Connect to game")
        })
        {
            var window = new DmcTrainerWindow("not-a-game.exe", english) { Width = 340, Height = 350 };
            try
            {
                window.Show();
                var buttons = window.GetLogicalDescendants().OfType<Button>().ToArray();
                var layout = Assert.IsType<Grid>(window.Content);
                var scroll = Assert.IsType<ScrollViewer>(layout.Children[0]);
                var statusPanel = Assert.IsType<ScrollViewer>(layout.Children[1]);
                var status = Assert.IsType<TextBlock>(statusPanel.Content);
                Assert.True(scroll.Extent.Height > scroll.Viewport.Height, "Trainer content should scroll on a small screen.");
                scroll.Offset = new Vector(0, scroll.Extent.Height - scroll.Viewport.Height);
                Dispatcher.UIThread.RunJobs();
                Assert.True(scroll.Offset.Y > 0, "Trainer could not scroll to the bottom.");
                Assert.Equal(english ? "Not connected to the game." : "尚未连接游戏。", status.Text);
                var statusPosition = status.TranslatePoint(new Point(0, 0), window);
                Assert.NotNull(statusPosition);
                Assert.InRange(statusPosition.Value.Y, 0, window.Bounds.Height - status.Bounds.Height);
                Assert.True(statusPanel.Bounds.Height > 0 && statusPanel.Bounds.Height <= 90);
                var initialStatus = status.Text;
                status.Text = string.Join(" ", Enumerable.Repeat("Error", 100));
                Dispatcher.UIThread.RunJobs();
                Assert.True(statusPanel.Bounds.Height <= 90, "Long status must not consume the whole screen.");
                Assert.True(statusPanel.Extent.Height > statusPanel.Viewport.Height, "Long status should remain scrollable.");
                status.Text = initialStatus;
                Dispatcher.UIThread.RunJobs();
                var undo = Assert.Single(buttons, button => button.Content?.ToString() == (english ? "Undo teleport" : "撤销传送"));
                var undoPosition = undo.TranslatePoint(new Point(0, 0), scroll);
                Assert.NotNull(undoPosition);
                Assert.InRange(undoPosition.Value.Y, 0, scroll.Bounds.Height);
                Assert.True(Assert.Single(buttons, button => button.Content?.ToString() == connect).IsEnabled);
                var amounts = window.GetLogicalDescendants().OfType<NumericUpDown>().ToArray();
                Assert.Equal(14, amounts.Length);
                var expectedItems = english
                    ? new[] { "Blue orb fragment", "Purple orb fragment", "Small vital star", "Large vital star", "Small devil star", "Large devil star" }
                    : new[] { "蓝宝珠碎片", "紫宝珠碎片", "小生命之星", "大生命之星", "小魔力之星", "大魔力之星" };
                var textLabels = window.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToArray();
                foreach (var item in expectedItems) Assert.Contains(item, textLabels);
                Assert.Contains(textLabels, text => text?.Contains(english ? "does not trigger pickup or conversion" : "不会主动触发拾取或兑换") == true);
                Assert.Contains(textLabels, text => text?.Contains(english ? "game restores consumables" : "消耗品记录覆盖") == true);
                foreach (var amount in amounts)
                {
                    Assert.False(amount.IsEnabled);
                    Assert.True(amount.Bounds.Height >= 44, "Amount input is shorter than 44 pixels.");
                    Assert.True(amount.Bounds.Width <= 340, "Amount input exceeds the window width.");
                    var row = Assert.IsType<WrapPanel>(amount.GetLogicalParent());
                    var adjusters = row.Children.OfType<Button>().ToArray();
                    var minusOne = Assert.Single(adjusters, button => button.Content?.ToString() == "−1");
                    var plusOne = Assert.Single(adjusters, button => button.Content?.ToString() == "+1");
                    var minusTen = Assert.Single(adjusters, button => button.Content?.ToString() == "−10");
                    var plusTen = Assert.Single(adjusters, button => button.Content?.ToString() == "+10");
                    var minus = Assert.Single(adjusters, button => button.Content?.ToString() == "−100");
                    var plus = Assert.Single(adjusters, button => button.Content?.ToString() == "+100");
                    var maximum = Assert.Single(adjusters, button => button.Content?.ToString() == (english ? "Max" : "最大"));
                    Assert.False(minusOne.IsEnabled);
                    Assert.False(plusOne.IsEnabled);
                    Assert.False(minusTen.IsEnabled);
                    Assert.False(plusTen.IsEnabled);
                    Assert.False(minus.IsEnabled);
                    Assert.False(plus.IsEnabled);
                    Assert.False(maximum.IsEnabled);
                    foreach (var button in new[] { minusOne, plusOne, minusTen, plusTen, minus, plus, maximum })
                    {
                        Assert.True(button.Bounds.Height >= 44);
                        button.IsEnabled = true;
                    }
                    amount.IsEnabled = true;
                    amount.Value = 50;
                    plusTen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(60, amount.Value);
                    minusTen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(50, amount.Value);
                    minus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(0, amount.Value);
                    plus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(100, amount.Value);
                    plusOne.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(101, amount.Value);
                    minusOne.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(100, amount.Value);
                    if (amount.Maximum >= 10000)
                    {
                        Assert.DoesNotContain(adjusters, button => button.Content?.ToString() is "+100000" or "−100000");
                        var isRed = ReferenceEquals(amount, amounts[0]);
                        var increase = adjusters.SingleOrDefault(button => button.Content?.ToString() == "+1000");
                        var decrease = adjusters.SingleOrDefault(button => button.Content?.ToString() == "−1000");
                        Assert.Equal(isRed, increase is not null);
                        Assert.Equal(isRed, decrease is not null);
                        if (isRed)
                        {
                            Assert.False(increase!.IsEnabled);
                            Assert.False(decrease!.IsEnabled);
                            increase.IsEnabled = decrease.IsEnabled = true;
                            increase.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Assert.Equal(1100, amount.Value);
                            decrease.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Assert.Equal(100, amount.Value);
                        }
                        var bigPlus = adjusters.SingleOrDefault(button => button.Content?.ToString() == "+10000");
                        var bigMinus = adjusters.SingleOrDefault(button => button.Content?.ToString() == "−10000");
                        Assert.Equal(isRed, bigPlus is not null);
                        Assert.Equal(isRed, bigMinus is not null);
                        if (isRed)
                        {
                            bigPlus!.IsEnabled = bigMinus!.IsEnabled = true;
                            bigPlus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Assert.Equal(10100, amount.Value);
                            bigMinus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Assert.Equal(100, amount.Value);
                        }
                    }
                    maximum.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(amount.Maximum, amount.Value);
                    plus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(amount.Maximum, amount.Value);
                }
                foreach (var label in labels)
                {
                    var button = Assert.Single(buttons, candidate => candidate.Content?.ToString()?.Contains(label) == true);
                    Assert.False(button.IsEnabled);
                    Assert.True(button.Bounds.Height >= 44, $"{label} button is shorter than 44 pixels.");
                    Assert.True(button.Bounds.Width <= 340, $"{label} button exceeds the window width.");
                }
            }
            finally { window.Close(); }
        }

        var vm = new MainWindowViewModel(null!, null!, null!, null!, null!, null!);
        vm.SelectedGame = new GameListItemViewModel("custom-title", "DmC 鬼泣", "", false);
        Assert.Equal(OperatingSystem.IsWindows(), vm.IsDmcSelected);
        var notified = false;
        vm.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(vm.IsDmcSelected)) notified = true; };
        vm.CurrentDeviceGamePath = "new-game-path";
        Assert.True(notified);

        if (OperatingSystem.IsWindows())
        {
            vm.HasSelectedGame = true;
            var main = new MainWindow { DataContext = vm, Width = 700, Height = 700 };
            try
            {
                main.Show();
                var entry = Assert.Single(main.GetLogicalDescendants().OfType<Button>(),
                    button => button.Content?.ToString() == vm.DmcTrainerLabel);
                Assert.True(entry.IsEffectivelyVisible);
                var toolbar = Assert.IsType<WrapPanel>(entry.GetLogicalParent());
                Assert.True(entry.Bounds.Height >= 44);
                Assert.True(entry.Bounds.Right <= toolbar.Bounds.Width, "Trainer entry extends beyond the toolbar.");
                entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var field = typeof(MainWindow).GetField("_dmcTrainerWindow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                var first = Assert.IsType<DmcTrainerWindow>(field.GetValue(main));
                entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Same(first, field.GetValue(main));
                first.Close();
                Assert.Null(field.GetValue(main));
            }
            finally { main.Close(); }
        }

        var currentPath = "first-missing-game.exe";
        string? observedPath = null;
        var dynamicWindow = new DmcTrainerWindow(() => { observedPath = currentPath; return currentPath; }, false);
        try
        {
            dynamicWindow.Show();
            var connect = Assert.Single(dynamicWindow.GetLogicalDescendants().OfType<Button>(),
                button => button.Content?.ToString() == "连接游戏");
            currentPath = "updated-missing-game.exe";
            connect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(currentPath, observedPath);
            var until = DateTime.UtcNow.AddSeconds(5);
            while (!connect.IsEnabled && DateTime.UtcNow < until)
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(10);
            }
            Dispatcher.UIThread.RunJobs();
            Assert.True(connect.IsEnabled, "Connection attempt did not finish.");
        }
        finally { dynamicWindow.Close(); }
    }
}
