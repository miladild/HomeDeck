# HomeDeck Redesign — Copilot Handoff

This folder is a step-by-step plan for porting the HomeDeck Redesign mock (see `HomeDeck Redesign.html`) into the existing MAUI app. Each step has:

- **Why** — one-line rationale tying back to the design
- **Files to touch** — what Copilot is allowed to edit
- **Prompt** — paste into Copilot Chat in VS Code

> Run the steps **in order**. Each step builds on the last. Don't let Copilot reorder them or merge steps — the design depends on the layering (tokens → models → controls → pages → editing).

---

## Map of the redesign

| Old (current MAUI) | New |
|---|---|
| Big "Server" card eats top of window | Connection collapses to a pill in a top bar |
| Every tile is a saturated blue `Border` | Tile is a `ContentView` that switches template by `TileKind` (action, toggle, folder, live-cpu, media, slider, time) |
| Editing via `Pages` / `Manage Setups` dialogs | Edit toggle on top bar → click a tile → side **Inspector** opens, live grid reflects edits |
| `Profile` and `Setup` are two concepts | Single taxonomy: **Profile → Pages**; profile switcher in left rail |
| Buttons: Refresh / Add Subpage / Pages / Manage Setups in a bottom bar | Top bar (Edit, Settings, search) + left rail (pages, profile, plug-ins) + right inspector (when editing) |
| Mobile: server URL entry + grid only | Mobile: connect screen → connected deck with page tabs and bottom dock |

The visual system: dark surfaces (`#0c0c0e` bg, `#141417` surface), violet accent (`oklch(0.72 0.16 290)` ≈ `#a07cff`), Geist sans / Geist mono / Instrument Serif italic for page titles.

---

## Step 0 — Branch + restore

**Why:** safe undo if Copilot goes sideways.

```bash
git checkout -b redesign/homedeck-v2
git add -A && git commit -m "snapshot before redesign"
```

---

## Step 1 — Design tokens (Resources/Styles)

**Why:** the redesign hinges on a token system (colors, radii, spacing). Centralize it once and every step after just references keys.

**Files to touch:** `Resources/Styles/Colors.xaml`, `Resources/Styles/Styles.xaml`, `Resources/Styles/Typography.xaml` (create if missing), `App.xaml`.

**Prompt:**

> Create three resource dictionaries under `Resources/Styles/`:
>
> 1. **`Colors.xaml`** — define color resources for the HomeDeck dark theme. Use these exact hex values:
>    - `BgPrimary`: `#0C0C0E`
>    - `Surface`: `#141417`
>    - `Surface2`: `#1B1B1F`
>    - `Surface3`: `#232328`
>    - `BorderSubtle`: `#1A1A1F`
>    - `BorderStrong`: `#2A2A30`
>    - `TextPrimary`: `#ECECEF`
>    - `TextDim`: `#9A9AA3`
>    - `TextFaint`: `#5E5E66`
>    - `Accent`: `#A07CFF`
>    - `AccentSoft`: `#251F3D`
>    - `AccentRing`: `#6B4FE6`
>    - `Success`: `#6CCF8E`
>    - `Warning`: `#E0B36E`
>    - `Danger`: `#E57360`
>
> 2. **`Typography.xaml`** — register font families `GeistSans`, `GeistMono`, `InstrumentSerif`. Add `FontFamily` registration in `MauiProgram.cs` for files placed under `Resources/Fonts/`.
>
> 3. **`Styles.xaml`** — define implicit styles for `Border`, `Label`, `Button`, `Entry` keyed off the colors above. Specifically:
>    - `Style x:Key="Pill"` — `Border` with `Surface2` background, `BorderSubtle` stroke, 999 corner radius, padding `10,4`, height ~26
>    - `Style x:Key="PrimaryButton"` — `Accent` background, white text, no border, 8 radius
>    - `Style x:Key="GhostButton"` — transparent background, `TextDim` text, hover (use `VisualStateManager`) → `Surface2`
>    - `Style x:Key="HeadlineSerif"` — `InstrumentSerif`, 28, `TextPrimary`, italic
>    - `Style x:Key="LabelMono"` — `GeistMono`, 11, `TextFaint`, letter-spacing 1.5
>
> Merge all three into `App.xaml`'s `ResourceDictionary.MergedDictionaries`. Update `BackgroundColor` references in existing XAML to use `{StaticResource BgPrimary}`.

