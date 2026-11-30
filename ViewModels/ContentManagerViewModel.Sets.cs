using System;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using PlumbobForge.Backend.Database;
using PlumbobForge.Backend.Services;
using PlumbobForge.Desktop.Views.Dialogs;
using PlumbobForge.Desktop.Services.Localization;

namespace PlumbobForge.Desktop.ViewModels;

public partial class ContentManagerViewModel
{
    [RelayCommand]
    public void SetSortMode(string sortMode)
    {
        CurrentSetSort = sortMode;
        SortSetsTree();
    }

    public void SortSetsTree()
    {
        if (RootSets.Count <= 1) return;

        var allItemsNode = RootSets.FirstOrDefault(n => n.IsAllItems);
        var favoritesNode = RootSets.FirstOrDefault(n => n.IsFavorites);
        var modsNode = RootSets.FirstOrDefault(n => n.IsModsRoot);
        var otherNodes = RootSets.Where(n => !n.IsSpecialNode).ToList();

        otherNodes = SortNodeList(otherNodes);

        // The sidebar's TreeView binds SelectedItem both ways and clears it when its items are cleared.
        var keepSelected = SelectedSetNode;
        RootSets.Clear();
        if (allItemsNode != null)
        {
            RootSets.Add(allItemsNode);
        }
        if (favoritesNode != null)
        {
            RootSets.Add(favoritesNode);
        }
        foreach (var node in otherNodes)
        {
            SortChildNodesRecursive(node);
            RootSets.Add(node);
        }
        // The Mods folder section always comes after the sets.
        if (modsNode != null)
        {
            RootSets.Add(modsNode);
        }
        PlaceSectionHeaders();
        if (keepSelected != null && !ReferenceEquals(SelectedSetNode, keepSelected) && AllSidebarNodes().Contains(keepSelected))
        {
            SelectedSetNode = keepSelected;
        }
    }

    private List<SetNodeViewModel> SortNodeList(List<SetNodeViewModel> nodes)
    {
        return CurrentSetSort switch
        {
            "NameAsc" => nodes.OrderBy(n => n.Name).ToList(),
            "NameDesc" => nodes.OrderByDescending(n => n.Name).ToList(),
            _ => nodes.OrderByDescending(n => n.Id ?? 0).ToList()
        };
    }

    private void SortChildNodesRecursive(SetNodeViewModel parentNode)
    {
        if (parentNode.Children.Count <= 1) return;

        var sortedChildren = SortNodeList(parentNode.Children.ToList());
        parentNode.Children.Clear();
        foreach (var child in sortedChildren)
        {
            SortChildNodesRecursive(child);
            parentNode.Children.Add(child);
        }
    }

    public async Task ReloadSetsTreeAsync(long? selectedSetIdToRestore = null)
    {
        // Sets waiting behind an Undo toast are already gone as far as the library shows.
        var setsList = (await _db.SetsEntities.AsNoTracking().ToListAsync()).Where(s => !IsSetDeletePending(s.Id)).ToList();

        FlatSets.Clear();
        foreach (var set in setsList)
        {
            FlatSets.Add(set);
        }

        var allItemsNode = RootSets.FirstOrDefault(n => n.IsAllItems) ?? new SetNodeViewModel(LocalizationManager.Instance.GetString("library.all_items"), null);
        var favoritesNode = RootSets.FirstOrDefault(n => n.IsFavorites) ?? new SetNodeViewModel(LocalizationManager.Instance.GetString("library.favorites"), null)
        {
            IsFavorites = true,
            Icon = "SolidStar",
            Color = "#f59e0b"
        };

        var treeState = CaptureSetTreeState();
        RootSets.Clear();
        RootSets.Add(allItemsNode);
        RootSets.Add(favoritesNode);

        var nodeMap = setsList.ToDictionary(s => s.Id, s => new SetNodeViewModel(s));
        foreach (var set in setsList)
        {
            var node = nodeMap[set.Id];
            if (set.ParentSetsEntityId.HasValue && nodeMap.TryGetValue(set.ParentSetsEntityId.Value, out var parentNode))
            {
                parentNode.Children.Add(node);
            }
            else
            {
                RootSets.Add(node);
            }
        }

        RestoreSetExpansion(RootSets, treeState);
        SortSetsTree();
        PlaceModsNode(_modsRootNode != null);
        _ = RefreshConfigurationStateAsync();
        RecalculateSetCounts();

        foreach (var root in RootSets)
        {
            RegisterNodeSelectionHandler(root);
        }
        UpdateSelectedSetsCount();

        if (selectedSetIdToRestore.HasValue)
        {
            SelectedSetNode = FindNodeById(RootSets, selectedSetIdToRestore.Value) ?? allItemsNode;
            // Only the asked-for set: the earlier multi-selection is not brought back.
            treeState.SelectedSetIds.Clear();
        }
        else if (SelectedSetNode?.IsModsNode == true)
        {
            // PlaceModsNode already selected the rebuilt Mods node.
        }
        else
        {
            SelectedSetNode = RestoredSelection(treeState, favoritesNode) ?? allItemsNode;
        }

        // The nodes were just rebuilt, so none is marked selected yet: mark the restored one (and the rest of a
        // multi-selection), otherwise the sidebar shows no highlight for the set whose items are on screen.
        ApplyRestoredSelection(treeState);

        var configVm = App.Services?.GetService<ConfigurationsViewModel>();
        if (configVm != null)
        {
            _ = configVm.LoadDataAsync();
        }
    }

