using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlumbobForge.Backend.Services;

namespace PlumbobForge.Desktop.ViewModels;

public partial class ContentManagerViewModel
{
    private static readonly char[] CasFilterDelimiters = new[] { ',', ';', ' ' };

    // Main Type Filters
    [ObservableProperty] private bool _filterTypeCAS = true;
    [ObservableProperty] private bool _filterTypeBuildBuy = true;
    [ObservableProperty] private bool _filterTypeOther = true;

    // Script mods: plain script mods, core mods, and packages without a script
    [ObservableProperty] private bool _filterScriptMods = true;
    [ObservableProperty] private bool _filterCoreMods = true;
    [ObservableProperty] private bool _filterNoScript = true;

    // CAS Categories
    [ObservableProperty] private bool _filterCasHair = true;
    [ObservableProperty] private bool _filterCasFullBody = true;
    [ObservableProperty] private bool _filterCasTops = true;
    [ObservableProperty] private bool _filterCasBottoms = true;
    [ObservableProperty] private bool _filterCasShoes = true;
    [ObservableProperty] private bool _filterCasDetails = true;
    [ObservableProperty] private bool _filterCasSkins = true;
    [ObservableProperty] private bool _filterCasAccessories = true;
    [ObservableProperty] private bool _filterCasSliders = true;
    [ObservableProperty] private bool _filterCasPresets = true;
    [ObservableProperty] private bool _filterCasOther = true;

    // Ages
    [ObservableProperty] private bool _filterAgeBaby = true;
    [ObservableProperty] private bool _filterAgeToddler = true;
    [ObservableProperty] private bool _filterAgeChild = true;
    [ObservableProperty] private bool _filterAgeTeen = true;
    [ObservableProperty] private bool _filterAgeYoungAdult = true;
    [ObservableProperty] private bool _filterAgeAdult = true;
    [ObservableProperty] private bool _filterAgeElder = true;

    // Gender
    [ObservableProperty] private bool _filterGenderMale = true;
    [ObservableProperty] private bool _filterGenderFemale = true;

    // Outfit Categories
    [ObservableProperty] private bool _filterOutfitEveryday = true;
    [ObservableProperty] private bool _filterOutfitFormal = true;
    [ObservableProperty] private bool _filterOutfitSleepwear = true;
    [ObservableProperty] private bool _filterOutfitSwimwear = true;
    [ObservableProperty] private bool _filterOutfitAthletic = true;
    [ObservableProperty] private bool _filterOutfitCareer = true;
    [ObservableProperty] private bool _filterOutfitOuterwear = true;

    // Build/Buy Kinds
    [ObservableProperty] private bool _filterBBObjects = true;
    [ObservableProperty] private bool _filterBBDoorsWindows = true;
    [ObservableProperty] private bool _filterBBLandscaping = true;
    [ObservableProperty] private bool _filterBBWallsFloors = true;
    [ObservableProperty] private bool _filterBBTerrain = true;
    [ObservableProperty] private bool _filterBBFencesRailings = true;
    [ObservableProperty] private bool _filterBBStairs = true;
    [ObservableProperty] private bool _filterBBRoofs = true;
    [ObservableProperty] private bool _filterBBOtherBuild = true;

    // Build/Buy Rooms
    [ObservableProperty] private bool _filterBBRoomLiving = true;
    [ObservableProperty] private bool _filterBBRoomDining = true;
    [ObservableProperty] private bool _filterBBRoomKitchen = true;
    [ObservableProperty] private bool _filterBBRoomNursery = true;
    [ObservableProperty] private bool _filterBBRoomBathroom = true;
    [ObservableProperty] private bool _filterBBRoomLaundry = true;
    [ObservableProperty] private bool _filterBBRoomBedroom = true;
    [ObservableProperty] private bool _filterBBRoomStudy = true;
    [ObservableProperty] private bool _filterBBRoomOutdoor = true;
    [ObservableProperty] private bool _filterBBRoomCommunity = true;
    [ObservableProperty] private bool _filterBBRoomResort = true;

    // Build/Buy Functions
    [ObservableProperty] private bool _filterBBFuncAppliances = true;
    [ObservableProperty] private bool _filterBBFuncElectronics = true;
    [ObservableProperty] private bool _filterBBFuncEntertainment = true;
    [ObservableProperty] private bool _filterBBFuncLighting = true;
    [ObservableProperty] private bool _filterBBFuncPlumbing = true;
    [ObservableProperty] private bool _filterBBFuncDecor = true;
    [ObservableProperty] private bool _filterBBFuncKids = true;
    [ObservableProperty] private bool _filterBBFuncStorage = true;
    [ObservableProperty] private bool _filterBBFuncComfort = true;
    [ObservableProperty] private bool _filterBBFuncSurfaces = true;
    [ObservableProperty] private bool _filterBBFuncVehicles = true;
    [ObservableProperty] private bool _filterBBFuncPets = true;
    [ObservableProperty] private bool _filterBBFuncMisc = true;

    // Build/Buy Price range (null = no limit)
    [ObservableProperty] private decimal? _filterBBPriceMin;
    [ObservableProperty] private decimal? _filterBBPriceMax;

    // Other Sub-Categories
    [ObservableProperty] private bool _filterOtherWorlds = true;
    [ObservableProperty] private bool _filterOtherSims = true;
    [ObservableProperty] private bool _filterOtherLots = true;
    [ObservableProperty] private bool _filterOtherMisc = true;

    // Mode
    [ObservableProperty] private bool _filterModeEnabled = true;
    [ObservableProperty] private bool _filterModeDisabled = true;
    [ObservableProperty] private bool _filterModeOptimizedOnly;

