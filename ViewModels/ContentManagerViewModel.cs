using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PlumbobForge.Backend.Database;
using PlumbobForge.Backend.Services;
using PlumbobForge.Desktop.Services;
using PlumbobForge.Desktop.Services.Localization;
using PlumbobForge.Desktop.Utils;
using PlumbobForge.Desktop.Views.Dialogs;

namespace PlumbobForge.Desktop.ViewModels;

public partial class ContentManagerViewModel : ObservableObject
{
    private readonly AppDbContext _db;
    private readonly PKGManager _pkgManager;
    private readonly ThumbnailService _thumbnailService;
    private readonly UiStateService _uiStateService;
    private readonly NotificationService _notificationService;
    private readonly Microsoft.Extensions.Options.IOptionsMonitor<PlumbobForge.Backend.Configuration.PlumbobForgeOptions>? _optionsMonitor;
    private readonly Guid _notificationSubscriptionId;
    private bool _isInitializingState = false;
    private long? _savedSetId = null;

    public event Action<long>? RequestScrollToItem;
    public void ScrollToItem(long itemId) => RequestScrollToItem?.Invoke(itemId);
    private (long itemId, long? setId)? _pendingNavigateToItem = null;

    [ObservableProperty]
    private bool _isLoading = true;

    [ObservableProperty]
    private bool _isDragOver = false;

