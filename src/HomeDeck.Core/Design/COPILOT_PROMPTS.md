# Copilot prompt cheat-sheet

Paste each block into Copilot Chat **in VS Code**, one at a time, in order. After each: build, eyeball, commit, move on.

Open the relevant reference file from `handoff/` in a tab before prompting — Copilot reads the active editor as context.

---

### Step 1 prompt — Tokens

```
@workspace
I'm porting a redesign defined in /handoff/. Read /handoff/Colors.xaml and /handoff/Styles.xaml.

Add Resources/Styles/Colors.xaml and Resources/Styles/Styles.xaml with the contents of the handoff files. Merge both into App.xaml's MergedDictionaries.

Then register three font files (GeistSans.ttf, GeistMono.ttf, InstrumentSerif.ttf — I'll drop them into Resources/Fonts/ separately) in MauiProgram.cs via fonts.AddFont(...).

Update any existing BackgroundColor="#..." or TextColor="#..." references in MainPage.xaml and Client/MainPage.xaml to use {StaticResource ...} from the new tokens where possible — but don't change layout yet, just colors.

Do NOT introduce new hex values.
```

### Step 2 prompt — TileKind + DeckButton

```
@workspace
Read /handoff/TileKind.cs.

Add HomeDeck.Shared/Models/TileKind.cs from the handoff file.

Then extend HomeDeck.Shared/Models/DeckButton.cs with these properties (preserve existing ones):

  public TileKind Kind { get; set; } = TileKind.Action;
  public string? IconOff { get; set; }
  public bool State { get; set; }
  public int Value { get; set; }
  public string? Badge { get; set; }
  public List<DeckButton>? Children { get; set; }
  public bool Destructive { get; set; }
  public bool ConfirmBeforeRun { get; set; }
  public int Span { get; set; } = 1;

Update any DTO/JSON serialization (look for [JsonPropertyName] or [JsonSerializable] in HomeDeck.Shared) so the new fields round-trip. Verify existing buttons.json (if any) still deserializes — defaults handle that.
```

### Step 3 prompt — DeckTile + selector + 7 templates

```
@workspace
Read /handoff/DeckTile.xaml, /handoff/TileTemplateSelector.cs, /handoff/ActionTileTemplate.xaml.

1. Create HomeDeck.Host/Controls/DeckTile.xaml + .cs from the handoff file.
2. Create HomeDeck.Host/Controls/TileTemplateSelector.cs from the handoff file.
3. Create HomeDeck.Host/Controls/Tiles/ActionTileTemplate.xaml from the handoff file.

4. Now create the other six templates in HomeDeck.Host/Controls/Tiles/ following the same pattern as ActionTileTemplate:
   - ToggleTileTemplate: icon top-left + 22x13 switch top-right; when State=true fill with Color (or Accent) and white text "ON"; off → Surface2 background and "OFF" in MonoLabel.
   - FolderTileTemplate: 3x3 mini-grid filling the top area, each cell tinted with child's color (small white icon centered) or empty (dashed BorderSubtle). Below: folder icon + name + count in MonoLabel.
   - LiveCpuTileTemplate: header ("CPU"), big mono number, sparkline GraphicsView below using IDrawable to draw an area path (AccentSoft fill + Accent stroke). Subscribe to a stub CpuMonitorService that updates Samples every second.
   - MediaTileTemplate: 2-column row — 56x56 album art (MediaArtworkGradient placeholder) + stacked NOW-PLAYING eyebrow / track / artist / mini transport row (prev / play-pause / next). This template's Border has aspect ratio 2:1, not 1:1. Set Span = 2 in the model.
   - SliderTileTemplate: header icon + title eyebrow, big mono "{Value}%", horizontal progress bar at bottom with five tick marks.
   - TimeTileTemplate: "LOCAL" eyebrow, mono time HH:MM, small mono date. Bind to a Clock service that fires a property-changed every 60s.

5. Implement value converters used by ActionTileTemplate:
   - TileBackgroundConverter: returns Color when not null, else {StaticResource Surface2}
   - TileForegroundConverter: returns White when Color set, else {StaticResource TextPrimary}
   - IconToImageSource: takes a string like "spotify" and returns a FontImageSource pointing at the glyph in your icon font (if you don't have one, use a fallback emoji map for now — wire to a real Phosphor/Lucide font later)
   - NotNullOrEmptyConverter: bool from string

Register the converters in App.xaml under MergedDictionaries.
```

### Step 4 prompt — HostTopBar