    public void SelectSetById(long setId, long? selectItemId = null)
    {
        if (selectItemId.HasValue && Items.Count == 0 && (_isDataLoading || IsLoading))
        {
            _pendingNavigateToItem = (selectItemId.Value, setId);
        }

        var targetNode = FindNodeById(RootSets, setId);
        if (targetNode != null)
        {
            ExpandAncestorsRecursive(RootSets, setId);
            DeselectAllSets();
            targetNode.IsSelected = true;
            SelectedSetNode = targetNode;
        }
        else
        {
            var allItemsNode = RootSets.FirstOrDefault(n => n.IsAllItems);
            if (allItemsNode != null)
            {
                DeselectAllSets();
                allItemsNode.IsSelected = true;
                SelectedSetNode = allItemsNode;
            }
        }

        if (selectItemId.HasValue)
        {
            SelectItemAndScroll(selectItemId.Value);
        }
    }

    public void SelectAllItemsAndSelectItem(long selectItemId)
    {
        if (Items.Count == 0 && (_isDataLoading || IsLoading))
        {
            _pendingNavigateToItem = (selectItemId, null);
        }

        // Mods items live under the Mods section, not All Items.
        if (TrySelectModsItem(selectItemId)) return;

        var allItemsNode = RootSets.FirstOrDefault(n => n.IsAllItems);
        if (allItemsNode != null)
        {
            DeselectAllSets();
            allItemsNode.IsSelected = true;
            SelectedSetNode = allItemsNode;
        }

        SelectItemAndScroll(selectItemId);
    }

    public void SelectItemAndScroll(long selectItemId)
    {
        DeselectAll();
        var targetItem = Items.FirstOrDefault(i => i.Entity.Id == selectItemId);
        if (targetItem != null)
        {
            EnsureItemVisibleInFilters(targetItem);
            ApplyFilter();

            targetItem.IsSelected = true;
            UpdateSelectionState();
            targetItem.TriggerJumpHighlight();

            ScrollToItem(selectItemId);
        }
    }

    private bool ExpandAncestorsRecursive(IEnumerable<SetNodeViewModel> nodes, long targetId)
    {
        foreach (var node in nodes)
        {
            if (node.Id == targetId) return true;

            if (node.Children.Count > 0 && ExpandAncestorsRecursive(node.Children, targetId))
            {
                node.IsExpanded = true;
                return true;
            }
        }
        return false;
    }

    public void UpdateSelectedSetsCount()
    {
        SelectedSetsCount = GetSelectedSetNodes().Count;
        RequestFilterUpdate(0);
    }

    private void RegisterNodeSelectionHandler(SetNodeViewModel node)
    {
        node.SelectionChanged -= UpdateSelectedSetsCount;
        node.SelectionChanged += UpdateSelectedSetsCount;
        foreach (var child in node.Children)
        {
            RegisterNodeSelectionHandler(child);
        }
    }

    public List<SetNodeViewModel> GetSelectedSetNodes()
    {
        var result = new List<SetNodeViewModel>();
        void Collect(IEnumerable<SetNodeViewModel> nodes)
        {
            foreach (var node in nodes)
            {
                if (!node.IsAllItems && !node.IsModsNode && !node.IsSetsHeader && !node.IsSmartSet && !node.IsSmartHeader && node.IsSelected)
                {
                    result.Add(node);
                }
                Collect(node.Children);
            }
        }
        Collect(RootSets);
        return result;
    }