    // Collapsible Accordion Section States
    [ObservableProperty] private bool _isTypeExpanded = true;
    [ObservableProperty] private bool _isCasSubFiltersExpanded = true;
    [ObservableProperty] private bool _isCasCategoryExpanded = true;
    [ObservableProperty] private bool _isCasAgeExpanded = true;
    [ObservableProperty] private bool _isCasGenderExpanded = true;
    [ObservableProperty] private bool _isCasOutfitExpanded = true;
    [ObservableProperty] private bool _isBBSubFiltersExpanded = true;
    [ObservableProperty] private bool _isBBKindExpanded = true;
    [ObservableProperty] private bool _isBBRoomExpanded = true;
    [ObservableProperty] private bool _isBBFunctionExpanded = true;
    [ObservableProperty] private bool _isBBPriceExpanded = true;
    [ObservableProperty] private bool _isOtherSubExpanded = true;
    [ObservableProperty] private bool _isModeExpanded = true;
    [ObservableProperty] private bool _isScriptExpanded = true;

    [RelayCommand] public void ToggleTypeExpanded() { IsTypeExpanded = !IsTypeExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleCasSubFiltersExpanded() { IsCasSubFiltersExpanded = !IsCasSubFiltersExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleCasCategoryExpanded() { IsCasCategoryExpanded = !IsCasCategoryExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleCasAgeExpanded() { IsCasAgeExpanded = !IsCasAgeExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleCasGenderExpanded() { IsCasGenderExpanded = !IsCasGenderExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleCasOutfitExpanded() { IsCasOutfitExpanded = !IsCasOutfitExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleBBSubFiltersExpanded() { IsBBSubFiltersExpanded = !IsBBSubFiltersExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleBBKindExpanded() { IsBBKindExpanded = !IsBBKindExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleBBRoomExpanded() { IsBBRoomExpanded = !IsBBRoomExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleBBFunctionExpanded() { IsBBFunctionExpanded = !IsBBFunctionExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleBBPriceExpanded() { IsBBPriceExpanded = !IsBBPriceExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleOtherSubExpanded() { IsOtherSubExpanded = !IsOtherSubExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleModeExpanded() { IsModeExpanded = !IsModeExpanded; SaveCurrentUiState(); }
    [RelayCommand] public void ToggleScriptExpanded() { IsScriptExpanded = !IsScriptExpanded; SaveCurrentUiState(); }

    [RelayCommand]
    public void SelectAllFilters()
    {
        FilterTypeCAS = true;
        FilterTypeBuildBuy = true;
        FilterTypeOther = true;

        FilterCasHair = true;
        FilterCasFullBody = true;
        FilterCasTops = true;
        FilterCasBottoms = true;
        FilterCasShoes = true;
        FilterCasDetails = true;
        FilterCasSkins = true;
        FilterCasAccessories = true;
        FilterCasSliders = true;
        FilterCasPresets = true;
        FilterCasOther = true;

        FilterAgeBaby = true;
        FilterAgeToddler = true;
        FilterAgeChild = true;
        FilterAgeTeen = true;
        FilterAgeYoungAdult = true;
        FilterAgeAdult = true;
        FilterAgeElder = true;

        FilterGenderMale = true;
        FilterGenderFemale = true;

        FilterOutfitEveryday = true;
        FilterOutfitFormal = true;
        FilterOutfitSleepwear = true;
        FilterOutfitSwimwear = true;
        FilterOutfitAthletic = true;
        FilterOutfitCareer = true;
        FilterOutfitOuterwear = true;

        SetAllBBKinds(true);
        SetAllBBRooms(true);
        SetAllBBFunctions(true);
        FilterBBPriceMin = null;
        FilterBBPriceMax = null;

        FilterOtherWorlds = true;
        FilterOtherSims = true;
        FilterOtherLots = true;
        FilterOtherMisc = true;

        FilterModeEnabled = true;
        FilterModeDisabled = true;
        FilterModeOptimizedOnly = false;

        FilterScriptMods = true;
        FilterCoreMods = true;
        FilterNoScript = true;

        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ClearAllFilters()
    {
        FilterTypeCAS = false;
        FilterTypeBuildBuy = false;
        FilterTypeOther = false;

        FilterCasHair = false;
        FilterCasFullBody = false;
        FilterCasTops = false;
        FilterCasBottoms = false;
        FilterCasShoes = false;
        FilterCasDetails = false;
        FilterCasSkins = false;
        FilterCasAccessories = false;
        FilterCasSliders = false;
        FilterCasPresets = false;
        FilterCasOther = false;

        FilterAgeBaby = false;
        FilterAgeToddler = false;
        FilterAgeChild = false;
        FilterAgeTeen = false;
        FilterAgeYoungAdult = false;
        FilterAgeAdult = false;
        FilterAgeElder = false;

        FilterGenderMale = false;
        FilterGenderFemale = false;

        FilterOutfitEveryday = false;
        FilterOutfitFormal = false;
        FilterOutfitSleepwear = false;
        FilterOutfitSwimwear = false;
        FilterOutfitAthletic = false;
        FilterOutfitCareer = false;
        FilterOutfitOuterwear = false;

        SetAllBBKinds(false);
        SetAllBBRooms(false);
        SetAllBBFunctions(false);
        FilterBBPriceMin = null;
        FilterBBPriceMax = null;

        FilterOtherWorlds = false;
        FilterOtherSims = false;
        FilterOtherLots = false;
        FilterOtherMisc = false;

        FilterModeEnabled = false;
        FilterModeDisabled = false;
        FilterModeOptimizedOnly = false;

        FilterScriptMods = false;
        FilterCoreMods = false;
        FilterNoScript = false;

        RequestFilterUpdate(0);
    }

    // Section All-Selected States & Commands
    public bool IsAllTypesSelected => FilterTypeCAS && FilterTypeBuildBuy && FilterTypeOther;
    public bool IsAllCasCategorySelected =>
        FilterCasHair && FilterCasFullBody && FilterCasTops && FilterCasBottoms &&
        FilterCasShoes && FilterCasDetails && FilterCasSkins && FilterCasAccessories &&
        FilterCasSliders && FilterCasPresets && FilterCasOther;
    public bool IsAllCasAgeSelected =>
        FilterAgeBaby && FilterAgeToddler && FilterAgeChild && FilterAgeTeen &&
        FilterAgeYoungAdult && FilterAgeAdult && FilterAgeElder;
    public bool IsAllCasGenderSelected => FilterGenderMale && FilterGenderFemale;
    public bool IsAllCasOutfitSelected =>
        FilterOutfitEveryday && FilterOutfitFormal && FilterOutfitSleepwear && FilterOutfitSwimwear &&
        FilterOutfitAthletic && FilterOutfitCareer && FilterOutfitOuterwear;
    public bool IsAllBBKindSelected =>
        FilterBBObjects && FilterBBDoorsWindows && FilterBBLandscaping && FilterBBWallsFloors &&
        FilterBBTerrain && FilterBBFencesRailings && FilterBBStairs && FilterBBRoofs && FilterBBOtherBuild;
    public bool IsAllBBRoomSelected =>
        FilterBBRoomLiving && FilterBBRoomDining && FilterBBRoomKitchen && FilterBBRoomNursery &&
        FilterBBRoomBathroom && FilterBBRoomLaundry && FilterBBRoomBedroom && FilterBBRoomStudy && FilterBBRoomOutdoor &&
        FilterBBRoomCommunity && FilterBBRoomResort;
    public bool IsAllBBFunctionSelected =>
        FilterBBFuncAppliances && FilterBBFuncElectronics && FilterBBFuncEntertainment && FilterBBFuncLighting &&
        FilterBBFuncPlumbing && FilterBBFuncDecor && FilterBBFuncKids && FilterBBFuncStorage &&
        FilterBBFuncComfort && FilterBBFuncSurfaces && FilterBBFuncVehicles && FilterBBFuncPets && FilterBBFuncMisc;
    public bool IsBBPriceFiltered => FilterBBPriceMin.HasValue || FilterBBPriceMax.HasValue;
    public bool IsAllOtherCategorySelected =>
        FilterOtherWorlds && FilterOtherSims && FilterOtherLots && FilterOtherMisc;
    public bool IsAllModeSelected => FilterModeEnabled && FilterModeDisabled;
    public bool IsAllScriptSelected => FilterScriptMods && FilterCoreMods && FilterNoScript;

    [RelayCommand]
    public void ToggleAllTypes()
    {
        bool targetState = !IsAllTypesSelected;
        FilterTypeCAS = targetState;
        FilterTypeBuildBuy = targetState;
        FilterTypeOther = targetState;
        OnPropertyChanged(nameof(IsAllTypesSelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllCasCategory()
    {
        bool targetState = !IsAllCasCategorySelected;
        FilterCasHair = targetState;
        FilterCasFullBody = targetState;
        FilterCasTops = targetState;
        FilterCasBottoms = targetState;
        FilterCasShoes = targetState;
        FilterCasDetails = targetState;
        FilterCasSkins = targetState;
        FilterCasAccessories = targetState;
        FilterCasSliders = targetState;
        FilterCasPresets = targetState;
        FilterCasOther = targetState;
        OnPropertyChanged(nameof(IsAllCasCategorySelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllCasAge()
    {
        bool targetState = !IsAllCasAgeSelected;
        FilterAgeBaby = targetState;
        FilterAgeToddler = targetState;
        FilterAgeChild = targetState;
        FilterAgeTeen = targetState;
        FilterAgeYoungAdult = targetState;
        FilterAgeAdult = targetState;
        FilterAgeElder = targetState;
        OnPropertyChanged(nameof(IsAllCasAgeSelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllCasGender()
    {
        bool targetState = !IsAllCasGenderSelected;
        FilterGenderMale = targetState;
        FilterGenderFemale = targetState;
        OnPropertyChanged(nameof(IsAllCasGenderSelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllCasOutfit()
    {
        bool targetState = !IsAllCasOutfitSelected;
        FilterOutfitEveryday = targetState;
        FilterOutfitFormal = targetState;
        FilterOutfitSleepwear = targetState;
        FilterOutfitSwimwear = targetState;
        FilterOutfitAthletic = targetState;
        FilterOutfitCareer = targetState;
        FilterOutfitOuterwear = targetState;
        OnPropertyChanged(nameof(IsAllCasOutfitSelected));
        RequestFilterUpdate(0);
    }

    private void SetAllBBKinds(bool value)
    {
        FilterBBObjects = value;
        FilterBBDoorsWindows = value;
        FilterBBLandscaping = value;
        FilterBBWallsFloors = value;
        FilterBBTerrain = value;
        FilterBBFencesRailings = value;
        FilterBBStairs = value;
        FilterBBRoofs = value;
        FilterBBOtherBuild = value;
    }

    private void SetAllBBRooms(bool value)
    {
        FilterBBRoomLiving = value;
        FilterBBRoomDining = value;
        FilterBBRoomKitchen = value;
        FilterBBRoomNursery = value;
        FilterBBRoomBathroom = value;
        FilterBBRoomLaundry = value;
        FilterBBRoomBedroom = value;
        FilterBBRoomStudy = value;
        FilterBBRoomOutdoor = value;
        FilterBBRoomCommunity = value;
        FilterBBRoomResort = value;
    }

    private void SetAllBBFunctions(bool value)
    {
        FilterBBFuncAppliances = value;
        FilterBBFuncElectronics = value;
        FilterBBFuncEntertainment = value;
        FilterBBFuncLighting = value;
        FilterBBFuncPlumbing = value;
        FilterBBFuncDecor = value;
        FilterBBFuncKids = value;
        FilterBBFuncStorage = value;
        FilterBBFuncComfort = value;
        FilterBBFuncSurfaces = value;
        FilterBBFuncVehicles = value;
        FilterBBFuncPets = value;
        FilterBBFuncMisc = value;
    }

    [RelayCommand]
    public void ToggleAllBBKind()
    {
        SetAllBBKinds(!IsAllBBKindSelected);
        OnPropertyChanged(nameof(IsAllBBKindSelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllBBRoom()
    {
        SetAllBBRooms(!IsAllBBRoomSelected);
        OnPropertyChanged(nameof(IsAllBBRoomSelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllBBFunction()
    {
        SetAllBBFunctions(!IsAllBBFunctionSelected);
        OnPropertyChanged(nameof(IsAllBBFunctionSelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ResetBBPrice()
    {
        FilterBBPriceMin = null;
        FilterBBPriceMax = null;
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllOtherCategory()
    {
        bool targetState = !IsAllOtherCategorySelected;
        FilterOtherWorlds = targetState;
        FilterOtherSims = targetState;
        FilterOtherLots = targetState;
        FilterOtherMisc = targetState;
        OnPropertyChanged(nameof(IsAllOtherCategorySelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllMode()
    {
        bool targetState = !IsAllModeSelected;
        FilterModeEnabled = targetState;
        FilterModeDisabled = targetState;
        OnPropertyChanged(nameof(IsAllModeSelected));
        RequestFilterUpdate(0);
    }

    [RelayCommand]
    public void ToggleAllScript()
    {
        bool targetState = !IsAllScriptSelected;
        FilterScriptMods = targetState;
        FilterCoreMods = targetState;
        FilterNoScript = targetState;
        OnPropertyChanged(nameof(IsAllScriptSelected));
        RequestFilterUpdate(0);
    }

    public bool ShowCasSubFilters => FilterTypeCAS && IsCasSubFiltersExpanded;
    public bool ShowBuildBuySubFilters => FilterTypeBuildBuy && IsBBSubFiltersExpanded;
    public bool ShowOtherSubFilters => FilterTypeOther && IsOtherSubExpanded;

    partial void OnFilterTypeCASChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowCasSubFilters));
        OnPropertyChanged(nameof(IsAllTypesSelected));
        RequestFilterUpdate();
    }

    partial void OnIsCasSubFiltersExpandedChanged(bool value) => OnPropertyChanged(nameof(ShowCasSubFilters));

    partial void OnFilterTypeBuildBuyChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowBuildBuySubFilters));
        OnPropertyChanged(nameof(IsAllTypesSelected));
        RequestFilterUpdate();
    }

    partial void OnIsBBSubFiltersExpandedChanged(bool value) => OnPropertyChanged(nameof(ShowBuildBuySubFilters));

    partial void OnFilterTypeOtherChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowOtherSubFilters));
        OnPropertyChanged(nameof(IsAllTypesSelected));
        RequestFilterUpdate();
    }

    partial void OnIsOtherSubExpandedChanged(bool value) => OnPropertyChanged(nameof(ShowOtherSubFilters));

    partial void OnFilterCasHairChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasFullBodyChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasTopsChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasBottomsChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasShoesChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasDetailsChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasSkinsChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasAccessoriesChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasSlidersChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasPresetsChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterCasOtherChanged(bool value) { OnPropertyChanged(nameof(IsAllCasCategorySelected)); RequestFilterUpdate(); }

    partial void OnFilterAgeBabyChanged(bool value) { OnPropertyChanged(nameof(IsAllCasAgeSelected)); RequestFilterUpdate(); }
    partial void OnFilterAgeToddlerChanged(bool value) { OnPropertyChanged(nameof(IsAllCasAgeSelected)); RequestFilterUpdate(); }
    partial void OnFilterAgeChildChanged(bool value) { OnPropertyChanged(nameof(IsAllCasAgeSelected)); RequestFilterUpdate(); }
    partial void OnFilterAgeTeenChanged(bool value) { OnPropertyChanged(nameof(IsAllCasAgeSelected)); RequestFilterUpdate(); }
    partial void OnFilterAgeYoungAdultChanged(bool value) { OnPropertyChanged(nameof(IsAllCasAgeSelected)); RequestFilterUpdate(); }
    partial void OnFilterAgeAdultChanged(bool value) { OnPropertyChanged(nameof(IsAllCasAgeSelected)); RequestFilterUpdate(); }
    partial void OnFilterAgeElderChanged(bool value) { OnPropertyChanged(nameof(IsAllCasAgeSelected)); RequestFilterUpdate(); }

    partial void OnFilterGenderMaleChanged(bool value) { OnPropertyChanged(nameof(IsAllCasGenderSelected)); RequestFilterUpdate(); }
    partial void OnFilterGenderFemaleChanged(bool value) { OnPropertyChanged(nameof(IsAllCasGenderSelected)); RequestFilterUpdate(); }

    partial void OnFilterOutfitEverydayChanged(bool value) { OnPropertyChanged(nameof(IsAllCasOutfitSelected)); RequestFilterUpdate(); }
    partial void OnFilterOutfitFormalChanged(bool value) { OnPropertyChanged(nameof(IsAllCasOutfitSelected)); RequestFilterUpdate(); }
    partial void OnFilterOutfitSleepwearChanged(bool value) { OnPropertyChanged(nameof(IsAllCasOutfitSelected)); RequestFilterUpdate(); }
    partial void OnFilterOutfitSwimwearChanged(bool value) { OnPropertyChanged(nameof(IsAllCasOutfitSelected)); RequestFilterUpdate(); }
    partial void OnFilterOutfitAthleticChanged(bool value) { OnPropertyChanged(nameof(IsAllCasOutfitSelected)); RequestFilterUpdate(); }
    partial void OnFilterOutfitCareerChanged(bool value) { OnPropertyChanged(nameof(IsAllCasOutfitSelected)); RequestFilterUpdate(); }
    partial void OnFilterOutfitOuterwearChanged(bool value) { OnPropertyChanged(nameof(IsAllCasOutfitSelected)); RequestFilterUpdate(); }

    partial void OnFilterBBObjectsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBDoorsWindowsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBLandscapingChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBWallsFloorsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBTerrainChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFencesRailingsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBStairsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoofsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBOtherBuildChanged(bool value) { OnPropertyChanged(nameof(IsAllBBKindSelected)); RequestFilterUpdate(); }

    partial void OnFilterBBRoomLivingChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomDiningChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomKitchenChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomNurseryChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomBathroomChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomLaundryChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomBedroomChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomStudyChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomOutdoorChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomCommunityChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBRoomResortChanged(bool value) { OnPropertyChanged(nameof(IsAllBBRoomSelected)); RequestFilterUpdate(); }

    partial void OnFilterBBFuncAppliancesChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncElectronicsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncEntertainmentChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncLightingChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncPlumbingChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncDecorChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncKidsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncStorageChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncComfortChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncSurfacesChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncVehiclesChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncPetsChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }
    partial void OnFilterBBFuncMiscChanged(bool value) { OnPropertyChanged(nameof(IsAllBBFunctionSelected)); RequestFilterUpdate(); }

    // Text shown in the price boxes. Kept as typed; anything that isn't a non-negative number means "no limit".
    private string _filterBBPriceMinText = "";
    private string _filterBBPriceMaxText = "";
    private bool _isTypingBBPrice;

    public string FilterBBPriceMinText
    {
        get => _filterBBPriceMinText;
        set
        {
            if (!SetProperty(ref _filterBBPriceMinText, value)) return;
            _isTypingBBPrice = true;
            FilterBBPriceMin = ParseBBPrice(value);
            _isTypingBBPrice = false;
        }
    }

    public string FilterBBPriceMaxText
    {
        get => _filterBBPriceMaxText;
        set
        {
            if (!SetProperty(ref _filterBBPriceMaxText, value)) return;
            _isTypingBBPrice = true;
            FilterBBPriceMax = ParseBBPrice(value);
            _isTypingBBPrice = false;
        }
    }

    private static decimal? ParseBBPrice(string? text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out var price) && price >= 0 ? price : null;

    private static string FormatBBPrice(decimal? price) => price?.ToString("0", CultureInfo.CurrentCulture) ?? "";

    partial void OnFilterBBPriceMinChanged(decimal? value)
    {
        if (!_isTypingBBPrice) SetProperty(ref _filterBBPriceMinText, FormatBBPrice(value), nameof(FilterBBPriceMinText));
        OnPropertyChanged(nameof(IsBBPriceFiltered));
        RequestFilterUpdate(300);
    }

    partial void OnFilterBBPriceMaxChanged(decimal? value)
    {
        if (!_isTypingBBPrice) SetProperty(ref _filterBBPriceMaxText, FormatBBPrice(value), nameof(FilterBBPriceMaxText));
        OnPropertyChanged(nameof(IsBBPriceFiltered));
        RequestFilterUpdate(300);
    }

    partial void OnFilterOtherWorldsChanged(bool value) { OnPropertyChanged(nameof(IsAllOtherCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterOtherSimsChanged(bool value) { OnPropertyChanged(nameof(IsAllOtherCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterOtherLotsChanged(bool value) { OnPropertyChanged(nameof(IsAllOtherCategorySelected)); RequestFilterUpdate(); }
    partial void OnFilterOtherMiscChanged(bool value) { OnPropertyChanged(nameof(IsAllOtherCategorySelected)); RequestFilterUpdate(); }

    partial void OnFilterModeEnabledChanged(bool value) { OnPropertyChanged(nameof(IsAllModeSelected)); RequestFilterUpdate(); }
    partial void OnFilterModeDisabledChanged(bool value) { OnPropertyChanged(nameof(IsAllModeSelected)); RequestFilterUpdate(); }
    partial void OnFilterModeOptimizedOnlyChanged(bool value) => RequestFilterUpdate();

    partial void OnFilterScriptModsChanged(bool value) { OnPropertyChanged(nameof(IsAllScriptSelected)); RequestFilterUpdate(); }
    partial void OnFilterCoreModsChanged(bool value) { OnPropertyChanged(nameof(IsAllScriptSelected)); RequestFilterUpdate(); }
    partial void OnFilterNoScriptChanged(bool value) { OnPropertyChanged(nameof(IsAllScriptSelected)); RequestFilterUpdate(); }

    partial void OnSelectedSetNodeChanged(SetNodeViewModel? value)
    {
        _savedSetId = value?.Id;
        OnPropertyChanged(nameof(CanShowSortFavoritesFirst));
        SyncSmartFilters(value);
        SaveCurrentUiState();
        RequestFilterUpdate(0);
    }

    private Avalonia.Threading.DispatcherTimer? _filterDebounceTimer;

    private void RequestFilterUpdate(int debounceMs = 30)
    {
        SaveCurrentUiState();
        RaiseSmartState();

        if (debounceMs <= 0)
        {
            _filterDebounceTimer?.Stop();
            ApplyFilter();
            return;
        }

        if (_filterDebounceTimer == null)
        {
            _filterDebounceTimer = new Avalonia.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(debounceMs)
            };
            _filterDebounceTimer.Tick += (s, e) =>
            {
                _filterDebounceTimer.Stop();
                ApplyFilter();
            };
        }

        _filterDebounceTimer.Interval = TimeSpan.FromMilliseconds(debounceMs);
        _filterDebounceTimer.Stop();
        _filterDebounceTimer.Start();
    }

    partial void OnSearchQueryChanged(string value)
    {
        RequestFilterUpdate(200);
    }

    private List<ItemViewModel> _allMatchingItems = new();

    // Accessibility (Settings): a set or Mods folder shows its sub-sets' or sub-folders' items too.
    public bool ShowSubfolderItems => _optionsMonitor?.CurrentValue?.ShowSubfolderItems ?? false;

    private IEnumerable<SetNodeViewModel> WithSubSets(IEnumerable<SetNodeViewModel> nodes) =>
        ShowSubfolderItems ? nodes.SelectMany(n => n.GetAllDescendants().Prepend(n)).Distinct() : nodes;

    // Accessibility (Settings): how sets and Mods folders the active configuration leaves out look in the sidebar.
    // Dimmed when neither is true.
    private string DisabledSetLook => DisabledLookOption.Normalize(_optionsMonitor?.CurrentValue?.DisabledSetLook);
    public bool DisabledLookCrossed => DisabledSetLook == DisabledLookOption.CrossedOut;
    public bool DisabledLookNone => DisabledSetLook == DisabledLookOption.None;

    public void OnDisabledSetLookChanged()
    {
        OnPropertyChanged(nameof(DisabledLookCrossed));
        OnPropertyChanged(nameof(DisabledLookNone));
    }

    // After the setting changes: the list and the sidebar counts follow at once.
    public void OnShowSubfolderItemsChanged()
    {
        RecalculateSetCounts();
        ApplyFilter();
    }

    // keepIfSame: the same items in the same order stay as they are, so the list doesn't move.
    public void ApplyFilter(bool keepIfSame = false)
    {
        if (_isQuietReload) return;
        var query = Items.AsEnumerable();

        if (SelectedSetNode != null && (SelectedSetNode.IsSmartSet || SelectedSetNode.IsSmartHeader))
        {
            // A smart set is its filters over everything.
        }
        else if (SelectedSetNode != null && SelectedSetNode.IsFavorites)
        {
            query = query.Where(i => i.IsFavorite);
        }
        else if (SelectedSetNode != null && SelectedSetNode.IsModsNode)
        {
            query = FilterByModsNode(query, SelectedSetNode);
        }
        else if (SelectedSetNode != null && SelectedSetNode.IsSetsHeader)
        {
            query = FilterBySetsHeader(query);
        }
        else
        {
            var selectedNodes = GetSelectedSetNodes();
            if (selectedNodes.Count > 0)
            {
                var targetSetIds = WithSubSets(selectedNodes).Where(s => s.Id.HasValue).Select(s => s.Id!.Value).ToHashSet();
                query = query.Where(i => i.Entity.SetsEntityId.HasValue && targetSetIds.Contains(i.Entity.SetsEntityId.Value));
            }
            else if (SelectedSetNode != null && SelectedSetNode.Id.HasValue)
            {
                var targetSetIds = WithSubSets(new[] { SelectedSetNode }).Where(s => s.Id.HasValue).Select(s => s.Id!.Value).ToHashSet();
                query = query.Where(i => i.Entity.SetsEntityId.HasValue && targetSetIds.Contains(i.Entity.SetsEntityId.Value));
            }
        }

        query = FilterByPanel(query);

        query = (CurrentItemSort, SortFavoritesFirst) switch
        {
            ("NameAsc", true) => query.OrderByDescending(i => i.IsFavorite).ThenBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            ("NameAsc", false) => query.OrderBy(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            ("NameDesc", true) => query.OrderByDescending(i => i.IsFavorite).ThenByDescending(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            ("NameDesc", false) => query.OrderByDescending(i => i.FileName, StringComparer.OrdinalIgnoreCase),
            (_, true) => query.OrderByDescending(i => i.IsFavorite).ThenByDescending(i => i.Id),
            (_, false) => query.OrderByDescending(i => i.Id)
        };

        var newMatchingList = query.ToList();
        var newMatchingSet = new HashSet<ItemViewModel>(newMatchingList);

        // Smart thumbnail cache preservation: only unload thumbnails for items NO LONGER matching
        foreach (var oldItem in FilteredItems)
        {
            if (!newMatchingSet.Contains(oldItem))
            {
                oldItem.UnloadThumbnail();
            }
        }

        _allMatchingItems = newMatchingList;
        if (keepIfSame && newMatchingList.SequenceEqual(FilteredItems))
        {
            RecountSmartSets();
            return;
        }

        FilteredItems.ReplaceAll(_allMatchingItems);
        RebuildRows();
        RecountSmartSets();
    }

    // The filter panel (search, on/off, type and its sub-filters) over a set of items. Smart sets count with it too.
    private IEnumerable<ItemViewModel> FilterByPanel(IEnumerable<ItemViewModel> query)
    {
        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var q = SearchQuery.Trim().ToLowerInvariant();
            query = query.Where(i => i.FileName.ToLowerInvariant().Contains(q) ||
                                     (i.UserTags != null && i.UserTags.ToLowerInvariant().Contains(q)));
        }

        // Mode filter
        query = query.Where(i => (i.Enabled && FilterModeEnabled) || (!i.Enabled && FilterModeDisabled));
        if (FilterModeOptimizedOnly) query = query.Where(i => i.IsOptimized);

        // Script filter
        query = query.Where(MatchScript);

        // Type filter
        query = query.Where(i =>
        {
            var type = i.PackageType ?? "";
            var isCas = PackageTypeHelper.IsCas(type);
            var isBuildBuy = PackageTypeHelper.IsBuildBuy(type);
            var isOther = !isCas && !isBuildBuy;

            if (isCas)
            {
                if (!FilterTypeCAS) return false;
                if (!MatchCasCategory(i)) return false;
                if (!MatchCasAge(i)) return false;
                if (!MatchCasGender(i)) return false;
                if (!MatchCasOutfit(i)) return false;
                return true;
            }

            if (isBuildBuy)
            {
                if (!FilterTypeBuildBuy) return false;
                if (!MatchBBKind(i)) return false;
                if (!MatchBBRoom(i)) return false;
                if (!MatchBBFunction(i)) return false;
                if (!MatchBBPrice(i)) return false;
                return true;
            }

            if (isOther)
            {
                if (!FilterTypeOther) return false;
                return MatchOtherSubCategory(i);
            }

            return false;
        });
        return query;
    }

    private bool MatchCasCategory(ItemViewModel item)
    {
        if (FilterCasHair && FilterCasFullBody && FilterCasTops && FilterCasBottoms &&
            FilterCasShoes && FilterCasDetails && FilterCasSkins && FilterCasAccessories &&
            FilterCasSliders && FilterCasPresets && FilterCasOther)
            return true;

        var cats = item.Entity.CASCategories ?? "Other";
        if (FilterCasHair && cats.Contains("Hair", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasFullBody && (cats.Contains("Full body", StringComparison.OrdinalIgnoreCase) || cats.Contains("FullBody", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterCasTops && cats.Contains("Tops", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasBottoms && cats.Contains("Bottoms", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasShoes && cats.Contains("Shoes", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasDetails && cats.Contains("Details", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasSkins && cats.Contains("Skins", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasAccessories && cats.Contains("Accessories", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasSliders && cats.Contains("Sliders", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasPresets && cats.Contains("Presets", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterCasOther && cats.Contains("Other", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private bool MatchCasAge(ItemViewModel item)
    {
        if (FilterAgeBaby && FilterAgeToddler && FilterAgeChild && FilterAgeTeen &&
            FilterAgeYoungAdult && FilterAgeAdult && FilterAgeElder)
            return true;

        var ages = item.Entity.CASAge ?? "";
        if (string.IsNullOrEmpty(ages)) return true;

        var parts = ages.Split(CasFilterDelimiters, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (FilterAgeBaby && parts.Any(p => string.Equals(p, "Baby", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterAgeToddler && parts.Any(p => string.Equals(p, "Toddler", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterAgeChild && parts.Any(p => string.Equals(p, "Child", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterAgeTeen && parts.Any(p => string.Equals(p, "Teen", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterAgeYoungAdult && parts.Any(p => string.Equals(p, "YoungAdult", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterAgeAdult && parts.Any(p => string.Equals(p, "Adult", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterAgeElder && parts.Any(p => string.Equals(p, "Elder", StringComparison.OrdinalIgnoreCase))) return true;
        return false;
    }

    private bool MatchCasGender(ItemViewModel item)
    {
        if (FilterGenderMale && FilterGenderFemale) return true;

        var gender = item.Entity.CASGender ?? "";
        if (string.IsNullOrEmpty(gender)) return true;

        var parts = gender.Split(CasFilterDelimiters, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (FilterGenderMale && parts.Any(p => string.Equals(p, "Male", StringComparison.OrdinalIgnoreCase))) return true;
        if (FilterGenderFemale && parts.Any(p => string.Equals(p, "Female", StringComparison.OrdinalIgnoreCase))) return true;
        return false;
    }

    private bool MatchCasOutfit(ItemViewModel item)
    {
        if (FilterOutfitEveryday && FilterOutfitFormal && FilterOutfitSleepwear && FilterOutfitSwimwear &&
            FilterOutfitAthletic && FilterOutfitCareer && FilterOutfitOuterwear)
            return true;

        var outfits = item.Entity.CASOutfitCategory ?? "";
        if (string.IsNullOrEmpty(outfits)) return true;

        if (FilterOutfitEveryday && outfits.Contains("Everyday", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterOutfitFormal && outfits.Contains("Formal", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterOutfitSleepwear && outfits.Contains("Sleepwear", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterOutfitSwimwear && outfits.Contains("Swimwear", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterOutfitAthletic && outfits.Contains("Athletic", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterOutfitCareer && outfits.Contains("Career", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterOutfitOuterwear && outfits.Contains("Outerwear", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool HasToken(string[] parts, string token) =>
        parts.Any(p => string.Equals(p, token, StringComparison.OrdinalIgnoreCase));

    private bool MatchBBKind(ItemViewModel item)
    {
        if (IsAllBBKindSelected) return true;

        // Items scanned before Build/Buy kinds existed are objects.
        var kinds = string.IsNullOrEmpty(item.Entity.BBKind) ? BuildBuyCategories.KindObjects : item.Entity.BBKind;
        var parts = kinds.Split(CasFilterDelimiters, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (FilterBBObjects && HasToken(parts, BuildBuyCategories.KindObjects)) return true;
        if (FilterBBDoorsWindows && HasToken(parts, BuildBuyCategories.KindDoorsWindows)) return true;
        if (FilterBBLandscaping && HasToken(parts, BuildBuyCategories.KindLandscaping)) return true;
        if (FilterBBWallsFloors && HasToken(parts, BuildBuyCategories.KindWallsFloors)) return true;
        if (FilterBBTerrain && HasToken(parts, BuildBuyCategories.KindTerrain)) return true;
        if (FilterBBFencesRailings && HasToken(parts, BuildBuyCategories.KindFencesRailings)) return true;
        if (FilterBBStairs && HasToken(parts, BuildBuyCategories.KindStairs)) return true;
        if (FilterBBRoofs && HasToken(parts, BuildBuyCategories.KindRoofs)) return true;
        if (FilterBBOtherBuild && HasToken(parts, BuildBuyCategories.KindOtherBuild)) return true;
        return false;
    }

    // Unlike the CAS filters, an item with no room (doors, walls...) is hidden once rooms are narrowed down.
    private bool MatchBBRoom(ItemViewModel item)
    {
        if (IsAllBBRoomSelected) return true;

        var parts = (item.Entity.BBRooms ?? "").Split(CasFilterDelimiters, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (FilterBBRoomLiving && HasToken(parts, "Living")) return true;
        if (FilterBBRoomDining && HasToken(parts, "Dining")) return true;
        if (FilterBBRoomKitchen && HasToken(parts, "Kitchen")) return true;
        if (FilterBBRoomNursery && HasToken(parts, "Nursery")) return true;
        if (FilterBBRoomBathroom && HasToken(parts, "Bathroom")) return true;
        if (FilterBBRoomLaundry && HasToken(parts, "Laundry")) return true;
        if (FilterBBRoomBedroom && HasToken(parts, "Bedroom")) return true;
        if (FilterBBRoomStudy && HasToken(parts, "Study")) return true;
        if (FilterBBRoomOutdoor && HasToken(parts, "Outdoor")) return true;
        if (FilterBBRoomCommunity && HasToken(parts, "Community")) return true;
        if (FilterBBRoomResort && HasToken(parts, "Resort")) return true;
        return false;
    }

    private bool MatchBBFunction(ItemViewModel item)
    {
        if (IsAllBBFunctionSelected) return true;

        var parts = (item.Entity.BBFunctions ?? "").Split(CasFilterDelimiters, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (FilterBBFuncAppliances && HasToken(parts, "Appliances")) return true;
        if (FilterBBFuncElectronics && HasToken(parts, "Electronics")) return true;
        if (FilterBBFuncEntertainment && HasToken(parts, "Entertainment")) return true;
        if (FilterBBFuncLighting && HasToken(parts, "Lighting")) return true;
        if (FilterBBFuncPlumbing && HasToken(parts, "Plumbing")) return true;
        if (FilterBBFuncDecor && HasToken(parts, "Decor")) return true;
        if (FilterBBFuncKids && HasToken(parts, "Kids")) return true;
        if (FilterBBFuncStorage && HasToken(parts, "Storage")) return true;
        if (FilterBBFuncComfort && HasToken(parts, "Comfort")) return true;
        if (FilterBBFuncSurfaces && HasToken(parts, "Surfaces")) return true;
        if (FilterBBFuncVehicles && HasToken(parts, "Vehicles")) return true;
        if (FilterBBFuncPets && HasToken(parts, "Pets")) return true;
        if (FilterBBFuncMisc && HasToken(parts, "Misc")) return true;
        return false;
    }

    // Matches when any object in the package is priced inside the range.
    private bool MatchBBPrice(ItemViewModel item)
    {
        if (!IsBBPriceFiltered) return true;

        var min = item.Entity.BBPriceMin;
        var max = item.Entity.BBPriceMax;
        if (!min.HasValue || !max.HasValue) return false;

        if (FilterBBPriceMin.HasValue && max.Value < (double)FilterBBPriceMin.Value) return false;
        if (FilterBBPriceMax.HasValue && min.Value > (double)FilterBBPriceMax.Value) return false;
        return true;
    }

    private bool MatchOtherSubCategory(ItemViewModel item)
    {
        if (FilterOtherWorlds && FilterOtherSims && FilterOtherLots && FilterOtherMisc)
            return true;

        var type = item.PackageType ?? "";
        var name = item.FileName.ToLowerInvariant();

        if (FilterOtherWorlds && (type.Equals("World", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".world"))) return true;
        if (FilterOtherSims && (type.Equals("Sim", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".sim"))) return true;
        if (FilterOtherLots && type.Equals("Lot", StringComparison.OrdinalIgnoreCase)) return true;
        if (FilterOtherMisc && !type.Equals("World", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".world") &&
            !type.Equals("Sim", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".sim") && !type.Equals("Lot", StringComparison.OrdinalIgnoreCase)) return true;

        return false;
    }

    public void EnsureItemVisibleInFilters(ItemViewModel targetItem)
    {
        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var q = SearchQuery.Trim().ToLowerInvariant();
            bool matchesSearch = targetItem.FileName.ToLowerInvariant().Contains(q) ||
                                 (targetItem.UserTags != null && targetItem.UserTags.ToLowerInvariant().Contains(q));
            if (!matchesSearch)
            {
                SearchQuery = string.Empty;
            }
        }

        if (targetItem.Enabled && !FilterModeEnabled)
        {
            FilterModeEnabled = true;
        }
        else if (!targetItem.Enabled && !FilterModeDisabled)
        {
            FilterModeDisabled = true;
        }

        if (!MatchScript(targetItem))
        {
            FilterScriptMods = true;
            FilterCoreMods = true;
            FilterNoScript = true;
        }

        var type = targetItem.PackageType ?? "";
        var isCas = PackageTypeHelper.IsCas(type);
        var isBuildBuy = PackageTypeHelper.IsBuildBuy(type);
        var isOther = !isCas && !isBuildBuy;

        if (isCas)
        {
            FilterTypeCAS = true;
            if (!MatchCasCategory(targetItem))
            {
                FilterCasHair = true;
                FilterCasFullBody = true;
                FilterCasTops = true;
                FilterCasBottoms = true;
                FilterCasShoes = true;
                FilterCasDetails = true;
                FilterCasSkins = true;
                FilterCasAccessories = true;
                FilterCasSliders = true;
                FilterCasPresets = true;
                FilterCasOther = true;
            }
            if (!MatchCasAge(targetItem))
            {
                FilterAgeBaby = true;
                FilterAgeToddler = true;
                FilterAgeChild = true;
                FilterAgeTeen = true;
                FilterAgeYoungAdult = true;
                FilterAgeAdult = true;
                FilterAgeElder = true;
            }
            if (!MatchCasGender(targetItem))
            {
                FilterGenderMale = true;
                FilterGenderFemale = true;
            }
            if (!MatchCasOutfit(targetItem))
            {
                FilterOutfitEveryday = true;
                FilterOutfitFormal = true;
                FilterOutfitSleepwear = true;
                FilterOutfitSwimwear = true;
                FilterOutfitAthletic = true;
                FilterOutfitCareer = true;
                FilterOutfitOuterwear = true;
            }
        }
        else if (isBuildBuy)
        {
            FilterTypeBuildBuy = true;
            if (!MatchBBKind(targetItem)) SetAllBBKinds(true);
            if (!MatchBBRoom(targetItem)) SetAllBBRooms(true);
            if (!MatchBBFunction(targetItem)) SetAllBBFunctions(true);
            if (!MatchBBPrice(targetItem))
            {
                FilterBBPriceMin = null;
                FilterBBPriceMax = null;
            }
        }
        else if (isOther)
        {
            FilterTypeOther = true;
            if (!MatchOtherSubCategory(targetItem))
            {
                FilterOtherWorlds = true;
                FilterOtherSims = true;
                FilterOtherLots = true;
                FilterOtherMisc = true;
            }
        }
    }

    // A core mod is also a script mod, but counts only under "Core mods".
    private bool MatchScript(ItemViewModel i) =>
        i.IsCoreMod ? FilterCoreMods : i.IsScriptMod ? FilterScriptMods : FilterNoScript;
}