```
@workspace
Read /handoff/HostTopBar.xaml.

Create HomeDeck.Host/Controls/HostTopBar.xaml + .cs from the handoff file.

In code-behind, expose BindableProperties:
  - Editing (bool, two-way)
  - ConnectedCount (int)
  - HostAddresses (IList<string>)
  - Clients (IList<ClientInfo>)

Fire an EditToggled event when the Edit button is tapped. When Editing changes:
  - if true, swap EditButton's Style to PrimaryButton, Text to "✓ Done editing"
  - if false, restore SecondaryButton, "✎ Edit"

The connection pill should open a flyout (use CommunityToolkit.Maui's Popup) listing:
  - LAN host addresses (mono font) under header "LAN endpoints"
  - then a separator
  - then each client (icon + name + IP + green/grey dot) under "Clients"
```

### Step 5 prompt — PagesRail

```
@workspace
Read /handoff/PagesRail.xaml.

Create HomeDeck.Host/Controls/PagesRail.xaml + .cs from the handoff file.

In code-behind:
  - Bindable: Pages (IEnumerable<DeckPage>), ActivePage (DeckPage, two-way), Editing (bool), Profile (Profile), Profiles (IEnumerable<Profile>)
  - Profile.Initial returns first char uppercase; add this if not present
  - DeckPage needs: Id (string), Name (string), IconGlyph (string), TileCount (int derived)

Wire OnPageRowTapped → ActivePage = (DeckPage)((BindableObject)sender).BindingContext.
OnProfileTapped → open a flyout with the profile list + "New profile…" footer.
OnAddPageClicked → raise an AddPageRequested event.
```

### Step 6 prompt — TileInspector

```
@workspace
Read /handoff/TileInspector.xaml.

Create HomeDeck.Host/Controls/TileInspector.xaml + .cs.

Also create three small companion ContentViews under HomeDeck.Host/Controls/:
  - IconPicker.xaml — a wrapped grid of 8 columns, ~24 icons (use FlexLayout). Bindable SelectedIcon. Selected cell: AccentSoft bg, Accent foreground.
  - ColorPicker.xaml — horizontal layout of 26x26 swatches; values: null (neutral with crosshatch), and 7 named colors. Plus a dashed "+" custom-color button that pops a Microsoft.Maui.Controls.ColorPicker or System color dialog.
  - ActionRow.xaml — single tappable Border showing the bound action's icon + name + detail (e.g. "⌘⇧K" in mono) + chevron. Raises Tapped event.
  - SwitchRow.xaml — Switch + Label row, with bindable Label and IsToggled.

Wire converters:
  - KindToEyebrowConverter: TileKind enum → "TILE · ACTION", "TILE · TOGGLE", etc.

HasSelection / HasNoSelection on the inspector are derived booleans from SelectedButton.
```

### Step 7 prompt — DesktopMainPage shell

```
@workspace
Read /handoff/DesktopMainPage.xaml.

1. Rename DesktoopMainPage.xaml → DesktopMainPage.xaml (fix typo). Update the partial-class name in code-behind to DesktopMainPage. Update any registration in MauiProgram.cs / AppShell.
2. Replace the file's content with the handoff file's XAML.
3. Implement value converter BoolToInspectorWidth: true → new GridLength(320), false → new GridLength(0). Add to App.xaml resources.
4. Extend ServerStatusViewModel with:
   - ObservableCollection<DeckPage> Pages
   - DeckPage ActivePage
   - Profile ActiveProfile
   - ObservableCollection<Profile> Profiles
   - DeckButton? SelectedButton
   - bool Editing
   - string PrimaryHostAddress (= first of LocalAddresses)
   - int TotalClients
5. Move any existing "Manage Setups" / "Pages" / "Add Subpage" command logic into commands exposed to the new controls. Old buttons can stay as backup commands behind an "experimental" flag if you want, but they should no longer be in the new shell.

Build. Fix compile errors. Don't touch the visual structure — only fill in the bindings the new shell expects.
```

### Step 8 prompt — Action picker + IDeckAction

```
@workspace
Look for any existing IDeckAction interface or "action" abstraction in HomeDeck.Shared. If there isn't one, create:

  interface IDeckAction { string Kind { get; } Task ExecuteAsync(); }
  classes: LaunchAppAction, SendHotkeyAction, RunCommandAction, OpenUrlAction,
           MuteAction, SetVolumeAction, SceneAction, MultiAction.

Each concrete class has its own properties (e.g. LaunchAppAction has string Path).
Use System.Text.Json [JsonDerivedType] / [JsonPolymorphic] so they round-trip.

Add Action property to DeckButton (IDeckAction? Action).

Create HomeDeck.Host/Controls/ActionPickerPopup.xaml using CommunityToolkit.Maui Popup.
  - Width 360
  - Top: Entry "Search actions…"
  - Below: grouped CollectionView, groups: System, Audio, OBS, Logic.
  - Each row: 28x28 icon square, action display name, chevron-right.
  - Tap closes the popup returning a new IDeckAction instance (use a factory dict).

Wire the inspector's ActionRow Tapped event to open this popup. On close with a result, assign it to SelectedButton.Action.

In DesktopMainPage code-behind, OnDeckTileTapped:
  - if Editing: set SelectedButton = (DeckButton)((BindableObject)sender.Parent).BindingContext
  - else: await ((DeckButton)…).Action?.ExecuteAsync(); (handle null Action gracefully)
```