---

## Step 2 — Model: `TileKind` + extend `DeckButton`

**Why:** the design's biggest move is that tiles aren't all the same. The model has to admit `kind`.

**Files to touch:** `HomeDeck.Shared/Models/DeckButton.cs`, `HomeDeck.Shared/Models/TileKind.cs` (new).

**Prompt:**

> Add a `TileKind` enum in `HomeDeck.Shared/Models/`:
>
> ```csharp
> public enum TileKind {
>     Action,    // default — icon + label, fires once
>     Toggle,    // stateful on/off; binds to a server-side toggle
>     Folder,    // opens a sub-page; mini-grid preview of contents
>     LiveCpu,   // live data — CPU graph
>     Media,     // wide 2x1 now-playing widget
>     Slider,    // value-control tile (e.g. volume)
>     Time       // clock readout
> }
> ```
>
> Extend `DeckButton` to add:
>
> - `TileKind Kind { get; set; } = TileKind.Action;`
> - `string? IconOff { get; set; }` (for toggles)
> - `bool State { get; set; }` (toggle on/off)
> - `int Value { get; set; }` (slider 0–100)
> - `string? Badge { get; set; }`
> - `List<DeckButton>? Children { get; set; }` (folder contents)
> - `bool Destructive { get; set; }` (triggers confirm UX)
> - `bool ConfirmBeforeRun { get; set; }`
> - `int Span { get; set; } = 1;` (1 for normal, 2 for `Media`)
>
> If `DeckButton` is `[ObservableObject]` or uses MVVM source-gen, regenerate. Update any DTO/JSON serialization to round-trip the new fields. Keep the default of `Kind = Action` so existing data deserializes unchanged.

---

## Step 3 — Tile rendering: `DeckTile` ContentView with `DataTemplateSelector`

**Why:** the visual vocabulary lives here. One control, many templates.

**Files to touch:** `HomeDeck.Host/Controls/DeckTile.xaml(.cs)` (new), `HomeDeck.Host/Controls/TileTemplateSelector.cs` (new), `HomeDeck.Host/Controls/Tiles/*.xaml` (one DataTemplate per kind).

**Prompt:**

> Create a `DeckTile` ContentView under `Controls/`. It binds to a `DeckButton` and uses a `DataTemplateSelector` to swap its visual based on `Kind`.
>
> Create one `DataTemplate` per `TileKind` under `Controls/Tiles/`:
>
> - **`ActionTileTemplate.xaml`** — `Border` (8 radius), centered icon + label below. If `Color` is set, fill with that color and use white text/icon; otherwise `Surface2` background and `TextPrimary`. Add a small `Badge` label top-right if `Badge` is set, rendered in `GeistMono` 9pt on a 40%-black pill.
>
> - **`ToggleTileTemplate.xaml`** — same border, but layout has icon top-left + a small 22x13 switch top-right. When `State=true`, fill the whole tile with `Color` (or `Accent`) and show white text "ON"; when off, neutral `Surface2` background and label "OFF" in `LabelMono` style.
>
> - **`FolderTileTemplate.xaml`** — Border with a 3x3 mini-grid filling the top, each cell tinted with that child's color (small white icon centered) or empty (dashed `BorderSubtle`). Below: folder icon + folder name + count badge in `LabelMono`.
>
> - **`LiveCpuTileTemplate.xaml`** — small header ("CPU"), large mono number ("66%"), then a sparkline `GraphicsView` filling the lower half. Use `Microsoft.Maui.Graphics` `IDrawable` to draw the area chart in `AccentSoft` and stroke in `Accent`. Sample points from a `CpuMonitorService` (create stub).
>
> - **`MediaTileTemplate.xaml`** — 2-column layout: 56x56 album-art block on the left (gradient placeholder if no art), and stacked rows on the right: "NOW PLAYING" eyebrow in `LabelMono`, track title (13), artist (11 dim), then a row with prev / play-or-pause / next mini-buttons.
>
> - **`SliderTileTemplate.xaml`** — header row with icon + title, big mono number with "%" sign, then a horizontal progress bar at the bottom with tick marks.
>
> - **`TimeTileTemplate.xaml`** — "LOCAL" eyebrow in mono, then big mono time, then small date string. Bind to a `Clock` view-model that ticks once a minute.
>
> Each template should fill the cell with `aspectRatio=1` (set `HeightRequest` and `WidthRequest` from parent) and a 14 corner radius. Hovering a tile lifts it 1px (use `VisualState.Name="PointerOver"`).
>
> Wire `TileTemplateSelector` so `DeckTile`'s `ContentTemplate` switches automatically when `Kind` changes.