    private SetNodeViewModel? _lastSelectedSetNode;

    public List<SetNodeViewModel> GetVisibleSetNodes()
    {
        var result = new List<SetNodeViewModel>();
        foreach (var root in RootSets)
        {
            CollectVisible(root, result);
        }
        return result;

        static void CollectVisible(SetNodeViewModel node, List<SetNodeViewModel> list)
        {
            if (!node.IsAllItems && !node.IsModsNode)
            {
                list.Add(node);
            }
            if (node.IsExpanded)
            {
                foreach (var child in node.Children)
                {
                    CollectVisible(child, list);
                }
            }
        }
    }

    public void SelectSetNode(SetNodeViewModel setNode, bool isCtrlPressed, bool isShiftPressed)
    {
        // Sets and Mods folders are never selected together.
        if (!setNode.IsModsNode) ClearModsHighlight();

        // A smart set is always picked on its own.
        if (setNode.IsSmartSet)
        {
            DeselectAllSets();
            SelectedSetNode = setNode;
            setNode.IsSelected = true;
            return;
        }

        if (setNode.IsAllItems)
        {
            SelectedSetNode = setNode;
            DeselectAllSets();
            _lastSelectedSetNode = null;
            return;
        }

        var visibleSets = GetVisibleSetNodes();

        if (isCtrlPressed)
        {
            setNode.IsSelected = !setNode.IsSelected;
            if (setNode.IsSelected)
            {
                _lastSelectedSetNode = setNode;
                SelectedSetNode = setNode;
            }
        }
        else if (isShiftPressed)
        {
            int anchorIndex = -1;
            if (_lastSelectedSetNode != null)
            {
                anchorIndex = visibleSets.IndexOf(_lastSelectedSetNode);
            }

            if (anchorIndex == -1)
            {
                for (int i = 0; i < visibleSets.Count; i++)
                {
                    if (visibleSets[i].IsSelected)
                    {
                        anchorIndex = i;
                        break;
                    }
                }
            }

            int currentIndex = visibleSets.IndexOf(setNode);

            if (anchorIndex != -1 && currentIndex != -1)
            {
                int start = Math.Min(anchorIndex, currentIndex);
                int end = Math.Max(anchorIndex, currentIndex);
                for (int i = 0; i < visibleSets.Count; i++)
                {
                    visibleSets[i].IsSelected = (i >= start && i <= end);
                }
                SelectedSetNode = setNode;
            }
            else
            {
                DeselectAllSets();
                setNode.IsSelected = true;
                _lastSelectedSetNode = setNode;
                SelectedSetNode = setNode;
            }
        }
        else
        {
            DeselectAllSets();
            setNode.IsSelected = true;
            _lastSelectedSetNode = setNode;
            SelectedSetNode = setNode;
        }

        UpdateSelectedSetsCount();
    }

    public void DeselectAllSets()
    {
        _lastSelectedSetNode = null;
        void ClearSelection(IEnumerable<SetNodeViewModel> nodes)
        {
            foreach (var node in nodes)
            {
                node.IsSelected = false;
                ClearSelection(node.Children);
            }
        }
        ClearSelection(RootSets);
        UpdateSelectedSetsCount();
    }

