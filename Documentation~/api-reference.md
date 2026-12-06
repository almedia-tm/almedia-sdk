# Almedia SDK - API Reference

Complete reference for the Almedia SDK for Unity. For task-driven guidance (install, configure, customize), see the [integration guide](./integration-guide.md).

The SDK's entry point is `Almedia`, in the `AlmediaSDK` namespace. The [migration guide](./migration-guide.md) moves code written against the `AlmediaLink` API of earlier releases to `Almedia`.

The SDK is versioned. The current release is reflected in `Almedia.Version` and in `Packages/com.almedia.sdk/package.json`.

---

## Contents

- [Namespaces](#namespaces)
- [`Almedia`](#almedia) - public static entry point
- [`AlmediaConfig`](#almediaconfig) - runtime configuration
- [`AlmediaSettings`](#almediasettings) - ScriptableObject configuration
- Models
  - [`AlmediaStatus`](#almediastatus)
  - [`AlmediaNotAvailableReason`](#almedianotavailablereason)
  - [`AlmediaError`](#almediaerror)
  - [`AlmediaErrorCode`](#almediaerrorcode)
  - [`AlmediaNotification`](#almedianotification)
  - [`AlmediaNotificationAction`](#almedianotificationaction)
  - [`AlmediaButtonState`](#almediabuttonstate)
  - [`AlmediaButtonStateSource`](#almediabuttonstatesource)
  - [`AlmediaButtonCountdown`](#almediabuttoncountdown)
  - [`AlmediaButtonIndicator`](#almediabuttonindicator)
  - [`AlmediaButtonNotification`](#almediabuttonnotification)
  - [`AlmediaButtonDisplay`, `AlmediaButtonIcon`, `AlmediaButtonEffect`](#almediabuttondisplay-almediabuttonicon-almediabuttoneffect)
  - [`AlmediaInGameRewardGrant`](#almediaingamerewardgrant)
  - [`AlmediaInGameReward`](#almediaingamereward)
  - [`AlmediaProgress`](#almediaprogress)
  - [`AlmediaTask`](#almediatask)
  - [`AlmediaTaskKind`](#almediataskkind)
  - [`AlmediaTaskProgress`](#almediataskprogress)
  - [`AlmediaCompletedTask`](#almediacompletedtask)
  - [`AlmediaRewardPoints`](#almediarewardpoints)
  - [`AlmediaMoney`](#almediamoney)
  - [`AlmediaTaskCompletion`](#almediataskcompletion)
  - [`AlmediaBalanceChange`](#almediabalancechange)
  - [`AlmediaPlacementType`](#almediaplacementtype)
  - [`AlmediaLinkSource`](#almedialinksource)
  - [`AlmediaLinkSourceKind`](#almedialinksourcekind)
  - [`AlmediaScreen`](#almediascreen)
  - [`AlmediaFeature`](#almediafeature)
  - [`AlmediaEvent`](#almediaevent)
  - [`AlmediaStoreReceipt`](#almediastorereceipt)
  - [`AlmediaBoostRequest`](#almediaboostrequest)
  - [`AlmediaInAppScreenResult`](#almediainappscreenresult)
  - [`AlmediaLogLevel`](#almedialoglevel)
- [Editor testing](#editor-testing)
  - [`AlmediaEditorMock`](#almediaeditormock)
- UI components
  - [`AlmediaNotificationsController`](#almedianotificationscontroller)
  - [`AlmediaLinkPopupController`](#almedialinkpopupcontroller)
  - [`AlmediaOfferPopupController`](#almediaofferpopupcontroller)
  - [`AlmediaLinkButtonController`](#almedialinkbuttoncontroller)
  - [`AlmediaLinkBannerController`](#almedialinkbannercontroller)
  - [`LinkButtonController`](#linkbuttoncontroller)
  - [`LinkBannerController`](#linkbannercontroller)
  - [`LinkPopupController`](#linkpopupcontroller)
  - [`OfferPopupController`](#offerpopupcontroller)
  - [`NotificationCardController`](#notificationcardcontroller)
  - [`ActivityOverlayController`](#activityoverlaycontroller)
- [Prefabs](#prefabs)
- [Editor menu items](#editor-menu-items)
- [Assembly definitions](#assembly-definitions)

---

## Namespaces

| Namespace            | Contents |
|----------------------|----------|
| `AlmediaSDK`         | The static `Almedia` entry point, `AlmediaConfig`, `AlmediaSettings`, the status, error, notification, button state, progress, placement, link popup source, feature, boost request, in-app screen result and log level types, and the `AlmediaNotificationsController`, `AlmediaLinkPopupController`, `AlmediaOfferPopupController`, `AlmediaLinkButtonController` and `AlmediaLinkBannerController` base classes for your own UI. |
| `AlmediaSDK.UI`      | UI controllers. |
| `AlmediaSDK.Editor`  | Editor-only tooling (Settings window, iOS post-build hook). Excluded from player builds. |
| `AlmediaSDK.Editor.Testing` | `AlmediaEditorMock` - editor-only test hook for driving non-happy paths. Excluded from player builds. |

Most host code only needs `using AlmediaSDK;`.

---

## `Almedia`

Namespace: `AlmediaSDK` · static class

The single entry point for host code. All methods and events are static; the SDK is a process-wide singleton in practice.

### Properties

#### `static string Version { get; }`

The current SDK semantic version, e.g. `"1.3.0"`.

#### `static AlmediaStatus Status { get; }`

The player's current status. See [`AlmediaStatus`](#almediastatus). Never `null`. Reads `AlmediaStatus.NotInitialized` until the native bridge reports the first status, and again while `Initialize` applies a different configuration.

Read this from components that mount after `Initialize` has already completed - by then the first `OnStatusChanged` may have already fired, and `Status` is the way to recover the latest value before subscribing for further changes.

```csharp
Refresh(Almedia.Status);
Almedia.OnStatusChanged += Refresh;
```

Updated **before** `OnStatusChanged` fires, so a handler can read it directly. The flags of a `Linked` status can change at any time. Do **not** cache them in your own field - see [Availability comes and goes](./integration-guide.md#availability-comes-and-goes).

#### `static AlmediaProgress Progress { get; }`

The latest progress snapshot, or `null` when the SDK has none. See [`AlmediaProgress`](#almediaprogress). It is `null` before the first snapshot arrives, after the native SDK clears the snapshot with its message stream token (an account change, or a token the server refused), and after `Initialize` with a different configuration. The SDK keeps it in memory only.

The SDK updates it before [`OnProgressUpdated`](#static-event-actionalmediaprogress-onprogressupdated) fires. A scene that loads after the event can read the accessor, then subscribe for updates:

```csharp
void OnEnable()
{
    Render(Almedia.Progress);                 // null until the first snapshot
    Almedia.OnProgressUpdated += Render;
}
```

A snapshot is complete. Render the snapshot you get. Do not keep state from a previous snapshot.

#### `static AlmediaButtonState ButtonState { get; }`

What the Link button shows, or `null` when there is nothing to show. See [`AlmediaButtonState`](#almediabuttonstate). The backend sets a default for each link status and can send a newer state at any time. The native SDK saves the last defaults, so the button works offline.

It is `null` before the first status, while the SDK is disabled, when the player's status has no default, and after `Initialize` with a different configuration. It changes before [`OnButtonStateChanged`](#static-event-actionalmediabuttonstate-onbuttonstatechanged) fires.

The bundled Link button renders it. For a button of your own, render it on [`OnButtonStateChanged`](#static-event-actionalmediabuttonstate-onbuttonstatechanged) and call [`PerformButtonAction()`](#static-void-performbuttonaction) on tap, or derive from [`AlmediaLinkButtonController`](#almedialinkbuttoncontroller), which also applies the status guards and records the impressions.

---

### Methods

Call every method on the **Unity main thread**. A call from another thread can fail. See [Threading](./integration-guide.md#threading) in the integration guide.

#### `static void Initialize(AlmediaConfig config)`

Boots the SDK. Merges `config` with `AlmediaSettings`, instantiates the native bridge for the current platform, sends an `init` request to the backend, and starts the status lifecycle that resolves into the first status (delivered via `OnStatusChanged` and reflected in `Status`). A `null` config reads as an empty `AlmediaConfig`.

With **Auto-Initialize From Prefabs** enabled in [`AlmediaSettings`](#almediasettings), a `LinkButton` prefab calls this by itself with the settings values when nothing has called it by the end of the button's first frame. A call of your own always takes precedence.

**Validation.** If the resolved integration key for the current platform is missing or empty (no value supplied by `config` and no value in the settings asset), the method synchronously raises `OnErrorOccurred` with `AlmediaErrorCode.InvalidConfiguration` and returns without initializing the bridge.

**Failure modes.** `Initialize` never throws. All initialization failures are surfaced through `OnErrorOccurred`:

| Cause                                                          | `AlmediaError.Code`    | Notes                                                                                  |
|----------------------------------------------------------------|------------------------|----------------------------------------------------------------------------------------|
| Missing / empty integration key for the current platform       | `InvalidConfiguration` | Fired synchronously from `Initialize`.                                                 |
| Running on a platform other than iOS or Android (player build) | `InvalidConfiguration` | Fired synchronously from `Initialize`. The SDK stays inactive for the app lifetime.    |
| Native bridge construction fails for any other reason          | `Unexpected`           | Fired synchronously from `Initialize`. `AlmediaError.Message` includes the root cause. |
| Backend / network errors raised after the bridge is up         | See `AlmediaErrorCode` | Fired asynchronously from the native layer.                                            |

Subscribe to `OnErrorOccurred` **before** calling `Initialize` to receive synchronous errors.

**Retry from the error handler.** A call to `Initialize` from an `OnErrorOccurred` handler that `Initialize` raised is ignored and logged at `Warning` via `OnLog`. Retry from a later frame instead.

**Idempotency.** Calling `Initialize` again with the **same effective configuration** is a no-op: `Status` is preserved and the native layer is not contacted again (the call is logged at `Info` level). This holds whether the first call is still in flight or has already resolved. Calling `Initialize` with a **different** configuration tears down the current session and re-initializes. `Status` returns to `NotInitialized`, `OnStatusChanged` reports that when the status had already resolved, and the status then resolves again, driven by the native layer. The native bridge instance is reused across calls; it is never recreated.

**OS support floor.** On devices below **iOS 16** or **Android API 25**, initialization completes normally but resolves to `AlmediaStatus.NotAvailable`, and every further SDK call is inert - nothing crosses into native code. A single warning stating the device OS version and the required one is reported through [`OnLog`](#static-event-actionalmedialoglevel-string-onlog); it is the only diagnostic emitted below the floor, so wire `OnLog` into your logging pipeline if you need to distinguish this case from the other `NotAvailable` causes in the field. On devices at or above the floor, behavior is unchanged. Editor play mode is unaffected.

#### `static void ShowLink()`

Shows the link popup to a player who can link, with [`AlmediaLinkSource.ShowLink`](#almedialinksource) as the source. The same as `ShowLink(AlmediaLinkSource.ShowLink)`.

#### `static void ShowLink(AlmediaLinkSource source)`

Shows the link popup to a player who can link. The popup's CTA button starts linking. The popup reports the same analytics as when the `LinkButton` prefab opens it. This is the recommended way to start linking from your own button.

`source` says where the popup opens from. The popup reads it as `Source`, and the [`AlmediaLinkPopupController`](#almedialinkpopupcontroller) events carry it. A `null` source reads as `AlmediaLinkSource.ShowLink`. See [`AlmediaLinkSource`](#almedialinksource).

The popup comes from **Almedia → Settings → Default UI Prefabs → Link Popup** (see [`AlmediaSettings`](#default-ui-prefabs)). With that slot empty, it shows the popup assigned in the Link Popup Override slot of a settings asset from before 1.2.0. With neither assigned, it shows no popup: linking starts directly, and the SDK logs a warning through `OnLog` once. No popup event fires in that case.

A no-op (with a warning) until the SDK is ready. After that, it does nothing, with a log, unless `Status.CanShowLink` is true, whatever the status. It also does nothing while a link popup is already open. A popup that fails to open, for example a Prefab Variant with a missing reference, is removed and reported through `OnLog` at `Error`. It counts no show and fires no event. Linking then starts directly.

#### `static void StartLinking()`

Opens the native account-linking flow directly, without the popup, and reports the `Popup` placement. The same as `StartLinking(AlmediaPlacementType.Popup)`.

#### `static void StartLinking(AlmediaPlacementType placement)`

Opens the native account-linking flow directly, without the popup. The `placement` value is analytics metadata - it tells the backend which UI surface drove the call. See [`AlmediaPlacementType`](#almediaplacementtype). A `null` placement reads as `Popup`.

**In the bundled integration, host code does not call this directly.** The `LinkPopup`'s CTA button starts linking for you, whether the popup came from the `LinkButton` prefab or from [`ShowLink()`](#static-void-showlink). A popup built on [`AlmediaLinkPopupController`](#almedialinkpopupcontroller), including a Prefab Variant of `LinkPopup`, starts linking from its own `StartLinking` and reports the tap. Call `Almedia.StartLinking` yourself only from a popup built without it. Such a popup reports no show, tap or dismiss.

A no-op (with a warning logged via `OnLog`) if `Initialize` has not been called, or if the SDK has not yet resolved its first status (the first `OnStatusChanged` has not fired).

#### `static void ShowRewardHub()`

Opens the reward progression screen in a webview. When the screen appears, [`OnScreenPresented`](#static-event-actionalmediascreen-onscreenpresented) fires with `AlmediaScreen.RewardHub`, and its dismissal is reported through [`OnScreenDismissed`](#static-event-actionalmediascreen-almediainappscreenresult-onscreendismissed).

A no-op (with a warning) until the SDK is ready. Safe to call in any state: native opens the screen only while the reward hub is available, whatever the status, and otherwise does nothing with the reason logged through `OnLog` - a no-op call fires neither lifecycle event. Reward hub availability can change mid-session, so a call that worked earlier may later be a no-op.

Check [`CanShowRewardHub`](#almediastatus) before calling, and gate your entry point on it rather than on a flag you cache yourself. Availability can still change between rendering a button and the tap.

#### `static void ShowOffer()`

Shows the offer popup, whose button opens the offer screen. The popup comes from **Almedia → Settings → Default UI Prefabs → Offer Popup** (see [`AlmediaSettings`](#default-ui-prefabs)). With that slot empty, `ShowOffer()` opens the offer screen directly, as [`StartOffer()`](#static-void-startoffer) does. Clear the slot when the game shows its own popup before calling `ShowOffer()`.

A no-op (with a warning) until the SDK is ready. The popup shows only while `Status.CanShowOffer` is true; otherwise the call goes on to the offer screen, which then does nothing and logs. No popup shows while another SDK screen is open. The call then goes on to the offer screen and is ignored with a log. It also does nothing while the offer popup is already open. A popup that fails to open, for example a Prefab Variant with a missing reference, is removed and reported through `OnLog` at `Error`. The offer screen then opens directly.

Check [`CanShowOffer`](#almediastatus) before calling, and gate your entry point on it rather than on a flag you cache yourself. Availability can still change between rendering a button and the tap; such a call does nothing and logs.

#### `static void StartOffer()`

Opens the offer screen in a webview directly, without the offer popup, whatever the Offer Popup slot holds. Call it from the button of a popup built without `AlmediaOfferPopupController`, or where the game opens the offer screen without a popup. When the screen appears, [`OnScreenPresented`](#static-event-actionalmediascreen-onscreenpresented) fires with `AlmediaScreen.Offer`, and its dismissal is reported through [`OnScreenDismissed`](#static-event-actionalmediascreen-almediainappscreenresult-onscreendismissed).

A no-op (with a warning) until the SDK is ready. Safe to call in any state: native opens the screen only while an offer is available, whatever the status, and otherwise does nothing with the reason logged through `OnLog` - a no-op call fires neither lifecycle event. Offer availability can change mid-session, so a call that worked earlier may later be a no-op.

#### `static void ShowBoost(AlmediaBoostRequest request)`

Opens the boost screen, where the player receives a boost for what they completed in your game, such as a rewarded ad. Call it after the ad has closed, not from the ad's reward callback, or the screen opens behind the ad. See [`AlmediaBoostRequest`](#almediaboostrequest) for what to send. When the screen appears, [`OnScreenPresented`](#static-event-actionalmediascreen-onscreenpresented) fires with `AlmediaScreen.Boost`, and its dismissal is reported through [`OnScreenDismissed`](#static-event-actionalmediascreen-almediainappscreenresult-onscreendismissed).

A no-op (with a warning) until the SDK is ready. Safe to call in any state: native opens the screen only while a boost is available, whatever the status, and otherwise does nothing with the reason logged through `OnLog` - a no-op call fires neither lifecycle event. When a boost could open, a blank `Network` or `Currency`, or a `null` request, fires [`OnErrorOccurred`](#static-event-actionalmediaerror-onerroroccurred) with `AlmediaErrorCode.InvalidState` and opens nothing.

Check [`CanShowBoost`](#almediastatus) before calling, and gate your entry point on it rather than on a flag you cache yourself.

#### `static void PerformAction(AlmediaNotification notification)`

Performs the action of `notification`. Call it when the player taps a notification whose [`Action`](#almedianotification) is set. The bundled notification UI calls it for you.

| `Action` | Opens | Lifecycle events |
|---|---|---|
| `OpenWebview` | The page, in the SDK's in-app screen | [`OnScreenPresented`](#static-event-actionalmediascreen-onscreenpresented) with `AlmediaScreen.Notification`, then exactly one [`OnScreenDismissed`](#static-event-actionalmediascreen-almediainappscreenresult-onscreendismissed) |
| `OpenBrowser` | The URL, in the system browser or in the app that handles it. `mailto:` and `sms:` open a composer | None. The game goes to the background. |
| `ShowRewardHub` | The reward hub, as [`ShowRewardHub`](#static-void-showrewardhub) does, when `CanShowRewardHub` is set | The pair, with `AlmediaScreen.RewardHub` |
| `ShowOffer` | The offer screen, as [`StartOffer`](#static-void-startoffer) does, when `CanShowOffer` is set. The offer popup does not show | The pair, with `AlmediaScreen.Offer` |
| `ShowLink` | The link popup assigned in Almedia > Settings, or linking when none is assigned, as [`ShowLink`](#static-void-showlink) does. Native runs the guards (`Eligible` with a linking URL, no other screen, one tap per second) and counts the tap, then the SDK presents the popup. The link reports the `Notification` placement | Those of the linking the popup starts |

A no-op (with a log through `OnLog`) for a `null` notification, for a notification without an action, and until the SDK is ready. Native also does nothing, with the reason logged through `OnLog`, when the player's status does not allow the action, notifications are disabled or another SDK screen is open. A no-op call fires neither lifecycle event. Only notifications that the SDK delivered through `OnNotificationsReceived` have an action. What opens is always what the backend sent. The SDK records the tap once something opens.

```csharp
Almedia.OnNotificationsReceived += notifications =>
{
    foreach (var n in notifications)
    {
        var toast = MyToastSystem.Show(n.Title, n.Message);
        if (n.Action != null)
            toast.OnTap = () => Almedia.PerformAction(n);
    }
};
```

#### `static void PerformButtonAction()`

Performs the action of [`ButtonState`](#static-almediabuttonstate-buttonstate--get-). Call it when the player taps a Link button of your own. The bundled button and [`AlmediaLinkButtonController`](#almedialinkbuttoncontroller) call it for you.

| `ButtonState.Action` | Opens |
|---|---|
| `null`, `CanShowLink` | The link popup, as `ShowLink` does |
| `null`, otherwise `CanShowRewardHub` | The reward hub |
| Any case | As for [`PerformAction`](#static-void-performactionalmedianotification-notification), with the same guards |

The native SDK checks the guard and records the tap. A link popup opened this way is the one assigned on the bundled button, else the one in **Almedia → Settings**. A no-op (with a log) while `ButtonState` is `null` and until the SDK is ready. Native also does nothing, with the reason logged through `OnLog`, when the player's status does not allow the action or another SDK screen is open.

#### `static void PerformAction(AlmediaButtonNotification notification)`

Performs the action of `notification`, a temporary message for the Link button. Call it when the player taps the message in a UI of your own. The bundled bubble and banner call it for you. Routes as [`PerformButtonAction()`](#static-void-performbuttonaction) does, and a message without an action opens what a state without one opens. A link started from a message reports the `Notification` placement. A no-op (with a log) for a `null` message and until the SDK is ready.

#### `static void FetchNotifications()`

Issues a one-shot request for the latest reward notifications. Result arrives via `OnNotificationsReceived` if there are any. It works whenever the backend has messages on for the player, whatever the Link status, and reports `OnErrorOccurred` otherwise. A stop through `StopNotificationPolling()` does not block it. A no-op (with a warning) until the SDK is ready - i.e. before the first `OnStatusChanged` has fired. Offline, the request fails quietly: a `Warning` log, no `OnErrorOccurred`, and nothing delivered until the next poll or call finds the network again. The backend can hold the request for up to a minute until a message arrives.

**Resets the polling clock when polling is active.** Calling `FetchNotifications` while the polling loop is running fires the immediate request and reschedules the next polling tick to `now + interval` instead of letting it fire at the originally planned time. This dedups the immediate request against a near-due scheduled tick - hosts that call `FetchNotifications` on user action (e.g. opening a notifications drawer) won't see a near-duplicate poll arrive moments later.

#### `static void StartNotificationPolling()`

Resumes automatic polling after `StopNotificationPolling()`. Polling is on by default. The choice is stored across launches. It cannot override the backend or a [`AlmediaFeature.Messages`](#almediafeature) in your config: polling runs only while the backend asks for it and has not disabled messages, and only in the foreground. The backend can set the interval. When it sets none, the interval comes from `AlmediaConfig.NotificationsPollingIntervalSec` / `AlmediaSettings.NotificationPollIntervalSeconds` (default 30 s, minimum 5 s). A no-op (with a warning) until the SDK is ready - i.e. before the first `OnStatusChanged` has fired.

**Idempotent.** Calling `StartNotificationPolling` while the loop is already running is a no-op - it does not double-schedule, does not shorten the interval, and does not trigger an immediate poll. To force an immediate fetch, call `FetchNotifications`.

#### `static void StopNotificationPolling()`

Stops automatic polling for this player. Call this from cinematics, full-screen ads, or any UI state where notifications would intrude. The choice is stored, so it holds across launches and SDK updates until `StartNotificationPolling()`. `FetchNotifications()` still works.

**Idempotent.** Calling `StopNotificationPolling` when the loop is not running is a no-op. Safe to call defensively before a scene where notifications should be suppressed.

#### `static void Track(AlmediaEvent e)`

Reports a player event, the one way to send one. Build it with an [`AlmediaEvent`](#almediaevent) factory. The SDK attributes it to this install and forwards it to the Almedia backend. Nothing throws. An invalid event is logged as a warning and dropped, as is a call before `Initialize`. Events ship dark until Almedia enables ingestion for your integration. Never put personal data in events.

#### `static void SetGlobalEventParam(string key, string value)` (also `long`, `double`, `bool`)

Adds a parameter to every later event, kept across launches but not restored from a backup. At most 10 keys; an 11th new key is ignored. A parameter set on the event itself wins. `static void RemoveGlobalEventParam(string key)` and `static void ClearGlobalEventParams()` undo it.

#### `static class AppsFlyerAutoCapture` - `static void Activate()`

Reports the AppsFlyer in-app events the game already sends as custom events named after the AppsFlyer event (`source = appsflyer_auto`), with `af_revenue` and `af_currency` as their revenue when both are valid, and as ordinary params otherwise. An event named like a standard event (`purchase`, `level_achieved`, ...) or starting with `alm_` is not reported; AppsFlyer's own `af_` names are. `AppsFlyer.logAdRevenue` calls are reported as `ad_impression` events, with `ad_unit`, `placement` and `ad_type` as their fields and the other parameters as params. Validated purchases (`validateAndSendInAppPurchase` on 6.x, `validateAndLogInAppPurchase` on 7.x) are reported when the game makes the call: as `purchase` or `subscription_started` when the call has a price, or when its additional parameters hold a valid `af_revenue` and `af_currency`, with the Android purchase token (and signature, where given) as the receipt. Otherwise they are an `af_purchase` custom event with `af_content_id`, `purchase_type` and `transaction_id` or `purchase_token` as params. Purchases sent through AppsFlyer's Purchase Connector are not reported. Nothing is reported while AppsFlyer is stopped (`stopSDK(true)`). Off unless activated, and additionally gated by the server-side progress-events flag. Call once, typically next to `AppsFlyer.initSDK`. When AppsFlyer is not initialized yet, the SDK watches for about 30 seconds and attaches when it appears. Requires the AppsFlyer Unity plugin 6.15.1 to 6.18.3, the tested versions, and the `ALMEDIA_APPSFLYER_AUTOCAPTURE` assembly, or AppsFlyer 7 and the `ALMEDIA_APPSFLYER7_AUTOCAPTURE` assembly, which hooks `AppsFlyer.logEvent`, `logAdRevenue`, `stop` and `validateAndLogInAppPurchase` at build time; without them the call is a logged no-op. On AppsFlyer 7 for iOS, AppsFlyer cannot report that it is stopped, so only a `stop(true)` made in the current session, before or after `Activate()`, pauses capture. See the README's "AppsFlyer auto-capture" section for the setup.

#### `static class AdjustAutoCapture`

Reports the host's Adjust events (`source = adjust_auto`): a purchase with revenue, currency, product id and transaction id as a `purchase` event with the token under `adjust_token`, any other event as a custom event named after its token. Off unless activated, and additionally gated by the server-side progress-events flag. Nothing throws.

##### `static void Activate()`

Records every `Adjust.TrackEvent` call with its token, revenue, currency, callback parameters, partner parameters (prefixed `partner_`) and callback, deduplication, product and transaction ids; those ids win over a callback parameter of the same name. An event Adjust drops because it is disabled or the player was forgotten is not reported, and the event is read off the game thread. The capture runs inside the native Adjust SDK (Android 4.36 to 5.x, iOS 4.13 to 5.x), so it needs no define or extra assembly and also sees events tracked from native code. Call once, any time, before or after `Initialize` and `Adjust.InitSdk`. Device builds only: the Editor captures nothing.

---

### Events

All events are static. Subscribe before calling `Initialize` if you want to observe every change. Components that mount later can recover the current state by reading `Status` and then subscribing to `OnStatusChanged` for further changes.

All events fire on the **Unity main thread**, so handlers can touch any Unity API (UI, `GetComponent`, `transform`, scene loading) directly. See [Threading](./integration-guide.md#threading) in the integration guide for the underlying mechanism.

A handler that throws is reported through `OnLog` at `Error`. It does not stop the other subscribers or later SDK callbacks.

#### `static event Action<AlmediaStatus> OnStatusChanged`

Fires with the new status whenever [`Status`](#static-almediastatus-status--get-) changes. `Status` already holds the new value. The first emission after `Initialize` carries the first resolved status: `Eligible`, `Linked`, `NotAvailable`, `Blocked` or `Disabled`. Later emissions report every change:

| What changed in the native update | `OnStatusChanged` |
|---|---|
| The status | fires |
| `CanShowRewardHub`, `CanShowOffer` or `CanShowBoost` alone | fires |
| The reason of `NotAvailable` | fires, unless both the old and the new reason read `Unknown` |
| Nothing (identical payload) | - |

It also fires with `NotInitialized` when `Initialize` runs with a different configuration after the status had resolved.

Use it both for one-shot setup that should happen once the SDK has resolved (skip `NotInitialized` and use your own guard flag) and for live UI that mirrors the current status. `StartLinking`, `FetchNotifications`, and `StartNotificationPolling` called before the first status are safe no-ops (a warning is logged), so a mistimed call is harmless rather than a crash.

#### `static event Action<string> OnLinkCompleted`

Fires when the player completes account linking flow. The argument is an ISO-8601 timestamp string from the backend, e.g. `"2026-05-13T14:23:01Z"`.

Does **not** fire for players who were already linked at `Initialize` time - they receive a `Linked` status via `OnStatusChanged` instead. Use this event when you need to distinguish a fresh link from an already-linked session (e.g. celebration UX, one-time analytics).

#### `static event Action<List<AlmediaNotification>> OnNotificationsReceived`

Fires when a polling tick or `FetchNotifications()` returns one or more notifications. Empty results do not fire the event. Notifications are delivered in arrival order (oldest first).

#### `static event Action<AlmediaInGameRewardGrant> OnInGameRewardGrantRequested`

Fires when the backend instructs the game to grant in-game rewards. Credit the player and celebrate here.

One event per grant. A grant is a bundle of one or more rewards granted together ([`AlmediaInGameRewardGrant.Rewards`](#almediaingamerewardgrant)): "250 gems and 3 spins for finishing the chapter" arrives as one event with one id and deserves one celebration. Three separate grants arriving in the same polling tick raise three events.

**Delivery is at-least-once.** The same grant can arrive more than once. The server-to-server reward postback remains the authoritative record of what was granted; treat this event as the real-time convenience, not the ledger. Each grant has a unique [`Id`](#almediaingamerewardgrant) that a redelivery repeats, so deduplicate on it when a repeat credit matters to your economy. A short memory of recent ids suffices:

```csharp
private readonly HashSet<string> _credited = new HashSet<string>();

Almedia.OnInGameRewardGrantRequested += grant =>
{
    if (!_credited.Add(grant.Id)) return;   // redelivered; already credited
    foreach (var reward in grant.Rewards)
        Wallet.Credit(reward.Code, reward.Amount);
};
```

#### `static event Action<AlmediaProgress> OnProgressUpdated`

Fires when [`Progress`](#static-almediaprogress-progress--get-) changes. The argument is the new snapshot, or `null` when the native SDK cleared the snapshot with its message stream token. The accessor already holds the new value. A handler can read the argument or the accessor. Hide the progress UI on `null`.

The SDK applies only a strictly newer snapshot. The new snapshot replaces the previous one completely. This includes [`Username`](#almediaprogress): a newer snapshot without a username clears the previous username.

#### `static event Action<AlmediaTaskCompletion> OnTaskCompleted`

Fires when the server reports a completed task. The argument carries the message id and the completion, with the reward the completion paid. See [`AlmediaTaskCompletion`](#almediataskcompletion).

The event is historical and best-effort. The task is not always in the current snapshot. The event does not update the snapshot. The same completion can arrive more than once, also after the SDK resets its stream token. The server never reuses an `Id`. Deduplicate on it:

```csharp
private readonly HashSet<string> _seen = new HashSet<string>();

Almedia.OnTaskCompleted += completion =>
{
    if (!_seen.Add(completion.Id)) return;   // replayed; already celebrated
    Celebrate(completion.Task.Task.Title, completion.Task.ActualReward);
};
```

#### `static event Action<AlmediaBalanceChange> OnBalanceChanged`

Fires when the server reports a balance change. The argument carries the balance after the change and the signed change. See [`AlmediaBalanceChange`](#almediabalancechange). The change is negative for a reversal.

The event is historical and best-effort, like `OnTaskCompleted`. The balance can differ from the current snapshot. The event does not update the snapshot. A replay carries the same `Id`.

#### `static event Action<AlmediaButtonState> OnButtonStateChanged`

Fires when [`ButtonState`](#static-almediabuttonstate-buttonstate--get-) changes: a newer state, or `null` when there is nothing to show any more. The accessor already holds the new value. The same state never fires twice. Render the Link button here when you build your own; see [`AlmediaLinkButtonController`](#almedialinkbuttoncontroller) for the guards the bundled button applies.

#### `static event Action<List<AlmediaButtonNotification>> OnButtonNotificationsReceived`

Fires with each batch of temporary messages for the Link button, oldest first. See [`AlmediaButtonNotification`](#almediabuttonnotification). The bundled UI shows each one once: a `bubble` next to the Link button, a `banner` at the top of the screen. For your own UI, show them and call [`PerformAction(AlmediaButtonNotification)`](#static-void-performactionalmediabuttonnotification-notification) on tap.

#### `static event Action<AlmediaError> OnErrorOccurred`

Fires for both synchronous (local validation) and asynchronous (native, network) errors. See [`AlmediaErrorCode`](#almediaerrorcode) for the full set.

Connectivity loss in work the SDK runs on its own - notification polling, event delivery, status refreshes, a `FetchNotifications` that finds no network - does not fire it. Those are logged at `Warning` through [`OnLog`](#static-event-actionalmedialoglevel-string-onlog) and retried by the SDK. A 4xx response, an undecodable response, or a failure of work the game asked for still does.

#### `static event Action<AlmediaScreen> OnScreenPresented`

Fires when an SDK screen ([`AlmediaScreen`](#almediascreen): the linking webview, the reward hub, an offer, the boost screen, or a notification's page) is now on top of the game - pause gameplay here. It fires at the moment the native container commits to presenting, **before** the page loads, so a slow network cannot delay the pause.

The event fires for every trigger that actually presents a screen: the API methods (`StartLinking`, `ShowRewardHub`, `ShowOffer`, `StartOffer`, `ShowBoost`, `PerformAction`), the `LinkPopup`'s CTA after the `LinkButton` prefab or `ShowLink()` opened it, the `OfferPopup`'s CTA, and a tap on a notification in the bundled notification UI. The popups themselves are not SDK screens and fire neither event.

**Matched-pair guarantee.** Every screen that appears produces exactly one `OnScreenPresented` and, later, exactly one matching [`OnScreenDismissed`](#static-event-actionalmediascreen-almediainappscreenresult-onscreendismissed):

| Scenario | `OnScreenPresented` | `OnScreenDismissed` |
|---|---|---|
| A screen actually appears | exactly one | exactly one (later, matching) |
| Call opens nothing (wrong state, missing URL, a screen already open) | never | never |
| System-browser linking (web-browser strategy) | never | never - only the link callbacks fire |
| A notification's `OpenBrowser` action | never | never |

#### `static event Action<AlmediaScreen, AlmediaInAppScreenResult> OnScreenDismissed`

Fires when the screen reported by [`OnScreenPresented`](#static-event-actionalmediascreen-onscreenpresented) is gone - resume gameplay here. Exactly one per `OnScreenPresented` (see the matched-pair table above). The [`AlmediaInAppScreenResult`](#almediainappscreenresult) argument reports how the screen was dismissed - `Completed` (closed by the web client), `Cancelled` (user closed it), or `Failed` (it could not load, with the detail in `Error`).

Native completes its sync-on-close **before** this fires, so state read in the handler (e.g. `Status`) already reflects anything that happened inside the screen. For webview linking the pair fires in addition to the link callbacks, and `OnScreenDismissed` fires before the outcome callbacks (`OnLinkCompleted` / `OnErrorOccurred`).

#### `static event Action<AlmediaLogLevel, string> OnLog`

Fires for every log line emitted by the SDK, including forwarded logs from the native plugins. No subscribers means no console output - the SDK does not call `UnityEngine.Debug` directly. Wire this into your own logging pipeline as needed. See [`AlmediaLogLevel`](#almedialoglevel) for the levels.

---

## `AlmediaConfig`

Namespace: `AlmediaSDK` · class

Mutable POCO you build at runtime and pass to `Initialize`. Code-supplied values override the corresponding `AlmediaSettings` defaults. Nullable wrappers (`int?`, `bool?`) signal "fall back to settings" - set them only when you want a code-supplied value to override the asset.

### Fields

| Property                                           | Type      | Fallback chain                                  |
|----------------------------------------------------|-----------|-------------------------------------------------|
| `IosIntegrationKey`                                | `string`  | settings → none (required on iOS)               |
| `AndroidIntegrationKey`                            | `string`  | settings → none (required on Android)           |
| `Gaid`                                             | `string`  | none (config only)                              |
| `Asid`                                             | `string`  | none (config only)                              |
| `Oaid`                                             | `string`  | none (config only)                              |
| `Idfa`                                             | `string`  | none (config only)                              |
| `Idfv`                                             | `string`  | none (config only)                              |
| `AdjustDeviceId`                                   | `string`  | none (config only)                              |
| `AppsFlyerId`                                      | `string`  | none (config only)                              |
| `TenjinAnalyticsInstallationId`                    | `string`  | none (config only)                              |
| `AccountId`                                        | `string`  | none (config only)                              |
| `TrafficSource`                                    | `string`  | none (config only)                              |
| `Meta1` / `Meta2` / `Meta3` / `Meta4`              | `string`  | none (config only)                              |
| `NotificationsPollingIntervalSec`                  | `int?`    | settings (`NotificationPollIntervalSeconds`) → 30 |
| `DisabledFeatures`                                 | `HashSet<AlmediaFeature>` | settings ∪ config (never null; collection initializer) |
| `BackendUrl`                                       | `string`  | none (config only); empty = production          |
| `AttBackendUrl`                                    | `string`  | none (config only); iOS only                    |

**Polling interval.** The backend can set the polling interval. `NotificationsPollingIntervalSec` applies when it sets none.

**Platform selection.** During `Initialize`, the bridge picks `IosIntegrationKey` on iOS builds and `AndroidIntegrationKey` on Android builds. In the Editor, the SDK prefers iOS but falls back to Android if iOS is empty. Only the platform-relevant key is forwarded to the native layer.

**Empty strings vs null.** For the string identifiers (`Gaid`, `Idfa`, etc.), the SDK treats `null` and `""` interchangeably and forwards an empty string to native when neither config nor caller provides one. Pass `null` if you don't have the value.

**`Idfv` (iOS).** Identifier for Vendor. When omitted (`null` or `""`), the iOS native layer collects it automatically via `UIDevice.current.identifierForVendor`; a supplied value overrides it. Unlike `Idfa`, it is not gated behind ATT. iOS-only - ignored on Android. Requires the matching iOS native binary; older bundled plugins ignore the field.

**Android device identifiers.** The native SDK collects identifiers on its own where the platform allows, and mints its own install-scoped ALID, so initialization succeeds even when nothing can be collected and no identifier is passed - though where Almedia has not enabled it for the integration, that ALID is never stored and the SDK reports not-available. Supplying `Gaid`, `Asid`, `Oaid`, `AdjustDeviceId`, or `AppsFlyerId` improves attribution. The C# layer does not pre-validate identifiers. Identifiers that don't apply to the running platform are ignored, so they can be set unconditionally.

**`AdjustDeviceId` / `AppsFlyerId` / `TenjinAnalyticsInstallationId` (both platforms).** When not supplied, the native layer on iOS and Android reads each one from what the Adjust, AppsFlyer or Tenjin SDK bundled in the app has stored, once the backend enables that identifier for the integration; a supplied value always wins. Requires the matching native binaries; older bundled plugins send only the supplied values.

**`TrafficSource`.** Where the user was originally acquired, sent as `sub3` on the linking URL. Pass your MMP's media source verbatim, e.g. `applovin_int` or `googleadwords_int`. The same rules as `Meta1`-`Meta4` below apply.

**`Meta1`-`Meta4`.** Optional values that the SDK appends to the linking URL. Reward hub and offer URLs never carry them. The SDK does not read or modify them. Use them to receive your own data back in S2S reports.

- Each value is limited to 250 UTF-8 bytes. A multi-byte character counts as more than one byte.
- A longer value is left off the link, and a warning at initialization names it. Initialization and linking still proceed.
- An empty value is treated as unset.
- Your value replaces any parameter of the same name already on the link.
- Changing a value re-initializes the session. Set them once, at startup.

**`DisabledFeatures`.** The parts of the Link experience this game hides from the current player - see [`AlmediaFeature`](#almediafeature). Getter-only and never null; declare it with a collection initializer: `new AlmediaConfig { DisabledFeatures = { AlmediaFeature.Offer } }`. Joined with the settings asset's **Disabled Features** as a union: the asset is the floor, code adds and never removes. The set is sent once at `Initialize`; a different set on a later call re-initializes.

**`BackendUrl` / `AttBackendUrl`.** The backend to talk to, as an origin: `https://host` or `https://host:port`. Null or empty means production. `AttBackendUrl` is iOS only: the host that receives the IDFA once the player grants tracking. Without it a custom backend never receives the IDFA. Set them in development builds only. A release build whose code contains the testing backend URL fails to build. A release build that still sets a backend logs an error on every `Initialize`, and a store build talks to production instead, with `OnErrorOccurred` reporting `InvalidConfiguration`. An invalid value logs a warning in the Editor and fails `Initialize` on a device with `InvalidConfiguration`; Android ignores `AttBackendUrl`. A different backend re-initializes. See [Test your integration](./testing.md).

---

## `AlmediaSettings`

Namespace: `AlmediaSDK` · `ScriptableObject`

Edit-time configuration backed by `Assets/Almedia/Resources/AlmediaSettings.asset`. The asset is created automatically on first package import and is never overwritten by SDK upgrades. `Almedia.Initialize` reads it. `AlmediaSettings.Load()` returns the loaded asset.

Open the settings window via **Almedia → Settings** in the Unity menu bar.

### Properties

All properties are read-only from outside the asset (set via the Unity Inspector).

#### SDK Configuration

| Property                          | Type     | Default | Description                                                                                                                                                                                    |
|-----------------------------------|----------|---------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `IosIntegrationKey`               | `string` | empty   | Almedia-issued key for iOS.                                                                                                                                                                    |
| `AndroidIntegrationKey`           | `string` | empty   | Almedia-issued key for Android.                                                                                                                                                                |
| `NotificationPollIntervalSeconds` | `int`    | 30      | Notification polling cadence when the backend sets none. Min 5.                                                                                                                                                           |
| `EnableDefaultNotificationUI`     | `bool`   | true    | When false, SDK does not show its NotificationCard or ActivityOverlay; host receives `OnNotificationsReceived` and renders.                                                                    |
| Auto-Initialize From Prefabs      | `bool`   | true    | When on, a `LinkButton` prefab initializes the SDK with the settings values unless the host has already called `Initialize`. Settings toggle only, with no public accessor. |

#### Disabled Features

One toggle per [`AlmediaFeature`](#almediafeature), drawn from the SDK's feature list so a new feature appears without an editor update. Stored as wire names. The ticked set is the floor for every player; `AlmediaConfig.DisabledFeatures` adds to it for the current player. Settings toggles only, with no public accessor.

#### Game

The link popup and the offer popup show these. All are optional. Settings fields only, with no public accessor.

| Field           | Type     | Default | Description |
|-----------------|----------|---------|-------------|
| Game Name       | `string` | empty   | The game's name as both popups print it. Empty uses the Product Name from Player Settings. |
| Game Icon       | `Sprite` | empty   | Shown next to the Freecash icon. Empty hides the game's tile. |
| Currency Icon   | `Sprite` | empty   | Icon of the in-game currency the player gets for linking. |
| Currency Amount | `int`    | 0       | How much of that currency the player gets. |
| Currency Name   | `string` | empty   | The currency's name as the popup prints it after the amount, for example `coins`. |

The link popup shows the currency row and the amount badge on its button only while the icon, the amount and the name are all set. It leaves out a name with characters that neither its font nor your TextMesh Pro fallback fonts have.

The offer popup has its own currency, since an offer can pay a different reward:

| Field                 | Type     | Default | Description |
|-----------------------|----------|---------|-------------|
| Offer Currency Icon   | `Sprite` | empty   | Icon of the in-game currency the player gets for an offer. |
| Offer Currency Amount | `int`    | 0       | How much of that currency the player gets. |
| Offer Currency Name   | `string` | empty   | The currency's name as the popup prints it after the amount, for example `gems`. |

While the icon, the amount and the name are all set, step 3 of the offer popup shows that reward with the game name, and its button carries the icon and the amount. Otherwise step 3 shows the cash-out step and the button has no badge. The popup leaves out a name its fonts cannot draw, as the link popup does.

#### Notifications

| Property                       | Type     | Description |
|--------------------------------|----------|-------------|
| `OverlayTitle`                 | `string` | Title at the top of the Activity Overlay (notification list). |
| `NotificationBackgroundColor`  | `Color`  | Notification card background. |

#### Default UI Prefabs

| Property                  | Type                          | Description |
|---------------------------|-------------------------------|-------------|
| Link Popup                | `AlmediaLinkPopupController`  | The popup [`ShowLink()`](#static-void-showlink) presents. The settings asset the SDK creates on first import has the bundled prefab here. An existing one keeps the slot empty after the upgrade. Assign a Prefab Variant, or a prefab with your own derived controller, to customize. A popup assigned here ships in every build. Settings slot only, with no public accessor. |
| Offer Popup               | `AlmediaOfferPopupController` | The popup [`ShowOffer()`](#static-void-showoffer) presents. The settings asset the SDK creates on first import has the bundled prefab here. An existing one keeps the slot empty after the upgrade, so `ShowOffer()` keeps opening the offer screen directly. Assign a Prefab Variant, or a prefab with your own derived controller, to customize. Clear it when the game shows its own popup before `ShowOffer()`. A popup assigned here ships in every build. Settings slot only, with no public accessor. |
| `NotificationCardPrefab`  | `AlmediaNotificationsController` | The notification card the SDK instantiates when notifications arrive. Pre-filled with the bundled prefab; assign a Prefab Variant, or a prefab with your own derived controller, to customize. |
| `ActivityOverlayPrefab`   | `ActivityOverlayController`   | The notification list overlay opened from a stacked card. Same semantics. |
| Link Banner               | `AlmediaLinkBannerController` | The banner the SDK shows for a Link button message that displays at the top of the screen. Same semantics. Settings slot only, with no public accessor. |

The three notification slots track **Enable Default Notification UI**: disabling the toggle clears slots that point at the bundled prefabs so they (and their art) stay out of the build, and re-enabling restores the bundled defaults into empty slots. A variant you assigned yourself survives the toggle in both directions. A `LinkButton` opens the popup assigned on the button itself, and falls back to the Link Popup slot when that reference is empty.

A settings asset from before 1.2.0 can carry a popup in its Link Popup Override slot. That popup wins over the button's popup reference, and `ShowLink()` shows it while the **Link Popup** slot is empty.

---

## Models

### `AlmediaStatus`

Namespace: `AlmediaSDK` · abstract class

The player's status. [`Status`](#static-almediastatus-status--get-) holds it and [`OnStatusChanged`](#static-event-actionalmediastatus-onstatuschanged) delivers every change. Each status is a nested sealed class that carries its own data, and every status tells which screens can open.

```csharp
public abstract class AlmediaStatus : IEquatable<AlmediaStatus>
{
    public bool CanShowLink      { get; }
    public bool CanShowRewardHub { get; }
    public bool CanShowOffer     { get; }
    public bool CanShowBoost     { get; }

    public sealed class NotInitialized : AlmediaStatus { public NotInitialized(); }

    public sealed class Eligible : AlmediaStatus
    {
        public Eligible();  // CanShowLink is true
        public Eligible(bool canShowLink, bool canShowRewardHub, bool canShowOffer);
        public Eligible(bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost);
    }

    public sealed class Linked : AlmediaStatus
    {
        public Linked(bool canShowRewardHub, bool canShowOffer);
        public Linked(bool canShowLink, bool canShowRewardHub, bool canShowOffer);
        public Linked(bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost);
    }

    public sealed class NotAvailable : AlmediaStatus
    {
        public NotAvailable(string rawReason);
        public NotAvailable(string rawReason, bool canShowLink, bool canShowRewardHub, bool canShowOffer);
        public NotAvailable(string rawReason, bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost);
        public AlmediaNotAvailableReason Reason    { get; }
        public string                    RawReason { get; }
    }

    public sealed class Blocked : AlmediaStatus
    {
        public Blocked();
        public Blocked(bool canShowLink, bool canShowRewardHub, bool canShowOffer);
        public Blocked(bool canShowLink, bool canShowRewardHub, bool canShowOffer, bool canShowBoost);
    }

    public sealed class Disabled : AlmediaStatus { public Disabled(); }
}
```

| Status            | Meaning |
|-------------------|---------|
| `NotInitialized`  | Before `Initialize` resolves the first status, and while it applies a different configuration. |
| `Eligible`        | Service is available and the player has not linked yet. |
| `Linked`          | Player has linked their Freecash account. Reward notifications can flow. |
| `NotAvailable`    | Service is not available for this user (region, eligibility, holdout). `Reason` says why. |
| `Blocked`         | User is blocked by the backend (abuse, fraud). Unlike `NotAvailable`, retrying does not help. |
| `Disabled`        | Integration is killswitched at the backend level. SDK runs in a no-op mode until the backend re-enables it. |

| Member                    | Notes |
|---------------------------|-------|
| `CanShowLink`             | [`ShowLink()`](#static-void-showlink) and `StartLinking()` can open linking right now. Holds on every status. It does not promise the linking succeeds. |
| `CanShowRewardHub`        | `ShowRewardHub()` would present a screen right now. Holds on every status. |
| `CanShowOffer`            | `StartOffer()` would present a screen right now, and `ShowOffer()` shows the offer popup. Holds on every status. |
| `CanShowBoost`            | `ShowBoost()` would present a screen right now. Holds on every status, also for a player who has not linked. A status without it, from a constructor that does not take it, reads `false`. |
| `NotAvailable.Reason`     | Why the service is not available. See [`AlmediaNotAvailableReason`](#almedianotavailablereason). Never `null`. |
| `NotAvailable.RawReason`  | The reason exactly as the server sent it. Empty when the server sent none. `Reason` is parsed from it. |

Read the screen flags directly and test the type only where it matters. Keep a `default` branch in a `switch`: a later version can add statuses.

```csharp
var status = Almedia.Status;
linkButton.SetActive(status.CanShowLink);
rewardsButton.SetActive(status.CanShowRewardHub);
offerButton.SetActive(status.CanShowOffer);
boostButton.SetActive(status.CanShowBoost);
```

**The flags are live.** A `Linked` player can have either flag `false` - a reward hub the backend has withdrawn, or an offer that has not appeared yet - and the flags can flip between syncs while the player stays linked. Each change arrives as a new `Linked` status through `OnStatusChanged`.

Statuses compare by value. Two `Linked` statuses with the same flags are equal, and so are two `NotAvailable` statuses with the same `RawReason`. `ToString()` includes the data of `Linked` and `NotAvailable`, for example `Linked(canShowRewardHub: True, canShowOffer: False)`, and returns the class name for the other statuses.

Every constructor is public, so a test can build any status and deliver it with [`AlmediaEditorMock.EmitStatus`](#static-void-emitstatusalmediastatus-status).

---

### `AlmediaNotAvailableReason`

Namespace: `AlmediaSDK` · sealed class

Why the status is `NotAvailable`. Read it from `Reason` on [`AlmediaStatus.NotAvailable`](#almediastatus). Only the static members below exist. Compare them with `==`. `ToString()` returns the member name.

| Member     | Meaning |
|------------|---------|
| `Unknown`  | The backend sent no reason, or one this SDK version does not recognize. Not an error - read it as "not available, cause unspecified". |
| `Holdout`  | The player is in the holdout (control) group and is deliberately excluded from the Link experience. |
| `Disabled` | The game declared `Linking` in its [disabled features](#almediafeature). |

A reason added by the backend later reads as `Unknown` in an existing build, and `RawReason` keeps the string the server sent. Handle `Unknown` as a real case.

The reason never changes what the SDK does - the entry point hides on `NotAvailable` whatever the reason. Use it for analytics, support diagnostics, and messaging:

```csharp
Almedia.OnStatusChanged += status =>
{
    if (status is AlmediaStatus.NotAvailable notAvailable
        && notAvailable.Reason == AlmediaNotAvailableReason.Holdout)
        Analytics.Track("link_holdout");
};
```

---

### `AlmediaError`

Namespace: `AlmediaSDK` · sealed class

Immutable error payload passed to `OnErrorOccurred`.

```csharp
public AlmediaErrorCode Code    { get; }
public string           Message { get; }

public AlmediaError(AlmediaErrorCode code, string message);
```

| Property   | Notes |
|------------|-------|
| `Code`     | See [`AlmediaErrorCode`](#almediaerrorcode). Unrecognized native codes map to `Unknown`. Never `null`: the constructor reads a `null` code as `Unknown`. |
| `Message`  | Human-readable string. May contain native-side detail; safe to log, but do not rely on its format for branching. |

Errors compare by value: two errors with the same code and message are equal.

---

### `AlmediaErrorCode`

Namespace: `AlmediaSDK` · sealed class

Only the static members below exist. Compare them with `==`. `ToString()` returns the member name.

| Member                 | Source           | Typical cause |
|------------------------|------------------|---------------|
| `Unknown`              | Native           | Unrecognized native code (version mismatch). |
| `InvalidConfiguration` | Local or native  | Missing integration key, malformed config. Local errors fire synchronously from `Initialize`. |
| `NetworkFailure`       | Native           | Native HTTP request did not complete (offline, DNS, timeout). |
| `ServerError`          | Native           | Backend returned 5xx. |
| `RateLimited`          | Native           | Backend returned 429. |
| `Disabled`             | Native           | Integration is killswitched. SDK will not function until re-enabled. |
| `LinkingFailed`        | Native           | The linking flow ended without success (user closed, backend rejected). |
| `InvalidState`         | Native           | Method called in a state it does not support. |
| `Unexpected`           | Native           | Catch-all for uncaught native exceptions. |

---

### `AlmediaNotification`

Namespace: `AlmediaSDK` · class

Immutable reward-notification payload delivered via `OnNotificationsReceived`.

```csharp
public string           Id         { get; }
public string           Title      { get; }
public string           Message    { get; }
public string           Timestamp  { get; }
public DateTimeOffset?  ReceivedAt { get; }
public string           Display    { get; }
public string           IconUrl    { get; }
public AlmediaNotificationAction Action { get; }

[Obsolete] public string Type      { get; }   // alias of Display

public AlmediaNotification(string id, string title, string message, string timestamp, string display, string iconUrl);
[Obsolete] public AlmediaNotification(string id, string title, string message, string timestamp, string type);
```

| Property     | Notes |
|--------------|-------|
| `Id`         | Stable, unique per notification. Use for dedup and tracking. |
| `Title`      | Short headline. |
| `Message`    | Body. May be multi-line; render in a wrapping text element. |
| `Timestamp`  | Raw ISO 8601 string as delivered by the backend (e.g. `"2025-03-15T10:30:00Z"`). Preserved for logging / re-serialization; prefer `ReceivedAt` for display logic. |
| `ReceivedAt` | Parsed UTC `DateTimeOffset?`, or `null` when `Timestamp` is empty or unparseable. Always normalized to UTC (offset 0), so `DateTimeOffset.UtcNow - notification.ReceivedAt.Value` gives the elapsed time directly. |
| `Display`    | Presentation hint: `"popup"` or `"tray"`. Open set - treat values you do not recognize as `"popup"`. Never null or empty. |
| `IconUrl`    | Absolute URL of the notification's icon, or `null`. The bundled UI does not render it; the notification prefab supplies the row icon. In custom UI, load it yourself and fall back to your own art when null or unreachable. |
| `Action`     | The action to perform on tap, or `null` when the notification has none. When it is set, make the notification tappable and call [`Almedia.PerformAction`](#static-void-performactionalmedianotification-notification) on tap. See [`AlmediaNotificationAction`](#almedianotificationaction). |
| `Type`       | **Obsolete.** Alias of `Display`. Until 1.2.0 this carried a free-form category (`"reward"`, `"status"`); those values no longer exist on the wire, so comparisons against them never match. |

The constructor reads an empty `display` as `"popup"` and an empty `iconUrl` as `null`, and parses `ReceivedAt` from `timestamp`. A notification built with it has no action. Tests pass notifications built this way to [`AlmediaEditorMock.EmitNotifications`](#static-void-emitnotificationsparams-almedianotification-notifications), and add an action with [`AlmediaEditorMock.WithAction`](#static-almedianotification-withactionalmedianotification-notification-almedianotificationaction-action).

---

### `AlmediaNotificationAction`

Namespace: `AlmediaSDK` · abstract class with nested sealed cases

What tapping a notification, a Link button message or the Link button does. Read it from [`AlmediaNotification.Action`](#almedianotification), [`AlmediaButtonNotification.Action`](#almediabuttonnotification) or [`AlmediaButtonState.Action`](#almediabuttonstate), and pass the owner to [`PerformAction`](#static-void-performactionalmedianotification-notification), [`PerformAction(AlmediaButtonNotification)`](#static-void-performactionalmediabuttonnotification-notification) or [`PerformButtonAction()`](#static-void-performbuttonaction) on tap. Each case carries its own data. Keep a default branch when you switch on it: a later version can add cases.

```csharp
public sealed class OpenWebview   : AlmediaNotificationAction { public string Url { get; } }
public sealed class OpenBrowser   : AlmediaNotificationAction { public string Url { get; } }
public sealed class ShowRewardHub : AlmediaNotificationAction { }
public sealed class ShowOffer     : AlmediaNotificationAction { }
public sealed class ShowLink      : AlmediaNotificationAction { }
```

| Case | Native string | Opens |
|------|---------------|-------|
| `OpenWebview` | `"openWebview"` | `Url` in the SDK's in-app screen. An absolute `http` or `https` URL, or a page sent inline: the native SDK keeps it, and `Url` reads `data:text/html,`. |
| `OpenBrowser` | `"openBrowser"` | `Url` in the system browser, or in the app that handles it. Also any URI an app opens, such as `mailto:`, `sms:` or an app's own scheme. |
| `ShowRewardHub` | `"showRewardHub"` | The reward hub, as [`ShowRewardHub`](#static-void-showrewardhub) does. |
| `ShowOffer` | `"showOffer"` | The offer screen, as [`StartOffer`](#static-void-startoffer) does. |
| `ShowLink` | `"showLink"` | The link popup, as [`ShowLink`](#static-void-showlink) does, once native has run its guards and counted the tap. |

```csharp
switch (notification.Action)
{
    case AlmediaNotificationAction.OpenWebview page:
        label.text = $"Opens {page.Url}";
        break;
    case AlmediaNotificationAction.ShowRewardHub _:
        label.text = "Opens your rewards";
        break;
    case null:
        break;
    default:
        label.text = "Tap to open";
        break;
}
```

Actions compare by value with `==`; `ToString()` gives the case name and the URL, if any. The SDK does not deliver a notification whose action it cannot perform. That covers an action type this version does not know, a URL the platform cannot open, and an `OpenWebview` page the in-app screen may not open. The cases have public constructors for tests; on a device, only the backend sets actions, and `PerformAction` performs what the backend sent.

---

### `AlmediaButtonState`

Namespace: `AlmediaSDK` · sealed class

What the Link button shows and what a tap opens. Read it from [`Almedia.ButtonState`](#static-almediabuttonstate-buttonstate--get-); [`OnButtonStateChanged`](#static-event-actionalmediabuttonstate-onbuttonstatechanged) delivers it. The backend decides the content. A newer state replaces the previous one completely; `null` means there is nothing to show. The constructor exists for editor tests through [`AlmediaEditorMock.EmitButtonState`](#static-void-emitbuttonstatealmediabuttonstate-state).

```csharp
public string                   PresentationId { get; }
public AlmediaButtonStateSource Source         { get; }
public string                   Timestamp      { get; }
public DateTimeOffset?          BuiltAt        { get; }
public string                   Indicator      { get; }
public string                   Badge          { get; }
public AlmediaButtonCountdown   Countdown      { get; }
public AlmediaTaskProgress      Progress       { get; }
public AlmediaNotificationAction Action        { get; }
```

| Property | Notes |
|----------|-------|
| `PresentationId` | Identifies the presentation in telemetry: the snapshot id, or `default:<status>` for the default of the player's status. Never empty. |
| `Source` | Whether the backend pushed the state or it is the default for the status. See [`AlmediaButtonStateSource`](#almediabuttonstatesource). |
| `Timestamp`, `BuiltAt` | When the snapshot was built; `null` for a default. |
| `Indicator` | The status slot, one of [`AlmediaButtonIndicator`](#almediabuttonindicator), or `null` for none. The set is open: leave the slot empty for a value you do not know. |
| `Badge` | The badge text, such as `CLAIM`, or `null` for none. |
| `Countdown` | The countdown the state carries, or `null`. The bundled button does not render it. See [`AlmediaButtonCountdown`](#almediabuttoncountdown). |
| `Progress` | The progress the state carries, or `null`. The bundled button does not render it. See [`AlmediaTaskProgress`](#almediataskprogress). |
| `Action` | What a tap opens, or `null` for the default: the link popup while `CanShowLink` is true, else the reward hub while `CanShowRewardHub` is true. Pass the tap to [`PerformButtonAction()`](#static-void-performbuttonaction) either way. |

States compare by value with `==`. A state whose action the player's status does not allow is not shown by the bundled button; see [`AlmediaLinkButtonController`](#almedialinkbuttoncontroller).

---

### `AlmediaButtonStateSource`

Namespace: `AlmediaSDK` · sealed class

Where an [`AlmediaButtonState`](#almediabuttonstate) came from. Only the two static members exist. Compare them with `==`.

| Member     | Native string | Meaning |
|------------|---------------|---------|
| `Snapshot` | `"snapshot"`  | The backend pushed the state for this player. |
| `Default`  | `"default"`   | The default the backend configured for the player's status. |

---

### `AlmediaButtonCountdown`

Namespace: `AlmediaSDK` · sealed class

A countdown on the Link button. `EndsAtTimestamp` is the raw ISO 8601 end time and `EndsAt` its parsed UTC value, or `null` when the string is not ISO 8601. `RemainingAt(DateTimeOffset now)` returns the time left, never negative. Compute it each time you render; reaching zero changes nothing until the next state. The constructor takes a `DateTimeOffset`, for editor tests.

---

### `AlmediaButtonIndicator`

Namespace: `AlmediaSDK` · static class

The known values of [`AlmediaButtonState.Indicator`](#almediabuttonstate), as `const string`. The server can add more.

| Constant  | Value       | Shown when |
|-----------|-------------|------------|
| `Lock`    | `"lock"`    | The player has not linked yet. |
| `Check`   | `"check"`   | Something completed: a link, a claim, a task. |
| `Pending` | `"pending"` | Something is waiting on the player: an install, an incomplete task. |

---

### `AlmediaButtonNotification`

Namespace: `AlmediaSDK` · sealed class

A temporary message for the Link button: a speech bubble next to the button or a banner at the top of the screen. [`OnButtonNotificationsReceived`](#static-event-actionlistalmediabuttonnotification-onbuttonnotificationsreceived) delivers them. The backend decides which messages a player gets and how each one displays; the bundled UI shows each one once. The constructor exists for editor tests through [`AlmediaEditorMock.EmitButtonNotifications`](#static-void-emitbuttonnotificationsparams-almediabuttonnotification-notifications).

```csharp
public string                    Id           { get; }
public string                    Timestamp    { get; }
public DateTimeOffset?           ReceivedAt   { get; }
public string                    Display      { get; }
public string                    Icon         { get; }
public string                    Headline     { get; }
public string                    BodyTemplate { get; }
public AlmediaRewardPoints       Reward       { get; }
public AlmediaInGameReward       InGameReward { get; }
public string                    Effect       { get; }
public AlmediaNotificationAction Action       { get; }
```

| Property | Notes |
|----------|-------|
| `Id` | Server-issued and unique per message. The bundled UI shows an id once. |
| `Display` | Where the message shows, one of [`AlmediaButtonDisplay`](#almediabuttondisplay-almediabuttonicon-almediabuttoneffect). Never empty: a missing value reads as `"bubble"`. Show a value you do not know as a bubble. |
| `Icon` | The bundled icon to show, one of `AlmediaButtonIcon`, or `null`. Show your default icon for a value you do not know. |
| `Headline` | The first line. Never null. |
| `BodyTemplate` | The second line, with the placeholders `{reward}` for `Reward` and `{inGameReward}` for `InGameReward`. Replace a placeholder whose value is `null`, and one you do not know, with nothing. The bundled UI renders the amounts as pills. |
| `Reward`, `InGameReward` | The Freecash reward and the in-game reward the message is about, or `null`. |
| `Effect` | The motion that accompanies the message, one of `AlmediaButtonEffect`, or `null`. Play nothing for a value you do not know. |
| `Action` | What a tap opens, or `null`. Pass the message to [`PerformAction(AlmediaButtonNotification)`](#static-void-performactionalmediabuttonnotification-notification) either way. |

---

### `AlmediaButtonDisplay`, `AlmediaButtonIcon`, `AlmediaButtonEffect`

Namespace: `AlmediaSDK` · static classes

The known values of `Display`, `Icon` and `Effect` on an [`AlmediaButtonNotification`](#almediabuttonnotification), as `const string`. The server can add more.

| Class | Constants |
|-------|-----------|
| `AlmediaButtonDisplay` | `Bubble` (`"bubble"`): a speech bubble next to the Link button. `Banner` (`"banner"`): a banner at the top of the screen. |
| `AlmediaButtonIcon` | `Link` (`"link"`), `Coin` (`"coin"`). |
| `AlmediaButtonEffect` | `Coins` (`"coins"`): coins fly from the message into the button. |

---

### `AlmediaInGameRewardGrant`

Namespace: `AlmediaSDK` · class

An in-game-reward grant delivered via [`OnInGameRewardGrantRequested`](#static-event-actionalmediaingamerewardgrant-oningamerewardgrantrequested). Every reward in `Rewards` was granted together and belongs to one celebration.

```csharp
public string                             Id         { get; }
public string                             Timestamp  { get; }
public DateTimeOffset?                    ReceivedAt { get; }
public IReadOnlyList<AlmediaInGameReward> Rewards    { get; }

public AlmediaInGameRewardGrant(string id, string timestamp, params AlmediaInGameReward[] rewards);
```

| Property     | Notes |
|--------------|-------|
| `Id`         | Server-issued and unique per grant; a redelivery repeats it. The dedup key for hosts that want exactly-once crediting. |
| `Timestamp`  | Raw ISO 8601 string of when the backend issued the grant. |
| `ReceivedAt` | Parsed UTC `DateTimeOffset?`, or `null` when `Timestamp` is empty or unparseable. |
| `Rewards`    | The reward line items. At least one entry. |

The constructor throws `ArgumentException` when `rewards` is empty.

---

### `AlmediaInGameReward`

Namespace: `AlmediaSDK` · class

One reward line item of an [`AlmediaInGameRewardGrant`](#almediaingamerewardgrant).

```csharp
public double Amount { get; }
public string Code   { get; }

public AlmediaInGameReward(double amount, string code);
```

| Property   | Notes |
|------------|-------|
| `Amount`   | Amount to credit. Whole today, but the contract permits fractions - do not truncate to an integer. |
| `Code`     | Reward code agreed with Almedia (e.g. `"gems"`, `"spins"`). Treat unrecognized codes as a no-op rather than an error. |

---

### `AlmediaProgress`

Namespace: `AlmediaSDK` · sealed class

A snapshot of the player's progress in this game. [`Progress`](#static-almediaprogress-progress--get-) exposes it and [`OnProgressUpdated`](#static-event-actionalmediaprogress-onprogressupdated) delivers it. A snapshot is never partial. A newer snapshot replaces the previous one. The SDK does not merge snapshots.

```csharp
public string                              Id        { get; }
public string                              Timestamp { get; }
public DateTimeOffset?                     BuiltAt   { get; }
public string                              Username  { get; }
public AlmediaRewardPoints                 Balance   { get; }
public AlmediaRewardPoints                 Earned    { get; }
public IReadOnlyList<AlmediaTask>          Pending   { get; }
public IReadOnlyList<AlmediaCompletedTask> Completed { get; }
public IReadOnlyList<AlmediaTask>          Expired   { get; }

public AlmediaProgress(string id, string timestamp, string username, AlmediaRewardPoints balance, AlmediaRewardPoints earned,
    IReadOnlyList<AlmediaTask> pending, IReadOnlyList<AlmediaCompletedTask> completed, IReadOnlyList<AlmediaTask> expired);
```

| Property    | Notes |
|-------------|-------|
| `Id`        | Opaque and unique for each snapshot. It has no order. Compare `BuiltAt` instead. |
| `Timestamp` | Raw ISO 8601 string. The time when the server built the snapshot. |
| `BuiltAt`   | Parsed UTC `DateTimeOffset?`. `null` when `Timestamp` is empty or not valid. |
| `Username`  | The player's username. `null` when the server sent none. A newer snapshot without a username clears the previous value. |
| `Balance`   | The player's total balance. |
| `Earned`    | The total the player earned in this game. |
| `Pending`   | Tasks the player can still do in this game. Not more than one entry for each task. |
| `Completed` | One entry for each completion, newest first. The server limits the number of entries. |
| `Expired`   | Tasks the player can no longer complete. The server can limit the number of entries. |

The constructor copies the lists, reads a `null` list as empty and reads an empty username as `null`.

---

### `AlmediaTask`

Namespace: `AlmediaSDK` · sealed class

A task the player can do in this game to earn a reward.

```csharp
public string              Id                     { get; }
public string              Kind                   { get; }
public string              Title                  { get; }
public AlmediaRewardPoints Reward                 { get; }
public AlmediaTaskProgress Progress               { get; }
public string              RewardDropsAtTimestamp { get; }
public DateTimeOffset?     RewardDropsAt          { get; }

public AlmediaTask(string id, string kind, string title, AlmediaRewardPoints reward,
    AlmediaTaskProgress progress = null, string rewardDropsAtTimestamp = null);
```

| Property                 | Notes |
|--------------------------|-------|
| `Id`                     | Opaque and stable across snapshots and reward decreases. It identifies the task, not one completion. |
| `Kind`                   | Groups similar tasks. One of [`AlmediaTaskKind`](#almediataskkind). The set is open. Treat an unknown value as `AlmediaTaskKind.Main`. |
| `Title`                  | The title to show the player. |
| `Reward`                 | The reward for one completion. |
| `Progress`               | The player's progress, or `null` for a yes-or-no task. |
| `RewardDropsAtTimestamp` | Raw ISO 8601 string. The time of the next `Reward` decrease, or `null` when none is scheduled. |
| `RewardDropsAt`          | Parsed UTC `DateTimeOffset?`. `null` when `RewardDropsAtTimestamp` is `null` or not valid. |

The constructor reads an empty `rewardDropsAtTimestamp` as `null`.

---

### `AlmediaTaskKind`

Namespace: `AlmediaSDK` · static class

The known values of [`AlmediaTask.Kind`](#almediatask), as `const string` members. The server can add more.

| Member                 | Value                    | Notes |
|------------------------|--------------------------|-------|
| `Main`                 | `"main"`                 | A regular task. |
| `PurchaseBonus`        | `"purchaseBonus"`        | Pays when the player makes a purchase. |
| `Burning`              | `"burning"`              | Its reward decreases on a schedule. See `AlmediaTask.RewardDropsAt`. |
| `BurningPurchaseBonus` | `"burningPurchaseBonus"` | A purchase bonus whose reward decreases on a schedule. |
| `TimeLimited`          | `"timeLimited"`          | Must be completed before a deadline. |
| `Daily`                | `"daily"`                | Can be completed once a day. |
| `Play`                 | `"play"`                 | Pays for time played. |
| `Unlimited`            | `"unlimited"`            | Can be completed any number of times. |

---

### `AlmediaTaskProgress`

Namespace: `AlmediaSDK` · sealed class

The progress of an [`AlmediaTask`](#almediatask).

```csharp
public long Value  { get; }
public long Target { get; }

public AlmediaTaskProgress(long value, long target);
```

| Property | Notes |
|----------|-------|
| `Value`  | The value reached so far, in the task's own unit: levels, days, or percent of 100 for ad revenue. |
| `Target` | The value needed to complete the task, in the same unit. Show `Value / Target` as a ratio; the unit is not exposed. |

---

### `AlmediaCompletedTask`

Namespace: `AlmediaSDK` · sealed class

One completion of an [`AlmediaTask`](#almediatask). A player can complete the same task more than once.

```csharp
public AlmediaTask         Task         { get; }
public string              Timestamp    { get; }
public DateTimeOffset?     CompletedAt  { get; }
public AlmediaRewardPoints ActualReward { get; }

public AlmediaCompletedTask(AlmediaTask task, string timestamp, AlmediaRewardPoints actualReward);
```

| Property       | Notes |
|----------------|-------|
| `Task`         | The completed task. |
| `Timestamp`    | Raw ISO 8601 string. The time of the completion. |
| `CompletedAt`  | Parsed UTC `DateTimeOffset?`. `null` when `Timestamp` is empty or not valid. |
| `ActualReward` | The reward this completion paid. It differs from `Task.Reward` when the reward decreased before completion, or when Freecash adjusted the credit. |

---

### `AlmediaRewardPoints`

Namespace: `AlmediaSDK` · sealed class

A balance or a reward in coins, with the display values the server supplied.

```csharp
public long         Coins            { get; }
public AlmediaMoney InPlayerCurrency { get; }
public AlmediaMoney InUsd            { get; }

public AlmediaRewardPoints(long coins, AlmediaMoney inPlayerCurrency, AlmediaMoney inUsd);
```

| Property           | Notes |
|--------------------|-------|
| `Coins`            | The canonical amount. The money values are for display only. The value is signed. A reversal is negative. |
| `InPlayerCurrency` | The amount in the currency the server selected for the player. If this SDK version does not support that currency, the SDK substitutes the `InUsd` value and the `"USD"` code. |
| `InUsd`            | The amount in USD. |

Each SDK version supports a closed set of player currencies. You can write your formatting against this list. This release supports `USD`, `EUR`, `GBP`, `CAD`, `AUD`, `PLN`, `CHF`, `KRW`, `JPY` and `SEK`. A new market needs a new SDK release.

---

### `AlmediaMoney`

Namespace: `AlmediaSDK` · sealed class

A coin amount in real money, for display only.

```csharp
public decimal Amount   { get; }
public string  Currency { get; }

public AlmediaMoney(decimal amount, string currency);
```

| Property   | Notes |
|------------|-------|
| `Amount`   | An exact `decimal`. The SDK parses it from the wire string, independent of the device locale. The SDK never uses a `float` or a `double`. The scale from the server stays: `12.50` stays `12.50`. |
| `Currency` | The ISO 4217 code, in upper case. |

Every progress type compares by value, so `progress.Completed.Contains(completion.Task)` works and two snapshots with the same content are equal. `AlmediaMoney` compares numerically: `12.50` equals `12.5`.

The SDK does not format money. Format `Amount` with your own symbols, decimals and fonts:

```csharp
var eur = new CultureInfo("de-DE");
label.text = money.Amount.ToString("N2", eur) + " " + money.Currency;   // "12,50 EUR"
```

---

### `AlmediaTaskCompletion`

Namespace: `AlmediaSDK` · sealed class

A task the server reports as completed. [`OnTaskCompleted`](#static-event-actionalmediataskcompletion-ontaskcompleted) delivers it.

```csharp
public string               Id   { get; }
public AlmediaCompletedTask Task { get; }

public AlmediaTaskCompletion(string id, AlmediaCompletedTask task);
```

| Property | Notes |
|----------|-------|
| `Id`     | The server-generated message id. A replay carries the same id. Deduplicate on it. |
| `Task`   | The completion, with `ActualReward`. The task is not always in the current snapshot. |

---

### `AlmediaBalanceChange`

Namespace: `AlmediaSDK` · sealed class

A balance change the server reports. [`OnBalanceChanged`](#static-event-actionalmediabalancechange-onbalancechanged) delivers it.

```csharp
public string              Id      { get; }
public AlmediaRewardPoints Balance { get; }
public AlmediaRewardPoints Change  { get; }

public AlmediaBalanceChange(string id, AlmediaRewardPoints balance, AlmediaRewardPoints change);
```

| Property  | Notes |
|-----------|-------|
| `Id`      | The server-generated message id. A replay carries the same id. Deduplicate on it. |
| `Balance` | The balance after the change. It can differ from the current snapshot. |
| `Change`  | The signed change. A reversal is negative. |

---

### `AlmediaPlacementType`

Namespace: `AlmediaSDK` · sealed class

Analytics tag passed to [`StartLinking(placement)`](#static-void-startlinkingalmediaplacementtype-placement). Only the static members below exist. Compare them with `==`. `ToString()` returns the member name.

| Member       | Native string  | Suggested context |
|--------------|----------------|-------------------|
| `Popup`      | `"popup"`      | Default. Linking initiated from a modal popup. |
| `RewardHub`  | `"reward_hub"` | Linking initiated from a rewards / store UI. |
| `Banner`     | `"banner"`     | Linking initiated from an in-game banner ad slot. |
| `Notification` | `"notification"` | A notification the player tapped. Set by the SDK when a notification opens the link popup or starts linking. |

Behaviorally identical - the difference is reflected only in analytics.

---

### `AlmediaLinkSource`

Namespace: `AlmediaSDK` · sealed class

Where a link popup open came from. [`ShowLink(source)`](#static-void-showlinkalmedialinksource-source) takes it, the popup reads it as `Source`, and the [`AlmediaLinkPopupController`](#almedialinkpopupcontroller) events carry it.

| Member | Description |
|---|---|
| `AlmediaLinkSource(string name)` | A source of kind `ShowLink`. A null or empty name reads as `custom`. |
| `AlmediaLinkSource(string name, object payload)` | The same, with an object of yours attached. |
| `static AlmediaLinkSource ShowLink` | The source of `ShowLink()` called without an argument. Name `show_link`, kind `ShowLink`. |
| `string Name` | The label as given. Never null or empty. |
| `AlmediaLinkSourceKind Kind` | What opened the popup. The SDK sets it; a source you create always reads `ShowLink`. |
| `object Payload` | The object you attached, or null. The SDK never reads, logs or sends it. |

Two sources are equal, with `==` and `Equals`, when their `Kind` and `Name` are equal. The payload takes no part. `ToString()` returns the name.

---

### `AlmediaLinkSourceKind`

Namespace: `AlmediaSDK` · sealed class

What opened the link popup, read from [`AlmediaLinkSource.Kind`](#almedialinksource). Only the static members below exist. Compare them with `==`. `ToString()` returns the member name.

| Member         | Meaning | Name of the source |
|----------------|---------|--------------------|
| `ShowLink`     | The game called `ShowLink()` or `ShowLink(source)`. | `show_link`, or the name you gave |
| `LinkButton`   | The player tapped a Link button: a `LinkButton` prefab, your own button built on `AlmediaLinkButtonController`, or a button that calls `Almedia.PerformButtonAction()`. | The button's **Source Name**, `link_button` by default |
| `Notification` | The player tapped a notification, or a message of the Link button. | `notification`, or `button_message` for a speech bubble and `banner_message` for a banner |

---

### `AlmediaScreen`

Namespace: `AlmediaSDK` · sealed class

Identifies which SDK screen a lifecycle event is about. Delivered to [`OnScreenPresented`](#static-event-actionalmediascreen-onscreenpresented) and [`OnScreenDismissed`](#static-event-actionalmediascreen-almediainappscreenresult-onscreendismissed). Only the static members below exist. Compare them with `==`. `ToString()` returns the member name.

| Member      | Native string  | Meaning |
|-------------|----------------|---------|
| `Linking`   | `"linking"`    | The account-linking flow shown in an in-app webview. System-browser linking is not reported. |
| `RewardHub` | `"reward_hub"` | The reward progression screen ([`ShowRewardHub()`](#static-void-showrewardhub)). |
| `Offer`     | `"offer"`      | The offer screen ([`StartOffer()`](#static-void-startoffer), or the button of the popup [`ShowOffer()`](#static-void-showoffer) shows). |
| `Boost`     | `"boost"`      | The boost screen ([`ShowBoost()`](#static-void-showboostalmediaboostrequest-request)). |
| `Notification` | `"notification"` | The page of a notification action, opened by [`PerformAction`](#static-void-performactionalmedianotification-notification) or by a tap in the bundled notification UI. |

An unrecognized screen string from native is logged as a warning and the callback is dropped - the events never fire with a garbage value.

---

### `AlmediaFeature`

Namespace: `AlmediaSDK` · sealed class

A part of the Link experience a game can declare it hides from its players, through [`AlmediaConfig.DisabledFeatures`](#almediaconfig) or the settings asset. The backend enforces the declaration; the SDK only reports it and reacts to the status that comes back. Only the static members below exist; there is no constructor and no cast, so an undeclared value cannot be built. A `null` entry in `DisabledFeatures` is ignored. `ToString()` returns the wire name.

| Member          | Wire name         | Disabled means |
|-----------------|-------------------|----------------|
| `Linking`       | `"linking"`       | A not-linked player reads `NotAvailable` with reason [`Disabled`](#almedianotavailablereason); `StartLinking()` fails through the existing status check. A linked player is untouched. |
| `RewardHub`     | `"reward_hub"`    | `CanShowRewardHub` is false; `ShowRewardHub()` is a no-op; the bundled button hides. |
| `Offer`         | `"offer"`         | `CanShowOffer` is false; `ShowOffer()` shows no popup and `StartOffer()` is a no-op. |
| `Notifications` | `"notifications"` | No Almedia notification reaches the game, in the SDK's UI or through `OnNotificationsReceived`. Reward grants are unaffected. |
| `Messages`      | `"messages"`      | The whole message stream: notifications, reward grants, progress. No polling, and `FetchNotifications()` reports an error. `StartNotificationPolling()` cannot turn it back on. |
| `LinkButton`    | `"link_button"`   | The Link button gets no state and no message: `ButtonState` stays `null` and the bundled button stays hidden. |

Linking and the two screens are independent: hiding the entry point does not un-link anyone or close the hub to a player who linked earlier.

---

### `AlmediaEvent`

Namespace: `AlmediaSDK` · sealed class

A player event for `Almedia.Track`. Immutable: `Param` and `DedupId` return a copy.

| Factory | Wire name | Notes |
|---|---|---|
| `LevelAchieved(int level, long? score = null)` | `level_achieved` | `level` 0-1,000,000,000 |
| `TutorialCompleted(string tutorialId = null, bool? success = null)` | `tutorial_completed` | |
| `AchievementUnlocked(string achievementId)` | `achievement_unlocked` | |
| `Purchase(string sku, double revenue, string currency, string transactionId, int quantity = 1, AlmediaStoreReceipt receipt = null)` | `purchase` | `quantity` 1-1,000 |
| `Refund(string sku, double revenue, string currency, string transactionId)` | `refund` | `revenue` is the refunded amount; sent negative |
| `SubscriptionStarted(string sku, double revenue, string currency, string transactionId, AlmediaStoreReceipt receipt = null)` | `subscription_started` | |
| `TrialStarted(string sku)` | `trial_started` | |
| `AdImpression(string network, double revenue, string currency, string mediation = null, string adUnitId = null, string placement = null, string adType = null, string precision = null, string impressionId = null)` | `ad_impression` | revenue above 0 |
| `VirtualCurrencyEarned(string currencyName, long amount, string itemId = null)` | `virtual_currency_earned` | |
| `VirtualCurrencySpent(string currencyName, long amount, string itemId = null)` | `virtual_currency_spent` | |
| `Registration(string method = null)` | `registration` | |
| `Login()` | `login` | |
| `Custom(string name)`, `Custom(string name, double revenue, string currency)` | `name` | 1-100 chars; not a standard name, no `alm_` prefix |

`AlmediaEvent Param(string key, string value)` (also `long`, `double`, `bool`) adds a custom parameter: up to 25 per event (the lowest keys are kept), keys up to 40 characters, string values up to 1000. A bad parameter, or one whose key is a standard field of the event, is dropped and the event kept. `AlmediaEvent DedupId(string id)` lets the backend count events with the same id once.

Required text fields are 1-256 characters. Every length counts characters as a player sees them (an emoji is one), and the lowest keys are in Unicode code point order, on Android and iOS alike. Revenue is finite, 0 to 1,000,000,000, and always comes with an ISO-4217 `currency`.

---

### `AlmediaStoreReceipt`

Namespace: `AlmediaSDK` · sealed class

`AlmediaStoreReceipt(string token, string signature = null)`. The store's proof of a purchase, for server-side verification: on Google Play the purchase token with its signature, on the App Store the signed transaction (JWS).

---

### `AlmediaBoostRequest`

Namespace: `AlmediaSDK` · sealed class

What the player completed for a boost, passed to [`ShowBoost`](#static-void-showboostalmediaboostrequest-request).

```csharp
public sealed class AlmediaBoostRequest
{
    public AlmediaBoostRequest(string network, double revenue);
    public string Network  { get; }
    public double Revenue  { get; }
    public string Currency { get; set; }  // "USD" by default
    public string Reward   { get; set; }  // optional
}
```

| Member     | Notes |
|------------|-------|
| `Network`  | The ad network that served the impression, e.g. `applovin`. Trimmed; blank is an error. |
| `Revenue`  | Your revenue for the impression, in `Currency`. Sent in plain decimal notation. A negative value, such as an ad network's `-1` for an unknown amount, is sent as given. |
| `Currency` | The currency of `Revenue`. `USD` by default. Any code is sent as given, ISO or not. Trimmed; blank is an error. |
| `Reward`   | What the player got in the game, e.g. `50 coins`. Trimmed; left off when `null` or blank. |

```csharp
Almedia.ShowBoost(new AlmediaBoostRequest("applovin", 0.012) { Currency = "EUR", Reward = "50 coins" });
```

---

### `AlmediaInAppScreenResult`

Namespace: `AlmediaSDK` · abstract class

How an in-app screen was dismissed. Delivered to [`OnScreenDismissed`](#static-event-actionalmediascreen-almediainappscreenresult-onscreendismissed). Each result is a nested sealed class.

```csharp
public abstract class AlmediaInAppScreenResult : IEquatable<AlmediaInAppScreenResult>
{
    public sealed class Completed : AlmediaInAppScreenResult { public Completed(); }
    public sealed class Cancelled : AlmediaInAppScreenResult { public Cancelled(); }

    public sealed class Failed : AlmediaInAppScreenResult
    {
        public Failed(AlmediaError error);
        public AlmediaError Error { get; }
    }
}
```

| Result      | Native string | Meaning |
|-------------|---------------|---------|
| `Completed` | `"completed"` | The web client closed the screen through its JS bridge. |
| `Cancelled` | `"cancelled"` | The player closed the screen with the close/back button. |
| `Failed`    | `"failed"`    | The screen could not load. `Error` carries the detail. |

An unrecognized value from native is treated as `Cancelled` and logged. Test a result with a type pattern. Keep a `default` branch in a `switch`: a later version can add results.

```csharp
switch (result)
{
    case AlmediaInAppScreenResult.Completed _: break;
    case AlmediaInAppScreenResult.Cancelled _: break;
    case AlmediaInAppScreenResult.Failed failed: Debug.LogWarning(failed.Error.Message); break;
    default: break;
}
```

Results compare by value. `Failed` built with a `null` error carries an `Unknown` error.

---

### `AlmediaLogLevel`

Namespace: `AlmediaSDK` · sealed class

Severity levels for `OnLog`, ordered low → high: `Verbose`, `Debug`, `Info`, `Warning`, `Error`. Only these static members exist. Compare them with `==`, and order them with `<`, `<=`, `>` and `>=`. `ToString()` returns the member name.

```csharp
Almedia.OnLog += (level, message) =>
{
    if (level >= AlmediaLogLevel.Warning)
        Debug.LogWarning(message);
};
```

---

## Editor testing

Editor-only test hook for driving the SDK into any state (status, error, notifications, in-game reward grants, progress, native log) from a play-mode test or an editor host script. See [Driving non-happy paths](./integration-guide.md#driving-non-happy-paths) in the integration guide for the narrative.

The API lives in `AlmediaSDK.Editor.Testing` (assembly `AlmediaSDK.Editor`, `includePlatforms:["Editor"]`). Host references must be wrapped in `#if UNITY_EDITOR` so they don't reach iOS/Android player compilation.

---

### `AlmediaEditorMock`

Namespace: `AlmediaSDK.Editor.Testing` · static class

The first call to any method here except `WithAction` puts the underlying editor mock into **manual mode** for the rest of the play session: every subsequent `Initialize` / `StartLinking` / `FetchNotifications` becomes a no-op so canned coroutines cannot race against test emissions, and any already-scheduled simulate coroutine is cancelled on the flip. Manual mode resets on domain reload.

Every method except `WithAction` **throws `InvalidOperationException`** if called before `Almedia.Initialize` - the throw is deliberate so test ordering bugs surface at test-author time instead of as silent no-ops. A `null` status, code, screen, result, level, task, balance or change throws `ArgumentNullException`.

#### `static void EmitStatus(AlmediaStatus status)`

Delivers `status` as if native had reported it. `Status` equals it afterwards, and `OnStatusChanged` fires as it would for a native report - not at all when the status equals the current one. No `yield return` is needed before reading.

```csharp
// Holdout player.
AlmediaEditorMock.EmitStatus(new AlmediaStatus.NotAvailable("holdout"));

// Linking declared in DisabledFeatures - the bundled LinkButton hides.
AlmediaEditorMock.EmitStatus(new AlmediaStatus.NotAvailable("disabled"));

// Linked, but the reward hub is gone - the bundled LinkButton hides.
AlmediaEditorMock.EmitStatus(new AlmediaStatus.Linked(false, false));
```

#### `static void EmitError(AlmediaErrorCode code, string message)`

Fires `OnErrorOccurred` with the given code and message. Use this to exercise error-handling UI under every [`AlmediaErrorCode`](#almediaerrorcode).

#### `static void EmitLinkCompleted()`

Fires `OnLinkCompleted` with the current UTC timestamp. Use it to test "celebrate a fresh link" UX in isolation from the linking flow itself.

#### `static void EmitNotifications(params AlmediaNotification[] notifications)`

Fires `OnNotificationsReceived` with the supplied notifications, delivered through the same bridge path the native plugins use. Pass no arguments for an empty batch (note: the SDK short-circuits empty batches and does **not** raise `OnNotificationsReceived` - useful for verifying the "no new rewards" branch on the SDK side). A notification without a timestamp arrives with an empty `Timestamp` and a `null` `ReceivedAt`.

```csharp
AlmediaEditorMock.EmitNotifications(new AlmediaNotification("n-1", "Reward", "You earned 100 coins",
    DateTime.UtcNow.ToString("o"), "popup", null));
```

#### `static AlmediaNotification WithAction(AlmediaNotification notification, AlmediaNotificationAction action)`

Returns a copy of `notification` with `action`, to pass to `EmitNotifications`. On a device, only the backend sets actions. A `null` notification or action throws `ArgumentNullException`. An `OpenWebview` or `OpenBrowser` whose URL is not an absolute `http` or `https` URL throws `ArgumentException`. The other cases carry no URL.

In manual mode `PerformAction` opens nothing. Reproduce the screen with `EmitScreenPresented(AlmediaScreen.Notification)` and `EmitScreenDismissed`.

```csharp
var bonus = new AlmediaNotification("n-2", "Daily bonus", "Claim it now", DateTime.UtcNow.ToString("o"), "popup", null);
AlmediaEditorMock.EmitNotifications(
    AlmediaEditorMock.WithAction(bonus, new AlmediaNotificationAction.OpenWebview("https://freecash.com/")));
```

#### `static void EmitButtonState(AlmediaButtonState state)`

Applies `state` as what the Link button shows: `Almedia.ButtonState` holds it and `OnButtonStateChanged` fires. A `null` state models native reporting nothing to show. The bundled button shows a state only when the current status allows its action, so emit the status first. An `OpenWebview` or `OpenBrowser` whose URL is not an absolute `http` or `https` URL throws `ArgumentException`.

```csharp
AlmediaEditorMock.EmitStatus(new AlmediaStatus.Linked(true, true));
AlmediaEditorMock.EmitButtonState(new AlmediaButtonState(
    "snap-1", AlmediaButtonStateSource.Snapshot, DateTime.UtcNow.ToString("o"),
    AlmediaButtonIndicator.Check, "CLAIM", new AlmediaButtonCountdown(DateTimeOffset.UtcNow.AddHours(2)),
    new AlmediaTaskProgress(3, 10), new AlmediaNotificationAction.ShowRewardHub()));
```

#### `static void EmitButtonNotifications(params AlmediaButtonNotification[] notifications)`

Fires `OnButtonNotificationsReceived` with the given messages. The SDK does not raise the event for an empty batch, and the bundled UI shows a message id it already received only once. A bad page URL throws as for `EmitButtonState`. In manual mode a tap performs nothing; reproduce the screen with `EmitScreenPresented` and `EmitScreenDismissed`.

The editor mock also resolves a default state by itself: a lock while eligible, the bare icon once linked, and a `CLAIM` snapshot with a bubble after the simulated link flow. Opening the reward hub while it holds the `CLAIM` snapshot claims the reward: when the hub closes, a "Reward received" bubble with the coins effect and a next-goal bubble arrive, and the button state loses `CLAIM`.

#### `static void EmitInGameRewardGrant(params AlmediaInGameReward[] rewards)`

Fires `OnInGameRewardGrantRequested` with a generated grant id and the current UTC timestamp, delivered through the same bridge path the native plugins use. Pass at least one reward; the SDK drops a rewardless grant as malformed, which a bare `EmitInGameRewardGrant()` can exercise.

#### `static void EmitInGameRewardGrant(string id, params AlmediaInGameReward[] rewards)`

Same, with an explicit grant id (null or empty generates one). Delivery on device is at-least-once, so call this twice with the same id to reproduce a redelivered grant and verify your dedup:

```csharp
var rewards = new[] { new AlmediaInGameReward(250, "gems"), new AlmediaInGameReward(3, "spins") };
AlmediaEditorMock.EmitInGameRewardGrant("grant-1", rewards);
AlmediaEditorMock.EmitInGameRewardGrant("grant-1", rewards);   // must credit once
```

#### `static void EmitProgress(AlmediaProgress progress)`

Applies `progress` as the latest snapshot. It uses the same bridge path as the native plugins. `Almedia.Progress` holds the snapshot and `OnProgressUpdated` fires on the same call. Pass `null` to model the native SDK clearing the snapshot: the accessor becomes `null` and the event fires with `null`. Build a snapshot with the public constructors. Pass a `null` username to model a snapshot that clears the previous username:

```csharp
var points = new AlmediaRewardPoints(12500, new AlmediaMoney(11.50m, "EUR"), new AlmediaMoney(12.50m, "USD"));
var task = new AlmediaTask("t-1", AlmediaTaskKind.Burning, "Reach level 10", points, new AlmediaTaskProgress(3, 10),
    DateTimeOffset.UtcNow.AddHours(2).ToString("o"));                          // RewardDropsAt in two hours
AlmediaEditorMock.EmitProgress(new AlmediaProgress("s-1", "2026-09-14T10:00:00.000Z", "demo_player",
    points, points, new[] { task }, new AlmediaCompletedTask[0], new AlmediaTask[0]));
AlmediaEditorMock.EmitProgress(new AlmediaProgress("s-2", "2026-09-14T10:01:00.000Z", null,
    points, points, new[] { task }, new AlmediaCompletedTask[0], new AlmediaTask[0]));   // Username reads null
AlmediaEditorMock.EmitProgress(null);                                          // Progress reads null
```

#### `static void EmitTaskCompleted(string id, AlmediaCompletedTask task)`

Fires `OnTaskCompleted`. If `id` is null or empty, the mock generates one. Delivery on a device is best-effort and can repeat. Call this method twice with the same id to reproduce a replay and to test your deduplication.

#### `static void EmitBalanceChanged(string id, AlmediaRewardPoints balance, AlmediaRewardPoints change)`

Fires `OnBalanceChanged` with the balance after the change and the signed change. Pass negative coins and negative amounts in `change` to model a reversal.

#### `static void EmitScreenPresented(AlmediaScreen screen)`

Fires `OnScreenPresented` for the given screen, without opening a real webview. Pair it with a later `EmitScreenDismissed` for the same screen to reproduce native's matched-pair contract in a test.

#### `static void EmitScreenDismissed(AlmediaScreen screen, AlmediaInAppScreenResult result)`

Fires `OnScreenDismissed` for the given screen with the given result:

```csharp
AlmediaEditorMock.EmitScreenDismissed(AlmediaScreen.Offer,
    new AlmediaInAppScreenResult.Failed(new AlmediaError(AlmediaErrorCode.NetworkFailure, "offline")));
```

#### `static void EmitNativeLog(AlmediaLogLevel level, string message)`

Delivers a forwarded log line through the same path the iOS/Android plugins use. Subscribers of `Almedia.OnLog` receive it as if it had come from the native side.

#### `static void CancelPending()`

Stops any pending auto-simulate coroutine. Mostly relevant for tests that want to assert "no callback fires" after `Initialize` - call this immediately after `Almedia.Initialize` and the scheduled `Eligible` status never arrives. The first call to any other `Emit*` method calls this internally as part of the manual-mode flip.

---

## UI components

The bundled UI controllers live in `AlmediaSDK.UI`; the base classes they derive from, for your own UI, live in `AlmediaSDK`. The SDK ships ready-to-drop prefabs in `Packages/com.almedia.sdk/Runtime/Prefabs/`; host code never needs to instantiate or call into the controllers directly. Customize by editing a prefab, creating a Prefab Variant, or deriving from a base class. The popup, card, and overlay prefabs each carry an **Apply Host Settings** checkbox controlling whether the values from **Almedia → Settings** are applied to them at runtime - untick it on a fully hand-authored variant.

---

### `AlmediaNotificationsController`

Namespace: `AlmediaSDK` · abstract `MonoBehaviour`

The base of the component that shows notifications. The SDK instantiates the prefab assigned to **Almedia → Settings → Default UI Prefabs → Notification Card** when the first batch arrives, keeps it across scenes, and calls `ShowNotifications` with every batch. `NotificationCardController` derives from it, and so can your own notification UI; see [Your own notification UI](./integration-guide.md#your-own-notification-ui).

| Member | Description |
|---|---|
| `protected abstract void ShowNotifications(IReadOnlyList<AlmediaNotification> notifications)` | Every batch the SDK delivers, oldest first. A notification among the last 128 this instance received is left out. Show, queue or drop them as the game sees fit. An exception thrown here is logged through `OnLog` at `Error` and does not reach the game. |
| `protected void TrackNotificationShown(AlmediaNotification notification)` | Call when the notification becomes visible to the player. |
| `protected void TrackNotificationsShown(IReadOnlyList<AlmediaNotification> notifications)` | Call when several become visible together. |
| `protected bool PerformNotificationAction(AlmediaNotification notification)` | Call when the player taps the notification. Performs its action, if any, as [`PerformAction`](#static-void-performactionalmedianotification-notification) does, and records the tap. Returns `true` when the action started. |

A prefab with no Canvas on its root object is instantiated inside the SDK's screen-space overlay canvas. One with a Canvas on its root is instantiated as a root object. A Canvas further down the hierarchy, on a badge or an effect, does not count.

---

### `AlmediaLinkPopupController`

Namespace: `AlmediaSDK` · abstract `MonoBehaviour`

The base of the component that shows the link popup. [`ShowLink()`](#static-void-showlink) and the `LinkButton` prefab instantiate the assigned prefab once, as a root object kept across scenes, and open it on every call. `LinkPopupController` derives from it, and so can your own popup; see [Your own popup](./integration-guide.md#your-own-popup).

| Member | Description |
|---|---|
| `static event Action<AlmediaLinkSource> OnShown` | A popup opened. Once per open, after `ShowPopup` returned. The return after the player cancels the linking screen does not fire it. |
| `static event Action<AlmediaLinkSource> OnCtaClicked` | The player tapped the popup's button. Linking starts right after. Can fire more than once per open. |
| `static event Action<AlmediaLinkSource> OnDismissed` | The player closed the popup without linking. |
| `protected AlmediaLinkSource Source` | What opened the popup. Set before `ShowPopup` runs, null while the popup is closed. |
| `protected abstract void ShowPopup()` | Shows the visuals. Called when the popup opens, and again when the player closes the linking screen without linking. |
| `protected abstract void HidePopup()` | Hides the visuals. Called when the popup closes, and when the linking screen covers it. |
| `protected void StartLinking()` | Call from the popup's button. Records the tap, raises `OnCtaClicked` and starts linking with the `Popup` placement, or `Notification` when the source's kind is `Notification`. |
| `protected void Dismiss()` | Call from the close button. Records the dismiss, raises `OnDismissed` and hides the popup. |

The events fire for every popup built on this class: the bundled `LinkPopup`, a Prefab Variant of it and your own subclass. Subscribe once at app start; no popup reference is needed. Each event fires at the moment the SDK records the same action, so your counts and Almedia's agree. The events are cleared on domain reload, not by `Initialize`. They fire on the Unity main thread. A subscriber that throws is reported through `OnLog` at `Error` and the others still run.

The SDK closes the popup when linking completes or fails, when the player can no longer link, and when another SDK screen opens. None of those raises an event. `StartLinking` and `Dismiss` do nothing while the popup is not open, while it waits behind the linking screen, and inside `ShowPopup`. An exception thrown by `ShowPopup` while the popup opens is logged through `OnLog` at `Error` and the popup is removed. It counts no show and raises no event. The next `ShowLink()` instantiates it again.

---

### `AlmediaOfferPopupController`

Namespace: `AlmediaSDK` · abstract `MonoBehaviour`

The base of the component that shows the offer popup. [`ShowOffer()`](#static-void-showoffer) instantiates the prefab assigned to **Almedia → Settings → Default UI Prefabs → Offer Popup** once, as a root object kept across scenes, and opens it on every call. `OfferPopupController` derives from it, and so can your own popup; see [Your own offer popup](./integration-guide.md#your-own-offer-popup).

| Member | Description |
|---|---|
| `protected abstract void ShowPopup()` | Shows the visuals. Called when the popup opens. |
| `protected abstract void HidePopup()` | Hides the visuals. Called when the popup closes. |
| `protected void StartOffer()` | Call from the popup's button. Records the tap and opens the offer screen. |
| `protected void Dismiss()` | Call from the close button. Records the dismiss and hides the popup. |

The SDK closes the popup when an SDK screen opens, the offer screen included, when the offer screen is no longer available, and when the link popup opens. `StartOffer` and `Dismiss` do nothing while the popup is not open. An exception thrown by `ShowPopup` while the popup opens is logged through `OnLog` at `Error` and the popup is removed; the offer screen then opens, and the next `ShowOffer()` instantiates the popup again. A prefab with no Canvas on its root object cannot render; the SDK reports it once through `OnLog` at `Warning`.

---

### `AlmediaLinkButtonController`

Namespace: `AlmediaSDK` · abstract `MonoBehaviour`

The base of the component that drives a Link button. The SDK decides what the button shows from [`Almedia.ButtonState`](#static-almediabuttonstate-buttonstate--get-) and the player's status, activates the GameObject while there is something to show, hands it temporary messages one at a time and records the impressions. `LinkButtonController` derives from it, and so can your own button; see [Your own Link button](./integration-guide.md#your-own-link-button).

| Member | Description |
|---|---|
| `protected abstract void ApplyState(AlmediaButtonState state)` | Render the state, or hide every part when it is `null`. Called once from `Awake`, and again whenever the state to show changes. The GameObject is active while a state is applied and is deactivated after `null`. The same state is never applied twice in a row. |
| `protected abstract void ShowMessage(AlmediaButtonNotification message)` | Show the message next to the button. One shows at a time. |
| `protected abstract void HideMessage()` | Hide the message: its time is up, the player tapped it, the button hid, or messages were turned off. |
| `protected void PerformButtonAction()` | Call when the player taps the button. Performs the state's action as [`Almedia.PerformButtonAction()`](#static-void-performbuttonaction) does. |
| `protected bool PerformMessageAction()` | Call when the player taps the message. Performs its action and hides the message. Returns `false` when nothing was sent, as before the SDK is ready. |
| `protected AlmediaButtonNotification CurrentMessage { get; }` | The message showing right now, or `null`. |
| `public bool PresentationEnabled { get; set; }` | Off: the button shows nothing, keeps the latest state and records no impression. Back on, it shows what is valid then. Also an inspector field. |
| `public bool MessagesEnabled { get; set; }` | Off: no message shows on this button; the button itself still does. Also an inspector field. |
| Message hold seconds | Inspector field: how long a message stays before the next one (default 3). |
| Source Name | Inspector field: the name the link popup opened by a tap on this button reports through the [`AlmediaLinkPopupController`](#almedialinkpopupcontroller) events, with kind `LinkButton` (default `link_button`). Give each button its own name to tell them apart. An empty name reads as `custom`. |

The button shows only while a state exists and the player's status allows its action: `ShowLink` needs `CanShowLink`, `ShowRewardHub` needs `CanShowRewardHub`, `ShowOffer` needs `CanShowOffer`, a page needs a status other than `NotInitialized` and `Disabled`, and a state without an action needs `CanShowLink` or `CanShowRewardHub`. Every tap goes to the native SDK, which checks the action's guard and records the tap. A tap that leads to the link popup opens the popup assigned on the button, else the one in Almedia > Settings. A message that arrives while no button can show it waits ten seconds, then the SDK drops it. The same message id shows once.

The base owns the GameObject's active state. Hide the button with `PresentationEnabled`, not with `SetActive`. It uses `Awake`, `OnEnable`, `OnDisable` and `OnDestroy`, all `protected virtual`: an override calls the base implementation, and wires any listeners before `base.Awake()`, which applies the first state. An exception thrown by one of the abstract members is logged through `OnLog` at `Error` and does not reach the game.

The base class serializes `_presentationEnabled`, `_messagesEnabled`, `_messageHoldSeconds` and `_sourceName`. Give the serialized fields of your class other names: Unity reports a name serialized twice in one class hierarchy as an error.

---

### `AlmediaLinkBannerController`

Namespace: `AlmediaSDK` · abstract `MonoBehaviour`

The base of the component that shows the Link button's banner messages at the top of the screen. The SDK instantiates the prefab assigned to **Almedia → Settings → Default UI Prefabs → Link Banner** when the first banner arrives, keeps it across scenes, and calls `ShowButtonNotifications` with every batch. `LinkBannerController` derives from it, and so can your own banner.

| Member | Description |
|---|---|
| `protected abstract void ShowButtonNotifications(IReadOnlyList<AlmediaButtonNotification> notifications)` | Every batch of banner messages, oldest first. A message the SDK already delivered is left out. Show them one at a time, queue them or drop them as the game sees fit. An exception thrown here is logged through `OnLog` at `Error` and does not reach the game. |
| `protected void TrackButtonNotificationShown(AlmediaButtonNotification notification)` | Call when the message becomes visible to the player. |
| `protected bool PerformButtonNotificationAction(AlmediaButtonNotification notification)` | Call when the player taps the message. Performs its action as [`PerformAction(AlmediaButtonNotification)`](#static-void-performactionalmediabuttonnotification-notification) does. Returns `false` when nothing was sent, as before the SDK is ready. |

A prefab with no Canvas on its root object is instantiated inside the SDK's screen-space overlay canvas, as the notification card is. Banners show only while **Enable Default Notification UI** is on, also with your own controller, and `PresentationEnabled` and `MessagesEnabled` on a button do not affect them.

---

### `LinkButtonController`

The component on the `LinkButton` prefabs, derived from [`AlmediaLinkButtonController`](#almedialinkbuttoncontroller). Every slot is optional: an unassigned slot leaves that part out. The `LinkButton` prefab renders the state's indicator and badge (a badge takes the indicator's place), turns rays and pops stars around the icon while the indicator is `check`, shows a message as a speech bubble with the reward amounts as pills, and plays the SDK-authored motion. `LinkButtonA` to `LinkButtonD` keep their two visual states (`Eligible` / `Linked`, each a self-contained subtree with its own button) and show no augmentations.

Drop a `LinkButton` prefab into your Canvas - no code needed. With **Auto-Initialize From Prefabs** enabled in **Almedia → Settings**, the button calls `Initialize` with the settings values when nothing has called it by the end of its first frame. An earlier call of your own runs first, and a later call with a different configuration takes over. See [Initialize the SDK](./integration-guide.md#initialize-the-sdk).

| Inspector | What it does |
|---|---|
| **Publisher controls** | `PresentationEnabled`, `MessagesEnabled`, the message hold and **Source Name**, from the base class. |
| **Button**, **Status slot**, **Badge**, **Effects**, **Bubble** | The parts of the `LinkButton` prefab. The status slot and the bubble icon map the backend's names to sprites; a name not in the list shows nothing, or the default icon. **Effects** also holds the rays (`LinkRaysView` on an Image whose material uses the `AlmediaLinkSDK/UI/LinkRays` shader; tune the material) and the stars (`LinkSparklesView`: a star template, the slots it pops into, how many fly at once, and the pop, hold, gap and size ranges) and the shine (a band under a `Mask` shaped like the icon). |
| **Link popup** | The popup a tap opens when it leads to linking, from the button or from its speech bubble. Assign a Prefab Variant to customize it; leave it empty to use the slot in **Almedia → Settings**. |
| **Legacy visuals** | The two subtrees of `LinkButtonA` to `LinkButtonD`. Empty on `LinkButton`. |
| **Motion** | One block per motion: a duration and a curve, plus the loop periods. **Motion enabled** turns every motion off, also from code through `MotionEnabled`. |

In Play Mode, the component's context menu (**Preview**) drives the editor mock through the states a player can see.

---

### `LinkBannerController`

The component on the `LinkBanner` prefab, derived from [`AlmediaLinkBannerController`](#almedialinkbannercontroller). Shows one banner message at a time at the top centre of the screen, under the safe area, as wide as its message up to **Max Width**: the logo pops in at the centre and flips into the message icon, the icon glides into place while the pill grows out behind it, the message holds, then the banner leaves. A tap performs the message's action and closes the banner when something opened. The hold and the motion blocks are inspector-tunable; **Motion enabled** turns the entrance and exit off.

Customize via Prefab Variant assigned in **Almedia → Settings → Default UI Prefabs → Link Banner**.

---

### `LinkPopupController`

The component on the `LinkPopup` prefab, derived from [`AlmediaLinkPopupController`](#almedialinkpopupcontroller). Renders the modal account-linking popup; the CTA button starts linking, and the popup closes itself on the close button, when linking completes, and when the player can no longer link. While the in-app linking screen is open, the popup is hidden. It comes back when the player closes that screen without linking. Any other SDK screen closes the popup. The SDK instantiates the prefab once and reuses the instance.

`Show()` and `Show(AlmediaLinkSource source)` no longer compile. [`ShowLink()`](#static-void-showlink) and [`ShowLink(source)`](#static-void-showlinkalmedialinksource-source) open the popup assigned in the **Link Popup** slot. See [Opening the link popup](./migration-guide.md#opening-the-link-popup) in the migration guide.

Customize via Prefab Variant assigned on the `LinkButton` prefab's **Link Popup** field, or in **Almedia → Settings → Default UI Prefabs → Link Popup**, which [`ShowLink()`](#static-void-showlink) and a button with an empty field use. The game icon, the game name and the in-game currency come from **Almedia → Settings → Game**, applied while the popup's **Apply Host Settings** checkbox is ticked. The popup's other text is fixed.

The prefab holds a `Portrait` and a `Landscape` layout and shows the one that matches the screen. With one layout assigned, it shows that one in both orientations. The card stays inside the safe area and scales down when it does not fit.

---

### `OfferPopupController`

The component on the `OfferPopup` prefab, derived from [`AlmediaOfferPopupController`](#almediaofferpopupcontroller). Renders the offer popup: three steps that lead to a reward, the button that opens the offer screen and a close button. Step 3 and the button badge show the offer currency from **Almedia → Settings → Game**, with the game name, applied while the popup's **Apply Host Settings** checkbox is ticked. Without an offer currency, step 3 shows the cash-out step. Long names wrap in portrait, and the card grows. The popup's other text is fixed.

Customize via Prefab Variant assigned in **Almedia → Settings → Default UI Prefabs → Offer Popup**. The prefab holds a `Portrait` and a `Landscape` layout and shows the one that matches the screen. With one layout assigned, it shows that one in both orientations. The card stays inside the safe area and scales down when it does not fit.

---

### `NotificationCardController`

The component on the `NotificationCard` prefab, derived from [`AlmediaNotificationsController`](#almedianotificationscontroller). Slides up from the bottom when notifications arrive, auto-dismisses after a few seconds, and opens the `ActivityOverlay` if multiple notifications stack. `ShowNotifications(List<AlmediaNotification>)` no longer compiles: the SDK delivers notifications itself.

A tap on a single card performs the notification's action through [`PerformAction`](#static-void-performactionalmedianotification-notification) and closes the card. While the SDK is not ready, the tap does nothing and the card stays. A card without an action stays until it auto-dismisses. A tap on a stacked card opens the `ActivityOverlay` and performs no action.

Customize via Prefab Variant assigned in **Almedia → Settings → Default UI Prefabs → Notification Card**. The dismiss delay and bottom padding are inspector-tunable on the prefab.

---

### `ActivityOverlayController`

The component on the `ActivityOverlay` prefab. Full-screen notification list, opened by tapping a stacked `NotificationCard`. A tap on a row performs that notification's action through [`PerformAction`](#static-void-performactionalmedianotification-notification). The list stays open.

Customize via Prefab Variant assigned in **Almedia → Settings → Default UI Prefabs → Activity Overlay**.

---

## Prefabs

All shipping prefabs live under `Packages/com.almedia.sdk/Runtime/Prefabs/`. They can be:

- Dropped directly into a scene Canvas (`LinkButton`, `LinkButtonA` to `LinkButtonD`).
- Instantiated by the SDK through serialized references (the rest): the link popup from the button's **Link Popup** field, the offer popup, the notification card, overlay and banner from **Almedia → Settings → Default UI Prefabs**.
- Used as the base for Prefab Variants.

Only prefabs that something references are included in a build.

| Prefab                    | Root component               |
|---------------------------|------------------------------|
| `LinkButton.prefab`       | `LinkButtonController`       |
| `LinkButtonA.prefab`      | `LinkButtonController`       |
| `LinkButtonB.prefab`      | `LinkButtonController`       |
| `LinkButtonC.prefab`      | `LinkButtonController`       |
| `LinkButtonD.prefab`      | `LinkButtonController`       |
| `LinkBanner.prefab`       | `LinkBannerController`       |
| `LinkPopup.prefab`        | `LinkPopupController`        |
| `OfferPopup.prefab`       | `OfferPopupController`       |
| `NotificationCard.prefab` | `NotificationCardController` |
| `ActivityOverlay.prefab`  | `ActivityOverlayController`  |

---

## Editor menu items

| Menu                                  | What it does |
|---------------------------------------|--------------|
| **Almedia → Settings**                | Opens the `AlmediaSettingsEditor` window. Creates `Assets/Almedia/Resources/AlmediaSettings.asset` from the package default if missing. |

Android dependencies are provided automatically by the `AlmediaSDK.androidlib` subproject (`Packages/com.almedia.sdk/Plugins/Android/AlmediaSDK.androidlib/`). EDM4U-enabled projects additionally resolve `AlmediaSDKDependencies.xml`; Gradle dedupes by Maven coordinate. The iOS post-build hook (`AlmediaBuildPostProcessor`) runs automatically as part of `BuildTarget.iOS` builds and exposes no menu item.

---

## Assembly definitions

| Asmdef                          | Includes platforms       | Auto-referenced | Notes |
|---------------------------------|---------------------------|:---------------:|-------|
| `AlmediaSDK.asmdef`             | Any                       | yes             | `Almedia`, `AlmediaSettings`, the UI components and every other type in the `AlmediaSDK` namespaces. `includePlatforms` is empty, so the runtime assembly compiles on every player target. Platform support is gated at runtime by native bridge selection: only iOS and Android are supported, and other targets raise `OnErrorOccurred` with `InvalidConfiguration` at `Initialize`. Root namespace: `AlmediaSDK`. |
| `AlmediaSDK.Editor.asmdef`      | Editor                    | yes             | Editor-only tooling and `AlmediaEditorMock`. Root namespace: `AlmediaSDK.Editor`. References `AlmediaSDK`. |

If you use Assembly Definition References yourself, add a reference to `AlmediaSDK`, and to `AlmediaSDK.Editor` only for editor test code that uses `AlmediaEditorMock`.