---

## Step 4 — Top bar control: `HostTopBar`

**Why:** replaces the giant `ServerInfoBorder`. Single 48px-tall bar with brand, ⌘K search, connection pill (expands), Edit toggle, Settings.

**Files to touch:** `HomeDeck.Host/Controls/HostTopBar.xaml(.cs)` (new), `HomeDeck.Host/MainPage.xaml`.

**Prompt:**

> Create a `HostTopBar` ContentView. Layout is a single 48px-tall `Grid` with `ColumnDefinitions="220,*,Auto"`:
>
> - **Left column:** 24×24 gradient logo box (linear gradient from `Accent` to `#5849A8`), label "HomeDeck", small "host" pill.
> - **Center column:** a `Button` styled to look like a search field — height 30, 8 radius, `Surface2` bg, `Search…` icon, "Search actions, pages, plug-ins…" placeholder, `⌘K` chip on the right.
> - **Right column:** connection pill (compact: green dot + "{N} connected" + chevron — clicking it pops a flyout listing LAN addresses + each connected client), Edit toggle button (`PrimaryButton` style when on, ghost otherwise), Settings gear ghost icon button.
>
> Expose properties:
>
> - `bool Editing` (two-way bindable)
> - `int ConnectedCount`
> - `IList<string> HostAddresses`
> - `IList<ClientInfo> Clients`
>
> Use `BindableProperty.Create(...)` for each. Fire `EditToggled` event when the edit button is clicked. The flyout uses `Popup` from `CommunityToolkit.Maui`.
>
> Replace the existing `<Border>` "HomeDeck Host" block at the top of `DesktoopMainPage.xaml` with `<controls:HostTopBar ... />`.

---

## Step 5 — Left rail: pages + profile switcher

**Why:** pages are the user's organization. They deserve persistent navigation, not a dialog.

**Files to touch:** `HomeDeck.Host/Controls/PagesRail.xaml(.cs)` (new), `HomeDeck.Host/MainPage.xaml`.

**Prompt:**

> Create a `PagesRail` ContentView, 220px wide, `Surface` background, `BorderSubtle` right border. Vertical layout:
>
> 1. **Profile switcher** (top): a 36-tall button with `Surface2` bg, showing the active profile's initial in an accent square + "PROFILE" eyebrow + profile name + chevron-down. Clicking it pops a flyout listing all profiles with a "+ New profile…" footer row.
>
> 2. **"PAGES" section** with the eyebrow label and an inline "+" button (only visible when `Editing`). Below: a `CollectionView` bound to `Pages` collection. Each row: page icon (12), page name (12), tile count badge in mono on the right. Active page row: `AccentSoft` background, `Accent` text. Hover (non-active): `Surface2` background. Use `VisualStateManager` for the states.
>
> 3. **Footer** (border-top separator): three ghost rows — "Setups" (layers icon), "Theme" (paintbrush), "Plug-ins" (globe).
>
> When editing, each page row should also reveal a drag-handle icon on the right so users can reorder.
>
> Replace `Manage Setups` / `Pages` bottom-bar buttons in `DesktoopMainPage.xaml` with this rail in column 0 of a new top-level `Grid` (see Step 7).