    public async Task MoveSetsAsync(List<long> setIdsToMove, long? targetParentSetId)
    {
        if (setIdsToMove == null || setIdsToMove.Count == 0) return;

        var idsList = setIdsToMove.Distinct().ToList();

        // If target parent is specified:
        if (targetParentSetId.HasValue)
        {
            // Target cannot be one of the sets being moved
            if (idsList.Contains(targetParentSetId.Value)) return;

            // Target cannot be a descendant of any of the sets being moved (prevent circular reference loops)
            foreach (var setId in idsList)
            {
                var movingNode = FindNodeById(RootSets, setId);
                if (movingNode != null && movingNode.ContainsDescendant(targetParentSetId.Value))
                {
                    return;
                }
            }
        }

        // Check if moving any set would cause a name collision under targetParentSetId
        var existingNamesUnderTarget = await _db.SetsEntities
            .Where(s => s.ParentSetsEntityId == targetParentSetId && !idsList.Contains(s.Id))
            .Select(s => s.Name.ToLower())
            .ToListAsync();

        bool anyModified = false;
        await SetDirtyTracker.RefreshTrackedSetsAsync(_db);
        foreach (var setId in idsList)
        {
            var entity = await _db.SetsEntities.FindAsync(setId);
            if (entity != null)
            {
                if (entity.ParentSetsEntityId != targetParentSetId)
                {
                    var existingCollisionSet = await _db.SetsEntities.FirstOrDefaultAsync(s => s.Id != entity.Id && s.ParentSetsEntityId == targetParentSetId && s.Name.ToLower() == entity.Name.ToLower());
                    if (existingCollisionSet != null)
                    {
                        string suggestedName = GetNextAvailableSetName(entity.Name, targetParentSetId, _db, entity.Id);
                        var actionResult = await DialogHelper.ShowMoveSetCollisionDialogAsync(
                            $"A set named '{entity.Name}' already exists in the destination.",
                            suggestedName);

                        if (actionResult.Action == MoveSetCollisionAction.Cancel)
                        {
                            continue;
                        }
                        else if (actionResult.Action == MoveSetCollisionAction.Rename)
                        {
                            string finalName = actionResult.RenamedName ?? suggestedName;
                            entity.Name = finalName;
                            entity.FolderName = finalName;
                            entity.LongName = finalName;
                            entity.ParentSetsEntityId = targetParentSetId;
                            entity.Dirty = true;
                            anyModified = true;
                        }
                        else if (actionResult.Action == MoveSetCollisionAction.Merge)
                        {
                            // Merge all items from entity into existingCollisionSet
                            var itemMetas = await _db.MetaEntities.Where(m => m.SetsEntityId == entity.Id).ToListAsync();

                            // Vault items must have their chunks copied into the other set's shards: deleting this set
                            // deletes its shards, and with them every chunk record still pointing there.
                            var vaultIds = itemMetas.Where(m => m.IsVaultManaged).Select(m => m.Id).ToList();
                            if (vaultIds.Count > 0)
                            {
                                var vaultService = App.Services?.GetService<VaultService>();
                                bool moved = vaultService != null && await vaultService.MoveModsBatchAsync(vaultIds, existingCollisionSet);
                                if (!moved || await _db.MetaEntities.AnyAsync(m => m.SetsEntityId == entity.Id && m.IsVaultManaged))
                                {
                                    await DialogHelper.ShowErrorAsync("Merge Error", $"Some items in '{entity.Name}' could not be moved, so the set was kept.");
                                    continue;
                                }
                                await vaultService!.DeleteEmptyShardsForSetAsync(entity.Id);
                            }

                            foreach (var meta in itemMetas)
                            {
                                meta.SetsEntityId = existingCollisionSet.Id;
                                var inMemoryItem = Items.FirstOrDefault(i => i.Entity.Id == meta.Id);
                                if (inMemoryItem != null)
                                {
                                    inMemoryItem.Entity.SetsEntityId = existingCollisionSet.Id;
                                }
                            }

                            // Merge all child sub-sets from entity into existingCollisionSet
                            var childSubSets = await _db.SetsEntities.Where(s => s.ParentSetsEntityId == entity.Id).ToListAsync();
                            foreach (var child in childSubSets)
                            {
                                bool childDuplicate = await _db.SetsEntities.AnyAsync(s => s.Id != child.Id && s.ParentSetsEntityId == existingCollisionSet.Id && s.Name.ToLower() == child.Name.ToLower());
                                if (childDuplicate)
                                {
                                    string childSuggested = GetNextAvailableSetName(child.Name, existingCollisionSet.Id, _db, child.Id);
                                    child.Name = childSuggested;
                                    child.FolderName = childSuggested;
                                    child.LongName = childSuggested;
                                }
                                child.ParentSetsEntityId = existingCollisionSet.Id;
                                child.Dirty = true;
                            }

                            // Remove old config associations and delete source entity
                            var oldConfigSets = await _db.ConfigSetsEntities.Where(cs => cs.SetsEntityId == entity.Id).ToListAsync();
                            _db.ConfigSetsEntities.RemoveRange(oldConfigSets);
                            _db.SetsEntities.Remove(entity);

                            existingCollisionSet.Dirty = true;
                            anyModified = true;
                        }
                    }
                    else
                    {
                        entity.ParentSetsEntityId = targetParentSetId;
                        entity.Dirty = true;
                        anyModified = true;
                    }
                }
            }
        }

        if (anyModified)
        {
            await _db.SaveChangesAsync();
            RecalculateSetCounts();
            await ReloadSetsTreeAsync(SelectedSetNode?.Id);
            ApplyFilter();

            // Expand the target parent if moving into a parent
            if (targetParentSetId.HasValue)
            {
                var targetNode = FindNodeById(RootSets, targetParentSetId.Value);
                if (targetNode != null)
                {
                    targetNode.IsExpanded = true;
                }
            }
            NotifyDirtyStateChanged();
        }

        DeselectAllSets();
    }

