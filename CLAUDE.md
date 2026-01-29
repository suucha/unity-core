# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Suucha Application Development Kit for Unity (Suucha ADKU) is a Unity SDK/library that provides pre-built functionality for common mobile game features. It abstracts component APIs and uses dependency injection (Zenject) to allow seamless switching between third-party service providers.

**Key Architecture Principles:**
- Interface-based abstraction with pluggable implementations
- Dependency injection via Zenject (Extenject 9.2.0-stcf3)
- Async operations via UniTask (2.3.1)
- Interceptor pattern for event modification and parameter injection

## Package Structure

The main package is located at `Packages/com.suucha.unity.core/` with the following structure:

```
Runtime/
├── AdPlaying/          # Advertisement management (banner, interstitial, rewarded video)
├── Assets/             # Asset management (coins, cards, etc.)
├── Contexts/           # Core app context (Suucha.App entry point)
├── Ioc/                # Dependency injection container (Zenject-based)
├── LogEvents/         # Event tracking system with interceptors
├── Logging/            # Structured logging with auto class-tagging
├── Storages/          # Local storage abstraction
└── Utils/              # Utility classes

Editor/                  # Editor-only code
```

## Core Concepts

### Entry Point
- `Suucha.App` - Singleton entry point for all SDK functionality
- `SuuchaBase` - Base class for non-MonoBehaviour classes (provides Logger, Storage)
- `SuuchaMonoBehaviourBase` - Base class for MonoBehaviour classes
- `IAfterSuuchaInit` - Implement this interface to execute code after SDK initialization

### Initialization Pattern
Implement `IAfterSuuchaInit.Execute()` for configuration:
```csharp
public class AfterSuuchaInit : SuuchaBase, IAfterSuuchaInit
{
    public void Execute()
    {
        Suucha.App.SetLogLevel(LogLevel.Debug);
        Suucha.App.UseUnityLogger();
        // Configure third-party services
    }
}
```

### Logging System
- Automatic class name tagging: `[DEBUG] [ClassName] message`
- Methods: `Logger.LogDebug()`, `Logger.LogError()`, etc.
- Levels: Trace, Debug, Information, Warning, Error, Critical, None
- Set via: `Suucha.App.SetLogLevel(LogLevel.Debug)`

### Event Tracking (LogEvents)
Key interfaces and classes:
- `ILogEventReporter` - Third-party service implementation (AppsFlyer, Firebase, etc.)
- `ILogEventIntercept` - Event interceptors (can generate new events)
- `ILogEventParameterIntercept` - Parameter interceptors (modify/add parameters only)

Interceptor execution order is determined by the `Order` property (lower values execute first).

Built-in interceptors:
- `AppRunDurationEventParameterIntercept` - Adds app runtime duration to events
- `EventCounterIntercept` - Generates milestone events (e.g., spin_10 at 10th spin)

### Ad Playing System
Key interfaces:
- `IAdManager` - Ad platform implementation (Max, etc.)
- `IAdPlayingStrategy` - Ad loading policy (when to load, max limits)

Ad types supported:
- Rewarded Video - `HasRewardedVideo()`, `ShowRewardedVideo(placement)`
- Interstitial - `HasInterstitialVideo()`, `ShowInterstitialVideo(placement)`
- Banner - `ShowBanner(placement)`, `HideBanner(placement)`

Returns `AdRequestResults` enum: Successful, NotReady, MaxTimes, InvalidPlacement, SdkNotInitialized, Other

### Dependency Injection
Uses Zenject container with auto-registration:
- Singleton services
- Transient services
- Automatic interface-to-implementation binding

## Third-Party Integration Pattern

To add a new third-party service:
1. Implement the core interface (e.g., `ILogEventReporter`, `IAdManager`)
2. Create extension method in `Suucha` partial class for initialization
3. Create extension method for the reporter/manager to `Use()` (register with container)

Example pattern:
```csharp
// In Suucha partial class
public static MyService InitMyService(this Suucha suucha, string config)
{
    // Create and configure service
    return service;
}

// In service extension
public static void Use(this IMyService service)
{
    Suucha.App.AddService(service);
}
```

## Common Development Tasks

### Adding a New Event Reporter
1. Inherit from `LogEventReporterAbstract`
2. Implement `LogEventInternal(string name, Dictionary<string, string> eventParameters)`
3. Add extension method to `Suucha` class for initialization
4. Add `Use()` extension method to register with SDK

### Adding a New Ad Manager
1. Implement `IAdManager` interface
2. Handle all ad types: rewarded, interstitial, banner
3. Implement loading, showing, and callbacks
4. Register via `Suucha.App.EnableAdPlaying(adManager, adPlayingStrategy)`

### Adding Event Interceptors
- Use `ILogEventIntercept` for events that generate new events
- Use `ILogEventParameterIntercept` for parameter-only modifications
- Register via `Suucha.App.AddLogEventIntercept()` or `Suucha.App.AddLogEventParameterIntercept()`
- Enable for specific reporters via `reporter.EnableEventIntercept<T>()`

## Dependencies

- **Zenject** (com.svermeulen.extenject) 9.2.0-stcf3 - Dependency injection
- **UniTask** (com.cysharp.unitask) 2.3.1 - Async operations
- **Newtonsoft.Json** - JSON serialization (in Runtime/Utilities)

## Unity Configuration

Package Manager scoped registry required:
- Name: `npmjs`
- URL: `https://registry.npmjs.org`
- Scope: `com.suucha`

Package: `com.suucha.unity.core` version 1.0.0

Unity Version: 2019.3+

## Related Packages

Separate packages provide third-party implementations:
- `com.suucha.unity.appsflyer` - AppsFlyer integration
- `com.suucha.unity.firebase` - Firebase Analytics integration
- `com.suucha.unity.max` - Max ad network integration
- `com.suucha.unity.thinkingdata` - ThinkingData Analytics integration

These packages depend on `com.suucha.unity.core` and extend it with platform-specific implementations.
