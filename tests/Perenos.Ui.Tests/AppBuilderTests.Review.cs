using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Perenos.Services;
using Perenos.ViewModels;
using Perenos.Views;

namespace Perenos.Ui.Tests;

public sealed partial class AppBuilderTests
{
    private async Task<MainWindow> OpenCompactRestoreAsync(string language = "ru-RU")
    {
        var window = Track(CreateWindow(language, 680));
        window.Height = 600;
        var vm = window.ViewModel;
        await vm.Account.RefreshAsync();
        await SignInToDemoAsync(vm.Account);
        vm.RestoreAppsCommand.Execute(null);
        await Until(() => vm.Source?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.Restore.ShowList);
        window.UpdateLayout();
        return window;
    }

    [AvaloniaFact]
    public async Task CatalogOnlyReviewNamesTheSourceWithoutReportingZeroPurchases()
    {
        var window = await OpenCompactRestoreAsync();
        var vm = window.ViewModel;
        var candidate = vm.Restore.Visible.First(item => !item.IsPurchase);
        candidate.IsSelected = true;

        await vm.PrimaryCommand.ExecuteAsync(null);

        Assert.True(vm.ShowInstallSummary);
        Assert.Equal(Loc.Get("Review_Catalog"), vm.SummaryFrom);
        Assert.Contains($"ID {candidate.App.AppStoreId}", Assert.Single(vm.ReviewApps).Detail);
        Assert.False(vm.Install.IsRunning);

        vm.BackCommand.Execute(null);
        vm.SaveRestoreAppsCommand.Execute(null);
        Assert.True(vm.ShowInstallSummary);
        Assert.Equal(Loc.Get("Review_Catalog"), vm.SummaryFrom);
        Assert.Contains($"ID {candidate.App.AppStoreId}", Assert.Single(vm.ReviewApps).Detail);
        Assert.False(vm.Install.IsRunning);
        window.Close();
    }

    [AvaloniaFact]
    public async Task RecoverSearchKeepsQueryAndProtectsTheHiddenSelection()
    {
        var window = await OpenCompactRestoreAsync();
        var vm = window.ViewModel;
        var list = vm.Restore;
        var hidden = list.Visible.Single(item => item.App.AppStoreId == 353127685);
        hidden.IsSelected = true;
        list.SetFilterCommand.Execute(RestoreFilter.Catalog);
        var step = window.GetVisualDescendants().OfType<AppsStepView>().Single();
        var search = step.FindControl<TextBox>("SearchBox")!;
        Assert.True(search.Focus());
        window.KeyTextInput("417281773");
        await Until(() => list.ShowNoMatches);
        window.UpdateLayout();

        var recover = step.FindControl<Button>("SearchRecovery")!;
        Assert.True(recover.IsEffectivelyVisible && recover.Focus());
        SendShortcut(window, PhysicalKey.Space);
        await Until(() => list.ShowPurchases && list.VisibleCount == 1);
        Assert.Equal("417281773", list.SearchText);
        var match = Assert.Single(list.Visible);
        Assert.False(list.CanQuickOpen(match));
        Assert.False(match.IsSelected);
        Assert.True(hidden.IsSelected);
        Assert.Equal(1, list.HiddenCount);
        Assert.Contains("Скрыто", vm.FooterHint);

        var clear = step.FindControl<Button>("ClearSearchButton")!;
        Assert.True(clear.IsEffectivelyVisible && clear.Focus());
        SendShortcut(window, PhysicalKey.Space);
        await Until(() => list.SearchText.Length == 0 && search.IsFocused);
        Assert.True(list.ShowPurchases);
        Assert.True(hidden.IsSelected);
        Assert.Equal(0, list.HiddenCount);
        Assert.Equal(1, list.SelectedCount);
        window.Close();
    }

