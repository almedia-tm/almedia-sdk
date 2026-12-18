# Almedia SDK for Unity

The Almedia SDK connects your Unity game to Freecash. Players who link a Freecash account through Link earn real cash rewards for playing, which lifts engagement, retention, and LTV. Players who came to your game through Freecash also see their Freecash balance, offer progress and reward notifications, without the linking step. It's a drop-in integration with zero third-party dependencies on the Unity side.

Mechanically, the SDK lets players connect a Freecash account from inside a host app, checks whether the service is available in their region, and surfaces reward notifications as they arrive. It also exposes the player's progress (balance, earnings and tasks) for the game to render. The linking flow runs in a secure native browser; the rest (popups, buttons, notification cards) is Unity UI that blends with the host game.

> [!NOTE]
> **Upgrading from a 1.x release or from the Almedia Link SDK (`com.almedia.link`)**
>
> Replace the `com.almedia.link` line in `Packages/manifest.json` with `"com.almedia.sdk": "https://github.com/almedia-tm/almedia-sdk.git"`. Never install both packages. The settings asset moves to its new folder on the first editor load. Code written against the `AlmediaLink` API no longer compiles. The [migration guide](./Documentation~/migration-guide.md) covers the upgrade and moving your code to `Almedia`.

---

## How it's built

The SDK has three layers:

- **C# API** (`Almedia`, in the `AlmediaSDK` namespace) - the only surface host code touches.
- **UI prefabs** - link button, popup, notification card, and activity overlay, all themable from **Almedia > Settings** or replaceable as Prefab Variants.
- **Native plugins** - one bridge per platform. iOS ships a single `.xcframework`; Android ships two AARs (`AlmediaSDK.aar` for the SDK and `AlmediaSDKBridge.aar` for the Unity glue). Zero third-party runtime dependencies on the Unity side.

---

## Platform Support

| Platform | Minimum version | Tested on    |
|----------|------------------|--------------|
| Unity    | 2022.3 LTS       | 2022.3.62f2, 6000.3.25f1, 6000.6.4f1 |
| iOS      | 13.x             | 16.x, 17.x, 18.x, 26.x |
| Android  | API 23           | API 25-37    |