---

## Step 6 — Inspector pane (right side, only visible while editing)

**Why:** in-context editing instead of modal dialogs. The user sees their change land.

**Files to touch:** `HomeDeck.Host/Controls/TileInspector.xaml(.cs)` (new).

**Prompt:**

> Create a `TileInspector` ContentView, 320px wide, `Surface` background, `BorderSubtle` left border. Bound to a `SelectedButton` (`DeckButton?`).
>
> Layout vertical:
>
> - **Header** (12 padding): "TILE · {Kind}" eyebrow, button title, then a row of ghost icon-buttons: Duplicate / Delete (danger color) / Close.
> - **Preview block** — striped diagonal background, centered live preview of the tile being edited (re-uses `DeckTile`, bound to the same `DeckButton`). Updates as the user edits.
> - **Body** (scrollable, 16 padding, 16 gap):
>   - **Title** — `Entry`, bound two-way.
>   - **Icon** — 8×3 grid of icon buttons (use `FontImageSource` with a glyph font like Phosphor or Lucide if available; fallback to a Frame with text). Selected icon: `AccentSoft` bg.
>   - **Tile color** — row of 26×26 swatch buttons: `null` (neutral), `#0078D4`, `#6366F1`, `#8764B8`, `#1DB954`, `#E11D48`, `#F59E0B`, `#0EA5E9`, plus a dashed "+" custom-color button that opens a color picker.
>   - **Action** — single-row button showing the currently-bound action (e.g. "Send hotkey" with detail "⌘⇧K" in mono on a second line) and a chevron. Opens the action picker (Step 8) when tapped.
>   - **Behavior** — three switch rows: "Long-press to repeat", "Confirm before running" (default on for Destructive=true), "Show on mobile only".
>   - **Grouping (tags)** — chip row.
>
> When `SelectedButton` is null, show an empty-state: 56×56 grid icon in a `Surface2` box, label "Nothing selected", subtitle "Click a tile to edit it, or press ⌘N to add one."
>
> When `SelectedButton.Kind == TileKind.New` (special sentinel), show the action catalog instead — a grouped list: System / Audio / OBS / Logic, each with its actions. Tapping one creates a new `DeckButton` in the page at the right position.

---

## Step 7 — Re-lay the desktop page shell

**Why:** the new layout is `top / left / center / right / bottom`, not the old top-card + grid + button-row.

