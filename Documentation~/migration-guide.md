# Almedia SDK - Migration Guide

This guide upgrades a game from a 1.x release, or from a release before 1.3.0 that shipped as `com.almedia.link`. Code that uses it does not compile until it moves to `Almedia`, the SDK's entry point in the `AlmediaSDK` namespace.

The [API reference](./api-reference.md) documents `AlmediaSDK`.

---

## Contents

1. [Upgrade the package](#upgrade-the-package)
2. [What no longer compiles](#what-no-longer-compiles)
3. [Migrate the code](#migrate-the-code)
4. [API mapping](#api-mapping)
5. [Status](#status)
6. [Value sets](#value-sets)
7. [Screen results](#screen-results)
8. [Starting linking](#starting-linking)
9. [Opening the link popup](#opening-the-link-popup)
10. [Editor mock](#editor-mock)
11. [Event differences](#event-differences)

---

## Upgrade the package

Releases before 1.3.0 ship as `com.almedia.link`. From 1.3.0 the package is `com.almedia.sdk`, published from a new repository. A game already on `com.almedia.sdk` skips to [What no longer compiles](#what-no-longer-compiles).

1. In `Packages/manifest.json`, replace the `com.almedia.link` line with:

   ```json
   "com.almedia.sdk": "https://github.com/almedia-tm/almedia-sdk.git"
   ```

   Append `#vX.Y.Z` to the URL to pin a release. Never install both packages. If both lines end up in the manifest, the project stops compiling: the Console shows `GUID … conflicts with` errors, one for each asset the two packages share. Remove the `com.almedia.link` line and the project compiles again.
2. Open the project in the editor. On the first load, the settings asset moves from `Assets/AlmediaLink/Resources/AlmediaLinkSettings.asset` to `Assets/Almedia/Resources/AlmediaSettings.asset`, and the empty `Assets/AlmediaLink` folder is removed. The Console logs the move. If the move fails, the Console shows a warning, the SDK keeps using the old asset, and the next editor load tries again.
3. Commit the manifest change and the moved asset together.

Every asset keeps its GUID, so scenes, Prefab Variants and settings references resolve as before. If your own code loads the settings asset with `Resources.Load("AlmediaLinkSettings")`, change that call to `AlmediaSettings.Load()`.

---

## What no longer compiles

- The `AlmediaLink`, `AlmediaLink.Models`, `AlmediaLink.UI`, `AlmediaLink.Tools` and `AlmediaLink.Editor` namespaces. The UI components now live in `AlmediaSDK.UI` and `AlmediaSDK.Tools`, the editor tooling in `AlmediaSDK.Editor`.
- `AlmediaLinkSDK`, `AlmediaLinkConfig` and `AlmediaLinkEditorMock`. The [API mapping](#api-mapping) names their replacements.
- `AlmediaLinkSettings`. It is now `AlmediaSettings`, in the `AlmediaSDK` namespace, with the same `Load()` and `InvalidateCache()`. Its `LinkPopupOverride`, `NotificationCardOverride`, `ActivityOverlayOverride` and `Att…` members, obsolete since 1.2.0, are gone. A popup assigned in the Link Popup Override slot of a settings asset from before 1.2.0 is still shown.
- `ATTPrePromptController`, a stub since 1.2.0. A Prefab Variant that still carries it loads with a missing script and works otherwise.
- Assembly definitions that reference `AlmediaLink` or `AlmediaLink.Editor`. Reference `AlmediaSDK` and `AlmediaSDK.Editor` instead.
- The link popup members of the settings asset: `PopupTitle`, `Benefit1Title`, `Benefit1Description`, `Benefit2Title`, `Benefit2Description`, `CtaButtonText`, `PopupBackgroundColor`, `CtaButtonColor` and `CtaButtonTextColor`. The link popup has a new design with fixed text and colors. The game and the in-game currency it shows are set in **Almedia → Settings → Game**.
- `PopupAnimator`. The link popup animates itself.
- `LinkPopupController.Show()` and `Show(AlmediaLinkSource)`. `Almedia.ShowLink()` and `Almedia.ShowLink(source)` open the popup. See [Opening the link popup](#opening-the-link-popup).
- `NotificationCardController.ShowNotifications`. The SDK shows notifications itself. For your own notification UI, derive from `AlmediaNotificationsController`.
- `NotificationRowView.Populate(notification, icon)`, from before 1.2.0. It takes only the notification.
- `NativeLogResponse` and `UIGradient.Direction`. Both are internal to the SDK now.

The settings asset, the prefabs and your Prefab Variants keep working without changes. The link popup is the exception:

- A Prefab Variant of the previous `LinkPopup` shows the new design and loses its changes to the old objects. Redo the variant on the new prefab, in both its `Portrait` and `Landscape` layouts.
- A copy of the previous `LinkPopup` cannot open, and linking starts directly. Replace it with the new prefab or a variant.

---

## Migrate the code

### Let the SDK migrate what it can

From 2.0.1 the SDK rewrites the parts of this migration that have one safe answer and lists the rest, each with its line, the reason and suggested code. It runs only when you start it.

It changes `.cs` and `.asmdef` files under `Assets` and in packages embedded in `Packages`. It never changes scenes, prefabs or `link.xml`, and in the settings only the Link Popup slot, when it moves your own link popup there. It does not read packages outside the project folder. It does not enter a linked folder, a symlink or a junction, because a link can lead into another project: the report names each folder it skipped. A linked file is listed and left alone. A folder or a file it cannot open is named in the report too, and the rest is still read. Before it writes, it copies the originals to `Library/AlmediaMigration/<time>`, with the report in `report.txt` beside them. To undo a migration, revert the files with version control, so commit or shelve your work first.

Code on the removed API would stop the project from compiling after the update. So that the editor still loads this version, the SDK gives that code declarations of the old API, in the editor only, and the Console shows warning `ALM001` for each assembly that gets them. An assembly that uses two others with these declarations gets its own copy, so the Console also shows warning `CS0436` where its code uses one. Your editor scripts that read from the old API or call it stop there with an error, so they cannot act on empty values. Play mode, player builds and command-line test runs stay blocked until the code is migrated.

Some code still does not compile. An assembly with a serialized field of an SDK component or asset type, such as `public LinkButtonController button;`, gets no declarations, because saving a scene would erase what the field holds: the Console shows warning `ALM002` with the reason. For such a project, change the package version with the editor closed.

**If the editor was open during a change that left compile errors.** Unity reloads code only after a compile that succeeds, so the editor shows the compile errors and keeps running the previous SDK. Nothing of this version runs: there is no **Code Migration** menu and no prompt. **Almedia → Settings** is still the previous version's window. It can report that the settings asset is not found and offer to create one. Leave it: the asset is still in place. Restart the editor and go on below.

**In the editor.** Where code on the removed API still does not compile, for example with warning `ALM002`, Unity asks whether to enter Safe Mode when it opens the project. Choose **Ignore**, although Unity marks it as not recommended: Safe Mode does not load packages, so the Almedia menu is missing there. If you are in Safe Mode already, exit it from its toolbar. The SDK then opens **Almedia → Settings** once, with a **Code Migration** section at the top:

- **Review…** opens the report: every change as a line before and after, and every place that needs you.
- **Migrate** applies the changes, after you confirm.
- **Mark all as done** clears what the migration left on the list, once you have looked at it. A line that needed no change stays listed until then.
- **Not now** hides the section. **Almedia → Code Migration** opens the report at any time.

A project still compiles when its old code sits in an `#if` branch that the editor does not build. So the SDK also reads the code once after each SDK update, and shows the same section when it finds any.

**From the command line.** Close the editor and run:

```
Unity -batchmode -projectPath <project> -ignoreCompilerErrors -executeMethod AlmediaSDK.Editor.AlmediaCodeMigration.Run -quit -logFile -
```

Running it is the confirmation: it migrates what it can and prints the report. A later run reads only the files that still use the removed API. For what the first run left in the other files, it names the report of that run.

It migrates where 2.0 has an exact equivalent, and writes the recommended replacement where 2.0 removed something:

- `using` directives and qualified names of the `AlmediaLink` namespaces. A `using` stays next to the new one where your project declares types in that namespace and the file can reach them.
- The types of the [API mapping](#api-mapping), and assembly definition references to `AlmediaLink` and `AlmediaLink.Editor`, by name or by GUID. `PlacementType` and `InAppScreenResult` only in a file that imports `AlmediaLink.Models`.
- `AlmediaLinkSDK` becomes `AlmediaSDK.Almedia`, with its namespace, in a project that has a namespace, a field, a property or a method named `Almedia`. C# would find that one before the SDK's type.
- `StartLinking` stays `StartLinking`, which starts linking without the popup. `Engage()` becomes the two calls it chose between: `Almedia.StartLinking(AlmediaPlacementType.RewardHub)` while the player can link, `Almedia.ShowRewardHub()` while the reward hub is available. For new code, see [Starting linking](#starting-linking).
- `CurrentStatus` becomes `Status`. `NotAvailableReason` becomes `(Almedia.Status as AlmediaStatus.NotAvailable)?.Reason`, null unless the player is not available, as before. `ScreenAvailability`, `OnScreenAvailabilityChanged` and `AlmediaScreenAvailability` become `Status`, `OnStatusChanged` and `AlmediaStatus`, which carry the same flags.
- Status comparisons, `Equals` calls and `case` labels become type patterns. See [Status](#status).
- A status value, such as `AlmediaStatus.Linked`: in a list, set, array or dictionary the file only searches, the collection holds kinds of status, `typeof(AlmediaStatus.Linked)`, and is searched with `GetType()`, so it matches every linked status as the enum did. In a collection the file only reads by position, and in a variable the file keeps to itself, it becomes a created status, `new AlmediaStatus.Linked(true, true)`. Where that variable is compared with another status, the kinds are compared, `s?.GetType() == Almedia.Status?.GetType()`, as the enum did.
- A status written into text gets `GetType().Name`, and `result.Type` as text too, so each prints the name it printed before. That includes a status your own type declares, such as `sdk.Status`, where the file shows that `sdk` is of that type.
- `(int)` on a status or a value set becomes the number the enum gave, -1 for a value 1.x did not have, and a cast from a number gives the value that had that number. `Enum.GetValues` and `Enum.GetNames` become the values and names 1.x had. `FromString` becomes a switch on the names it took.
- A status or value set with `?`, such as `AlmediaStatus?`, is the class itself, which can be null: `.HasValue` becomes `!= null`, `.Value` goes, and `.GetValueOrDefault()` becomes `?? ` the value the enum started at.
- A field with no value, a value set to `default`, and a default parameter value get the value the enum had: `new AlmediaStatus.NotInitialized()` or the first value, such as `AlmediaErrorCode.Unknown`. A parameter defaults to `null`, and the method gives it the value first.
- A serialized field of a value set type takes the new type and starts at its default value. Unity does not save the new types, so a value set in the Inspector is lost: the report lists each such field for you to check.
- `result.Error` on a screen result the file declares becomes `(result as AlmediaInAppScreenResult.Failed)?.Error`, null unless the screen failed, as before. Screen result checks become type patterns, and an `InAppScreenResultType` variable or parameter holds the result itself, so `result.Type` handed to it becomes `result`. See [Screen results](#screen-results).
- `nameof` of a renamed type becomes the text it gave, such as `"AlmediaLinkSDK"`. `"AlmediaLinkSettings"` in `Resources.Load` becomes `"AlmediaSettings"`, the name the settings asset has after the update.
- `LinkPopupController.Show()` becomes `Almedia.ShowLink()`, which opens the popup assigned in Almedia > Settings, where the popup shown is one the settings can hold: the bundled one, also loaded with `Resources.Load<LinkPopupController>("Prefabs/LinkPopup")` as 1.1 kept it, the one in Link Popup Override, or a copy of a prefab from a serialized field that is a Prefab Variant of the bundled LinkPopup. That prefab becomes the Link Popup in Almedia > Settings, and the settings asset is listed with the code that changes. To find the prefab, the migration reads your scenes and prefabs, which takes a while in a large project: it does so when you press Migrate or run the command, not when the window opens. Until then the window lists that `Show()` as a manual change and says so. A copy made with `Instantiate` only to be shown goes with it, listed as a removed line, and so does the read of the override it was made from.
- A popup in Link Popup Override moves to the Link Popup slot when that slot holds the bundled popup. 2.0 opens the override only while the slot is empty.
- A removed member of the settings, read from `AlmediaLinkSettings.Load()` or a variable that holds the settings, reads as its default where it is only handed to other code, such as `Track("popup_shown", settings.PopupTitle)`: `""` for a text, `default(Color)`, and `null` for a popup or a prefab. A call that hands the settings to code that sets a removed field by name through reflection, such as `Set(settings, "_popupTitle", text)`, goes: the popup's texts go on a Prefab Variant of the LinkPopup now.
- What 2.0 removed goes with the statements that use it, and with the variables those declare: `PopupAnimator`, `ATTPrePromptController`, `NotificationIconMap`, `NativeLogResponse`, `UIGradient.Direction` and `NotificationCardController.ShowNotifications`. The SDK animates its popup, shows notifications and logs on its own. The leftover `Assets/AlmediaLink/Resources/NotificationIconMap.asset` is deleted when the settings asset moves.
- The [editor mock](#editor-mock): `EmitStatus`, `EmitScreenDismissed` and `MockNotification` calls, with the timestamp of a `MockNotification` moved before the presentation hint. `EmitShowATTPrePrompt()` is deleted: the SDK has no ATT prompt.

It reports and leaves to you what has no answer in one file:

- A statement that hands something 2.0 removed to other code or does more with it, such as `Bootstrap(key, log)` or `if (animator != null) animator.Show();`, or stores it in a variable that stays, such as `_timer = animator.Duration;`. Only a statement that starts with it, or declares a variable that holds it, goes. The name of a removed settings field in any other statement, such as `Debug.Log("_popupTitle")`, is listed too.
- `LinkPopupController.Show()` on a popup placed in a scene, found at runtime, handed in, or made from a prefab the settings cannot take over: one that is no Prefab Variant of the LinkPopup, one of two different prefabs, one that a scene or another prefab overrides, or one loaded from a Resources folder of your own. `Resources.Load<LinkPopupController>("Prefabs/LinkPopup")` too: 2.0 keeps no popup in a Resources folder, so it loads null.
- A removed member of the settings that the code stores, tests or uses, such as `title.text = settings.PopupTitle;`: an empty value would change what that code does. `var prefab = settings.LinkPopupOverride;` compiles, holding no popup, and is listed: the code that showed the override is to be replaced by `Almedia.ShowLink()`.
- A status value that the file hands on or compares with `Equals`, such as `Force(status)`, `return status;` or `list.Contains(status)` on a list it also reads by position: the code that receives it may compare it with `==`, which compares the flags too in 2.0.
- Code that uses a name your project declares itself, such as your own `PlacementType` or a class named `Almedia`: it is never renamed. Where the SDK's renamed type would be confused with yours, it is written with its namespace, such as `AlmediaSDK.AlmediaConfig`.
- A call that has a comment or an `#if` inside its arguments, and `new(...)` without a type where it can create a `MockNotification`.
- An alias of a removed namespace, such as `using Models = AlmediaLink.Models;`, strings that name a removed type, and `link.xml`.
- In the [editor mock](#editor-mock): `EmitScreenDismissed` with a result type held in a variable, and a `MockNotification` whose fourth argument is a category.

It does not resolve types. A removed member called on a value whose type the file does not show is not listed: the compiler reports it. A `default` in any other place, such as one that is assigned later or returned, is not listed either, and it compiles.

### By hand

Move one file at a time, and each file in one step:

1. Replace `using AlmediaLink;` and `using AlmediaLink.Models;` with `using AlmediaSDK;`. Replace `using AlmediaLink.UI;` with `using AlmediaSDK.UI;`. In editor tests, replace `using AlmediaLink.Editor.Testing;` with `using AlmediaSDK.Editor.Testing;`.
2. Rename types and members with the [API mapping](#api-mapping).
3. Fix what the compiler reports. The sections below cover each case.

Code in an assembly definition needs a reference to `AlmediaSDK`. `AlmediaEditorMock` lives in the `AlmediaSDK.Editor` assembly, so editor test assemblies reference that too.

---

## API mapping

`AlmediaLinkSDK` becomes `Almedia`, and `AlmediaLinkConfig` becomes `AlmediaConfig`. The config keeps every property. These members keep their names:

- `Version`, `Progress`, `Initialize`, `ShowLink`, `ShowRewardHub`, `ShowOffer`, `FetchNotifications`, `StartNotificationPolling` and `StopNotificationPolling`.
- `OnStatusChanged`, `OnLinkCompleted`, `OnNotificationsReceived`, `OnInGameRewardGrantRequested`, `OnProgressUpdated`, `OnTaskCompleted`, `OnBalanceChanged`, `OnErrorOccurred`, `OnScreenPresented`, `OnScreenDismissed` and `OnLog`.

`OnStatusChanged` fires in more cases. See [Event differences](#event-differences).

These types keep their names, members and constructors: `AlmediaNotification`, `AlmediaInGameRewardGrant`, `AlmediaInGameReward`, `AlmediaProgress`, `AlmediaTask`, `AlmediaTaskKind`, `AlmediaTaskProgress`, `AlmediaCompletedTask`, `AlmediaRewardPoints`, `AlmediaMoney`, `AlmediaTaskCompletion`, `AlmediaBalanceChange`, `AlmediaFeature` and `AlmediaError`.

The rest maps as follows.

| `AlmediaLink` | `AlmediaSDK` |
|---|---|
| `AlmediaLinkSDK.CurrentStatus` | `Almedia.Status`. See [Status](#status). |
| `AlmediaLinkSDK.NotAvailableReason` | `Reason` on `AlmediaStatus.NotAvailable` |
| `AlmediaLinkSDK.ScreenAvailability` | `CanShowRewardHub` and `CanShowOffer` on `Almedia.Status` |
| `AlmediaLinkSDK.OnScreenAvailabilityChanged` | `Almedia.OnStatusChanged` |
| `AlmediaLinkSDK.StartLinking(PlacementType)` | `Almedia.ShowLink()`, with the **Link Popup** slot empty. See [Starting linking](#starting-linking). |
| `AlmediaLinkSDK.Engage()` | `Almedia.ShowLink()` or `Almedia.ShowRewardHub()`. See [Starting linking](#starting-linking). |
| `LinkPopupController.Show()` | `Almedia.ShowLink()`. See [Opening the link popup](#opening-the-link-popup). |
| `LinkPopupController.Show(AlmediaLinkSource)` | `Almedia.ShowLink(AlmediaLinkSource)` |
| `AlmediaStatus` enum | `AlmediaStatus` class, with one nested class per status |
| `AlmediaNotAvailableReason` enum | `AlmediaNotAvailableReason` class |
| `AlmediaScreenAvailability` | None. Its flags are on every `AlmediaStatus`. |
| `AlmediaErrorCode`, `AlmediaScreen` and `AlmediaLogLevel` enums | Classes with the same member names. `AlmediaScreen` also has `Notification`. See [Value sets](#value-sets). |
| `PlacementType` enum | `AlmediaPlacementType` class |
| `InAppScreenResult` and `InAppScreenResultType` | `AlmediaInAppScreenResult`. See [Screen results](#screen-results). |
| `AlmediaLinkEditorMock` | `AlmediaEditorMock`. See [Editor mock](#editor-mock). |
| `MockNotification` | `AlmediaNotification` |
| `MockInGameReward` | `AlmediaInGameReward` |
| `AlmediaLinkSettings` | `AlmediaSettings` |
| `AlmediaLink.UI.LinkButtonController` and the other UI components | The same names in `AlmediaSDK.UI` |

---

## Status

`Almedia.Status` holds the status as an object. It is never `null`. Each status is a nested class of `AlmediaStatus`: `NotInitialized`, `Eligible`, `Linked`, `NotAvailable`, `Blocked` and `Disabled`. Every status carries `CanShowLink`, `CanShowRewardHub` and `CanShowOffer`. `NotAvailable` also carries `Reason` and `RawReason`.

Read the screen flags directly and test the type with a type pattern. One event replaces the two `AlmediaLink` events.

Before:

```csharp
using AlmediaLink;
using AlmediaLink.Models;

void OnEnable()
{
    AlmediaLinkSDK.OnStatusChanged += OnStatus;
    AlmediaLinkSDK.OnScreenAvailabilityChanged += OnAvailability;
    Refresh();
}

void OnDisable()
{
    AlmediaLinkSDK.OnStatusChanged -= OnStatus;
    AlmediaLinkSDK.OnScreenAvailabilityChanged -= OnAvailability;
}

void OnStatus(AlmediaStatus status) => Refresh();
void OnAvailability(AlmediaScreenAvailability availability) => Refresh();

void Refresh()
{
    var status = AlmediaLinkSDK.CurrentStatus;
    var availability = AlmediaLinkSDK.ScreenAvailability;
    linkButton.SetActive(status == AlmediaStatus.Eligible);
    rewardsButton.SetActive(status == AlmediaStatus.Linked && availability.CanShowRewardHub);
    offerButton.SetActive(availability.CanShowOffer);

    if (status == AlmediaStatus.NotAvailable)
        Analytics.Track("link_unavailable", AlmediaLinkSDK.NotAvailableReason.ToString());
}
```

After:

```csharp
using AlmediaSDK;

void OnEnable()
{
    Almedia.OnStatusChanged += Refresh;
    Refresh(Almedia.Status);
}

void OnDisable() => Almedia.OnStatusChanged -= Refresh;

void Refresh(AlmediaStatus status)
{
    linkButton.SetActive(status.CanShowLink);
    rewardsButton.SetActive(status.CanShowRewardHub);
    offerButton.SetActive(status.CanShowOffer);

    if (status is AlmediaStatus.NotAvailable notAvailable)
        Analytics.Track("link_unavailable", notAvailable.Reason.ToString());
}
```

A `switch` on the status keeps a `default` branch. A later version can add statuses.

`Reason` is never `null` on `NotAvailable`. `RawReason` holds the reason exactly as the server sent it. It is empty when the server sent none.

Two statuses are equal when their class, their flags and their reason are the same. `Assert.AreEqual(AlmediaStatus.Linked, status)` held for every linked status. With `new AlmediaStatus.Linked(true, true)` in its place it holds only while both flags are set. Test the type: `status is AlmediaStatus.Linked`, or `Assert.IsInstanceOf<AlmediaStatus.Linked>(status)` in an NUnit test.

`ToString()` on `Linked` and `NotAvailable` includes their data, for example `Linked(canShowRewardHub: True, canShowOffer: False)`. `status.GetType().Name` returns the bare name, as the enum printed it.

---

## Value sets

`AlmediaNotAvailableReason`, `AlmediaErrorCode`, `AlmediaScreen`, `AlmediaLogLevel` and `AlmediaPlacementType` are classes, not enums. Each has a fixed set of static members, named as in the `AlmediaLink` enums. `AlmediaScreen` also has `Notification`, the page of a notification action, which the `AlmediaLink` enum does not have. Compare them with `==`. `ToString()` returns the member name.

Four enum habits do not carry over:

- A member is not a constant, so it cannot be a `case` label, a `const`, a default parameter value or an attribute argument.
- A member has no numeric value, so casts to `int` and the `Enum` methods do not apply.
- Unity does not serialize these classes. A serialized field of an `AlmediaLink` enum, such as a `PlacementType` chosen in the Inspector, cannot keep its type. Store a game-side enum or string instead, and map it to the SDK value in code.
- `default` is `null`. For an enum it was the first member, such as `AlmediaErrorCode.Unknown`. The same holds for `AlmediaStatus`, which started at `NotInitialized`.

`AlmediaLogLevel` also supports `<`, `<=`, `>` and `>=`, from `Verbose` up to `Error`.

Before:

```csharp
AlmediaLinkSDK.OnLog += (level, message) =>
{
    switch (level)
    {
        case AlmediaLogLevel.Error:   Debug.LogError(message); break;
        case AlmediaLogLevel.Warning: Debug.LogWarning(message); break;
        default:                      Debug.Log(message); break;
    }
};
```

After:

```csharp
Almedia.OnLog += (level, message) =>
{
    if (level == AlmediaLogLevel.Error) Debug.LogError(message);
    else if (level == AlmediaLogLevel.Warning) Debug.LogWarning(message);
    else Debug.Log(message);
};
```

Statuses, screen results and `AlmediaError` compare by value too.

---

## Screen results

`OnScreenDismissed` delivers an `AlmediaInAppScreenResult`. It is one of three nested classes: `Completed`, `Cancelled` or `Failed`. Only `Failed` carries an `Error`. Test the result with a type pattern.

Before:

```csharp
AlmediaLinkSDK.OnScreenDismissed += (screen, result) =>
{
    switch (result.Type)
    {
        case InAppScreenResultType.Completed: break;
        case InAppScreenResultType.Cancelled: break;
        case InAppScreenResultType.Failed: Debug.LogWarning(result.Error.Message); break;
    }
};
```

After:

```csharp
Almedia.OnScreenDismissed += (screen, result) =>
{
    switch (result)
    {
        case AlmediaInAppScreenResult.Completed _: break;
        case AlmediaInAppScreenResult.Cancelled _: break;
        case AlmediaInAppScreenResult.Failed failed: Debug.LogWarning(failed.Error.Message); break;
        default: break;
    }
};
```

A `switch` on the result keeps a `default` branch. A later version can add results.

---

## Starting linking

`Almedia.Engage()` is a compile error, and the error message names the replacements. Call `ShowLink()` while linking is available and `ShowRewardHub()` while the reward hub is available.

`ShowLink()` shows the link popup, and the popup's button starts linking. `Engage()` started linking without the popup. To keep that, the code migration writes `Almedia.StartLinking()` in place of `ShowLink()`.

Before:

```csharp
myButton.onClick.AddListener(() => AlmediaLinkSDK.Engage());
```

After:

```csharp
myButton.onClick.AddListener(() =>
{
    var status = Almedia.Status;
    if (status.CanShowLink)
        Almedia.ShowLink();
    else if (status.CanShowRewardHub)
        Almedia.ShowRewardHub();
});
```

`AlmediaLinkSDK.StartLinking` started linking without the popup. To keep that, clear the **Link Popup** slot and call `ShowLink()`. See [Opening the link popup](#opening-the-link-popup).

---

## Opening the link popup

`LinkPopupController.Show()` and `Show(AlmediaLinkSource)` are compile errors. `Almedia.ShowLink()` and `Almedia.ShowLink(source)` open the popup. The SDK creates the popup from the prefab in **Almedia → Settings → Default UI Prefabs → Link Popup**. It does not open an instance you placed in a scene.

Before:

```csharp
[SerializeField] private LinkPopupController _popup;

void OnShopOpened() => _popup.Show(new AlmediaLinkSource("shop"));
```

After:

```csharp
void OnShopOpened() => Almedia.ShowLink(new AlmediaLinkSource("shop"));
```

1. Assign the popup prefab to the **Link Popup** slot. It can be the bundled `LinkPopup`, your Prefab Variant of it, or your own popup built on `AlmediaLinkPopupController`. A settings asset created before 1.3.0 has this slot empty.
2. Remove the popup instance from your scene, and the field that held it.
3. Replace the call.

While the **Link Popup** slot is empty, `ShowLink` shows no popup. `OnShown`, `OnCtaClicked` and `OnDismissed` do not fire. Linking starts directly, and the SDK logs a warning through `OnLog` once. A settings asset from before 1.2.0 that has a popup in its Link Popup Override slot is the exception: `ShowLink` shows that popup.

`ShowLink` does nothing unless `Almedia.Status.CanShowLink` is true. `Show()` had no such check.

The `AlmediaLinkPopupController` events, `AlmediaLinkSource` and the Link button's **Source Name** keep their names and values. `AlmediaLinkSource.Kind` has a third value, `AlmediaLinkSourceKind.Notification`. A popup opened from a notification or from a Link button message reports it. Code that reads every kind other than `ShowLink` as a button tap now tests for `LinkButton`.

---

## Editor mock

`AlmediaEditorMock`, in `AlmediaSDK.Editor.Testing`, takes the `AlmediaSDK` types. Manual mode works as in `AlmediaLinkEditorMock`, and an `Emit*` call before `Initialize` throws as before.

| `AlmediaLinkEditorMock` | `AlmediaEditorMock` |
|---|---|
| `EmitStatus(AlmediaStatus.Eligible)` | `EmitStatus(new AlmediaStatus.Eligible())` |
| `EmitStatus(AlmediaStatus.Linked)` | `EmitStatus(new AlmediaStatus.Linked(true, true))` |
| `EmitStatus(AlmediaStatus.Linked, canShowRewardHub: false, canShowOffer: false)` | `EmitStatus(new AlmediaStatus.Linked(false, false))` |
| `EmitStatus(AlmediaStatus.NotAvailable)` | `EmitStatus(new AlmediaStatus.NotAvailable(""))` |
| `EmitStatus(AlmediaStatus.NotAvailable, "holdout")` | `EmitStatus(new AlmediaStatus.NotAvailable("holdout"))` |
| `EmitInGameRewardGrant("grant-1", new MockInGameReward(250, "gems"))` | `EmitInGameRewardGrant("grant-1", new AlmediaInGameReward(250, "gems"))` |
| `EmitScreenDismissed(AlmediaScreen.Offer, InAppScreenResultType.Cancelled)` | `EmitScreenDismissed(AlmediaScreen.Offer, new AlmediaInAppScreenResult.Cancelled())` |
| `EmitScreenDismissed(AlmediaScreen.Offer, InAppScreenResultType.Failed, AlmediaErrorCode.NetworkFailure, "offline")` | `EmitScreenDismissed(AlmediaScreen.Offer, new AlmediaInAppScreenResult.Failed(new AlmediaError(AlmediaErrorCode.NetworkFailure, "offline")))` |

The other methods keep their names and parameters. `EmitError`, `EmitNativeLog`, `EmitScreenPresented` and `EmitScreenDismissed` throw when their first argument is `null`, and `default` is `null` there now.

`EmitNotifications` takes `AlmediaNotification` instead of `MockNotification`. Its constructor takes six arguments, with the timestamp before the presentation hint:

```csharp
// AlmediaLinkEditorMock
new MockNotification("n-1", "Reward", "You earned 100 coins", "popup");

// AlmediaEditorMock
new AlmediaNotification("n-1", "Reward", "You earned 100 coins",
    DateTime.UtcNow.ToString("o"), "popup", null);
```

A `MockNotification` call with five or six arguments, copied argument for argument, still compiles. The timestamp and the presentation hint then trade places. Check each call.

Until 1.2.0 the fourth argument of `MockNotification` was a category, such as `"reward"`. It is the presentation hint now, `"popup"` or `"tray"`, and notifications carry no category. A category left there compiles.

`MockNotification` sets a missing timestamp to the current time. `AlmediaNotification` leaves it empty, and its `ReceivedAt` is then `null`.

---

## Event differences

`Almedia.OnStatusChanged` replaces both `AlmediaLink` status events. It also reports the reset when `Initialize` runs with a different configuration.

| Change | `AlmediaLinkSDK` | `Almedia` |
|---|---|---|
| The status changes | `OnStatusChanged` | `OnStatusChanged` |
| The reason of `NotAvailable` changes | `OnStatusChanged` | `OnStatusChanged` |
| A flag changes while the player stays linked | `OnScreenAvailabilityChanged` | `OnStatusChanged` |
| `Initialize` with a different configuration resets the status | No event | `OnStatusChanged` with `NotInitialized` |

As before, no event fires when the reason changes from one unrecognized value to another.

`AlmediaLinkSDK.OnScreenPresented` and `OnScreenDismissed` reported the linking webview, the reward hub and offers. `Almedia.OnScreenPresented` and `Almedia.OnScreenDismissed` also report the page a notification opens, as `AlmediaScreen.Notification`. A game that paused on the `AlmediaLink` events moves its pause and resume to `Almedia`:

```csharp
// AlmediaLink
AlmediaLinkSDK.OnScreenPresented += _ => PauseGame();
AlmediaLinkSDK.OnScreenDismissed += (_, _) => ResumeGame();

// Almedia
Almedia.OnScreenPresented += _ => PauseGame();
Almedia.OnScreenDismissed += (_, _) => ResumeGame();
```
