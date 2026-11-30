using Avalonia.Controls;
using Avalonia.Input;
using PlumbobForge.Desktop.Services.Localization;
using PlumbobForge.Desktop.ViewModels;
using PlumbobForge.Desktop.Views.Controls;

namespace PlumbobForge.Desktop.Views.Health;

public partial class CcOptimizerView : UserControl
{
    public CcOptimizerView()
    {
        InitializeComponent();
    }

    private static string L(string key) => LocalizationManager.Instance.GetString(key);

    private void OnItemContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is Control { DataContext: CcQueueItem item, ContextMenu: { } menu }) BuildItemMenu(menu, item);
        else e.Handled = true;
    }

    private void OnPackageContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is Control { DataContext: CcQueuePackage package, ContextMenu: { } menu }) BuildPackageMenu(menu, package);
        else e.Handled = true;
    }

    public void BuildPackageMenu(ItemsControl menu, CcQueuePackage package)
    {
        if (DataContext is not CcOptimizerViewModel vm) return;
        MenuBuilder.Fill(menu,
            [MenuBuilder.Item(L(package.IsExpanded ? "optimizer.package_collapse" : "optimizer.package_expand"), () => vm.TogglePackageCommand.Execute(package))],
            [MenuBuilder.Item(L("optimizer.remove_package_menu"), () => vm.RemovePackageCommand.Execute(package), enabled: vm.CanEditList)]);
    }

    public void BuildItemMenu(ItemsControl menu, CcQueueItem item)
    {
        if (DataContext is not CcOptimizerViewModel vm) return;
        MenuBuilder.Fill(menu,
            [item.IsInPackage ? MenuBuilder.Item(L("optimizer.keep_only"), () => vm.KeepOnlyItemCommand.Execute(item), enabled: vm.CanEditList) : null],
            [MenuBuilder.Item(L("optimizer.remove_item_menu"), () => vm.RemoveItemCommand.Execute(item), enabled: vm.CanEditList)]);
    }

    // Hide after the command runs, or it never runs.
    private void OnListMenuClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ListMenuButton.Flyout?.Hide());
}