**Files to touch:** `HomeDeck.Host/DesktoopMainPage.xaml` (rename to `DesktopMainPage.xaml` while you're at it — fix the typo, update references in `MauiProgram.cs` and code-behind class name).

**Prompt:**

> Rename `DesktoopMainPage.xaml` to `DesktopMainPage.xaml`. Update the partial class name and any `MauiProgram.cs` route registrations.
>
> Replace the page's root layout with this `Grid`:
>
> ```xml
> <Grid RowDefinitions="Auto,*,Auto"
>       ColumnDefinitions="220,*,320"
>       BackgroundColor="{StaticResource BgPrimary}">
>
>   <controls:HostTopBar Grid.Row="0" Grid.ColumnSpan="3"
>       Editing="{Binding Editing}"
>       ConnectedCount="{Binding ConnectedClients}"
>       HostAddresses="{Binding LocalAddresses}"
>       Clients="{Binding Clients}" />
>
>   <controls:PagesRail Grid.Row="1" Grid.Column="0"
>       Pages="{Binding Pages}"
>       ActivePage="{Binding ActivePage, Mode=TwoWay}"
>       Editing="{Binding Editing}"
>       Profile="{Binding ActiveProfile}"
>       Profiles="{Binding Profiles}" />
>
>   <Grid Grid.Row="1" Grid.Column="1" Padding="24,18,24,24"
>         RowDefinitions="Auto,*" RowSpacing="14">
>       <!-- GridHeader: eyebrow + serif page title + density pill + Add button -->
>       <controls:DeckGridHeader Grid.Row="0" Page="{Binding ActivePage}" Editing="{Binding Editing}" />
>       <!-- Deck grid -->
>       <CollectionView Grid.Row="1" ItemsSource="{Binding ActivePage.Buttons}">
>           <CollectionView.ItemsLayout>
>               <GridItemsLayout Orientation="Vertical"
>                                Span="{Binding ActivePage.Columns}"
>                                HorizontalItemSpacing="10"
>                                VerticalItemSpacing="10" />
>           </CollectionView.ItemsLayout>
>           <CollectionView.ItemTemplate>
>               <DataTemplate x:DataType="models:DeckButton">
>                   <controls:DeckTile />
>               </DataTemplate>
>           </CollectionView.ItemTemplate>
>       </CollectionView>
>   </Grid>
>
>   <controls:TileInspector Grid.Row="1" Grid.Column="2"
>       SelectedButton="{Binding SelectedButton, Mode=TwoWay}"
>       IsVisible="{Binding Editing}" />
>
>   <controls:StatusBar Grid.Row="2" Grid.ColumnSpan="3"
>       HostAddress="{Binding PrimaryHostAddress}"
>       Clients="{Binding Clients}" />
> </Grid>
> ```
>
> When `Editing` is false, the inspector column should collapse — bind the third `ColumnDefinition`'s `Width` to a converter that returns `320` when editing, `0` when not.
>
> Wire the existing `ServerStatusViewModel` to expose: `Pages` (ObservableCollection), `ActivePage`, `ActiveProfile`, `Profiles`, `SelectedButton`, `Editing`, `Clients`, `PrimaryHostAddress`. Migrate any existing setup/profile logic to fit this shape.

---

## Step 8 — Action picker (for the inspector)

**Why:** new tiles need an action; the inspector's "Action" row opens this.

**Files to touch:** `HomeDeck.Host/Controls/ActionPickerPopup.xaml(.cs)` (new), `HomeDeck.Shared/Actions/IDeckAction.cs` (if not present).

**Prompt:**

> Create `ActionPickerPopup` using `CommunityToolkit.Maui.Views.Popup`. Width 360. Inside, a search `Entry` at the top, then a grouped `CollectionView` of actions. Groups: System, Audio, OBS, Logic. Each item: 28×28 icon square, action name, chevron-right. Tapping an action returns an `IDeckAction` instance to the caller via `Close(action)`.
>
> If `IDeckAction` doesn't exist, scaffold:
>
> ```csharp
> public interface IDeckAction { string Kind { get; } Task ExecuteAsync(); }
> public class LaunchAppAction : IDeckAction { ... }
> public class SendHotkeyAction : IDeckAction { ... }
> public class RunCommandAction : IDeckAction { ... }
> public class OpenUrlAction : IDeckAction { ... }
> public class MuteAction : IDeckAction { ... }
> public class SetVolumeAction : IDeckAction { ... }
> public class SceneAction : IDeckAction { ... }
> public class MultiAction : IDeckAction { public List<IDeckAction> Steps { get; } = new(); }
> ```
>
> Persist `IDeckAction` on `DeckButton.Action` using polymorphic JSON (System.Text.Json `JsonDerivedType`). Wire `MainPage`'s tap handler so non-editing taps call `button.Action.ExecuteAsync()`.

---

## Step 9 — Mobile client redesign

**Why:** strip the connection chrome; the deck IS the app once connected.

**Files to touch:** `HomeDeck.Client/MainPage.xaml`, plus new pages: `ConnectPage.xaml`, `MobileDeckPage.xaml`.

**Prompt:**

> Split the mobile client into two pages:
>
> 1. **`ConnectPage.xaml`** — full-screen first-run. Top: logo + "Connect to host". Center: a single Entry pre-filled with the last successful `ws://` URL, with a green check icon on the right when it parses as valid. Big primary Connect button. Below: "or" divider, then "Found on LAN" — a `CollectionView` of discovered hosts (use `Zeroconf` or your existing discovery service). Each row: monitor icon, host name, address in mono, "recent" pill if previously connected, chevron.
>
> 2. **`MobileDeckPage.xaml`** — replaces current `MainPage.xaml`. Top: 14-padding row with logo, "HomeDeck" + status dot + host IP in mono, ghost gear button. Then a horizontal scrolling `CollectionView` of page tabs (chip style — active is `AccentSoft` + `Accent` text). Then the deck `CollectionView` (3 cols on phone, 5 on tablet — detect via `DeviceInfo.Idiom`). Bottom: 4-tab dock — Deck / Pages / Hosts / More.
>
> On launch, navigate to `ConnectPage` if no saved server URL; on successful connect, navigate to `MobileDeckPage`. Use the existing `DeckViewModel` and `WsClient`.

---

## Step 10 — Polish + hover/focus states + animations

**Why:** the design depends on small motion (tile lift on hover, accent-soft glow on focus, edit-mode subtle dim).

**Prompt:**

> Add visual states to `DeckTile`:
>
> - `PointerOver` (desktop) → `TranslationY = -1`, border `BorderStrong`.
> - `Pressed` → `Scale = 0.97`.
> - `Selected` (when inspector has this tile selected) → outer glow ring: 2px transparent stroke + 4px `AccentRing` outer stroke. Approximate using two stacked `Border`s.
>
> When entering edit mode, animate the deck container's `Opacity` from 1 to 0.95 over 150ms; reverse on exit. Use `ViewExtensions.FadeTo`.
>
> Tile press should play a haptic on mobile (`HapticFeedback.Default.Perform(HapticFeedbackType.Click)`).
>
> Add a `Ctrl+E` / `Cmd+E` keyboard shortcut on desktop to toggle Edit mode.

---

## Step 11 — Cleanup

**Prompt:**

> Remove the old `Manage Setups` and `Pages` dialog code paths if they are now redundant. Move any one-off color hex strings (`#0078D4`, `#8764B8`, `#444444`, `#605E5C`, `#1F1F1F`, `#2B2B2B`, `#3A3A3A`) found in the codebase to references on the new theme tokens.
>
> Run `dotnet format` and `dotnet build`. Fix any binding errors that surface in the MAUI runtime warning console.

---

## Reference files in this folder

Copilot can read these as starting points — open them in a tab when prompting the matching step:

- `Colors.xaml` — Step 1
- `Styles.xaml` — Step 1
- `TileKind.cs` — Step 2
- `DeckTile.xaml` — Step 3 (skeleton with template-selector wiring)
- `ActionTileTemplate.xaml` — Step 3 (example DataTemplate, port the others from this pattern)
- `HostTopBar.xaml` — Step 4 (skeleton)
- `PagesRail.xaml` — Step 5 (skeleton)
- `TileInspector.xaml` — Step 6 (skeleton with field layout)
- `DesktopMainPage.xaml` — Step 7 (final shape)

---

## How to drive Copilot effectively

1. **Open the relevant reference file in a tab before prompting.** Copilot Chat reads the active editor's content as context.
2. **Paste one step's prompt at a time.** Don't combine steps — Copilot will skip sub-bullets.
3. **After each step, build (`dotnet build`) and commit.** That gives you a clean rollback per step.
4. **If Copilot invents new tokens or colors, push back:** "Use the existing tokens in `Colors.xaml`. Don't introduce new hex values."
5. **If Copilot inlines styles, push back:** "Move this to a `Style` keyed `*` in `Styles.xaml` instead of inline."
6. **Reference the HTML mock by screenshot:** open `HomeDeck Redesign.html` in a browser, screenshot the relevant artboard, drag it into Copilot Chat alongside the prompt. The visual reference grounds it.

---

*Generated alongside `HomeDeck Redesign.html` — the HTML is the source of truth for the visual design; this doc is the porting plan.*
