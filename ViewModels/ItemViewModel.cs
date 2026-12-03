using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlumbobForge.Backend.Database;
using PlumbobForge.Backend.Services;
using PlumbobForge.Desktop.Services;
using PlumbobForge.Desktop.Services.Localization;
using SkiaSharp;

namespace PlumbobForge.Desktop.ViewModels;

public partial class ItemViewModel : ObservableObject
{
    private MetaEntity _entity;

    public long Id => _entity.Id;
    public string FileName => _entity.FileName;
    public double FileSize => _entity.FileSize;
    public string PackageType => _entity.PackageType;
    public bool Enabled => _entity.Enabled;
    public bool IsFavorite => _entity.IsFavorite;

    private static readonly IBrush BrushFavoriteGold = new SolidColorBrush(Color.Parse("#f59e0b"));
    private static readonly IBrush BrushFavoriteBgActive = new SolidColorBrush(Color.Parse("#40f59e0b"));
    private static readonly IBrush BrushFavoriteBorderActive = new SolidColorBrush(Color.Parse("#f59e0b"));
    private static readonly IBrush BrushFavoriteBorderInactive = new SolidColorBrush(Color.Parse("#40ffffff"));

    public IBrush FavoriteBadgeBackground => IsFavorite ? BrushFavoriteBgActive : BrushSemiBlack;
    public IBrush FavoriteBadgeBorder => IsFavorite ? BrushFavoriteBorderActive : BrushFavoriteBorderInactive;
    public IBrush FavoriteStarForeground => IsFavorite ? BrushFavoriteGold : BrushWhite;
    public string? UserTags => _entity.UserTags;
    public MetaEntity Entity => _entity;

    public static bool TextureOptimizationActive { get; set; }
    public bool ShowsOriginalTexturesBadge => TextureOptimizationActive && _entity.SkipTextureOptimization;
    public bool HasDisabledObjects => _entity.DisabledObjectCount > 0;

    // Set from the CC optimizer's backups; null when the item is as its creator made it.
    private DateTime? _optimizedAt;
    public DateTime? OptimizedAt
    {
        get => _optimizedAt;
        set
        {
            if (_optimizedAt == value) return;
            _optimizedAt = value;
            OnPropertyChanged(nameof(OptimizedAt));
            OnPropertyChanged(nameof(IsOptimized));
            OnPropertyChanged(nameof(OptimizedTip));
        }
    }
    public bool IsOptimized => _optimizedAt != null;
    public string OptimizedTip => _optimizedAt is { } at
        ? LocalizationManager.Instance.GetString("library.optimized_badge_tip", CcOptimizedEntry.FormatDate(at))
        : string.Empty;

    // A Mods folder file the game doesn't load: Resource.cfg doesn't reach it, or it is a Sims3Pack (which the game
    // only installs through the launcher). Sims3Packs can be moved into a set, which converts them.
    public bool IsModsSims3Pack => _entity.IsModsItem && ModsResourceCfg.StripDisabled(_entity.CompleteFileName).EndsWith(".sims3pack", StringComparison.OrdinalIgnoreCase);
    public bool HasModsWarning => _entity.IsModsItem && (_entity.ModsPriority == null || IsModsSims3Pack);
    public string ModsWarningText => LocalizationManager.Instance.GetString(IsModsSims3Pack ? "library.mods_warn_sims3pack" : "library.mods_warn_not_loaded");

    // The sets a Mods Sims3Pack can be moved into; the library view fills it.
    public static System.Collections.ObjectModel.ObservableCollection<SetsEntity>? AvailableSets { get; set; }
    public System.Collections.ObjectModel.ObservableCollection<SetsEntity>? SetChoices => AvailableSets;
    public static Func<ItemViewModel, SetsEntity, Task>? OnMoveToSetRequested { get; set; }

    [RelayCommand]
    private Task MoveToSet(SetsEntity? set) => set == null || OnMoveToSetRequested == null ? Task.CompletedTask : OnMoveToSetRequested(this, set);
    public int DisabledObjectCount => _entity.DisabledObjectCount;
    public string DisabledObjectsTooltip => LocalizationManager.Instance.GetString("library.objects_off_badge", _entity.DisabledObjectCount);