    public static string GetNextAvailableSetName(string baseName, long? parentSetId, AppDbContext db, long? excludeSetId = null)
    {
        var match = System.Text.RegularExpressions.Regex.Match(baseName.Trim(), @"^(.*?)( \(\d+\))?$");
        string rootName = match.Success && !string.IsNullOrWhiteSpace(match.Groups[1].Value) ? match.Groups[1].Value.Trim() : baseName.Trim();

        var existingNames = db.SetsEntities
            .Where(s => s.ParentSetsEntityId == parentSetId && (excludeSetId == null || s.Id != excludeSetId.Value))
            .Select(s => s.Name.ToLower())
            .ToHashSet();

        int counter = 2;
        while (true)
        {
            string candidate = $"{rootName} ({counter})";
            if (!existingNames.Contains(candidate.ToLower()))
            {
                return candidate;
            }
            counter++;
        }
    }

    [RelayCommand]
    public async Task CreateTopLevelSetAsync()
    {
        ExpandSetsSection();
        var name = await DialogHelper.ShowInputAsync("Create New Set", "Enter set folder name:", "");
        if (string.IsNullOrWhiteSpace(name)) return;

        await CreateSetNamedAsync(name, null);
    }

    [RelayCommand]
    public async Task AddSubSetAsync(SetNodeViewModel? parentNode)
    {
        if (parentNode == null || !parentNode.Id.HasValue) return;

        var name = await DialogHelper.ShowInputAsync("Create Sub-Set", $"Enter sub-folder name under '{parentNode.Name}':", "");
        if (string.IsNullOrWhiteSpace(name)) return;

        await CreateSetNamedAsync(name, parentNode);
    }

    public async Task CreateSetNamedAsync(string name, SetNodeViewModel? parentNode)
    {
        if (!PlumbobForge.Desktop.Utils.NameValidator.IsValidName(name, out _)) return;

        var trimmed = name.Trim();
        long? parentId = parentNode?.Id;
        bool duplicate = await _db.SetsEntities.AnyAsync(s => s.ParentSetsEntityId == parentId && s.Name.ToLower() == trimmed.ToLower());
        if (duplicate)
        {
            string suggested = GetNextAvailableSetName(trimmed, parentId, _db);
            string message = parentNode == null
                ? $"A top-level set named '{trimmed}' already exists."
                : $"A sub-set named '{trimmed}' already exists under '{parentNode.Name}'.";
            var chosen = await DialogHelper.ShowDuplicateSetNameDialogAsync(message, suggested);
            if (string.IsNullOrWhiteSpace(chosen)) return;
            trimmed = chosen;
        }

        var newSet = new SetsEntity
        {
            Name = trimmed,
            FolderName = trimmed,
            LongName = trimmed,
            ParentSetsEntityId = parentId,
            Dirty = true
        };
        _db.SetsEntities.Add(newSet);
        await _db.SaveChangesAsync();
        await ReloadSetsTreeAsync(newSet.Id);
        NotifyDirtyStateChanged();
    }