    [AvaloniaFact]
    public async Task CompactReviewIncludesHiddenPinnedPurchaseAndClosesOnBack()
    {
        var window = await OpenCompactRestoreAsync();
        var vm = window.ViewModel;
        var list = vm.Restore;
        var purchase = list.Visible.Single(item => item.App.AppStoreId == 417281773);
        await list.LoadVersionsCommand.ExecuteAsync(purchase);
        var build = purchase.Versions[1];
        purchase.PinVersionCommand.Execute(build);
        purchase.IsSelected = true;
        list.SetFilterCommand.Execute(RestoreFilter.Catalog);
        var candidate = list.Visible.First(item => item.IsSelectable);
        candidate.IsSelected = true;
        Assert.Equal(1, list.HiddenCount);
        await vm.PrimaryCommand.ExecuteAsync(null);
        await Until(() => vm.ShowInstallSummary);
        window.UpdateLayout();

        var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "ReviewAppsButton");
        Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
        Assert.Equal(Loc.Plural("Apps_Count", 2), vm.ReviewCountText);
        var bounds = BoundsIn(button, window);
        Assert.True(bounds.Width > 0 && bounds.Left >= 0 && bounds.Right <= window.Bounds.Width);
        var flyout = Assert.IsType<Flyout>(button.Flyout);
        Assert.True(button.Focus());
        SendShortcut(window, PhysicalKey.Space);
        await Until(() => flyout.IsOpen);
        var content = Assert.IsType<StackPanel>(flyout.Content);
        var review = content.Children.OfType<ListBox>().Single();
        await Until(() => review.ItemCount == 2);
        var rows = review.Items.Cast<ReviewApp>().ToList();
        Assert.Contains(rows, row => row.Name == purchase.Name && row.Detail.Contains(Loc.Get("Review_Purchases"))
            && row.Detail.Contains(build.ExternalVersionId));
        Assert.Contains(rows, row => row.Name == candidate.Name && row.Detail.Contains(Loc.Get("Review_Catalog")));
        Assert.All(rows, row => Assert.DoesNotContain("@example.com", row.Detail));

        vm.BackCommand.Execute(null);
        await Until(() => vm.IsAppsStep && !flyout.IsOpen);
        Assert.Empty(vm.ReviewApps);
        Assert.False(vm.CanReviewApps);
        Assert.Empty(vm.Install.Items);
        Assert.True(list.ShowCatalog);
        Assert.True(purchase.IsSelected && candidate.IsSelected);
        Assert.Equal(build.ExternalVersionId, purchase.PinnedVersionId);
        Assert.Equal(1, list.HiddenCount);
        window.Close();
    }

    [AvaloniaFact]
    public async Task LibraryF5PreservesEmptySelectionAndDoesNotSelectAReplacementVersion()
    {
        var window = Track(CreateWindow("en-US", 680));
        window.Height = 600;
        var vm = window.ViewModel;
        Assert.True(vm.Services.IsDemo);
        var folder = Directory.CreateDirectory(vm.Services.DownloadDirectory).FullName;
        const string bundle = "com.example.review";
        const string title = "Review Fixture";

        // Minimal local demo fixture for the real library scanner.
        void AddVersion(string version)
        {
            using var zip = ZipFile.Open(Path.Combine(folder, $"review-{version}.ipa"), ZipArchiveMode.Create);
            using (var info = new StreamWriter(zip.CreateEntry("Payload/Demo.app/Info.plist").Open()))
                info.Write($"""
                    <?xml version="1.0" encoding="UTF-8"?>
                    <plist version="1.0"><dict>
                    <key>CFBundleIdentifier</key><string>{bundle}</string>
                    <key>CFBundleDisplayName</key><string>{title}</string>
                    <key>CFBundleShortVersionString</key><string>{version}</string>
                    </dict></plist>
                    """);
            using var license = new StreamWriter(zip.CreateEntry("Payload/Demo.app/SC_Info/Demo.sinf").Open());
            license.Write("demo");
        }

        AddVersion("1.0");
        await vm.TransferLaterCommand.ExecuteAsync(null);
        Assert.True(vm.CanInstallSaved);
        vm.InstallSavedAppsCommand.Execute(null);
        await Until(() => vm.Target?.IsReady == true);
        await vm.PrimaryCommand.ExecuteAsync(null);
        var list = vm.Saved;
        await Until(() => list.ShowList);
        list.SearchText = title;
        var original = Assert.Single(list.Visible);
        Assert.True(original.IsSelected);
        list.ClearSelection();

        async Task<AppItemViewModel> RefreshAsync(AppItemViewModel previous)
        {
            window.UpdateLayout();
            var back = window.GetVisualDescendants().OfType<Button>()
                .Single(b => ReferenceEquals(b.Command, vm.BackCommand) && b.IsEffectivelyVisible);
            Assert.True(back.Focus());
            SendShortcut(window, PhysicalKey.F5);
            await Until(() => list.ShowList && list.Visible.Any(item => item.App.BundleId == bundle && !ReferenceEquals(item, previous)));
            Assert.Equal(title, list.SearchText);
            Assert.False(list.HasSelection);
            Assert.False(vm.IsPrimaryEnabled);
            return Assert.Single(list.Visible);
        }

        var refreshed = await RefreshAsync(original);
        Assert.Equal("1.0", refreshed.Saved!.Version);
        refreshed.IsSelected = true;
        Assert.True(vm.IsPrimaryEnabled);
        AddVersion("2.0");
        var replacement = await RefreshAsync(refreshed);
        Assert.Equal("2.0", replacement.Saved!.Version);
        Assert.False(replacement.IsSelected);
        window.Close();
    }
}