    [ObservableProperty]
    private string _importStatusText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchQuery))]
    private string _searchQuery = string.Empty;

    public bool HasSearchQuery => !string.IsNullOrEmpty(SearchQuery);

    [RelayCommand]
    public void ClearSearchQuery() => SearchQuery = string.Empty;

    [ObservableProperty]
    private SetNodeViewModel? _selectedSetNode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMultipleSetsSelected))]
    private int _selectedSetsCount = 0;

    public bool HasMultipleSetsSelected => SelectedSetsCount >= 2;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteItemsMenuHeader))]
    [NotifyPropertyChangedFor(nameof(ExportItemsMenuHeader))]
    [NotifyPropertyChangedFor(nameof(IsSingleItemSelected))]
    private int _selectedCount = 0;

    public string DeleteItemsMenuHeader => SelectedCount > 1 ? "Delete Items" : "Delete Item";

    public bool IsSingleItemSelected => SelectedCount == 1;
    public bool IsVaultActive => _optionsMonitor?.CurrentValue?.EnableSingleSourceVault ?? false;

    public string ExportItemsMenuHeader => SelectedCount > 1
        ? string.Format(LocalizationManager.Instance.GetString("library.export_selected_count") ?? "Export {0} Items", SelectedCount)
        : (LocalizationManager.Instance.GetString("library.export_item") ?? "Export Item");

    [ObservableProperty]
    private bool _hasSelectedItems = false;

    [ObservableProperty]
    private SetsEntity? _selectedMoveTargetSet;

    [ObservableProperty]
    private string _batchTagInput = string.Empty;

    [ObservableProperty]
    private string _batchPackageType = "CAS";

    [ObservableProperty]
    private string _currentSetSort = "DateCreated"; // "DateCreated", "NameAsc", "NameDesc"

    [ObservableProperty]
    private string _currentItemSort = "DateAdded"; // "DateAdded", "NameAsc", "NameDesc"

    [RelayCommand]
    public void SetItemSortMode(string sortMode)
    {
        CurrentItemSort = sortMode;
        SaveCurrentUiState();
        ApplyFilter();
    }

    [ObservableProperty]
    private bool _sortFavoritesFirst = true;

    public bool CanShowSortFavoritesFirst => SelectedSetNode?.IsFavorites != true;

    [RelayCommand]
    public void ToggleSortFavoritesFirst()
    {
        SortFavoritesFirst = !SortFavoritesFirst;
        SaveCurrentUiState();
        ApplyFilter();
    }

    [ObservableProperty]
    private bool _isSetsSidebarCollapsed = false;

    // The sidebar's open width; its right edge can be dragged between these limits.
    public const double SetsSidebarDefaultWidth = 260;
    public const double SetsSidebarMinWidth = 220;
    public const double SetsSidebarMaxWidth = 480;

    private double _setsSidebarWidth = SetsSidebarDefaultWidth;

    public double SetsSidebarWidth
    {
        get => _setsSidebarWidth;
        set
        {
            if (SetProperty(ref _setsSidebarWidth, ClampSetsSidebarWidth(value))) SaveCurrentUiState();
        }
    }

    public static double ClampSetsSidebarWidth(double width) =>
        double.IsFinite(width) ? Math.Clamp(Math.Round(width), SetsSidebarMinWidth, SetsSidebarMaxWidth) : SetsSidebarDefaultWidth;

    [ObservableProperty]
    private bool _isFiltersSidebarCollapsed = false;

    [ObservableProperty]
    private bool _isCompactListView = false;

    [ObservableProperty]
    private int _gridZoomLevel = 3; // 1 to 5, default 3 (middle)

    partial void OnIsCompactListViewChanged(bool value) => SaveCurrentUiState();
    partial void OnIsSetsSidebarCollapsedChanged(bool value) => SaveCurrentUiState();
    partial void OnIsFiltersSidebarCollapsedChanged(bool value) => SaveCurrentUiState();

    public double BaseItemWidth => GridZoomLevel switch
    {
        1 => 140.0,
        2 => 175.0,
        3 => 210.0,
        4 => 265.0,
        5 => 330.0,
        _ => 210.0
    };

    public double CardThumbnailHeight => GridZoomLevel switch
    {
        1 => 120.0,
        2 => 150.0,
        3 => 180.0,
        4 => 225.0,
        5 => 280.0,
        _ => 180.0
    };

    partial void OnGridZoomLevelChanged(int value)
    {
        ItemViewModel.GlobalThumbnailHeight = CardThumbnailHeight;
        foreach (var item in Items)
        {
            item.NotifyThumbnailHeightChanged();
        }
        if (_lastAvailableWidth > 0)
        {
            RecalculateColumns(_lastAvailableWidth);
        }
        else
        {
            RebuildRows();
        }
        SaveCurrentUiState();
    }

    private double _lastAvailableWidth = 0;

    public void RecalculateColumns(double availableWidth)
    {
        _lastAvailableWidth = availableWidth;
        int cols = Math.Max(1, (int)Math.Floor(availableWidth / BaseItemWidth));
        SetColumnCount(cols);
    }

    [RelayCommand]
    public void ToggleSetsSidebar() => IsSetsSidebarCollapsed = !IsSetsSidebarCollapsed;

    [RelayCommand]
    public void ToggleFiltersSidebar() => IsFiltersSidebarCollapsed = !IsFiltersSidebarCollapsed;

    [RelayCommand]
    public void SetGridView() => IsCompactListView = false;

    [RelayCommand]
    public void SetCompactListView() => IsCompactListView = true;

    [RelayCommand]
    public void ToggleViewMode() => IsCompactListView = !IsCompactListView;

    public ObservableCollection<SetNodeViewModel> RootSets { get; } = new();
    public ObservableCollection<SetsEntity> FlatSets { get; } = new();
    public RangeObservableCollection<ItemViewModel> Items { get; } = new();
    public RangeObservableCollection<ItemRowViewModel> FilteredRows { get; } = new();
    public RangeObservableCollection<ItemViewModel> FilteredItems { get; } = new();
    public int ColumnCount { get; private set; } = 4;
    public List<string> AvailablePackageTypes { get; } = new() { "CAS", "Build", "Buy", "Pattern", "Other" };

    [ObservableProperty]
    private ItemViewModel? _inspectedItem;

    [ObservableProperty]
    private bool _isDetailsModalOpen = false;

    [RelayCommand]
    public void OpenDetailsModal(ItemViewModel? item)
    {
        if (item == null) return;
        InspectedItem = item;
        IsDetailsModalOpen = true;
    }

    [RelayCommand]
    public void CloseDetailsModal()
    {
        IsDetailsModalOpen = false;
        InspectedItem = null;
    }

    public ContentManagerViewModel(
        AppDbContext db,
        PKGManager pkgManager,
        ThumbnailService thumbnailService,
        UiStateService uiStateService,
        NotificationService notificationService,
        Microsoft.Extensions.Options.IOptionsMonitor<PlumbobForge.Backend.Configuration.PlumbobForgeOptions>? optionsMonitor = null)
    {
        _db = db;
        _pkgManager = pkgManager;
        _thumbnailService = thumbnailService;
        _uiStateService = uiStateService;
        _notificationService = notificationService;
        _optionsMonitor = optionsMonitor ?? App.Services?.GetService<Microsoft.Extensions.Options.IOptionsMonitor<PlumbobForge.Backend.Configuration.PlumbobForgeOptions>>();
        _optionsMonitor?.OnChange((_, _) => Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { OnPropertyChanged(nameof(IsVaultActive)); OnPropertyChanged(nameof(ShowVaultItemActions)); }));
        ItemViewModel.GlobalThumbnailService = thumbnailService;
        ItemViewModel.GlobalThumbnailDirectory = thumbnailService.GetThumbnailDirectory();
        ItemViewModel.OnRenameRequested = item => _ = RenameItemAsync(item);
        ItemViewModel.OnEditTagsRequested = item => _ = EditItemTagsAsync(item);
        ItemViewModel.OnToggleEnableRequested = item => _ = ToggleEnableItemAsync(item);
        ItemViewModel.OnShowDetailsRequested = item => OpenDetailsModal(item);
        ItemViewModel.OnNoteChangedCallback = (item, note) => _ = SaveItemNoteAsync(item, note);
        ItemViewModel.OnToggleFavoriteRequested = item => _ = ToggleFavoriteItemAsync(item);
        ItemViewModel.OnRefreshRequested = item => _ = RefreshSingleItemAsync(item);
        ItemViewModel.AvailableSets = FlatSets;
        ItemViewModel.OnMoveToSetRequested = MoveModsItemToSetAsync;

        LocalizationManager.Instance.LanguageChanged += _ =>
        {
            var allNode = RootSets.FirstOrDefault(n => n.IsAllItems);
            if (allNode != null) allNode.Name = LocalizationManager.Instance.GetString("library.all_items");
            var favNode = RootSets.FirstOrDefault(n => n.IsFavorites);
            if (favNode != null) favNode.Name = LocalizationManager.Instance.GetString("library.favorites");
            OnPropertyChanged(nameof(DeleteItemsMenuHeader));
            OnPropertyChanged(nameof(ExportItemsMenuHeader));
        };
        
        _notificationSubscriptionId = _notificationService.Subscribe(async payload =>
        {
            if (payload.Contains("library_changed") || payload.Contains("items_imported"))
            {
                await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    await LoadDataAsync(quiet: true);
                });
            }
        });

        RestoreUiState();
        IsLoading = true;
    }

    private void RestoreUiState()
    {
        _isInitializingState = true;
        try
        {
            var state = _uiStateService.LoadState();
            IsCompactListView = state.IsCompactListView;
            GridZoomLevel = state.GridZoomLevel;
            _savedSetId = state.SelectedSetId;
            IsSetsSidebarCollapsed = state.IsSetsSidebarCollapsed;
            _setsSectionCollapsed = state.IsSetsSectionCollapsed;
            _modsSectionCollapsed = state.IsModsSectionCollapsed;
            SetsSidebarWidth = state.SetsSidebarWidth;
            _recentMoveSetIds = state.RecentMoveSetIds?.ToList() ?? new();
            _smartSets = state.SmartSets?.Where(s => !string.IsNullOrEmpty(s.Id)).ToList() ?? new();
            _savedSmartSetId = state.SelectedSmartSetId;
            _filtersBeforeSmart = state.SelectedSmartSetId != null ? state.FiltersBeforeSmartSet : null;
            _smartSectionCollapsed = state.IsSmartSectionCollapsed;
            IsFiltersSidebarCollapsed = state.IsFiltersSidebarCollapsed;
            if (!string.IsNullOrEmpty(state.CurrentItemSort)) CurrentItemSort = state.CurrentItemSort;
            if (!string.IsNullOrEmpty(state.CurrentSetSort)) CurrentSetSort = state.CurrentSetSort;
            SortFavoritesFirst = state.SortFavoritesFirst;

            // Main Type Filters
            FilterTypeCAS = state.FilterTypeCAS;
            FilterTypeBuildBuy = state.FilterTypeBuildBuy;
            FilterTypeOther = state.FilterTypeOther;

            // CAS Categories
            FilterCasHair = state.FilterCasHair;
            FilterCasFullBody = state.FilterCasFullBody;
            FilterCasTops = state.FilterCasTops;
            FilterCasBottoms = state.FilterCasBottoms;
            FilterCasShoes = state.FilterCasShoes;
            FilterCasDetails = state.FilterCasDetails;
            FilterCasSkins = state.FilterCasSkins;
            FilterCasAccessories = state.FilterCasAccessories;
            FilterCasSliders = state.FilterCasSliders;
            FilterCasPresets = state.FilterCasPresets;
            FilterCasOther = state.FilterCasOther;

            // Ages
            FilterAgeBaby = state.FilterAgeBaby;
            FilterAgeToddler = state.FilterAgeToddler;
            FilterAgeChild = state.FilterAgeChild;
            FilterAgeTeen = state.FilterAgeTeen;
            FilterAgeYoungAdult = state.FilterAgeYoungAdult;
            FilterAgeAdult = state.FilterAgeAdult;
            FilterAgeElder = state.FilterAgeElder;

            // Gender
            FilterGenderMale = state.FilterGenderMale;
            FilterGenderFemale = state.FilterGenderFemale;

            // Outfit Categories
            FilterOutfitEveryday = state.FilterOutfitEveryday;
            FilterOutfitFormal = state.FilterOutfitFormal;
            FilterOutfitSleepwear = state.FilterOutfitSleepwear;
            FilterOutfitSwimwear = state.FilterOutfitSwimwear;
            FilterOutfitAthletic = state.FilterOutfitAthletic;
            FilterOutfitCareer = state.FilterOutfitCareer;
            FilterOutfitOuterwear = state.FilterOutfitOuterwear;

            // Build/Buy Kinds
            FilterBBObjects = state.FilterBBObjects;
            FilterBBDoorsWindows = state.FilterBBDoorsWindows;
            FilterBBLandscaping = state.FilterBBLandscaping;
            FilterBBWallsFloors = state.FilterBBWallsFloors;
            FilterBBTerrain = state.FilterBBTerrain;
            FilterBBFencesRailings = state.FilterBBFencesRailings;
            FilterBBStairs = state.FilterBBStairs;
            FilterBBRoofs = state.FilterBBRoofs;
            FilterBBOtherBuild = state.FilterBBOtherBuild;

            // Build/Buy Rooms
            FilterBBRoomLiving = state.FilterBBRoomLiving;
            FilterBBRoomDining = state.FilterBBRoomDining;
            FilterBBRoomKitchen = state.FilterBBRoomKitchen;
            FilterBBRoomNursery = state.FilterBBRoomNursery;
            FilterBBRoomBathroom = state.FilterBBRoomBathroom;
            FilterBBRoomLaundry = state.FilterBBRoomLaundry;
            FilterBBRoomBedroom = state.FilterBBRoomBedroom;
            FilterBBRoomStudy = state.FilterBBRoomStudy;
            FilterBBRoomOutdoor = state.FilterBBRoomOutdoor;
            FilterBBRoomCommunity = state.FilterBBRoomCommunity;
            FilterBBRoomResort = state.FilterBBRoomResort;

            // Build/Buy Functions
            FilterBBFuncAppliances = state.FilterBBFuncAppliances;
            FilterBBFuncElectronics = state.FilterBBFuncElectronics;
            FilterBBFuncEntertainment = state.FilterBBFuncEntertainment;
            FilterBBFuncLighting = state.FilterBBFuncLighting;
            FilterBBFuncPlumbing = state.FilterBBFuncPlumbing;
            FilterBBFuncDecor = state.FilterBBFuncDecor;
            FilterBBFuncKids = state.FilterBBFuncKids;
            FilterBBFuncStorage = state.FilterBBFuncStorage;
            FilterBBFuncComfort = state.FilterBBFuncComfort;
            FilterBBFuncSurfaces = state.FilterBBFuncSurfaces;
            FilterBBFuncVehicles = state.FilterBBFuncVehicles;
            FilterBBFuncPets = state.FilterBBFuncPets;
            FilterBBFuncMisc = state.FilterBBFuncMisc;

            // Build/Buy Price
            FilterBBPriceMin = state.FilterBBPriceMin;
            FilterBBPriceMax = state.FilterBBPriceMax;

            // Other Sub-Categories
            FilterOtherWorlds = state.FilterOtherWorlds;
            FilterOtherSims = state.FilterOtherSims;
            FilterOtherLots = state.FilterOtherLots;
            FilterOtherMisc = state.FilterOtherMisc;

            // Mode
            FilterModeEnabled = state.FilterModeEnabled;
            FilterModeDisabled = state.FilterModeDisabled;
            FilterModeOptimizedOnly = state.FilterModeOptimizedOnly;

            // Script mods
            FilterScriptMods = state.FilterScriptMods;
            FilterCoreMods = state.FilterCoreMods;
            FilterNoScript = state.FilterNoScript;

            // Accordion Expansion States
            IsTypeExpanded = state.IsTypeExpanded;
            IsCasSubFiltersExpanded = state.IsCasSubFiltersExpanded;
            IsCasCategoryExpanded = state.IsCasCategoryExpanded;
            IsCasAgeExpanded = state.IsCasAgeExpanded;
            IsCasGenderExpanded = state.IsCasGenderExpanded;
            IsCasOutfitExpanded = state.IsCasOutfitExpanded;
            IsBBSubFiltersExpanded = state.IsBBSubFiltersExpanded;
            IsBBKindExpanded = state.IsBBKindExpanded;
            IsBBRoomExpanded = state.IsBBRoomExpanded;
            IsBBFunctionExpanded = state.IsBBFunctionExpanded;
            IsBBPriceExpanded = state.IsBBPriceExpanded;
            IsOtherSubExpanded = state.IsOtherSubExpanded;
            IsModeExpanded = state.IsModeExpanded;
            IsScriptExpanded = state.IsScriptExpanded;

            ItemViewModel.GlobalThumbnailHeight = CardThumbnailHeight;
        }
        finally
        {
            _isInitializingState = false;
        }
    }

    public void SaveCurrentUiState(bool immediate = false)
    {
        if (_isInitializingState) return;

        var state = new ContentManagerUiState
        {
            IsCompactListView = IsCompactListView,
            GridZoomLevel = GridZoomLevel,
            SelectedSetId = SelectedSetNode?.Id ?? _savedSetId,
            IsSetsSidebarCollapsed = IsSetsSidebarCollapsed,
            IsSetsSectionCollapsed = _setsSectionCollapsed,
            IsModsSectionCollapsed = _modsSectionCollapsed,
            SetsSidebarWidth = SetsSidebarWidth,
            RecentMoveSetIds = _recentMoveSetIds.ToList(),
            SmartSets = _smartSets.ToList(),
            SelectedSmartSetId = SelectedSetNode?.SmartSetId ?? _savedSmartSetId,
            FiltersBeforeSmartSet = _appliedSmartNode != null ? _filtersBeforeSmart : null,
            IsSmartSectionCollapsed = _smartSectionCollapsed,
            IsFiltersSidebarCollapsed = IsFiltersSidebarCollapsed,
            CurrentItemSort = CurrentItemSort,
            CurrentSetSort = CurrentSetSort,
            SortFavoritesFirst = SortFavoritesFirst,

            FilterTypeCAS = FilterTypeCAS,
            FilterTypeBuildBuy = FilterTypeBuildBuy,
            FilterTypeOther = FilterTypeOther,

            FilterCasHair = FilterCasHair,
            FilterCasFullBody = FilterCasFullBody,
            FilterCasTops = FilterCasTops,
            FilterCasBottoms = FilterCasBottoms,
            FilterCasShoes = FilterCasShoes,
            FilterCasDetails = FilterCasDetails,
            FilterCasSkins = FilterCasSkins,
            FilterCasAccessories = FilterCasAccessories,
            FilterCasSliders = FilterCasSliders,
            FilterCasPresets = FilterCasPresets,
            FilterCasOther = FilterCasOther,

            FilterAgeBaby = FilterAgeBaby,
            FilterAgeToddler = FilterAgeToddler,
            FilterAgeChild = FilterAgeChild,
            FilterAgeTeen = FilterAgeTeen,
            FilterAgeYoungAdult = FilterAgeYoungAdult,
            FilterAgeAdult = FilterAgeAdult,
            FilterAgeElder = FilterAgeElder,

            FilterGenderMale = FilterGenderMale,
            FilterGenderFemale = FilterGenderFemale,

            FilterOutfitEveryday = FilterOutfitEveryday,
            FilterOutfitFormal = FilterOutfitFormal,
            FilterOutfitSleepwear = FilterOutfitSleepwear,
            FilterOutfitSwimwear = FilterOutfitSwimwear,
            FilterOutfitAthletic = FilterOutfitAthletic,
            FilterOutfitCareer = FilterOutfitCareer,
            FilterOutfitOuterwear = FilterOutfitOuterwear,

            FilterBBObjects = FilterBBObjects,
            FilterBBDoorsWindows = FilterBBDoorsWindows,
            FilterBBLandscaping = FilterBBLandscaping,
            FilterBBWallsFloors = FilterBBWallsFloors,
            FilterBBTerrain = FilterBBTerrain,
            FilterBBFencesRailings = FilterBBFencesRailings,
            FilterBBStairs = FilterBBStairs,
            FilterBBRoofs = FilterBBRoofs,
            FilterBBOtherBuild = FilterBBOtherBuild,

            FilterBBRoomLiving = FilterBBRoomLiving,
            FilterBBRoomDining = FilterBBRoomDining,
            FilterBBRoomKitchen = FilterBBRoomKitchen,
            FilterBBRoomNursery = FilterBBRoomNursery,
            FilterBBRoomBathroom = FilterBBRoomBathroom,
            FilterBBRoomLaundry = FilterBBRoomLaundry,
            FilterBBRoomBedroom = FilterBBRoomBedroom,
            FilterBBRoomStudy = FilterBBRoomStudy,
            FilterBBRoomOutdoor = FilterBBRoomOutdoor,
            FilterBBRoomCommunity = FilterBBRoomCommunity,
            FilterBBRoomResort = FilterBBRoomResort,

            FilterBBFuncAppliances = FilterBBFuncAppliances,
            FilterBBFuncElectronics = FilterBBFuncElectronics,
            FilterBBFuncEntertainment = FilterBBFuncEntertainment,
            FilterBBFuncLighting = FilterBBFuncLighting,
            FilterBBFuncPlumbing = FilterBBFuncPlumbing,
            FilterBBFuncDecor = FilterBBFuncDecor,
            FilterBBFuncKids = FilterBBFuncKids,
            FilterBBFuncStorage = FilterBBFuncStorage,
            FilterBBFuncComfort = FilterBBFuncComfort,
            FilterBBFuncSurfaces = FilterBBFuncSurfaces,
            FilterBBFuncVehicles = FilterBBFuncVehicles,
            FilterBBFuncPets = FilterBBFuncPets,
            FilterBBFuncMisc = FilterBBFuncMisc,

            FilterBBPriceMin = FilterBBPriceMin,
            FilterBBPriceMax = FilterBBPriceMax,

            FilterOtherWorlds = FilterOtherWorlds,
            FilterOtherSims = FilterOtherSims,
            FilterOtherLots = FilterOtherLots,
            FilterOtherMisc = FilterOtherMisc,

            FilterModeEnabled = FilterModeEnabled,
            FilterModeDisabled = FilterModeDisabled,
            FilterModeOptimizedOnly = FilterModeOptimizedOnly,

            FilterScriptMods = FilterScriptMods,
            FilterCoreMods = FilterCoreMods,
            FilterNoScript = FilterNoScript,

            IsTypeExpanded = IsTypeExpanded,
            IsCasSubFiltersExpanded = IsCasSubFiltersExpanded,
            IsCasCategoryExpanded = IsCasCategoryExpanded,
            IsCasAgeExpanded = IsCasAgeExpanded,
            IsCasGenderExpanded = IsCasGenderExpanded,
            IsCasOutfitExpanded = IsCasOutfitExpanded,
            IsBBSubFiltersExpanded = IsBBSubFiltersExpanded,
            IsBBKindExpanded = IsBBKindExpanded,
            IsBBRoomExpanded = IsBBRoomExpanded,
            IsBBFunctionExpanded = IsBBFunctionExpanded,
            IsBBPriceExpanded = IsBBPriceExpanded,
            IsOtherSubExpanded = IsOtherSubExpanded,
            IsModeExpanded = IsModeExpanded,
            IsScriptExpanded = IsScriptExpanded
        };

        _uiStateService?.SaveState(state, immediate);
    }

    public SetNodeViewModel? FindNodeById(IEnumerable<SetNodeViewModel> nodes, long id)
    {
        foreach (var node in nodes)
        {
            if (node.Id == id) return node;
            var childMatch = FindNodeById(node.Children, id);
            if (childMatch != null) return childMatch;
        }
        return null;
    }

    public void SetColumnCount(int columns)
    {
        if (columns < 1) columns = 1;
        if (ColumnCount != columns)
        {
            ColumnCount = columns;
            RebuildRows();
        }
    }

    public void RebuildRows()
    {
        int cols = ColumnCount > 0 ? ColumnCount : 4;
        var items = FilteredItems;
        var newRows = new List<ItemRowViewModel>((items.Count + cols - 1) / cols);
        for (int i = 0; i < items.Count; i += cols)
        {
            int count = Math.Min(cols, items.Count - i);
            var rowItems = new List<ItemViewModel>(count);
            for (int j = 0; j < count; j++)
            {
                rowItems.Add(items[i + j]);
            }
            newRows.Add(new ItemRowViewModel(rowItems, cols));
        }
        FilteredRows.ReplaceAll(newRows);
    }

    private bool _isDataLoading = false;

    // Sets whose chain of parents ends at the top. A set in a loop of parents (A in B, B in A) would otherwise be
    // nobody's child and not at the top either, so it and its items would be missing from the sidebar.
    private static HashSet<long> SetsReachingTop(List<PlumbobForge.Backend.Database.SetsEntity> sets)
    {
        var byId = sets.ToDictionary(s => s.Id);
        var ok = new HashSet<long>();
        foreach (var set in sets)
        {
            var seen = new HashSet<long>();
            var current = set;
            while (current.ParentSetsEntityId is long parent && byId.TryGetValue(parent, out var next) && seen.Add(current.Id)) current = next;
            if (current.ParentSetsEntityId is not long p || !byId.ContainsKey(p)) ok.Add(set.Id);
        }
        if (ok.Count < sets.Count) AppLogger.LogWarning($"{sets.Count - ok.Count} sets have parents that loop; shown at the top", null, "ContentManagerViewModel");
        return ok;
    }

    private bool _hasLoadedOnce;
    private bool _reloadWanted;

    // quiet: a reload nobody asked for (the startup scan, the folder watchers, after a delete). It shows no loading
    // overlay, keeps the selection and swaps everything in one go. The first load always shows the overlay.
    public async Task LoadDataAsync(bool quiet = false)
    {
        // The load under way may have read the database before what this one is about.
        if (_isDataLoading) { _reloadWanted = true; return; }
        _isDataLoading = true;
        bool overlay = !quiet || !_hasLoadedOnce;
        if (overlay) IsLoading = true;
        IsModsOnly = PlumbobForge.Backend.Configuration.ModsFolderSupport.ModsOnly;
        try
        {
            do
            {
                _reloadWanted = false;
                await LoadDataCoreAsync(quiet: !overlay);
                _hasLoadedOnce = true;
                if (overlay) IsLoading = false;
                overlay = false;
            }
            while (_reloadWanted);
        }
        finally
        {
            _isDataLoading = false;
            if (overlay) IsLoading = false;
        }
    }

    private async Task LoadDataCoreAsync(bool quiet)
    {
        using var scope = App.Services?.CreateScope();
        var db = scope != null ? scope.ServiceProvider.GetRequiredService<AppDbContext>() : _db;
        var setsList = await db.SetsEntities.AsNoTracking().ToListAsync();

        SetNodeViewModel? modsSelectionBefore = null;
        (SetNodeViewModel AllItems, SetNodeViewModel Favorites)? roots = null;
        if (!quiet)
        {
            // The sets show at once, then the window, header and loading animation get a frame before the items load.
            modsSelectionBefore = SelectedSetNode?.IsModsNode == true ? SelectedSetNode : null;
            roots = BuildSetTree(setsList);
            await Task.Delay(150);
        }

        var modsFolders = await LoadModsFoldersAsync(db);
        // Cards of items that did not change are kept, with their thumbnails.
        var known = new Dictionary<long, ItemViewModel>();
        if (quiet)
        {
            foreach (var item in Items) known[item.Entity.Id] = item;
        }

        // Items are read off the UI thread.
        var (items, counts, totalCount, optimized) = await Task.Run(async () =>
        {
            using var itemScope = App.Services?.CreateScope();
            var itemDb = itemScope != null ? itemScope.ServiceProvider.GetRequiredService<AppDbContext>() : _db;
            // Mods folder files are items too; MetaEntities leaves them out.
            var itemsList = await itemDb.AllMetaEntities.AsNoTracking().ToListAsync();
            _thumbnailService.RefreshStalePreviews(itemsList);

            var itemVms = new List<ItemViewModel>(itemsList.Count);
            var itemCounts = new Dictionary<long, int>();
            var optimizedAt = OptimizedItemsSafe();

            foreach (var item in itemsList)
            {
                itemVms.Add(known.TryGetValue(item.Id, out var had) && had.ShowsAlready(item) ? had : new ItemViewModel(item));
                if (item.SetsEntityId.HasValue)
                {
                    itemCounts[item.SetsEntityId.Value] = itemCounts.GetValueOrDefault(item.SetsEntityId.Value, 0) + 1;
                }
            }

            return (itemVms, itemCounts, itemsList.Count, optimizedAt);
        });

        // From here on nothing is awaited, so a quiet reload shows up as one change.
        _modsFolders = modsFolders;
        var selectedIds = quiet ? Items.Where(i => i.IsSelected).Select(i => i.Entity.Id).ToHashSet() : new HashSet<long>();
        foreach (var item in items)
        {
            item.OptimizedAt = optimized.TryGetValue(item.Entity.Id, out var at) ? at : null;
            // A kept card has its selection already.
            if (item.OnSelectionChanged != null) continue;
            item.IsSelected = selectedIds.Contains(item.Entity.Id);
            item.OnSelectionChanged = UpdateSelectionState;
        }

        _isQuietReload = quiet;
        try
        {
            var offNodes = quiet ? OffNodeKeys() : new HashSet<(bool, long)>();
            if (quiet)
            {
                modsSelectionBefore = SelectedSetNode?.IsModsNode == true ? SelectedSetNode : null;
                roots = BuildSetTree(setsList);
            }
            var (allItemsNode, favoritesNode) = roots!.Value;

            allItemsNode.ItemCount = totalCount;
            favoritesNode.ItemCount = items.Count(i => i.IsFavorite);
            foreach (var rootNode in RootSets)
            {
                if (rootNode.Id.HasValue)
                {
                    rootNode.CalculateItemCount(counts, ShowSubfolderItems);
                }
            }

            // Items waiting behind an Undo toast stay out of the list until the delete runs or is undone.
            bool anyPending = items.Any(IsDeletePending);
            if (anyPending) items = items.Where(i => !IsDeletePending(i)).ToList();
            if (!quiet || !items.SequenceEqual(Items)) Items.ReplaceAll(items);
            if (anyPending) RecalculateSetCounts();
            PlaceModsNode(items.Any(i => i.Entity.IsModsItem), modsSelectionBefore);
            RestoreOffNodes(offNodes);
            _ = RefreshConfigurationStateAsync();
            RecalculateModsCounts();

            UpdateSelectionState();
        }
        finally
        {
            _isQuietReload = false;
        }
        ApplyFilter(keepIfSame: quiet);
        NotifyDirtyStateChanged();

        if (_pendingNavigateToItem.HasValue)
        {
            var pending = _pendingNavigateToItem.Value;
            _pendingNavigateToItem = null;
            if (pending.setId.HasValue)
            {
                SelectSetById(pending.setId.Value, pending.itemId);
            }
            else
            {
                SelectAllItemsAndSelectItem(pending.itemId);
            }
        }
    }

    // Set while a quiet reload rebuilds the tree: the list is filtered once, at the end.
    private bool _isQuietReload;

    private HashSet<(bool Mods, long Id)> OffNodeKeys() => AllSetNodes(RootSets).Where(n => n.IsOffInConfiguration)
        .Select(n => n.ModsFolder != null ? (true, n.ModsFolder.Id) : (false, n.Id ?? 0)).ToHashSet();

    // Until RefreshConfigurationStateAsync has read it again, so sets that are off don't flash as on.
    private void RestoreOffNodes(HashSet<(bool Mods, long Id)> off)
    {
        if (off.Count == 0) return;
        foreach (var node in AllSetNodes(RootSets))
        {
            if (node.CanToggleInConfiguration && off.Contains(node.ModsFolder != null ? (true, node.ModsFolder.Id) : (false, node.Id ?? 0))) node.IsOffInConfiguration = true;
        }
    }

    private (SetNodeViewModel AllItems, SetNodeViewModel Favorites) BuildSetTree(List<PlumbobForge.Backend.Database.SetsEntity> setsList)
    {
        FlatSets.Clear();
        foreach (var set in setsList)
        {
            FlatSets.Add(set);
        }

        var treeState = CaptureSetTreeState();
        RootSets.Clear();
        var allItemsNode = new SetNodeViewModel(LocalizationManager.Instance.GetString("library.all_items"), null);
        RootSets.Add(allItemsNode);
        var favoritesNode = new SetNodeViewModel(LocalizationManager.Instance.GetString("library.favorites"), null)
        {
            IsFavorites = true,
            Icon = "SolidStar",
            Color = "#f59e0b"
        };
        RootSets.Add(favoritesNode);

        var nodeMap = setsList.ToDictionary(s => s.Id, s => new SetNodeViewModel(s));
        var reachesTop = SetsReachingTop(setsList);
        foreach (var set in setsList)
        {
            var node = nodeMap[set.Id];
            if (set.ParentSetsEntityId.HasValue && reachesTop.Contains(set.Id) && nodeMap.TryGetValue(set.ParentSetsEntityId.Value, out var parentNode))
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

        // A reload keeps whatever was selected; the first load goes back to the set saved with the UI state.
        SetNodeViewModel? targetNode = RestoredSelection(treeState, favoritesNode);
        if (targetNode == null && treeState.Selected == null && _savedSetId.HasValue)
        {
            targetNode = FindNodeById(RootSets, _savedSetId.Value);
        }
        SelectedSetNode = targetNode ?? allItemsNode;
        // Mark the restored set (and the rest of a multi-selection) selected too, or the sidebar shows no
        // highlight until it is clicked.
        ApplyRestoredSelection(treeState);
        return (allItemsNode, favoritesNode);
    }

    public void NotifyDirtyStateChanged()
    {
        var mainVm = App.Services?.GetService<MainViewModel>();
        if (mainVm != null)
        {
            _ = mainVm.RefreshDirtyStateAsync();
        }

        if (_notificationService != null)
        {
            _ = _notificationService.BroadcastAsync("sets_changed", new { timestamp = DateTime.UtcNow });
        }
    }

    public void RecalculateSetCounts()
    {
        var itemCounts = new Dictionary<long, int>();
        foreach (var item in Items)
        {
            if (item.Entity.SetsEntityId.HasValue)
            {
                itemCounts[item.Entity.SetsEntityId.Value] = itemCounts.GetValueOrDefault(item.Entity.SetsEntityId.Value, 0) + 1;
            }
        }

        var allItemsNode = RootSets.FirstOrDefault(n => n.IsAllItems);
        if (allItemsNode != null)
        {
            allItemsNode.ItemCount = Items.Count;
        }

        var favoritesNode = RootSets.FirstOrDefault(n => n.IsFavorites);
        if (favoritesNode != null)
        {
            favoritesNode.ItemCount = Items.Count(i => i.IsFavorite);
        }

        foreach (var rootNode in RootSets)
        {
            if (rootNode.Id.HasValue)
            {
                rootNode.CalculateItemCount(itemCounts, ShowSubfolderItems);
            }
        }

        RecalculateModsCounts();
        UpdateSetsHeaderCount();
    }

    [RelayCommand]
    public async Task ImportDroppedFilesAsync(string[] filePaths)
    {
        if (filePaths == null || filePaths.Length == 0) return;

        // Check if any files or archive contents are duplicates
        string duplicateAction = "rename";
        var existingNames = Items.Select(i => i.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidateNames = new List<string>();
        foreach (var p in filePaths)
        {
            if (PKGManager.IsArchiveExtension(p))
            {
                candidateNames.AddRange(ArchiveService.GetArchivePackageFileNames(p));
            }
            else
            {
                candidateNames.Add(Path.GetFileName(p));
            }
        }

        bool hasDuplicates = candidateNames.Any(n => existingNames.Contains(n));

        if (hasDuplicates)
        {
            duplicateAction = await DialogHelper.ShowDuplicateAlertAsync(
                "Duplicate Files Detected",
                "Some of the dropped files already exist in your library. Choose how to handle duplicates:");

            if (duplicateAction == "cancel") return;
        }

        IsLoading = true;
        ImportStatusText = "Importing dropped files...";
        try
        {
            long? targetSetId = SelectedSetNode?.Id;
            // Dropped on a Mods folder (or the Mods Folder node: Mods/Packages), the files go into the Mods folder.
            long? targetModsFolderId = SelectedSetNode?.ModsFolder?.Id
                ?? (SelectedSetNode?.IsModsRoot == true ? DefaultModsImportFolderId() : null);
            await SetDirtyTracker.RefreshTrackedSetsAsync(_db);
            await Task.Run(async () =>
            {
                await _pkgManager.ImportFilesAsync(filePaths, msg =>
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        ImportStatusText = msg;
                    });
                }, duplicateAction, targetSetId, targetModsFolderId);
            });

            await LoadDataAsync();
        }
        finally
        {
            IsLoading = false;
            ImportStatusText = string.Empty;
        }
    }

    private async Task SaveItemNoteAsync(ItemViewModel item, string? note)
    {
        try
        {
            var meta = await _db.AllMetaEntities.FirstOrDefaultAsync(m => m.Id == item.Id);
            if (meta != null)
            {
                meta.Description = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
                await _db.SaveChangesAsync();
            }
        }
        catch
        {
            // Ignore background save errors
        }
    }

    [RelayCommand]
    public async Task RebuildCacheAsync(bool forceRebuild = false)
    {
        await RunRebuildAsync(forceRebuild);
    }

    private async Task<bool> RunRebuildAsync(bool forceRebuild)
    {
        // A delete waiting behind Undo has to land before the cache is built from the library.
        if (App.Services?.GetService<ActionToastService>() is { } toast) await toast.CommitPendingAsync();
        var mainVm = App.Services?.GetService<MainViewModel>();
        var modal = new TaskProgressModalViewModel();
        modal.Start(LocalizationManager.Instance.GetString(forceRebuild ? "progress.force_rebuilding_cache" : "progress.rebuilding_cache"));

        if (mainVm != null)
        {
            mainVm.ActiveProgressModal = modal;
        }

        modal.Closed += () =>
        {
            if (mainVm != null)
            {
                mainVm.ActiveProgressModal = null;
            }
        };

        bool success = false;
        try
        {
            // A fresh scope: this view model's own PKGManager keeps rows loaded long ago and would miss dirty flags set since.
            await Task.Run(() => FreshScope.RunAsync<PKGManager>(pkgManager =>
                pkgManager.RunAsync(isRefresh: true, onProgress: null, progress: modal, forceRebuild: forceRebuild)));
            success = true;
            modal.Finish(success: true);

            if (modal.CloseAppOnFinish && success)
            {
                await Task.Delay(400);
                if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop)
                {
                    desktop.Shutdown();
                    return success;
                }
            }

            await LoadDataAsync();
        }
        catch (Exception ex)
        {
            AppLogger.LogError("Error rebuilding cache", ex, "ContentManagerViewModel");
            modal.Finish(success: false);
        }
        return success;
    }
}