    [RelayCommand]
    public async Task CustomizeSetAsync(SetNodeViewModel? setNode)
    {
        if (setNode == null || !setNode.Id.HasValue || setNode.IsDefault) return;

        await SetDirtyTracker.RefreshTrackedSetsAsync(_db);
        var setEntity = await _db.SetsEntities.FindAsync(setNode.Id.Value);
        if (setEntity == null) return;

        var priorities = await SetPriorities.LoadAsync(_db);
        int inherited = SetPriorities.Of(setEntity.ParentSetsEntityId, priorities);
        var result = await DialogHelper.ShowCustomizeSetAsync(setEntity.Name, setEntity.Icon, setEntity.Color, currentPriority: setEntity.Priority,
            setPriority: true, inheritedPriority: inherited, inheritsFromParent: setEntity.ParentSetsEntityId.HasValue);
        if (result == null || !result.Confirmed) return;

        bool hasChanged = false;
        bool nameChanged = false;
        bool priorityChanged = false;

        if (result.Priority != setEntity.Priority)
        {
            setEntity.Priority = result.Priority;
            priorityChanged = true;
            hasChanged = true;
        }

        if (!string.IsNullOrWhiteSpace(result.Name) && !result.Name.Trim().Equals(setEntity.Name, StringComparison.OrdinalIgnoreCase))
        {
            string newName = result.Name.Trim();
            bool duplicate = await _db.SetsEntities.AnyAsync(s => s.Id != setEntity.Id && s.ParentSetsEntityId == setEntity.ParentSetsEntityId && s.Name.ToLower() == newName.ToLower());
            if (duplicate)
            {
                string levelDesc = setEntity.ParentSetsEntityId.HasValue ? "under this parent set" : "at the top level";
                string suggested = GetNextAvailableSetName(newName, setEntity.ParentSetsEntityId, _db, setEntity.Id);
                var chosen = await DialogHelper.ShowDuplicateSetNameDialogAsync($"A set named '{newName}' already exists {levelDesc}.", suggested);
                if (string.IsNullOrWhiteSpace(chosen)) return;
                newName = chosen;
            }

            await SetNewSetNameAsync(setEntity, newName);
            nameChanged = true;
            hasChanged = true;
        }

        if (result.Icon != setEntity.Icon)
        {
            setEntity.Icon = result.Icon;
            hasChanged = true;
        }

        if (result.Color != setEntity.Color)
        {
            setEntity.Color = result.Color;
            hasChanged = true;
        }

        if (hasChanged)
        {
            if (nameChanged)
            {
                await _db.Entry(setEntity).Collection(s => s.MetaEntities).LoadAsync();
                PlumbobForge.Backend.Services.SetDirtyTracker.UpdateDirtyState(setEntity);
            }
            await _db.SaveChangesAsync();
            await ReloadSetsTreeAsync(setEntity.Id);
            ApplyFilter();
            if (priorityChanged)
            {
                await ApplySetPriorityChangeAsync();
            }
            if (nameChanged || priorityChanged)
            {
                NotifyDirtyStateChanged();
            }
        }
    }

    // The rename itself, shared by Customize and the sidebar's inline rename (which have checked the name already).
    private async Task SetNewSetNameAsync(SetsEntity setEntity, string newName)
    {
        // Vault shards live in Set_{id} folders that do not depend on the name. Shards still in an old
        // name-based folder are resolved by the current name, so move them before the name changes.
        var vaultService = App.Services?.GetService<VaultService>();
        if (vaultService != null && await _db.VaultShards.AnyAsync(s => s.SetsEntityId == setEntity.Id))
        {
            if (await vaultService.MigrateLegacyShardsAsync(setEntity.Id) > 0)
            {
                await FreshScope.RunAsync<PKGManager>(pkg => pkg.SyncToSims3Async());
            }
        }

        setEntity.Name = newName;
        setEntity.FolderName = newName;
        setEntity.LongName = newName;
    }

    [RelayCommand]
    public Task RenameSetAsync(SetNodeViewModel? setNode) => CustomizeSetAsync(setNode);

    [RelayCommand]
    public async Task DeleteSetAsync(SetNodeViewModel? setNode)
    {
        if (setNode == null || !setNode.Id.HasValue || setNode.IsDefault) return;

        // Right-clicking one of several selected sets deletes them all, after one confirmation.
        var targets = SetMenuTargets(setNode).Where(n => n.Id.HasValue && !n.IsDefault && !n.IsModsFolder).ToList();
        var result = await DialogHelper.ShowDeleteSetConfirmAsync(setNode.Name,
            message: targets.Count > 1 ? string.Format(LocalizationManager.Instance.GetString("library.delete_sets_confirm"), targets.Count) : null);
        if (!result.Confirmed) return;

        // Only files deleted permanently can't be brought back; everything else waits behind Undo.
        if (result.DeleteFiles && result.Permanent)
        {
            foreach (var target in targets) await DeleteSetCoreAsync(target.Id!.Value, result);
            return;
        }
        await DeleteSetsWithUndoAsync(targets, result);
    }

    // The sets a sidebar menu acts on: every selected set when the clicked one is part of a selection, else just it.
    public List<SetNodeViewModel> SetMenuTargets(SetNodeViewModel node)
    {
        var selected = GetSelectedSetNodes();
        return selected.Count > 1 && selected.Contains(node) ? selected : new List<SetNodeViewModel> { node };
    }

