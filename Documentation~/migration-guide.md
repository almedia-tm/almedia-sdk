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

The settings asset, the prefabs and your Prefab Variants keep working without changes. The link popup is the exception:

- A Prefab Variant of the previous `LinkPopup` shows the new design and loses its changes to the old objects. Redo the variant on the new prefab, in both its `Portrait` and `Landscape` layouts.
- A copy of the previous `LinkPopup` cannot open, and linking starts directly. Replace it with the new prefab or a variant.

---

## Migrate the code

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
| `AlmediaLinkSDK.StartLinking(PlacementType)` | `Almedia.StartLinking(AlmediaPlacementType)` |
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

`ToString()` on `Linked` and `NotAvailable` includes their data, for example `Linked(canShowRewardHub: True, canShowOffer: False)`. `status.GetType().Name` returns the bare name, as the enum printed it.

---

## Value sets

`AlmediaNotAvailableReason`, `AlmediaErrorCode`, `AlmediaScreen`, `AlmediaLogLevel` and `AlmediaPlacementType` are classes, not enums. Each has a fixed set of static members, named as in the `AlmediaLink` enums. `AlmediaScreen` also has `Notification`, the page of a notification action, which the `AlmediaLink` enum does not have. Compare them with `==`. `ToString()` returns the member name.

Three enum habits do not carry over:

- A member is not a constant, so it cannot be a `case` label.
- A member has no numeric value, so casts to `int` and the `Enum` methods do not apply.
- Unity does not serialize these classes. A serialized field of an `AlmediaLink` enum, such as a `PlacementType` chosen in the Inspector, cannot keep its type. Store a game-side enum or string instead, and map it to the SDK value in code.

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

`ShowLink()` shows the link popup, and the popup's button starts linking. `Engage()` started linking without the popup.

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

`StartLinking` still starts linking without the popup. Its placement is an `AlmediaPlacementType`, so `StartLinking(PlacementType.Banner)` becomes `StartLinking(AlmediaPlacementType.Banner)`. `StartLinking()` without an argument reports `Popup`, as before.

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

The other methods keep their names and parameters.

`EmitNotifications` takes `AlmediaNotification` instead of `MockNotification`. Its constructor takes six arguments, with the timestamp before the presentation hint:

```csharp
// AlmediaLinkEditorMock
new MockNotification("n-1", "Reward", "You earned 100 coins", "popup");

// AlmediaEditorMock
new AlmediaNotification("n-1", "Reward", "You earned 100 coins",
    DateTime.UtcNow.ToString("o"), "popup", null);
```

A `MockNotification` call with five or six arguments, copied argument for argument, still compiles. The timestamp and the presentation hint then trade places. Check each call.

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