### Step 9 prompt — Mobile client (Connect + Deck pages)

```
@workspace
Replace HomeDeck.Client/MainPage.xaml with two new pages:

1. ConnectPage.xaml — full-screen first-run:
   - Header (logo + "Connect to host")
   - Entry pre-filled with last saved server URL; show green check icon when ws:// URL parses
   - Big "Connect" button (PrimaryButton)
   - "or" divider
   - "Found on LAN" — CollectionView bound to a DiscoveredHosts collection (use Zeroconf, or scaffold a stub that returns demo data). Each row: monitor icon, name, IP in mono, "recent" pill if previously connected, chevron.

2. MobileDeckPage.xaml — visible after connect:
   - Top row (padding 14,16,14,4): logo + "HomeDeck" + status dot + host IP in mono + ghost gear button.
   - Page tabs (horizontal scrolling CollectionView of pages, chip style; active = AccentSoft bg + Accent text)
   - Deck CollectionView (3 cols on phone — DeviceInfo.Idiom.Phone — else 5)
   - Bottom dock: 4 ghost buttons (Deck active, Pages, Hosts, More)

DeckViewModel (existing): add ObservableCollection<DeckPage> Pages, DeckPage ActivePage, bool Connected.

App startup logic (App.xaml.cs or AppShell):
  - if no saved server URL OR last connection failed → navigate to ConnectPage
  - on successful connect → Shell.Current.GoToAsync("//deck")

Add routes for ConnectPage and MobileDeckPage in AppShell.
```

### Step 10 prompt — Polish

```
@workspace
Add visual states to DeckTile (currently TileBase Style):
  - PointerOver: TranslationY = -1, Stroke = BorderStrong
  - Pressed: Scale = 0.97
  - Selected: Stroke = AccentRing, StrokeThickness = 2

Animate edit-mode entry/exit: when Editing becomes true, the deck CollectionView's container Opacity goes from 1.0 → 0.95 over 150ms. Use ViewExtensions.FadeTo. Reverse on exit.

Add a Cmd+E / Ctrl+E keyboard shortcut on DesktopMainPage to toggle ViewModel.Editing.

In mobile MobileDeckPage, on tap, fire HapticFeedback.Default.Perform(HapticFeedbackType.Click) before ExecuteAsync.
```

### Step 11 prompt — Cleanup

```
@workspace
Find and remove any obsolete code paths now that the redesign is in:
  - "Manage Setups" dialog if it's replaced by the new inspector + pages rail
  - Loose hex strings in XAML — move to tokens. Search for: #0078D4, #8764B8, #444444, #605E5C, #1F1F1F, #2B2B2B, #3A3A3A. Replace with the nearest token from Colors.xaml.
  - DesktoopMainPage.xaml (the typoed original) — confirm DesktopMainPage.xaml is fully wired before deleting.

Run dotnet build and dotnet format. Surface any binding warnings ("Binding: 'Foo' property not found on 'Bar'") so we can fix them.
```

---

## Tips if Copilot goes off-script

| Symptom | Fix-up prompt |
|---|---|
| Invents new colors | "Use only colors from Resources/Styles/Colors.xaml — no new hex." |
| Inlines styles | "Move this Style to Styles.xaml with a key. Reference via StaticResource." |
| Ignores `MaxLines`/truncation | "Add LineBreakMode=TailTruncation, MaxLines=1 to all single-line labels in tiles." |
| Squeezes the deck when inspector opens | "The inspector column is bound to BoolToInspectorWidth converter — verify converter returns 0 when Editing=false." |
| Toggle tile doesn't change appearance | "Wire the ToggleTileTemplate's outer Border BackgroundColor to a multi-binding on Color + State." |
| Mobile grid columns wrong | "Use DeviceInfo.Idiom: Phone=3 cols, Tablet=5. Bind via OnIdiom or set in DeckViewModel.DisplayColumns." |

---

*Mocks in `HomeDeck Redesign.html` are the visual source of truth. When in doubt, screenshot the relevant artboard and drop it into the Copilot chat with the prompt.*