    private async Task DeleteSetCoreAsync(long setId, DeleteSetDialogResult result)
    {
        try
        {
            var setEntity = await _db.SetsEntities.FindAsync(setId);
            if (setEntity != null)
            {
                var defaultSet = await _db.SetsEntities.FirstOrDefaultAsync(s => s.Id != setEntity.Id && (s.Name == "Default" || s.IsDefault))
                                 ?? await _db.SetsEntities.FirstOrDefaultAsync(s => s.Id != setEntity.Id);

                // Vault items kept in the app move first, before anything else changes: deleting the set deletes its
                // shards and every chunk record in them, so the set must stay if any of them could not be moved.
                if (!result.DeleteFiles && defaultSet != null)
                {
                    var vaultIds = await _db.MetaEntities.Where(m => m.SetsEntityId == setEntity.Id && m.IsVaultManaged).Select(m => m.Id).ToListAsync();
                    if (vaultIds.Count > 0)
                    {
                        var vaultService = App.Services?.GetService<VaultService>();
                        bool moved = vaultService != null && await vaultService.MoveModsBatchAsync(vaultIds, defaultSet);
                        if (!moved || await _db.MetaEntities.AnyAsync(m => m.SetsEntityId == setEntity.Id && m.IsVaultManaged))
                        {
                            await DialogHelper.ShowErrorAsync("Delete Error", $"Some items in '{setEntity.Name}' could not be moved to the Default set, so the set was kept.");
                            return;
                        }
                        foreach (var id in vaultIds)
                        {
                            var inMemoryItem = Items.FirstOrDefault(i => i.Entity.Id == id);
                            if (inMemoryItem != null) inMemoryItem.Entity.SetsEntityId = defaultSet.Id;
                        }
                        // Every chunk was copied out, so the old shard files are pure dead space now.
                        await vaultService!.DeleteEmptyShardsForSetAsync(setEntity.Id);
                    }
                }

                // Un-subset direct child sets so they move to the top level
                var childSets = await _db.SetsEntities.Where(s => s.ParentSetsEntityId == setEntity.Id).ToListAsync();
                foreach (var child in childSets)
                {
                    child.ParentSetsEntityId = null;
                }

                // Remove any configuration links for this set
                var configSets = await _db.ConfigSetsEntities.Where(cs => cs.SetsEntityId == setEntity.Id).ToListAsync();
                _db.ConfigSetsEntities.RemoveRange(configSets);

                // Remove any collection links for this set
                var collectionSets = await _db.CollectionSets.Where(cs => cs.SetsEntityId == setEntity.Id).ToListAsync();
                _db.CollectionSets.RemoveRange(collectionSets);

                var setItemMetas = await _db.MetaEntities.Where(m => m.SetsEntityId == setEntity.Id).ToListAsync();

                foreach (var meta in setItemMetas)
                {
                    try
                    {
                        var existingTomb = await _db.Tombstones.FirstOrDefaultAsync(t => t.FileName == meta.FileName);
                        if (existingTomb != null)
                        {
                            existingTomb.PackageType = meta.PackageType;
                            existingTomb.UserTags = meta.UserTags;
                            existingTomb.IsUserTagged = meta.IsUserTagged;
                            existingTomb.Description = meta.Description;
                            existingTomb.SetsEntityId = meta.SetsEntityId;
                            existingTomb.IsFavorite = meta.IsFavorite;
                            existingTomb.DeletedAt = DateTime.UtcNow;
                        }
                        else
                        {
                            _db.Tombstones.Add(new TombstoneEntity
                            {
                                FileName = meta.FileName,
                                PackageType = meta.PackageType,
                                UserTags = meta.UserTags,
                                IsUserTagged = meta.IsUserTagged,
                                Description = meta.Description,
                                IsFavorite = meta.IsFavorite,
                                SetsEntityId = meta.SetsEntityId,
                                DeletedAt = DateTime.UtcNow
                            });
                        }
                    }
                    catch { }
                }

                if (result.DeleteFiles)
                {
                    var vaultMetas = setItemMetas.Where(m => m.IsVaultManaged).ToList();
                    var defaultMetas = setItemMetas.Where(m => !m.IsVaultManaged).ToList();

                    if (vaultMetas.Count > 0)
                    {
                        var vaultService = App.Services?.GetService<VaultService>();
                        if (vaultService != null)
                        {
                            var topLevel = vaultMetas.Where(m => m.ParentMetaEntityId == null).ToList();
                            if (!result.Permanent)
                            {
                                await RecycleVaultItemsAsync(vaultService, topLevel.Select(m => (m.Id, m.FileName)));
                            }
                            await vaultService.DeleteModsBatchAsync(vaultMetas.Select(m => m.Id),
                                result.Permanent ? null : path => RecycleBinHelper.SendToRecycleBin(path));
                        }
                        foreach (var meta in vaultMetas)
                        {
                            var inMemoryItem = Items.FirstOrDefault(i => i.Entity.Id == meta.Id);
                            if (inMemoryItem != null)
                            {
                                Items.Remove(inMemoryItem);
                                FilteredItems.Remove(inMemoryItem);
                            }
                        }
                    }

                    // Only this set's own (now empty) shard files; never a whole folder that another set might share.
                    var vaultServiceDir = App.Services?.GetService<VaultService>();
                    if (vaultServiceDir != null)
                    {
                        await vaultServiceDir.DeleteEmptyShardsForSetAsync(setEntity.Id);
                    }

                    foreach (var meta in defaultMetas)
                    {
                        if (File.Exists(meta.CompleteFileName))
                        {
                            if (result.Permanent)
                            {
                                try { File.Delete(meta.CompleteFileName); } catch { }
                            }
                            else
                            {
                                RecycleBinHelper.SendToRecycleBin(meta.CompleteFileName);
                            }
                        }

                        _db.MetaEntities.Remove(meta);

                        var inMemoryItem = Items.FirstOrDefault(i => i.Entity.Id == meta.Id);
                        if (inMemoryItem != null)
                        {
                            Items.Remove(inMemoryItem);
                            FilteredItems.Remove(inMemoryItem);
                        }
                    }
                }
                else
                {
                    // Move the remaining library items to the Default set (vault items were moved above)
                    var defaultMetas = setItemMetas.Where(m => !m.IsVaultManaged).ToList();

                    foreach (var meta in defaultMetas)
                    {
                        meta.SetsEntityId = defaultSet?.Id;
                        var inMemoryItem = Items.FirstOrDefault(i => i.Entity.Id == meta.Id);
                        if (inMemoryItem != null)
                        {
                            inMemoryItem.Entity.SetsEntityId = defaultSet?.Id;
                        }
                    }

                    if (defaultSet != null) await SetDirtyTracker.MarkDirtyAsync(_db, new[] { defaultSet.Id });
                }

                _db.SetsEntities.Remove(setEntity);

                // A static bundle still holds the deleted set's mods until it is rebuilt.
                var options = _optionsMonitor?.CurrentValue;
                bool staticLibraryCache = options != null && !options.EnableSingleSourceVault &&
                    string.Equals(options.CacheMethod, "Static", StringComparison.OrdinalIgnoreCase);
                await SaveDeletionsAsync();
                if (staticLibraryCache && setItemMetas.Any(m => m.Enabled))
                {
                    // Written straight to the database: this context's copies of the other sets may be stale, and setting
                    // Dirty on a copy that already reads true would save nothing.
                    await _db.SetsEntities.Where(s => s.Id != setEntity.Id).ExecuteUpdateAsync(u => u.SetProperty(s => s.Dirty, true));
                }

                // Resource.cfg still lists the deleted set's cache or shard folder; rewrite it so the game stops loading it.
                try { await FreshScope.RunAsync<PKGManager>(pkg => pkg.SyncToSims3Async()); }
                catch (Exception syncEx) { AppLogger.LogError("Failed to update game files after deleting a set", syncEx, "ContentManagerViewModel"); }

                RecalculateSetCounts();
                await ReloadSetsTreeAsync();
                ApplyFilter();
                NotifyDirtyStateChanged();
            }
        }
        catch (Exception ex)
        {
            var message = DialogHelper.BuildDetailedExceptionMessage("An error occurred while deleting the set:", ex);
            await DialogHelper.ShowErrorAsync("Delete Error", message);
        }
    }

    private HashSet<long> GetAllSubSetIds(SetNodeViewModel node)
    {
        var ids = new HashSet<long>();
        if (node.Id.HasValue) ids.Add(node.Id.Value);
        foreach (var child in node.Children)
        {
            ids.UnionWith(GetAllSubSetIds(child));
        }
        return ids;
    }
}