    private static IBrush BrushGreen => ThemeService.GetCurrentAccentBrush();
    private static readonly IBrush BrushRed = new SolidColorBrush(Color.Parse("#ef4444"));
    private static readonly IBrush BrushSemiBlack = new SolidColorBrush(Color.Parse("#60000000"));
    private static IBrush BrushBorderMuted => ThemeService.GetCapsuleBorderBrush();
    private static readonly IBrush BrushWhite = new SolidColorBrush(Color.Parse("#ffffff"));
    private static readonly Thickness ThicknessSelected = new(2);
    private static readonly Thickness ThicknessNormal = new(1);

    public static double GlobalThumbnailHeight { get; set; } = 180;
    public double ThumbnailHeight => GlobalThumbnailHeight;

    public void NotifyThumbnailHeightChanged()
    {
        OnPropertyChanged(nameof(ThumbnailHeight));
    }

    // MetaEntity.FileSize is stored in KB, not bytes.
    public string FileSizeFormatted => FileSize >= 1024 * 1024 ? $"{FileSize / (1024.0 * 1024.0):F2} GB"
        : FileSize >= 1024 ? $"{FileSize / 1024.0:F2} MB"
        : $"{FileSize:F2} KB";
    public string FileSizeText => FileSizeFormatted;
    public string StatusText => Enabled ? "Enabled" : "Disabled";
    public IBrush StatusColor => Enabled ? BrushGreen : BrushRed;
    public IBrush EnableIconColor => Enabled ? BrushGreen : BrushRed;
    public IBrush SelectionBadgeBackground => IsSelected ? BrushGreen : BrushSemiBlack;
    public IBrush CardBorderBrush => IsSelected ? BrushGreen : BrushBorderMuted;
    public Thickness CardBorderThickness => IsSelected ? ThicknessSelected : ThicknessNormal;

    public TextDecorationCollection? FileNameTextDecoration => Enabled ? null : TextDecorations.Strikethrough;

