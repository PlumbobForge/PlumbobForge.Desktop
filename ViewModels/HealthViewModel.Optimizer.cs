using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PlumbobForge.Backend.Database;
using PlumbobForge.Backend.Services;
using PlumbobForge.Desktop.Services.Localization;
using PlumbobForge.Desktop.Utils;
using PlumbobForge.Desktop.Views.Dialogs;
using S3ForgeTools.GameFiles.Package;

namespace PlumbobForge.Desktop.ViewModels;

public partial class HealthViewModel
{
    public CcOptimizerViewModel Optimizer { get; } = new();

    // Counted like the optimizer list: each CAS part, and objects sharing meshes as one.
    public int VeryHeavyCount => OptimizerEntries(OptimizerRows.Where(r => r.IsVeryHeavy));
    public int HeavyCount => OptimizerEntries(OptimizerRows.Where(r => r.IsHeavyOrWorse));

    private IEnumerable<MeshReportRowViewModel> OptimizerRows => MeshKindFilter switch
    {
        MeshKindCas => ScopedMeshRows.Where(r => r.IsCas),
        MeshKindBuildBuy => ScopedMeshRows.Where(r => r.IsBuildBuy),
        _ => ScopedMeshRows,
    };
    public bool HasHeavy => HeavyCount > 0;
    public string OptimizeVeryHeavyText => LocalizationManager.Instance.GetString("tools.meshes.optimize_very_heavy", VeryHeavyCount);
    public string OptimizeHeavyText => LocalizationManager.Instance.GetString("tools.meshes.optimize_heavy", HeavyCount);

    private static int OptimizerEntries(IEnumerable<MeshReportRowViewModel> rows)
    {
        var list = rows.ToList();
        return list.Count(r => r.IsCas) + list.Where(r => !r.IsCas).Select(r => (r.Model.MetaEntityId, r.Model.MeshGroup)).Distinct().Count();
    }

    private void RaiseOptimizerCounts()
    {
        OnPropertyChanged(nameof(VeryHeavyCount));
        OnPropertyChanged(nameof(HeavyCount));
        OnPropertyChanged(nameof(HasHeavy));
        OnPropertyChanged(nameof(OptimizeVeryHeavyText));
        OnPropertyChanged(nameof(OptimizeHeavyText));
    }

    private void InitOptimizer()
    {
        Optimizer.ItemsSaved += ids =>
        {
            App.Services?.GetService<ContentManagerViewModel>()?.RefreshOptimizedFlags();
            if (!HasScannedMeshes) return;
            foreach (long id in ids) _ = RescanMeshItemAsync(id);
        };
        Optimizer.AddItemsHandler = AddItemsToOptimizerAsync;
        LocalizationManager.Instance.LanguageChanged += _ => RaiseOptimizerCounts();
        _ = PruneMeshBackupsAsync();
    }

    // Removes backups of deleted items.
    private async Task PruneMeshBackupsAsync()
    {
        try
        {
            await Task.Run(async () =>
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var ids = (await db.AllMetaEntities.AsNoTracking().Select(m => m.Id).ToListAsync()).ToHashSet();
                if (ids.Count > 0) MeshBackupStore.Prune(ids);
            });
        }
        catch (Exception ex)
        {
            AppLogger.LogWarning("Could not clean up CC Optimizer backups", ex, "HealthViewModel");
        }
    }

    public void OpenInOptimizer(IEnumerable<MeshReportRow> rows)
    {
        var list = rows.ToList();
        // Objects come with the ones that share their meshes.
        var groups = list.Where(r => !r.IsCas).Select(r => (r.MetaEntityId, r.MeshGroup)).ToHashSet();
        var withVariants = list.Where(r => r.IsCas)
            .Concat(_allMeshRows.Select(r => r.Model).Where(r => !r.IsCas && groups.Contains((r.MetaEntityId, r.MeshGroup))))
            .Concat(list.Where(r => !r.IsCas));
        Optimizer.AddRows(withVariants);
        SelectSection("Optimizer");
    }

    public async Task OpenInOptimizerAsync(IReadOnlyCollection<long> itemIds, ISet<(long ItemId, TGI_Key Key)>? only = null)
    {
        SelectSection("Optimizer");
        await Optimizer.AddItemsAsync(itemIds, only);
    }

    [RelayCommand]
    private void OptimizeVeryHeavy()
    {
        var rows = OptimizerRows.Where(r => r.IsVeryHeavy).ToList();
        if (rows.Count == 0) rows = OptimizerRows.Where(r => r.IsHeavyOrWorse).ToList();
        OpenInOptimizer(rows.Select(r => r.Model));
    }

    [RelayCommand]
    private void OptimizeHeavy() => OpenInOptimizer(OptimizerRows.Where(r => r.IsHeavyOrWorse).Select(r => r.Model));

    private async Task AddItemsToOptimizerAsync()
    {
        try
        {
            List<SetsEntity> sets;
            List<ModsFolderEntity> modsFolders;
            using (var scope = _serviceProvider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                sets = await db.SetsEntities.AsNoTracking().ToListAsync();
                modsFolders = PlumbobForge.Backend.Configuration.ModsFolderSupport.IsEnabled ? await db.ModsFolders.AsNoTracking().ToListAsync() : new();
            }
            var existing = Optimizer.Items.Select(i => i.ItemId).Distinct().Where(id => !Optimizer.IsPartlyListed(id)).ToDictionary(id => id, _ => true);
            var picked = await DialogHelper.ShowConfigItemPickerAsync(true, string.Empty, sets, existing, forOptimizer: true, modsFolders: modsFolders);
            if (picked.Count > 0) await Optimizer.AddItemsAsync(picked);
        }
        catch (Exception ex)
        {
            AppLogger.LogError("Could not add items to the CC optimizer", ex, "HealthViewModel");
            ShowCacheToast(ex.Message, isError: true);
        }
    }
}
