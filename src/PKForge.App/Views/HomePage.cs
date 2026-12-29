using PKForge.App.Services;
using PKForge.App.Theme;
using PKForge.App.ViewModels;
using PKForge.Domain;
using SkiaSharp;
using SkiaSharp.Views.Maui.Controls;

namespace PKForge.App.Views;

/// <summary>
/// Home: the shelf of games and the buttons to every place. This file is the handheld's page;
/// HomePage.Touch.cs is the one for fingers.
/// </summary>
public sealed partial class HomePage : ContentPage, ISystemBackHandler
{
    private readonly SavePickerViewModel _viewModel;
    private ScrollView _shelf = null!;
    private HorizontalStackLayout _shelfItems = null!;
    private int _shelfIndex = -1;
    private Label _shelfCount = null!;
    private ShelfArrow _shelfLeft = null!;
    private ShelfArrow _shelfRight = null!;
    private DsCard[] _cards = [];
    /// <summary>What the lower screen shows for each card.</summary>
    private static readonly string[] CardTitles = [HomeTitleView.Bank, HomeTitleView.Saves, HomeTitleView.Dex, HomeTitleView.Park, HomeTitleView.Events, HomeTitleView.Settings];
    private readonly StatusToast _toast = new();
    private int _zone;       // 0 = game shelf, 1 = the destination cards, 2 = the Achievements button above the shelf
    private int _cardIndex;
    private PokeparkPage? _parkPage;
    private int _parkNavigationPending;