    public string CategoryTagDisplay
    {
        get
        {
            var type = PackageType ?? "";
            if (type.Equals("CAS", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(_entity.CASCategories))
                {
                    return _entity.CASCategories;
                }
                return "CAS";
            }
            if (type.Equals("BuildBuy", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("Build/Buy", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("Object", StringComparison.OrdinalIgnoreCase))
            {
                return "Build-Buy";
            }
            if (type.Equals("World", StringComparison.OrdinalIgnoreCase) || FileName.EndsWith(".world", StringComparison.OrdinalIgnoreCase))
            {
                return "World";
            }
            if (type.Equals("Sim", StringComparison.OrdinalIgnoreCase) || FileName.EndsWith(".sim", StringComparison.OrdinalIgnoreCase))
            {
                return "Sim";
            }
            if (type.Equals("Lot", StringComparison.OrdinalIgnoreCase))
            {
                return "Lot";
            }
            if (type.Equals("Pattern", StringComparison.OrdinalIgnoreCase))
            {
                return "Pattern";
            }
            return string.IsNullOrWhiteSpace(PackageType) ? "Other" : PackageType;
        }
    }

    public IBrush CategoryTagForeground => BrushWhite;

    private IReadOnlyList<string>? _cachedTagsList;
    public IReadOnlyList<string> TagsList => _cachedTagsList ??= (!string.IsNullOrWhiteSpace(_entity.UserTags)
        ? _entity.UserTags.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        : Array.Empty<string>());

    public bool HasUserTags => TagsList.Count > 0;

    // Script and core mods get their own pill beside the category, read from the tags ScriptModTags adds.
    public bool IsScriptMod => TagsList.Contains(ScriptModTags.ScriptTag, StringComparer.OrdinalIgnoreCase);
    public bool IsCoreMod => TagsList.Contains(ScriptModTags.CoreTag, StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    private bool _isTagsExpanded = false;

    public IEnumerable<string> VisibleTags => IsTagsExpanded ? TagsList : TagsList.Take(3);
    public int RemainingTagsCount => Math.Max(0, TagsList.Count - 3);
    public bool HasRemainingTags => !IsTagsExpanded && RemainingTagsCount > 0;
    public string RemainingTagsText => $"+{RemainingTagsCount}";

    [RelayCommand]
    public void ToggleTagsExpanded()
    {
        IsTagsExpanded = !IsTagsExpanded;
        OnPropertyChanged(nameof(VisibleTags));
        OnPropertyChanged(nameof(HasRemainingTags));
    }

    public string CasCategoryDisplay => !string.IsNullOrWhiteSpace(_entity.CASCategories)
        ? _entity.CASCategories
        : (string.IsNullOrWhiteSpace(PackageType) ? "Details" : PackageType);
    public string AddedDateDisplay => !string.IsNullOrWhiteSpace(_entity.InstallDate) ? $"Added: {_entity.InstallDate}" : "Added: 12.08.2026 19:03:53";

    public Action? OnSelectionChanged { get; set; }

    public static ThumbnailService? GlobalThumbnailService { get; set; }
    public static string? GlobalThumbnailDirectory { get; set; }
    private string? _cachedThumbnailPath;
    private bool _hasNoThumbnail;

    public double ThumbnailOpacity => Enabled ? 1.0 : 0.75;

    public Bitmap? DisplayThumbnailBitmap
    {
        get
        {
            if (_hasNoThumbnail) return null;

            var bmp = ThumbnailCache.TryGet(Id, grayscale: !Enabled);
            if (bmp == null && !IsLoadingThumbnail)
            {
                _ = LoadThumbnailAsync();
            }
            return bmp;
        }
    }

    public Bitmap? ThumbnailBitmap => DisplayThumbnailBitmap;

    private volatile bool _isLoadingThumbnail;
    public bool IsLoadingThumbnail => _isLoadingThumbnail;

    // How many library cards or rows currently show this item. The thumbnail queue skips items that
    // scrolled out of view before their turn came.
    private int _viewCount;
    public bool IsOnScreen => Volatile.Read(ref _viewCount) > 0;

    public void AttachView()
    {
        if (Interlocked.Increment(ref _viewCount) == 1 && !_isLoadingThumbnail && !_hasNoThumbnail
            && ThumbnailCache.TryGet(Id, grayscale: !Enabled) == null)
        {
            _ = LoadThumbnailAsync();
        }
    }

    public void DetachView() => Interlocked.Decrement(ref _viewCount);

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isJumpHighlighted;

    [ObservableProperty]
    private bool _isDragging;

    private System.Threading.CancellationTokenSource? _jumpHighlightCts;

    public void TriggerJumpHighlight()
    {
        _jumpHighlightCts?.Cancel();
        _jumpHighlightCts = new System.Threading.CancellationTokenSource();
        var token = _jumpHighlightCts.Token;

        IsJumpHighlighted = true;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(2000, token);
                Avalonia.Threading.Dispatcher.UIThread.Post(() => IsJumpHighlighted = false);
            }
            catch (OperationCanceledException) { }
        });
    }

    [ObservableProperty]
    private bool _isInfoExpanded;

    [RelayCommand]
    public void ToggleInfoExpanded()
    {
        IsInfoExpanded = !IsInfoExpanded;
    }

    [ObservableProperty]
    private string _note = string.Empty;

    public static Action<ItemViewModel, string?>? OnNoteChangedCallback { get; set; }

    private System.Threading.CancellationTokenSource? _saveNoteCts;

    partial void OnNoteChanged(string value)
    {
        _entity.Description = string.IsNullOrWhiteSpace(value) ? null : value;
        _saveNoteCts?.Cancel();
        _saveNoteCts?.Dispose();
        _saveNoteCts = new System.Threading.CancellationTokenSource();
        var token = _saveNoteCts.Token;

        Task.Delay(350, token).ContinueWith(t =>
        {
            if (!t.IsCanceled)
            {
                OnNoteChangedCallback?.Invoke(this, _entity.Description);
            }
        }, TaskScheduler.Default);
    }

