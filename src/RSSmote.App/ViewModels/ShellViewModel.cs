using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RSSmote.App.Formatting;
using RSSmote.App.Services;
using RSSmote.Core.Discovery;
using RSSmote.Core.Rendering;
using RSSmote.Core.Models;
using RSSmote.Core.Library;

namespace RSSmote.App.ViewModels;

/// <summary>
/// The three columns (A5): selection flows sidebar â list â article. Store, settings and refresher events arrive
/// on any thread and are applied on the UI thread; structural store changes are debounced into one reload.
/// Every command a shortcut or menu can run lives here.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan ReloadDelay = TimeSpan.FromMilliseconds(300);

    private readonly ILibrary _store;
    private readonly ISettingsStore _settings;
    private readonly IRefresher? _refresher;
    private readonly ILauncher _launcher;
    private readonly IFeedFinder _finder;
    private readonly IFilePicker _files;
    private readonly IUiDispatcher _ui;
    private readonly IImageLoader _images;
    private readonly TimeProvider _clock;
    private readonly Debouncer _reload;
    private readonly Debouncer _recount;
    private AppSettings _lastSettings;

    public ShellViewModel(ILibrary store, ISettingsStore settings, IRefresher? refresher, IFeedFinder finder, IFilePicker files,
                          IImageLoader images, ILauncher launcher, IUiDispatcher ui, TimeProvider clock,
                          SidebarLayout layout = SidebarLayout.Desktop)
    {
        _store = store;
        _settings = settings;
        _refresher = refresher;
        _launcher = launcher;
        _finder = finder;
        _files = files;
        _ui = ui;
        _images = images;
        _clock = clock;
        _lastSettings = settings.Current;

        Sidebar = new SidebarViewModel(store, settings, images, ui, layout);
        List = new ArticleListViewModel(store, settings, images, ui, clock, id => store.Feed(id));
        Article = new ArticleViewModel();
        Settings = new SettingsViewModel(settings);
        _reload = new Debouncer(clock, ReloadDelay, ui, ReloadAll);
        _recount = new Debouncer(clock, ReloadDelay, ui, () => Sidebar.Reload());

        Sidebar.StreamSelected += (_, stream) => ShowStream(stream);
        List.ArticleSelected += (_, row) => OnArticleSelected(row);
        store.Changed += OnStoreChanged;
        settings.Changed += OnSettingsChanged;
        if (refresher is not null)
        {
            refresher.StateChanged += OnRefreshStateChanged;
        }

        UseLayout(layout);
        UpdateRefreshState();
    }

    /// <summary>
    /// Desktop columns or the phone stack (A22). The phone opens on the Feeds root, where its list is built only once a
    /// stream is picked (A16), and has no Settings mode.
    /// </summary>
    public void UseLayout(SidebarLayout layout)
    {
        Sidebar.Layout = layout;
        if (layout == SidebarLayout.Phone)
        {
            CloseSettings();
            List.Hide();
        }
        else
        {
            ShowStream(Sidebar.SelectedStream);
        }
    }

    public SidebarViewModel Sidebar { get; }
    public ArticleListViewModel List { get; }
    public ArticleViewModel Article { get; }
    public SettingsViewModel Settings { get; }

    /// <summary>The desktop Settings mode while it shows (D30), or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSettingsOpen))]
    public partial SettingsModeViewModel? SettingsMode { get; private set; }

    public bool IsSettingsOpen => SettingsMode is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsRefreshing { get; set; }

    /// <summary>Runs a pending debounced reload now; for tests.</summary>
    public void FlushPendingReload()
    {
        _reload.Flush();
        _recount.Flush();
    }

    public void Dispose()
    {
        _reload.Dispose();
        _recount.Dispose();
        SettingsMode?.Dispose();
        _store.Changed -= OnStoreChanged;
        _settings.Changed -= OnSettingsChanged;
        if (_refresher is not null)
        {
            _refresher.StateChanged -= OnRefreshStateChanged;
        }
    }

    // MARK: Flow

    private void ShowStream(ArticleStream? stream)
    {
        if (stream is null)
        {
            List.Clear();
        }
        else
        {
            List.Show(stream, Sidebar.Title(stream));
        }

        UpdateEmptyState();
    }

    /// <summary>A renamed feed or folder renames the list; a cleared list keeps the title it had.</summary>
    private void RetitleList()
    {
        if (List.Stream is { } stream)
        {
            List.Title = Sidebar.Title(stream);
        }
    }

    private void OnArticleSelected(ArticleRowViewModel? row)
    {
        if (row is not null && row.IsUnread && _settings.Current.MarkAsReadOnSelect)
        {
            _store.SetUnread([row.Id], false);
        }

        Article.Item = row is null ? null : _store.Item(row.Id) ?? row.Item;
        if (Article.Item is { } item && Article.Document is null)
        {
            _ = LoadArticleAsync(item.Id);
        }

        UpdateEmptyState();
    }

    /// <summary>The library's item may come without its content; the article shows once it is here.</summary>
    private async Task LoadArticleAsync(long id)
    {
        if (await _store.LoadItemAsync(id) is { } full)
        {
            _ui.Post(() => Article.ShowContent(full));
        }
    }

    private void ReloadAll()
    {
        Sidebar.Reload();
        RetitleList();
        List.Reload(keepSelection: true);
        UpdateEmptyState();
    }

    /// <summary>The article column's path ("3 of 9") and, with nothing selected, its empty state ("4 unread items in Unread").</summary>
    private void UpdateEmptyState()
    {
        var stream = List.Stream ?? new ArticleStream.All();
        var name = stream is ArticleStream.All ? ItemFormatting.FilterTitle(_settings.Current.Filter) : Sidebar.Title(stream);
        var filter = _settings.Current.Filter == StreamFilter.Starred ? StreamFilter.Starred : StreamFilter.Unread;
        var count = _store.Count(stream, filter);
        Article.EmptySubtitle = count > 0
            ? $"{ItemFormatting.CountText(count, filter, capitalized: false)} in {name}"
            : filter == StreamFilter.Starred ? "Nothing starred yet" : "All caught up";

        var articles = List.Articles.ToList();
        var selected = List.SelectedArticle;
        var index = selected is null ? -1 : articles.IndexOf(selected);
        Article.PositionText = index < 0 ? "" : $"{index + 1} of {articles.Count}";
        Article.Favicon = selected?.Favicon;
        Article.IsFaviconGrayscale = selected?.IsFaviconGrayscale ?? true;
    }

    private void OnStoreChanged(object? sender, LibraryChangedEventArgs e) => _ui.Post(() =>
    {
        if (e.ItemIds is { } ids)
        {
            List.ApplyFlags(ids);
            if (Article.Item is { } current && ids.Contains(current.Id))
            {
                Article.Item = _store.Item(current.Id);
            }

            UpdateEmptyState();
            _recount.Trigger(); // counts only: rows that were just read stay listed
            return;
        }
        _reload.Trigger();
    });

    private void OnSettingsChanged(object? sender, AppSettings settings) => _ui.Post(() =>
    {
        var previous = _lastSettings;
        _lastSettings = settings;
        Settings.Apply(settings);
        if (previous.Filter != settings.Filter || previous.SortNewestFirst != settings.SortNewestFirst
            || previous.GroupByDate != settings.GroupByDate || previous.DisplayFavicons != settings.DisplayFavicons
            || previous.GrayscaleFavicons != settings.GrayscaleFavicons || previous.HideEmptyFeeds != settings.HideEmptyFeeds
            || !previous.ExpandedFolders.SequenceEqual(settings.ExpandedFolders)
            || !previous.CollapsedSections.SequenceEqual(settings.CollapsedSections))
        {
            Sidebar.Reload();
            RetitleList();
            // The phone's pick of Unread or Starred changes the filter and has already built the list for it.
            List.ApplySettings(settings);
            UpdateEmptyState();
        }
        UpdateRefreshState();
    });

    private void OnRefreshStateChanged(object? sender, EventArgs e) => _ui.Post(UpdateRefreshState);

    private void UpdateRefreshState()
    {
        IsRefreshing = _refresher?.IsRefreshing == true;
        Sidebar.UpdateRefreshText(_settings.Current.LastRefresh, IsRefreshing, _clock.GetUtcNow());
    }

    // MARK: Commands

    private bool CanRefresh() => _refresher is not null && !IsRefreshing;

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private void Refresh() => _ = RefreshAsync();

    /// <summary>Refreshes every feed; completes when the pass ends, or at once without a refresher.</summary>
    public Task RefreshAsync() => _refresher?.RefreshAllAsync() ?? Task.CompletedTask;

    /// <summary>
    /// Back from the background (the phones): refreshes when automatic refresh is on and the last pass is older than
    /// its interval, as the timer may not have run meanwhile. True when it started one.
    /// </summary>
    public bool RefreshIfStale()
    {
        var settings = _settings.Current;
        if (IsRefreshing || settings.RefreshIntervalMinutes <= 0
            || settings.LastRefresh is { } last && _clock.GetUtcNow() - last < TimeSpan.FromMinutes(settings.RefreshIntervalMinutes))
        {
            return false;
        }

        _ = RefreshAsync();
        return true;
    }

    /// <summary>
    /// Marks the listed stream read and chooses nothing: the list empties, no article shows, and a feed or folder
    /// marked read leaves the sidebar at once when empty ones are hidden (D10).
    /// </summary>
    [RelayCommand]
    private void MarkAllRead()
    {
        if (List.Stream is not { } stream)
        {
            return;
        }

        _store.MarkAllRead(stream);
        Sidebar.ClearSelection();
        List.Clear();
        UpdateEmptyState();
    }

    [RelayCommand]
    private void ShowFilter(StreamFilter filter) => _settings.Update(s => s.Filter = filter);

    [RelayCommand]
    private void NextArticle()
    {
        if (!List.SelectAdjacent(1))
        {
            Sidebar.SelectAdjacent(1);
        }
    }

    [RelayCommand]
    private void PreviousArticle() => List.SelectAdjacent(-1);

    [RelayCommand]
    private void NextFeed() => Sidebar.SelectAdjacent(1);

    [RelayCommand]
    private void PreviousFeed() => Sidebar.SelectAdjacent(-1);

    [RelayCommand]
    private void ToggleRead()
    {
        if (Article.Item is { } item)
        {
            _store.SetUnread([item.Id], !item.Unread);
        }
    }

    [RelayCommand]
    private void ToggleStarred()
    {
        if (Article.Item is { } item)
        {
            _store.SetStarred([item.Id], !item.Starred);
        }
    }

    [RelayCommand]
    private void OpenInBrowser()
    {
        if (Article.Link is { } link)
        {
            _launcher.Open(link);
        }
    }

    // MARK: The article list's context menu (A6); a row there is not the article being read.

    [RelayCommand]
    private void ToggleRowRead(ArticleRowViewModel row) => _store.SetUnread([row.Id], !row.IsUnread);

    [RelayCommand]
    private void ToggleRowStarred(ArticleRowViewModel row) => _store.SetStarred([row.Id], !row.IsStarred);

    [RelayCommand]
    private void MarkAboveRead(ArticleRowViewModel row) => _store.SetUnread(List.UnreadBeside(row, below: false), false);

    [RelayCommand]
    private void MarkBelowRead(ArticleRowViewModel row) => _store.SetUnread(List.UnreadBeside(row, below: true), false);

    [RelayCommand]
    private void OpenRowInBrowser(ArticleRowViewModel row)
    {
        if (ArticleSanitizer.Resolve(row.Item.Url, null) is { } link)
        {
            _launcher.Open(link);
        }
    }

    /// <summary>A link clicked inside the article.</summary>
    [RelayCommand]
    private void OpenLink(Uri url) => _launcher.Open(url);

    /// <summary>Closes the article (".").</summary>
    [RelayCommand]
    private void GoBack() => List.SelectedRow = null;

    [RelayCommand]
    private void FocusSearch() => List.FocusSearch();

    // MARK: Settings

    /// <summary>Opens Settings on <paramref name="section"/>, or on Articles &amp; Refresh; while open, moves to it.</summary>
    [RelayCommand]
    private void OpenSettings(SettingsSection? section)
    {
        if (SettingsMode is { } open)
        {
            if (section is { } wanted)
            {
                open.Show(wanted);
            }

            return;
        }
        SettingsMode = new SettingsModeViewModel(this, section ?? SettingsSection.Reading);
    }

    /// <summary>Back to Feeds: pages left open are discarded.</summary>
    [RelayCommand]
    public void CloseSettings()
    {
        var mode = SettingsMode;
        SettingsMode = null;
        mode?.Dispose();
    }

    // MARK: Adding and removing feeds

    // The desktop shows these in its Settings mode (A6); the phone pushes a page for each (A16).

    public AddFeedViewModel CreateAddFeed() => new(_store, _finder.FindAllAsync, _store.AddFeedAsync);

    /// <summary>Null when the feed is gone.</summary>
    public EditFeedViewModel? CreateEditFeed(Feed feed) =>
        _store.Feed(feed.Id) is { } current ? new EditFeedViewModel(_store, current) : null;

    /// <summary>Null when the folder is gone.</summary>
    public EditFolderViewModel? CreateEditFolder(long folderId, Action<Feed> editFeed, Action<Folder> delete) =>
        _store.Folders().FirstOrDefault(f => f.Id == folderId) is { } folder
            ? new EditFolderViewModel(_store, folder, editFeed, delete)
            : null;

    public NewFolderViewModel CreateNewFolder() => new(_store);

    public ManageFeedsViewModel CreateManageFeeds() => new(_store, _settings, _images, _ui);

    /// <summary>Import Feeds with a preview (D27, D30); an import that adds feeds starts a refresh.</summary>
    public ImportFeedsViewModel CreateImportFeeds() => new(_store, _files, () => _ = RefreshAsync());

    public ExportFeedsViewModel CreateExportFeeds() => new(_store, _files);

    public ConfirmViewModel ConfirmDeleteFolder(Folder folder) => new(
        $"Delete “{folder.Title}”?",
        "The folder is deleted. Its feeds stay and move out of the folder.",
        "Delete Folder",
        () => _store.DeleteFolderAsync(folder.Id, deleteFeeds: false));

    /// <summary>The reader confirmed Sign Out; whoever holds the session signs this device out.</summary>
    public event EventHandler? SignOutRequested;

    public ConfirmViewModel ConfirmSignOut() => new(
        "Sign Out?",
        "This device asks for the key again. The library stays on the server.",
        "Sign Out",
        () =>
        {
            SignOutRequested?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        });

    /// <summary>Deletes the feed and all its articles, starred ones too, for good (A14).</summary>
    public ConfirmViewModel ConfirmRemoveFeed(Feed feed) => new(
        $"Remove “{feed.Title}”?",
        "The feed and all its articles, starred ones included, are deleted for good.",
        "Remove Feed",
        () => _store.DeleteFeedAsync(feed.Id));

    [RelayCommand]
    private void OpenSite(Feed feed)
    {
        var url = ArticleSanitizer.Resolve(feed.SiteUrl, null)
                  ?? ArticleSanitizer.Resolve(feed.Host is { } host ? "https://" + host : null, null);
        if (url is not null)
        {
            _launcher.Open(url);
        }
    }

    [RelayCommand]
    private void ReloadIcon(Feed feed) => Sidebar.ReloadFavicon(feed);

    /// <summary>Selects a feed just added, with its folder open and a filter that shows its articles.</summary>
    internal void ShowNewFeed(Feed feed, long? folderId)
    {
        _settings.Update(s =>
        {
            if (folderId is { } id && !s.ExpandedFolders.Contains(id))
            {
                s.ExpandedFolders = [.. s.ExpandedFolders, id];
            }
            // The new feed's items may all be read or old; show them anyway.
            if (s.Filter == StreamFilter.Starred)
            {
                s.Filter = StreamFilter.Unread;
            }
        });
        Sidebar.Select(new ArticleStream.OfFeed(feed.Id));
    }

    /// <summary>⌘/Ctrl + / − / 0: a step for the article, or for the pane chosen in the open Aa popover (D31).</summary>
    [RelayCommand]
    private void ChangeFontSize(int delta) => Settings.ChangeTextSize(Settings.KeyPane, delta);
}