The native plugins pull Kotlin coroutines and kotlinx serialization - see the [integration guide](./Documentation~/integration-guide.md#android---gradle-dependencies).

---

## Installation

In Unity: **Window > Package Manager > + > Add package from Git URL...** and paste:

```
https://github.com/almedia-tm/almedia-sdk.git
```

Append `#vX.Y.Z` to pin a specific release, e.g. `...almedia-sdk.git#v1.3.0`.

After install, open **Almedia > Settings** and fill in the iOS and Android integration keys.

---

## Quick Start

The shortest integration is three steps: install the package, set the integration keys in **Almedia → Settings**, and drag a `LinkButton` prefab onto a Canvas. The button initializes the SDK by itself using the settings values.

Initialize in code when you have runtime values to pass:

```csharp
using UnityEngine;
using AlmediaSDK;

public class AlmediaBootstrap : MonoBehaviour
{
    void Awake()
    {
        Almedia.Initialize(new AlmediaConfig
        {
            // IDs improve attribution and cover devices where automatic collection fails.
            // IDs that don't apply to the current platform are ignored.
            Idfa = "YOUR_IDFA",
            Gaid = "YOUR_GAID",
        });
    }
}
```

> The snippet above is the minimum bootstrap. For the full event surface see [Initialize the SDK](./Documentation~/integration-guide.md#initialize-the-sdk) in the integration guide.

Call every SDK method on the Unity main thread. All SDK events fire on the main thread too. See the [integration guide](./Documentation~/integration-guide.md#threading) for details.

The native SDK collects device identifiers on its own. Pass IDs to cover the devices where it cannot, and use the same config to supply `AccountId` and the other identifiers when available.

If your game hides part of Link from some players - an A/B test of the entry point, a staged reward hub rollout - declare it, in **Almedia → Settings → Disabled Features** or with `DisabledFeatures` on the config. The backend then does the hiding, and our reporting can tell your rollout from a broken integration. See [Disabled features](./Documentation~/integration-guide.md#disabled-features).

Drop one of the `LinkButton` prefabs (`LinkButtonA`, `LinkButtonB`, `LinkButtonC`, or `LinkButtonD`) into a Canvas. It shows itself as a linking entry while the player is eligible and as a rewards entry once they are linked, and hides while it has nothing to open - including a linked player whose reward hub the backend has withdrawn, so it never offers a screen that would not open. When nothing has called `Initialize` and **Auto-Initialize From Prefabs** is on, the button does it itself - see [Initialize the SDK](./Documentation~/integration-guide.md#initialize-the-sdk).

To start linking from your own button instead, call `Almedia.ShowLink()`. It shows the popup from **Almedia > Settings > Default UI Prefabs > Link Popup** to a player who can link, or starts linking directly while that slot is empty. It does nothing for other players. Show your button while `Almedia.Status` is `AlmediaStatus.Eligible`. See [Trigger linking programmatically](./Documentation~/integration-guide.md#trigger-linking-programmatically).

To test on a device without touching production data, point development builds at Almedia's testing backend. See [Test your integration](./Documentation~/testing.md).

---

## Player events

Report player events so the backend can attribute them to the install. `Almedia.Track` is the
one way to send one: build it with an `AlmediaEvent` factory, whose arguments are the fields that
event needs. A bad call never throws.

```csharp
using AlmediaSDK;

Almedia.Track(AlmediaEvent.LevelAchieved(12, score: 3400));
Almedia.Track(AlmediaEvent.Purchase("coins_500", 4.99, "USD", product.transactionID,
    receipt: new AlmediaStoreReceipt(purchaseToken, signature)));
Almedia.Track(AlmediaEvent.AdImpression(adInfo.NetworkName, adInfo.Revenue, "USD", adUnitId: adInfo.AdUnitIdentifier));
Almedia.Track(AlmediaEvent.Custom("boss_defeated").Param("boss", "hydra").DedupId(runId));
```

Standard events: `LevelAchieved`, `TutorialCompleted`, `AchievementUnlocked`, `Purchase`, `Refund`
(sent as negative revenue), `SubscriptionStarted`, `TrialStarted`, `AdImpression`,
`VirtualCurrencyEarned`, `VirtualCurrencySpent`, `Registration` and `Login`. `Custom(name)` takes
anything else; it rejects the standard names and the `alm_` prefix, so each event has one way to
be sent. `Custom(name, revenue, currency)` carries revenue.

`Track` never throws and returns nothing. An event with an invalid name, field, revenue or
currency is logged as a warning and dropped, as is a call before `Initialize` and an event with
revenue over 1,000,000,000, quantity over 1,000 or level over 1,000,000,000. Params take string,
long, double or bool values: up to 25 per event (the lowest keys are kept), keys up to 40 characters, string
values up to 1000; a bad param is dropped, the event kept. `DedupId` lets the backend count an
event once. `SetGlobalEventParam(key, value)` adds a param to every later event (at most 10, kept
across launches; the event's own param wins); `RemoveGlobalEventParam` and
`ClearGlobalEventParams` undo it. A restore from a backup starts with no queued events,
no global params and `seq` from 1. The Editor runs the same checks and logs the same warnings
as a device, so an invalid event shows up before a build; it sends nothing.

Events ship dark until Almedia enables ingestion for your integration.

**Never put personal data in events** - no emails, usernames, player IDs tied to a person, or
free-text the player typed. Player events are behavioral analytics attributed to the install; if
your Play Data Safety or App Store privacy declarations cover "app interactions" collected by SDKs,
these events fall under that entry.

### Forwarding MMP events

If your game already reports events to an MMP, report the matching Almedia event next to it:

```csharp
AppsFlyer.sendEvent("af_level_achieved", values);
Almedia.Track(AlmediaEvent.LevelAchieved(level));

Adjust.TrackEvent(new AdjustEvent(bossToken));
Almedia.Track(AlmediaEvent.Custom("boss_defeated"));
```

### Adjust auto-capture (opt-in, one line)

Call `Almedia.AdjustAutoCapture.Activate()` once, any time - before or after `Initialize` and
`Adjust.InitSdk`. Every `Adjust.TrackEvent` call is then reported (`source = adjust_auto`): a
purchase with revenue, currency, product id and transaction id as a `purchase` event with the
token under `adjust_token`, any other event as a custom event named after its token. Revenue,
currency, callback parameters, partner parameters (prefixed `partner_`) and the callback id
come along; Adjust's deduplication id becomes the dedup id. Adjust's own ids win over a
callback parameter of the same name. An event Adjust drops because it is disabled or the player
was forgotten (GDPR) is not reported either, and the event is read off the game thread. The
capture runs inside the native Adjust SDK on the device, so it needs no define or extra assembly,
works with Adjust 4.36 to 5.x on Android and 4.13 to 5.x on iOS, and also records events tracked
from native code. It captures nothing in the Editor. With capture on, do not also forward the same events by hand: they would
be counted twice.

### AppsFlyer auto-capture (opt-in)

The SDK can report the AppsFlyer in-app events your game already sends, as custom events named
after the AppsFlyer event, with no per-event code. It is off by default and requires **both** a developer opt-in and the server-side
flag - the SDK never reads another vendor's events silently. While AppsFlyer is stopped
(`stopSDK(true)`, its opt-out), nothing is reported. An event named like a standard event
(`purchase`, `level_achieved`, ...) or starting with `alm_` is not reported; AppsFlyer's own `af_`
names are. Ad revenue sent with `AppsFlyer.logAdRevenue` is reported as an `ad_impression`.
Validated purchases are reported when the game makes the call: `validateAndSendInAppPurchase` on
6.x, `validateAndLogInAppPurchase` on 7.x. A call with a price (6.x up to 6.17.1, and the 6.x legacy
calls) is a `purchase`, or `subscription_started` for a subscription. Calls without one (7.x, and
6.x from 6.17.5) are a purchase only when you add `af_revenue` and `af_currency` to their
additional parameters. Otherwise they are an `af_purchase` custom event with the product id,
purchase type and transaction id or purchase token. On Android the purchase token, with the
signature where the call has one, is the receipt. Purchases sent through AppsFlyer's Purchase
Connector are not reported: send those with `Almedia.Track(AlmediaEvent.Purchase(...))`.

AppsFlyer 7 (Unity 2023.1 or newer) is captured by a build-time hook in `AppsFlyer.logEvent`,
`logAdRevenue`, `stop` and `validateAndLogInAppPurchase`, enabled automatically on a UPM install, or with the
`ALMEDIA_APPSFLYER7_AUTOCAPTURE` define on a `.unitypackage` install. AppsFlyer 7 cannot report its
stopped state on iOS, so only a `stop(true)` made in the current session, before or after `Activate()`, pauses capture.

1. Call `Almedia.AppsFlyerAutoCapture.Activate();` once, typically next to your
   `AppsFlyer.initSDK` call (`AppsFlyer.init` on 7.x) - on 6.x, if AppsFlyer is not initialized
   yet, the SDK watches briefly and attaches when it appears.
2. Enable the opt-in assembly. On a UPM AppsFlyer install (package `appsflyer-unity-plugin`, or
   `com.appsflyer.unity` as 6.17.1 names it) this activates automatically for the tested 6.x plugin
   versions, 6.15.1 to 6.18.3, and for 7.x; with another AppsFlyer version,
   capture stays off until a release of this package supports it. On a `.unitypackage` install add
   the define for your version to **Project Settings > Player > Scripting Define Symbols**:
   `ALMEDIA_APPSFLYER_AUTOCAPTURE` for 6.x or `ALMEDIA_APPSFLYER7_AUTOCAPTURE` for 7.x (requires a
   plugin copy that ships its `AppsFlyer.asmdef`, which modern versions do), and remove it again
   before moving to an untested AppsFlyer version.

Without the AppsFlyer plugin the package compiles and runs exactly as before; the auto-capture
assembly is simply not built. Auto-capture covers AppsFlyer on Unity and Adjust on Unity,
Android and iOS; Singular and native AppsFlyer integrations use manual forwarding or
server-side postbacks - the design doc records why.

---

## Customization

Three levels of depth, from least to most invasive. Full detail in [Customize the UI](./Documentation~/integration-guide.md#customize-the-ui).

1. **Text and colors** - edit the strings and primary colors in **Almedia > Settings**. The built-in prefabs read the settings asset at runtime, so this works on a read-only UPM install.
2. **Prefab Variants** - create a Prefab Variant of any bundled UI prefab for full re-skin / layout control. Assign a popup variant on the LinkButton's **Link Popup** field. Assign the popup variant for `ShowLink()`, and card and overlay variants, under **Almedia > Settings > Default UI Prefabs**.
3. **Bring your own UI** - disable the default notification UI in settings and subscribe to `OnNotificationsReceived`, `OnStatusChanged`, and `OnLinkCompleted` to render your own visuals. When the player taps a notification that has an `Action`, call `Almedia.PerformAction`. The SDK still drives status, polling, and linking.

You also render a linked player's progress. `Almedia.Progress` holds the latest snapshot: balance, lifetime earnings, pending and completed tasks, and username. `OnProgressUpdated` fires when a newer snapshot arrives. `OnTaskCompleted` and `OnBalanceChanged` report events for celebrations. Money arrives as exact `decimal` values in the player's currency and in USD. The SDK does not format money. See [Progress and rewards](./Documentation~/integration-guide.md#progress-and-rewards).

---

## Editor testing

In the Unity Editor and play-mode tests, drive the SDK into any state via `AlmediaEditorMock`:

```csharp
#if UNITY_EDITOR
using AlmediaSDK;
using AlmediaSDK.Editor.Testing;

Almedia.Initialize(new AlmediaConfig { /* test keys */ });
AlmediaEditorMock.EmitStatus(new AlmediaStatus.Blocked());
AlmediaEditorMock.EmitStatus(new AlmediaStatus.NotAvailable("holdout"));   // holdout player
AlmediaEditorMock.EmitStatus(new AlmediaStatus.Linked(false, false));      // linked, nothing to open
AlmediaEditorMock.EmitError(AlmediaErrorCode.NetworkFailure, "Mock: backend unreachable");
AlmediaEditorMock.EmitNotifications(); // empty fetch
#endif
```

Surface: `EmitStatus`, `EmitError`, `EmitLinkCompleted`, `EmitNotifications`, `EmitInGameRewardGrant`, `EmitProgress`, `EmitTaskCompleted`, `EmitBalanceChanged`, `EmitScreenPresented`, `EmitScreenDismissed`, `EmitNativeLog`, `CancelPending`, and `WithAction` to give a test notification an action.

- **Editor-only.** Lives in `AlmediaSDK.Editor.Testing`, in the `AlmediaSDK.Editor` assembly (`includePlatforms:["Editor"]`); not present in iOS/Android player builds. Wrap host references in `#if UNITY_EDITOR` so your own code still compiles for device targets.
- **Manual mode.** The first call to any `AlmediaEditorMock` method except `WithAction` puts the bridge into manual mode for the rest of the play session — the auto-simulate coroutines that fire `Eligible`/`linked` for the happy path stop firing, so they can't race against your emits. Manual mode resets on domain reload.
- **Calling an `Emit*` method or `CancelPending` before `Almedia.Initialize` throws** `InvalidOperationException`.

## Documentation

- **[Integration Guide](./Documentation~/integration-guide.md)** - install, configure, lifecycle, iOS ATT, Android dependencies, UI customization, troubleshooting.
- **[API Reference](./Documentation~/api-reference.md)** - every public type, method, event, and settings field.
- **[Migration Guide](./Documentation~/migration-guide.md)** - upgrading from a 1.x release or from `com.almedia.link`, and moving code from the `AlmediaLink` API to `Almedia`.
- **[Changelog](./CHANGELOG.md)** - version history.

---

## Crash Symbols

Both native SDKs ship with symbol files so frames inside Almedia code deobfuscate in the host's crash reporter:

- **iOS dSYMs** - bundled inside `AlmediaSDK.xcframework`. Xcode folds them into the app's `.xcarchive` automatically; an existing symbol-upload pipeline picks them up without any extra step.
- **Android mapping files** - two assets published on each GitHub Release, one per `.aar`:
  - `AlmediaSDK-android-sdk-mapping-<version>.txt`
  - `AlmediaSDK-android-bridge-mapping-<version>.txt`

  Download both and upload them to the crash reporter alongside the host app's own mapping file. They are not bundled in the package by design.

---

## License

See [LICENSE.md](./LICENSE.md).