    public static Action<ItemViewModel>? OnRenameRequested { get; set; }
    public static Action<ItemViewModel>? OnEditTagsRequested { get; set; }
    public static Action<ItemViewModel>? OnToggleEnableRequested { get; set; }
    public static Action<ItemViewModel>? OnToggleFavoriteRequested { get; set; }
    public static Action<ItemViewModel>? OnShowDetailsRequested { get; set; }
    public static Action<ItemViewModel>? OnRefreshRequested { get; set; }

    [RelayCommand]
    public void Refresh() => OnRefreshRequested?.Invoke(this);

    [RelayCommand]
    public void Rename() => OnRenameRequested?.Invoke(this);

    [RelayCommand]
    public void EditTags() => OnEditTagsRequested?.Invoke(this);

    [RelayCommand]
    public void ToggleEnable() => OnToggleEnableRequested?.Invoke(this);

    [RelayCommand]
    public void ToggleFavorite()
    {
        _entity.IsFavorite = !_entity.IsFavorite;
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(FavoriteBadgeBackground));
        OnPropertyChanged(nameof(FavoriteBadgeBorder));
        OnPropertyChanged(nameof(FavoriteStarForeground));
        OnToggleFavoriteRequested?.Invoke(this);
    }

    [RelayCommand]
    public void ShowDetails() => OnShowDetailsRequested?.Invoke(this);

    [RelayCommand]
    public void ToggleSelection()
    {
        IsSelected = !IsSelected;
    }

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(CardBorderBrush));
        OnPropertyChanged(nameof(CardBorderThickness));
        OnPropertyChanged(nameof(SelectionBadgeBackground));
        OnSelectionChanged?.Invoke();
    }

    public void NotifyEntityChanged()
    {
        // The tags may have been edited: re-split them on the next read.
        _cachedTagsList = null;
        OnPropertyChanged(nameof(Enabled));
        OnPropertyChanged(nameof(PackageType));
        OnPropertyChanged(nameof(UserTags));
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(CategoryTagDisplay));
        OnPropertyChanged(nameof(CategoryTagForeground));
        OnPropertyChanged(nameof(TagsList));
        OnPropertyChanged(nameof(HasUserTags));
        OnPropertyChanged(nameof(IsScriptMod));
        OnPropertyChanged(nameof(IsCoreMod));
        OnPropertyChanged(nameof(VisibleTags));
        OnPropertyChanged(nameof(HasRemainingTags));
        OnPropertyChanged(nameof(RemainingTagsText));
        OnPropertyChanged(nameof(CasCategoryDisplay));
        OnPropertyChanged(nameof(AddedDateDisplay));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusColor));
        OnPropertyChanged(nameof(EnableIconColor));
        OnPropertyChanged(nameof(FileNameTextDecoration));
        OnPropertyChanged(nameof(ThumbnailOpacity));
        OnPropertyChanged(nameof(FileSizeFormatted));
        OnPropertyChanged(nameof(FileSizeText));
        OnPropertyChanged(nameof(DisplayThumbnailBitmap));
        OnPropertyChanged(nameof(ThumbnailBitmap));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(FavoriteBadgeBackground));
        OnPropertyChanged(nameof(FavoriteBadgeBorder));
        OnPropertyChanged(nameof(FavoriteStarForeground));
        OnPropertyChanged(nameof(ShowsOriginalTexturesBadge));
        OnPropertyChanged(nameof(HasDisabledObjects));
        OnPropertyChanged(nameof(HasModsWarning));
        OnPropertyChanged(nameof(IsModsSims3Pack));
        OnPropertyChanged(nameof(ModsWarningText));
        OnPropertyChanged(nameof(DisabledObjectCount));
        OnPropertyChanged(nameof(DisabledObjectsTooltip));
        Note =_entity.Description ?? string.Empty;
        OnPropertyChanged(nameof(Note));
    }

    private static readonly System.Reflection.PropertyInfo[] EntityValues = typeof(MetaEntity).GetProperties()
        .Where(p => p.CanWrite && (p.PropertyType.IsValueType || p.PropertyType == typeof(string))).ToArray();

    // Whether a reload can keep this card as it is. One without a thumbnail, or whose thumbnail is gone, starts over.
    internal bool ShowsAlready(MetaEntity now)
    {
        if (_hasNoThumbnail || (_cachedThumbnailPath != null && !File.Exists(_cachedThumbnailPath))) return false;
        static object? Value(System.Reflection.PropertyInfo p, MetaEntity e) => p.GetValue(e) is var v && v is "" ? null : v;
        return EntityValues.All(p => Equals(Value(p, _entity), Value(p, now)));
    }

    public void UpdateFromEntity(MetaEntity entity)
    {
        _entity = entity;
        _cachedTagsList = null;
        _cachedThumbnailPath = null;
        _hasNoThumbnail = false;
        NotifyEntityChanged();
    }

    [RelayCommand]
    public void SearchGoogle()
    {
        try
        {
            var url = $"https://www.google.com/search?q={Uri.EscapeDataString(FileName)}";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch { }
    }

    [RelayCommand]
    public void OpenInExplorer()
    {
        try
        {
            if (File.Exists(Entity.CompleteFileName))
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{Entity.CompleteFileName}\"",
                    UseShellExecute = true
                });
            }
        }
        catch { }
    }

    public ItemViewModel(MetaEntity entity)
    {
        _entity = entity;
        _note = entity.Description ?? string.Empty;
    }

    public void UnloadThumbnail()
    {
        // Persistent cache keeps decoded 140px bitmaps for 0-allocation smooth scrolling
    }

    public async Task ReloadThumbnailAsync(bool forceDiskExtraction = true)
    {
        if (forceDiskExtraction)
        {
            GlobalThumbnailService?.DeleteThumbnail(Id);
        }
        _cachedThumbnailPath = null;
        _hasNoThumbnail = false;
        ThumbnailCache.Invalidate(Id);
        await LoadThumbnailAsync(force: true);
    }

    // Queues the thumbnail; all file and package work runs on background threads (ThumbnailLoadQueue).
    public Task LoadThumbnailAsync(bool force = false)
    {
        if (_hasNoThumbnail || (_isLoadingThumbnail && !force)) return Task.CompletedTask;
        if (ThumbnailCache.TryGet(Id, grayscale: !Enabled) != null) return Task.CompletedTask;

        _isLoadingThumbnail = true;
        return ThumbnailLoadQueue.Enqueue(this, force);
    }

    // Called by the queue when the item scrolled away before its turn; it is queued again once shown.
    internal void OnThumbnailLoadSkipped()
    {
        _isLoadingThumbnail = false;
        // It may have come back into view while it was being skipped.
        if (IsOnScreen) _ = LoadThumbnailAsync();
    }

    // Runs on a background thread.
    internal async Task LoadThumbnailCoreAsync()
    {
        try
        {
            string? path = _cachedThumbnailPath;
            if (string.IsNullOrEmpty(path))
            {
                if (!string.IsNullOrEmpty(GlobalThumbnailDirectory))
                {
                    var noThumbPath = Path.Combine(GlobalThumbnailDirectory, $"{Id}.nothumb");
                    if (File.Exists(noThumbPath))
                    {
                        _hasNoThumbnail = true;
                        return;
                    }

                    var directPath = Path.Combine(GlobalThumbnailDirectory, $"{Id}.thumb");
                    if (File.Exists(directPath))
                    {
                        path = directPath;
                    }
                }

                if (string.IsNullOrEmpty(path))
                {
                    // Its own scope: several thumbnails load at once and a DbContext can't be shared.
                    using var scope = App.Services.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<ThumbnailService>();
                    path = await service.GetThumbnailPathAsync(Id, Entity.CompleteFileName);
                }
            }

            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                _cachedThumbnailPath = path;
                var bmp = await ThumbnailCache.GetOrLoadAsync(Id, path, grayscale: !Enabled);
                if (bmp != null)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                    {
                        OnPropertyChanged(nameof(DisplayThumbnailBitmap));
                        OnPropertyChanged(nameof(ThumbnailBitmap));
                    });
                }
                else
                {
                    _hasNoThumbnail = true;
                }
            }
            else
            {
                _cachedThumbnailPath = null;
                _hasNoThumbnail = true;
            }
        }
        catch
        {
            // Ignore
        }
        finally
        {
            _isLoadingThumbnail = false;
        }
    }
}