    public HomePage(SavePickerViewModel viewModel)
    {
        _viewModel = viewModel;
        BindingContext = viewModel;
        Title = "PKForge";
        BackgroundColor = UiTokens.Housing;
        NavigationPage.SetHasNavigationBar(this, false);

        // GAMES section: the cartridge shelf (reused), labelled DS-style.
        var gamesLabel = new Label
        {
            Text = "Games", FontFamily = DsChrome.PixelFont, FontSize = UiTokens.TextTitle,
            TextColor = UiTokens.Ink0, VerticalOptions = LayoutOptions.Center,
        };
        var filterCaption = new Label
        {
            FontFamily = DsChrome.PixelFont, FontSize = UiTokens.TextLabel,
            TextColor = UiTokens.Ink0, VerticalOptions = LayoutOptions.Center,
        };
        filterCaption.SetBinding(Label.TextProperty, new Binding("Caption",
            source: _viewModel.Filter, stringFormat: "Filtrar · {0}"));
        // A menu button (the summary's resting tab), not an outlined pill.
        var filterChip = Kit.Tab("Filter");
        filterChip.Content = filterCaption;
        Kit.SetTab(filterChip, false);
        filterCaption.TextColor = UiTokens.Ink0;
        filterChip.Padding = new Thickness(12, 4);
        filterChip.HorizontalOptions = LayoutOptions.End;
        var filterTap = new TapGestureRecognizer();
        filterTap.Tapped += (_, _) => ShowFilterMenuAsync().Observe("home", ReportError);
        filterChip.GestureRecognizers.Add(filterTap);
        // Where the cursor is among the games, and how many there are.
        _shelfCount = new Label
        {
            FontFamily = DsChrome.PixelFont, FontSize = UiTokens.TextTitle,
            TextColor = UiTokens.InkSoft, VerticalOptions = LayoutOptions.Center,
        };
        var gamesTitle = new HorizontalStackLayout { Spacing = 12, VerticalOptions = LayoutOptions.Center, Children = { gamesLabel, _shelfCount } };
        // − opens the filter: its key sits on the button instead of in the legend.
        var filterKey = Kit.GlyphKey("-", () => ShowFilterMenuAsync().Observe("home", ReportError));
        var pointsKey = Kit.GlyphKey("R", () => PushRestorePointsAsync().Observe("home", ReportError));
        var pointsChip = Kit.Tab("Restore points");
        pointsChip.Content = new Label
        {
            Text = "Restore points", FontFamily = DsChrome.PixelFont, FontSize = filterCaption.FontSize,
            TextColor = UiTokens.Ink0, VerticalOptions = LayoutOptions.Center,
        };
        Kit.SetTab(pointsChip, false);
        pointsChip.Padding = new Thickness(12, 4);
        var pointsTap = new TapGestureRecognizer();
        pointsTap.Tapped += (_, _) => PushRestorePointsAsync().Observe("home", ReportError);
        pointsChip.GestureRecognizers.Add(pointsTap);
        var headerRow = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto)],
            Children = { gamesTitle, BuildAchievementsButton(), _achievementsNews, filterKey, filterChip, pointsKey, pointsChip },
        };
        Grid.SetColumn(pointsKey, 4);
        Grid.SetColumn(pointsChip, 5);
        Grid.SetColumn(_achievementsButton, 1);
        Grid.SetColumn(_achievementsNews, 1);
        Grid.SetColumn(filterKey, 2);
        Grid.SetColumn(filterChip, 3);
        _shelfItems = new HorizontalStackLayout
        {
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center,
        };
        if (!TouchMode.On) BindableLayout.SetItemsSource(_shelfItems, _viewModel.Groups);
        BindableLayout.SetItemTemplate(_shelfItems, new DataTemplate(BuildCartridgeTile));
        _shelf = new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Never,
            VerticalScrollBarVisibility = ScrollBarVisibility.Never,
            VerticalOptions = LayoutOptions.Center,
            Content = _shelfItems,
        };
        // More games past an edge: an arrow there, a tap on it scrolls that way.
        // They sit in the screen's side margins, so the area reaches into them: a touch outside
        // its parent never arrives.
        _shelfLeft = new ShelfArrow(-1) { HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(1, 0, 0, 0) };
        _shelfRight = new ShelfArrow(1) { HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 2, 0) };
        headerRow.Margin = new Thickness(14, 0);
        _shelf.Margin = new Thickness(14, 0);
        _shelfLeft.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => PageShelf(-1)) });
        _shelfRight.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => PageShelf(1)) });
        var shelfArea = new Grid
        {
            RowSpacing = 6,
            Margin = new Thickness(-14, 0),
            RowDefinitions = [new(GridLength.Auto), new(GridLength.Star)],
            Children = { headerRow, _shelf, _shelfLeft, _shelfRight },
        };
        (_shelfArea, _headerRow) = (shelfArea, headerRow);
        Grid.SetRow(_shelf, 1);
        Grid.SetRow(_shelfLeft, 1);
        Grid.SetRow(_shelfRight, 1);
        _shelf.Scrolled += (_, _) => { _lastPressMs = Environment.TickCount64; UpdateShelfEdges(); };
        BlockNativeFocus(_shelf);
        // A short screen (a 20:9 phone in landscape) leaves the shelf less height than a
        // cartridge: the cartridges get shorter (their third line goes) instead of losing
        // their top and bottom. The Thor has the room, so nothing changes there.
        // Measured on the area, not on the shelf: the shelf is as tall as its tiles, so once shortened they never grew back.
        void FitTiles() => FitShelfTiles(shelfArea.Height - headerRow.Height - shelfArea.RowSpacing);
        shelfArea.SizeChanged += (_, _) => FitTiles();
        headerRow.SizeChanged += (_, _) => FitTiles();
        _shelf.SizeChanged += (_, _) => CenterShelf();
        _viewModel.Groups.CollectionChanged += OnShelfChanged;
        // The destinations as PKSM tiles with bundled pixel icons.
        var bank = new DsCard("bank", "Banco") { Tapped = () => PushAsync<BankPage>().Observe("home", ReportError) };
        var saves = new DsCard("sdcard", "Saves") { Tapped = () => PushSavesAsync().Observe("home", ReportError) };
        var autopilot = new DsCard("pokedex", "Dex Autopilot") { Tapped = () => OpenAutopilotAsync().Observe("home", ReportError) };
        var park = new DsCard("park", "Poképark") { Tapped = () => PushParkAsync().Observe("home", ReportError) };
        var events = new DsCard("events", "Mystery Gift") { Tapped = () => OpenGiftsAsync().Observe("home", ReportError) };
        var settings = new DsCard("settings", "Settings") { Tapped = () => ShowSettingsAsync().Observe("home", ReportError) };
        settings.ShowKey("+");
        _cards = [bank, saves, autopilot, park, events, settings];
        foreach (var card in _cards) BlockNativeFocus(card);
        var cards = new Grid
        {
            ColumnSpacing = 10,
        };
        for (var i = 0; i < _cards.Length; i++)
        {
            cards.ColumnDefinitions.Add(new(GridLength.Star));
            cards.Add(_cards[i], i);
        }

        var body = new Grid
        {
            Padding = new Thickness(14, 10),
            RowSpacing = 10,
            RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)],
            Children = { shelfArea, cards },
        };
        Grid.SetRow(cards, 1);
        _placesRow = cards;
        var bodyHost = new Grid { Children = { DsChrome.GridBackground(scene: true), body } };

        var footer = DsChrome.Footer(
            ("A", "Open", () => OnPadButton(PadButton.A)),
            // The cartridge's card: X on the pad, a hold by touch.
            ("X", "Card", () =>
            {
                if ((uint)_shelfIndex < (uint)_viewModel.Groups.Count) ShowGameCardAsync(_viewModel.Groups[_shelfIndex]).Observe("home", ReportError);
            }),
            // − (Filter), R (Restore points) and + (Settings) show their key on the button they open.
            ("Y", "Add games", () => ShowLinkMenuAsync().Observe("home", ReportError)));


        var root = new Grid
        {
            RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
            Children = { DsChrome.TitleBar(), DsChrome.StatusStripWithClock("PKForge"), bodyHost, footer },
        };
        Grid.SetRow((View)root.Children[1], 1);
        Grid.SetRow(bodyHost, 2);
        Grid.SetRow(footer, 3);

        _padHome = root;
        _hostGrid = new Grid { Children = { root } };
        _hostGrid.Add(_toast);
        Content = _hostGrid;
        Dress();
    }

    // Home's own messages ("HaX mode is ON.", "Archive saved…") pass by as a notice, like on the other pages.
    // Subscribed while Home shows: the view model is a singleton, and a color scheme change builds a
    // new Home, so a subscription made once would keep every old Home alive, toasting unseen.
    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // The scan's own report ("5 saves on the shelf…") is not news at every launch: only what
        // the player did is said.
        if (e.PropertyName == nameof(SavePickerViewModel.Status) && !_viewModel.IsBusy) _toast.Show(_viewModel.Status);
        if (e.PropertyName == nameof(SavePickerViewModel.IsBusy)) RedrawTouch();
    }

    private void OnShelfChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args)
    {
        CenterShelf();
        UpdateShelfCount();
        FollowSelection();
        RedrawTouch();
    }

    /// <summary>What a button asked for stopped on an error: said at once, not left to look like a dead button.</summary>
    private void ReportError(Exception error) => _toast.Show(Domain.ErrorText.Plain(error), NoticeTone.Problem);

    /// <summary>"Could not open this save. The file is gone…" under a "This save won't open" title: the reason alone.</summary>
    private static string AfterFirstSentence(string text) =>
        text.IndexOf(". ", StringComparison.Ordinal) is var cut and > 0 && cut + 2 < text.Length ? text[(cut + 2)..] : text;

    private Grid _hostGrid = null!;

    /// <summary>
    /// The shelf's selection is drawn by PKForge (the cyan frame); Android's own focused
    /// state is the grey box that sticks around until the next tap, so it is disabled here.
    /// </summary>
    private static void BlockNativeFocus(View view)
    {
        view.HandlerChanged += (_, _) =>
        {
            if (view.Handler?.PlatformView is Android.Views.View platform)
            {
                platform.Focusable = false;
                platform.FocusableInTouchMode = false;
            }
        };
    }

    /// <summary>
    /// Handles touch on <paramref name="view"/> from the native touch stream: a press released
    /// within the touch slop is a tap, one that rests for the platform long-press timeout is a
    /// long press. Both live here because subscribing to the native stream replaces the
    /// listener a MAUI tap recognizer relies on, so a recognizer on the same view never fires.
    /// A drag that scrolls the shelf cancels the press.
    /// </summary>
    /// <param name="onPress">The finger is on it (true), or not any more: what answers before the tap does.</param>
    private static void AttachPress(View view, Action<bool> onPress, Action onTap, Action onLongPress)
    {
        view.HandlerChanged += (_, _) =>
        {
            if (view.Handler?.PlatformView is not Android.Views.View platform) return;
            var slop = Android.Views.ViewConfiguration.Get(platform.Context!)!.ScaledTouchSlop;
            var timeout = Android.Views.ViewConfiguration.LongPressTimeout;
            var token = 0;
            var pressing = false;
            var finger = -1;
            float downX = 0, downY = 0;
            void LetGo()
            {
                if (pressing) onPress(false);
                pressing = false;
            }
            void Lift()
            {
                token++;
                finger = -1;
                var tapped = pressing;
                LetGo();
                if (tapped) TouchGuard.Run("HomePage.Tap", onTap);
            }
            platform.Touch += (_, e) =>
            {
                var motion = e.Event!;
                switch (motion.ActionMasked)
                {
                    case Android.Views.MotionEventActions.Down:
                        var pressed = ++token;
                        pressing = true;
                        finger = motion.GetPointerId(0);
                        downX = motion.GetX();
                        downY = motion.GetY();
                        onPress(true);
                        view.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(timeout), () =>
                        {
                            if (pressed != token || !pressing) return;
                            LetGo();
                            platform.PerformHapticFeedback(Android.Views.FeedbackConstants.LongPress);
                            TouchGuard.Run("HomePage.Hold", onLongPress);
                        });
                        break;
                    case Android.Views.MotionEventActions.Move:
                        if (motion.FindPointerIndex(finger) is >= 0 and var at
                            && (Math.Abs(motion.GetX(at) - downX) > slop || Math.Abs(motion.GetY(at) - downY) > slop))
                            LetGo();
                        break;
                    // The first finger's touch ends with it, whatever a second one does.
                    case Android.Views.MotionEventActions.PointerUp when motion.GetPointerId(motion.ActionIndex) == finger:
                    case Android.Views.MotionEventActions.Up when motion.GetPointerId(0) == finger:
                        Lift();
                        break;
                    case Android.Views.MotionEventActions.Cancel:
                        token++;
                        finger = -1;
                        LetGo();
                        break;
                }
                e.Handled = true;
            };
        };
    }

    // Once per launch, not per page: a color scheme change rebuilds Home, and the new page
    // must not scan, welcome or check for updates again.
    private static bool _appearedOnce;
    private static bool _scannedOnce;
    private static bool _updateCheckQueued;
    private bool _isAppearing;
    private bool _eventsSubscribed;
    private AvailableAppUpdate? _pendingAuthorizedUpdate;

    /// <summary>The lower screen is on from launch.</summary>
    private SecondScreenClaim? _secondClaim;

    private readonly TaskCompletionSource _appeared = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Done once Home has shown the first time: a widget tap at a cold start waits for it.</summary>
    internal Task Appeared => _appeared.Task;

    /// <summary>
    /// Lets go of the shelf once another Home took this one's place (a color scheme change, or
    /// the app left with B and opened again). The list outlives the page: a closed Home still
    /// building cartridges for it fails in its dead window and leaves the new shelf empty.
    /// </summary>
    internal void Retire()
    {
        _viewModel.Groups.CollectionChanged -= OnShelfChanged;
        try { BindableLayout.SetItemsSource(_shelfItems, null); }
        catch (Exception error) { AppLog.Error("home", "The closed Home's shelf did not clear", error); }
        _shelfTileFits.Clear();
        FreeTouch();
    }

    /// <summary>A short line in Home's toast (a widget's target that is gone, say).</summary>
    internal void Notice(string text) => _toast.Show(text);

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var appearingWatch = System.Diagnostics.Stopwatch.StartNew();
        if (!_appearedOnce) { _appearedOnce = true; PerfTrace.SinceProcessStart("start.home-appearing"); }
        PerfTrace.Since("home", "home.return.appearing");
        PerfTrace.Gc("home.appearing");
        _appeared.TrySetResult();
        MusicMenu.Enter(MusicPlace.Home);
        _isAppearing = true;
        var setup = SetupWizard.Wanted;
        if (!setup) _crashOffer = OfferCrashOnceAsync();
        _ = IPlatformApplication.Current?.Services.GetService<SpritePackDownloader>()?.FetchAddOnsQuietlyAsync();
        // The lower screen shows the shelf's highlighted game while Home is in front.
        _secondClaim ??= IPlatformApplication.Current?.Services.GetService<SecondScreenState>()?.Routes.CreateClaim(SecondScreenOwner.Home);
        _secondClaim?.Activate();
        if (!_eventsSubscribed)
        {
            App.Resumed += OnAppResumed;
            _viewModel.LinkReported += OnLinkReported;
            _viewModel.NoticeRaised += _toast.Show;
            _viewModel.PropertyChanged += OnViewModelChanged;
            _eventsSubscribed = true;
            // The PKForge folder syncs once per launch (after the first scan, below), then on resume and
            // after data writes: coming back to Home (from the boxes, the Bank, the park) is neither.
            IPlatformApplication.Current?.Services.GetService<PkforgeFolder>()?.Start();
            // The achievements wake 5 s later, in the background: Home's first frame never waits for them.
            if (AchievementService.Current is { } achievements)
            {
                AchievementNotices.Attach(achievements);
                achievements.Store.Changed += CountAchievements;
                achievements.Start();
            }
            HomeNews.Changed += OnNewsChanged;
            WakeTouch();
            CountAchievements();
        }
        else RefreshNews();
        FocusAchievements(false);
        ClearCardFocus();
        IPlatformApplication.Current?.Services.GetService<GamepadRouter>()?.Push(this);
        // Scan once per launch; coming back from the box must not trigger a re-walk.
        if (!_scannedOnce)
        {
            _scannedOnce = true;
            // The shelf's scan goes first, alone. The park's warm-up waits for it and runs on the
            // pool: its service brings the Bank, whose index (one JSON file for every banked
            // Pokémon) is read when first asked for. On the UI thread it held Home's first frame
            // back; beside the scan it slowed the shelf down.
            var services = IPlatformApplication.Current?.Services;
            var scan = _viewModel.RescanCommand.ExecuteAsync(null);
            if (services is not null)
            {
                // The folder's sync reads the Bank and asks the same storage as the scan: after it too,
                // unless a linked folder doesn't answer.
                _ = Task.WhenAny(scan, Task.Delay(TimeSpan.FromSeconds(30))).ContinueWith(_ => services.GetService<PkforgeFolder>()?.RequestSync(TimeSpan.Zero),
                    CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                _parkWarm = scan.ContinueWith(_ =>
                {
                    WarmFirstSave();
                    var parkWatch = System.Diagnostics.Stopwatch.StartNew();
                    if (services.GetService<PokeparkService>() is not { } park) return;
                    PerfTrace.Log("start.park-service-resolve", parkWatch);
                    park.EnsureInitialized();
                    HabitatCatalog.Warm(park.LoadRoster().Select(mon => (mon.Species, mon.Form)));
                    PerfTrace.Log("start.park-warm", parkWatch);
                    GameArt.SweepOldCopies();
                }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
            }
        }
        // Until the setup is over nothing else asks anything.
        if (setup) setup = SetupWizard.Meet(this);
        var host = IPlatformApplication.Current?.Services.GetService<ISecondaryDisplayHost>();
        if (host is AndroidSecondaryDisplayHost { IsAvailable: true } lower) lower.ShowSoon();
        if (_parkPage is null) _ = PrebuildParkAsync();

        // Returning from Android's install-unknown-apps screen finishes an update the
        // user already accepted with YES. No second question, no manual Check for update.
        if (_pendingAuthorizedUpdate is { } authorized && AppUpdateService.CanInstallUpdates())
        {
            _pendingAuthorizedUpdate = null;
            Dispatcher.DispatchAsync(async () => await InstallUpdateAsync(authorized));
            return;
        }

        if (!setup && !_updateCheckQueued)
        {
            _updateCheckQueued = true;
            Dispatcher.Dispatch(async () =>
            {
                // Nobody awaits this: an escaping exception would close the app.
                try
                {
                    await CheckForUpdateAsync(automatic: true);
                }
                catch (Exception error) when (error is not OutOfMemoryException) { AppLog.Error("update", "The update could not be offered", error); }
            });
        }
        PerfTrace.Log("home.onappearing", appearingWatch);
    }

    // ── With buttons or by touch ────────────────────────────────────────────

    private static string PlayStyleName => TouchMode.On ? "Phone or tablet" : "Handheld";

    /// <summary>"How do you play?", on today's answer, or on what this device looks made for. B changes nothing.</summary>
    private async Task AskPlayStyleAsync()
    {
        if (IPlatformApplication.Current?.Services.GetService<ISpriteService>() is not { } sprites) return;
        var lit = !TouchMode.Asked ? TouchMode.Guess() : TouchMode.On ? PlayStyle.Touch : PlayStyle.Handheld;
        if (await PlayStyleScreen.ShowAsync(_hostGrid, sprites, lit) is not { } style) return;
        AppLog.Info("touch", $"El jugador establece cómo juega en {style}");
        TouchMode.Choose(style);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        MusicMenu.Leave(MusicPlace.Home);
        _isAppearing = false;
        _secondClaim?.Release();
        if (_eventsSubscribed)
        {
            App.Resumed -= OnAppResumed;
            if (AchievementService.Current is { } achievements) achievements.Store.Changed -= CountAchievements;
            HomeNews.Changed -= OnNewsChanged;
            RestTouch();
            _viewModel.LinkReported -= OnLinkReported;
            _viewModel.NoticeRaised -= _toast.Show;
            _viewModel.PropertyChanged -= OnViewModelChanged;
            _eventsSubscribed = false;
        }
        IPlatformApplication.Current?.Services.GetService<GamepadRouter>()?.Remove(this);
    }

    private void OnLinkReported(string title, string message) =>
        MainThread.BeginInvokeOnMainThread(() => _ = PadMenu.ShowAsync(_hostGrid, title, message, "OK"));

    /// <summary>Android settings do not trigger MAUI page appearing again; resume does.</summary>
    private void OnAppResumed()
    {
        if (_pendingAuthorizedUpdate is not { } authorized || !AppUpdateService.CanInstallUpdates())
            return;

        _pendingAuthorizedUpdate = null;
        Dispatcher.DispatchAsync(async () => await InstallUpdateAsync(authorized));
    }

    /// <summary>Every button on the home screen, in one place.</summary>
    public bool OnPadButton(PadButton button)
    {
        _lastPressMs = Environment.TickCount64;
        var was = (_zone, _cardIndex, _shelfIndex);
        _padded = true;
        _touchBoard?.Drop();
        var taken = Press(button);
        RedrawTouch();
        // The cursor is where it was: no tick.
        if ((_zone, _cardIndex, _shelfIndex) == was) IPlatformApplication.Current?.Services.GetService<GamepadRouter>()?.Still();
        return taken;
    }

    /// <summary>
    /// The phone's own Back, in the touch mode: to the shelf first, then out of PKForge, which stays
    /// open behind (an older Android would close Home and build it again).
    /// </summary>
    public bool OnSystemBack()
    {
        if (_zone != 0) return OnPadButton(PadButton.B);
        Platform.CurrentActivity?.MoveTaskToBack(true);
        return true;
    }

    private bool Press(PadButton button)
    {
        // The save under way is the page on screen.
        if (_opening is not null) return true;
        switch (button)
        {
            case PadButton.Down when _zone == 0: _zone = 1; return FocusCard(0);
            case PadButton.Up when _zone == 1: _zone = 0; ClearCardFocus(); return true;
            case PadButton.Up when _zone == 0: FocusAchievements(true); return true;
            case PadButton.Down when _zone == 2: FocusAchievements(false); return true;
            case PadButton.Left or PadButton.Right or PadButton.Up when _zone == 2: return true;
            case PadButton.A when _zone == 2: ShowAchievementsAsync().Observe("home", ReportError); return true;
            // Below the cards: the status line's facts, each leading to its place.
            case PadButton.Left: return _zone == 0 ? MoveShelf(-1) : FocusCard(TouchMode.On ? BesideCard(-1) : _cardIndex - 1);
            case PadButton.Right: return _zone == 0 ? MoveShelf(1) : FocusCard(TouchMode.On ? BesideCard(1) : _cardIndex + 1);
            case PadButton.A:
                if (_zone == 1) { _cards[_cardIndex].Tapped?.Invoke(); return true; }
                return OpenShelfSelection();
            case PadButton.Select: ShowFilterMenuAsync().Observe("home", ReportError); return true;
            // B only ever goes back: to the shelf from the cards or the achievements.
            case PadButton.B when _zone == 1: _zone = 0; ClearCardFocus(); return true;
            case PadButton.B when _zone == 2: FocusAchievements(false); return true;
            // Coming back with a few B too many must not close the app.
            case PadButton.B: return true;
            case PadButton.X when _zone == 0 && _shelfIndex >= 0 && _shelfIndex < _viewModel.Groups.Count:
                ShowGameCardAsync(_viewModel.Groups[_shelfIndex]).Observe("home", ReportError);
                return true;
            case PadButton.Y: ShowLinkMenuAsync().Observe("home", ReportError); return true;
            case PadButton.R: PushRestorePointsAsync().Observe("home", ReportError); return true;
            case PadButton.Start: ShowSettingsAsync().Observe("home", ReportError); return true;
            default: return false;
        }
    }

    /// <summary>Move the cursor among the Bank/Events/Settings cards (the second focus zone).</summary>
    private bool FocusCard(int index)
    {
        if (_cards.Length == 0) return false;
        _cardIndex = Math.Clamp(index, 0, _cards.Length - 1);
        for (var i = 0; i < _cards.Length; i++) _cards[i].Selected = i == _cardIndex;
        ShowTitle(CardTitles[_cardIndex]);
        return true;
    }

    private void ClearCardFocus()
    {
        foreach (var card in _cards) card.Selected = false;
        ShowTitle(_settingsOpen ? HomeTitleView.Settings : null);
    }

    /// <summary>The lower screen's title for the card under the cursor; null: back to the game's.</summary>
    private static void ShowTitle(string? title)
    {
        if (IPlatformApplication.Current?.Services.GetService<SecondScreenState>() is { } state) state.PreviewTitle = title;
    }

    /// <summary>
    /// A shelf narrower than the screen (a filter left few games) sits in its middle. The
    /// scroller stretches the row to its own width, so the games' room is counted from the cards.
    /// </summary>
    private void CenterShelf()
    {
        if (_shelf.Width <= 0) return;
        _shelfItems.TranslationX = Math.Max(0, Math.Floor((_shelf.Width - ShelfRowWidth()) / 2));
        UpdateShelfEdges();
    }

    /// <summary>The games' own width: the scroller stretches the row, so it's counted from the cards.</summary>
    private double ShelfRowWidth()
    {
        var count = _viewModel.Groups.Count;
        return count * (TileInnerWidth + 2 * TilePadding) + Math.Max(0, count - 1) * _shelfItems.Spacing;
    }

    private void UpdateShelfEdges()
    {
        var room = _shelf.Width;
        var x = _shelf.ScrollX;
        _shelfLeft.IsVisible = room > 0 && x > 2;
        _shelfRight.IsVisible = room > 0 && ShelfRowWidth() - x > room + 2;
    }

    /// <summary>A tap on an edge arrow: most of a screen of games that way.</summary>
    private void PageShelf(int direction)
    {
        var max = Math.Max(0, ShelfRowWidth() - _shelf.Width);
        _ = _shelf.ScrollToAsync(Math.Clamp(_shelf.ScrollX + direction * _shelf.Width * 0.8, 0, max), 0, true);
    }

    private void UpdateShelfCount()
    {
        var count = _viewModel.Groups.Count;
        _shelfCount.Text = count == 0 ? "" : (uint)_shelfIndex < (uint)count ? $"{_shelfIndex + 1} / {count}" : $"{count}";
    }

    private bool _following;

    /// <summary>
    /// The shelf was built again after a rename, a color or a choice of game, and its lit cartridge
    /// may stand elsewhere: the keys act on that one. It is lit once the whole shelf is there.
    /// </summary>
    private void FollowSelection()
    {
        if (_following) return;
        _following = true;
        Dispatcher.Dispatch(() =>
        {
            _following = false;
            var at = _viewModel.Groups.ToList().FindIndex(group => group.IsSelected);
            if (at < 0) return;
            // A scan may have found another game there: the lower screen says the lit one.
            var lit = _viewModel.Groups[at].Save;
            if (IPlatformApplication.Current?.Services.GetService<SecondScreenState>() is { PreviewGame: { } shown } state
                && (shown.GameLabel, shown.ArtLabel, shown.CustomArtKey) != (lit.GameLabel, lit.ArtLabel, lit.CustomArtKey)) state.PreviewGame = lit;
            if (at == _shelfIndex) return;
            _shelfIndex = at;
            UpdateShelfCount();
        });
    }

    private bool MoveShelf(int delta)
    {
        if (_viewModel.Groups.Count == 0) return false;
        _shelfIndex = Math.Clamp(_shelfIndex < 0 ? 0 : _shelfIndex + delta, 0, _viewModel.Groups.Count - 1);
        var selected = _viewModel.Groups[_shelfIndex];
        for (var i = 0; i < _viewModel.Groups.Count; i++)
            _viewModel.Groups[i].IsSelected = i == _shelfIndex;
        UpdateShelfCount();
        if (_shelfIndex < _shelfItems.Children.Count && _shelfItems.Children[_shelfIndex] is View selectedView)
        {
            var centeredX = Math.Max(0, selectedView.X - Math.Max(0, (_shelf.Width - selectedView.Width) / 2));
            // Smooth scroll for single steps; snap while the pad repeats fast. Overlapping
            // animated scrolls during held navigation would make the shelf teleport.
            var snap = Environment.TickCount64 - _lastShelfMoveMs < 200;
            _ = _shelf.ScrollToAsync(centeredX, 0, !snap);
        }
        _lastShelfMoveMs = Environment.TickCount64;
        RevealGame();
        // The lower screen previews the highlighted game's hero art.
        var state = IPlatformApplication.Current?.Services.GetService<SecondScreenState>();
        if (state is not null) state.PreviewGame = selected.Save;
        return true;
    }

    private long _lastShelfMoveMs;
    /// <summary>The last time the player did something here, by the pad or by touch.</summary>
    private long _lastPressMs;

    private bool OpenShelfSelection()
    {
        if (_shelfIndex < 0 || _shelfIndex >= _viewModel.Groups.Count) return MoveShelf(0);
        OpenCardAsync(_viewModel.Groups[_shelfIndex]).Observe("home", ReportError);
        return true;
    }

    /// <summary>Narrows the cartridge shelf: every game, one generation, one console,
    /// or plain alphabetical.</summary>
    private async Task ShowFilterMenuAsync()
    {
        // Keys are persisted (see ShelfFilter); the menu text is free to change.
        (string Key, PadOption Option)[] filters =
        [
            ("all", new PadOption("All games", IconPath: "all")),
            ("release", new PadOption("Release order", IconPath: "calendar")),
            ("az", new PadOption("Alphabetical (A-Z)", IconPath: "alpha")),
            ("vanilla", new PadOption("Official games", IconPath: "game")),
            ("hacks", new PadOption("ROM hacks", IconPath: "patch")),
            ("gb", new PadOption("Game Boy & Color (Gen I-II)", IconPath: "platform-gb")),
            ("gbmono", new PadOption("Game Boy (Gen I)", IconPath: "platform-gb")),
            ("gbc", new PadOption("Game Boy Color (Gen II)", IconPath: "platform-gb")),
            ("gba", new PadOption("GBA (Gen III)", IconPath: "platform-gba")),
            ("ds", new PadOption("DS (Gen IV-V)", IconPath: "platform-ds")),
            ("3ds", new PadOption("3DS (Gen VI-VII)", IconPath: "azahar")),
            ("switch", new PadOption("Switch (Gen VII-IX)", IconPath: "eden")),
            ("gen1", new PadOption("Gen I", IconPath: "generation")),
            ("gen2", new PadOption("Gen II", IconPath: "generation")),
            ("gen3", new PadOption("Gen III", IconPath: "generation")),
            ("gen4", new PadOption("Gen IV", IconPath: "generation")),
            ("gen5", new PadOption("Gen V", IconPath: "generation")),
            ("gen6", new PadOption("Gen VI", IconPath: "generation")),
            ("gen7", new PadOption("Gen VII", IconPath: "generation")),
            ("gen8", new PadOption("Gen VIII", IconPath: "generation")),
            ("gen9", new PadOption("Gen IX", IconPath: "generation")),
        ];
        var choice = await PadMenu.ShowAsync(_hostGrid, "Filter games", null, filters.Select(f => f.Option).ToArray());
        if (choice is null) return; // backed out: keep the current filter
        var key = filters.FirstOrDefault(f => f.Option.Label == choice).Key ?? ShelfFilter.Default;
        _viewModel.ApplyFilter(key);
        // Groups were replaced wholesale: re-run selection so a cartridge is highlighted.
        MoveShelf(0);
    }

    /// <summary>A cartridge with one save opens it; a shared cartridge asks which save first.</summary>
    private async Task OpenCardAsync(SaveCard card)
    {
        var save = await ChooseSaveAsync(card, "Which save do you want to open?");
        if (save is not null) await OpenSaveAsync(save);
    }

    /// <summary>The cartridge's card, on its save played last; L and R turn the shelf's cartridges.</summary>
    private async Task ShowGameCardAsync(SaveCard card)
    {
        var services = IPlatformApplication.Current?.Services;
        if (_cardOpen || services?.GetService<GameCardModel>() is not { } model || services.GetService<ISpriteService>() is not { } sprites) return;
        _cardOpen = true;
        try
        {
            var end = await GameCard.ShowAsync(_hostGrid, sprites, model, card.Save.DocumentId, () => [.. _viewModel.Groups.Select(group => group.Save)]);
            HighlightSave(end.LastSeen);
            if (end.Open is { } save) await OpenSaveAsync(save);
        }
        catch (Exception error) when (error is not OutOfMemoryException) { AppLog.Error("home", "The card could not be shown", error); }
        finally { _cardOpen = false; }
    }

    private bool _cardOpen;

    /// <summary>Puts the shelf's cursor on a save's cartridge; where it was when that one has left Home.</summary>
    private void HighlightSave(string documentId)
    {
        var at = _viewModel.Groups.ToList().FindIndex(group => group.Saves.Any(save => save.DocumentId == documentId));
        if (at >= 0) _shelfIndex = at;
        MoveShelf(0);
    }

    private Task<DetectedSave?> ChooseSaveAsync(SaveCard card, string message) =>
        SavePickerSheet.ChooseFromTileAsync(_hostGrid, card.Saves,
            $"{card.DisplayName} · {card.SaveCount} guardados", message);

    /// <summary>
    /// First open of a save whose editions share one format (FireRed/LeafGreen, Ruby/Sapphire,
    /// Diamond/Pearl): the bytes cannot say which cartridge it is, so the player picks once and
    /// the choice sticks (its card can change it). False when they backed out.
    /// </summary>
    private async Task<bool> ChooseEditionOnceAsync(DetectedSave save)
    {
        var store = _viewModel.Identities;
        var current = store.Get(save.DocumentId) ?? new SaveIdentity(save.DocumentId);
        if (_editionDeferred.Contains(save.DocumentId) || save.Guess is not { } guess
            || !SaveIdentityRules.NeedsEditionChoice(guess, current.GameChoiceId))
            return true;

        const string later = "Decide later";
        var editions = SaveIdentityRules.ChoicesFor(guess.Family, guess.Label).Where(c => !c.IsHack).ToArray();
        var games = await Services.GameIcons.OfAllAsync(editions.Select(c => c.ArtLabel));
        var options = editions.Select((c, i) => new PadOption(c.Label, IconPath: "game", Game: games[i]))
            .Append(new PadOption(later, IconPath: "close")).ToArray();
        // The file's own name ("… Blue Version (USA).sav") puts the cursor on its edition.
        var named = SaveIdentityRules.EditionFromFileName(editions, save.FileName);
        var message = "Estas versiones escriben el mismo archivo de partida. " +
            "You can change it later on its card.";
        if (named >= 0)
            message = $"El nombre del archivo dice {editions[named].Label}. " + message;
        else if (guess.Family == SaveLayoutFamily.RedBlue && SaveIdentityRules.FileNameSaysYellow(save.FileName))
            // A real Yellow save is told by its bytes (its starter Pikachu) and never asks; this
            // one's data has no Yellow marks, so it is read as Red/Blue whatever the name says.
            message = "El nombre del archivo dice Amarillo, pero este guardado no contiene datos de Amarillo (aún no hay Pikachu inicial). " +
                "entonces PKForge lo lee como Rojo/Azul. " + message;
        var choice = await PadMenu.ShowAtAsync(_hostGrid, "Which version is this?", message, Math.Max(0, named), options);
        if (choice is null) return false;
        if (choice == later)
        {
            _editionDeferred.Add(save.DocumentId);
            return true;
        }
        store.Set(current with { GameChoiceId = editions.First(c => c.Label == choice).Id });
        return true;
    }

    /// <summary>
    /// A Battle Revolution file holds up to four trainers, each with boxes of their own. With
    /// several, opening it asks whose, on the one opened last. No go when they backed out.
    /// </summary>
    private async Task<(bool Go, int? Trainer)> ChooseTrainerAsync(string documentId)
    {
        if (IPlatformApplication.Current?.Services is not { } services
            || services.GetService<ISaveFileAccess>() is not { } files
            || services.GetService<ISaveEngine>() is not { } engine)
            return (true, null);
        IReadOnlyList<SaveTrainer> trainers;
        try { trainers = await Task.Run(async () => engine.TrainersIn(await files.ReadAsync(documentId))); }
        catch (Exception error) when (error is not OutOfMemoryException) { return (true, null); } // opening it says what's wrong

        if (trainers.Count == 0) return (true, null);
        var store = _viewModel.Identities;
        var current = store.Get(documentId) ?? new SaveIdentity(documentId);
        int? number = null;
        if (trainers.Count > 1)
        {
            var last = trainers.ToList().FindIndex(trainer => trainer.Number == SaveIdentityRules.TrainerOfChoice(current.GameChoiceId));
            // Two trainers may have the same name: their place tells them apart.
            var options = trainers.Select(trainer => new PadOption($"{trainer.Number}. {trainer.Name}")).ToArray();
            var choice = await PadMenu.ShowAtAsync(_hostGrid, "Which trainer?", "Each one has their own party and boxes.", Math.Max(0, last), options);
            if (choice is null) return (false, null);
            number = trainers[Array.FindIndex(options, option => option.Label == choice)].Number;
        }
        // One trainer needs no choice; a choice whose trainer was erased in the game is dropped.
        var id = number is { } chosen ? SaveIdentityRules.TrainerChoice(chosen).Id : null;
        if (current.GameChoiceId != id) store.Set(current with { GameChoiceId = id });
        return (true, number);
    }

    /// <summary>Saves whose edition the player chose to decide later: not asked again this session.</summary>
    private readonly HashSet<string> _editionDeferred = new(StringComparer.Ordinal);

    /// <summary>Platform folders keep emulator choices together for touch and controller use.</summary>
    private async Task ShowLinkMenuAsync()
    {
        if (TouchMode.On)
        {
            await ShowLinkTouchAsync();
            return;
        }
        while (true)
        {
            var platform = await PadMenu.ShowAsync(_hostGrid, "Add games", null,
                new PadOption("Game Boy / Game Boy Color", IconPath: "platform-gb"),
                new PadOption("Game Boy Advance", IconPath: "platform-gba"),
                new PadOption("Nintendo DS", IconPath: "platform-ds"),
                new PadOption("GameCube / Wii", IconPath: "platform-gc"),
                new PadOption("Nintendo 3DS", IconPath: "azahar"),
                new PadOption("Nintendo Switch", IconPath: "eden"),
                new PadOption("Single save file", IconPath: "file"));
            if (platform is null) return;
            if (platform == "Single save file") { await LinkFileAsync(); return; }
            var options = platform switch
            {
                "Game Boy / Game Boy Color" => new[]
                {
                    new PadOption("RetroArch", IconPath: "retroarch"),
                    new PadOption("Linkboy", IconPath: "linkboy"),
                    new PadOption("Pizza Boy C (GB/GBC)", IconPath: "pizzaboy"),
                    new PadOption("My OldBoy!", IconPath: "platform-gb"),
                    new PadOption("PokeDaisy", IconPath: "storage"),
                    new PadOption("Afterplay", IconPath: "file"),
                },
                "Game Boy Advance" => new[]
                {
                    new PadOption("RetroArch", IconPath: "retroarch"),
                    new PadOption("Linkboy", IconPath: "linkboy"),
                    new PadOption("Pizza Boy A (GBA)", IconPath: "pizzaboy"),
                    new PadOption("My Boy!", IconPath: "platform-gba"),
                    new PadOption("PokeDaisy", IconPath: "storage"),
                    new PadOption("Afterplay", IconPath: "file"),
                },
                "Nintendo DS" => new[]
                {
                    new PadOption("melonDS", IconPath: "melonds"),
                    new PadOption("DraStic", IconPath: "drastic"),
                    new PadOption("RetroArch", IconPath: "retroarch"),
                    new PadOption("PokeDaisy", IconPath: "storage"),
                    new PadOption("Afterplay", IconPath: "file"),
                },
                "GameCube / Wii" => new[] { new PadOption("Dolphin", IconPath: "dolphin") },
                "Nintendo 3DS" => new[]
                {
                    new PadOption("Azahar / Lime3DS", IconPath: "azahar"),
                    new PadOption("Citra MMJ", IconPath: "azahar"),
                },
                _ => new[]
                {
                    new PadOption("Eden", IconPath: "eden"),
                    new PadOption("Peanuts Native", IconPath: "storage"),
                },
            };
            var choice = await PadMenu.ShowAsync(_hostGrid, platform, null, options);
            if (choice is null) continue;
            var guidance = choice == "Afterplay"
                ? "Exporta la partida guardada del juego desde Afterplay, no un estado guardado, y luego selecciónala. Después de editarlo, impórtelo nuevamente."
                : choice == "Peanuts Native" ? $"Guarda en el juego y ciérralo primero.\n\nCarpeta: {AddGamesPage.FolderOf(choice)}"
                : $"Guarda el juego y ciérralo primero.\n\nCarpeta: {AddGamesPage.FolderOf(choice)}\n\nDespués de editar, inicia el juego normalmente: cargar un estado guardado anterior desharía tus ediciones.";
            var proceed = await PadMenu.ShowAsync(_hostGrid, $"Enlace {choice}",
                guidance + (choice is "Afterplay" or "Peanuts Native" ? "" : " Si Android oculta la carpeta, exporte el archivo de partida y selecciónelo con un archivo de partida único."),
