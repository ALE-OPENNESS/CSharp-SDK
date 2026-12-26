# o2g-sdk

A C# SDK for the ALE International O2G (OmniPCX OpenTouch Gateway) platform, providing a comprehensive API for telephony, call control, management and contact center services.

## Requirements

- .NET 8 or later
- An OmniPCX Enterprise node connected to an O2G server
- An O2G API license appropriate for the services you intend to use
- A DNS entry for the O2G server. The server returns URLs that contain its own
  host name (FQDN), so the computer that runs the application must be able to
  resolve this name, even if `SetHost` is given an IP address

## Getting Started

New to .NET or O2G? Follow the [Getting Started guide](https://github.com/ALE-OPENNESS/CSharp-SDK/blob/main/GETTING_STARTED.md)
for a complete step-by-step walkthrough from installing the tools to your first login.

## Installation

The o2g C# SDK is available on [NuGet](https://www.nuget.org/packages/o2g-sdk).

```bash
dotnet add package o2g-sdk --version 2.1.0
```

Or add the following to your `.csproj` file:

```xml
<PackageReference Include="o2g-sdk" Version="2.1.0" />
```

## Quick Start

```csharp
using o2g;
using o2g.Types;

// 1. Create the application and configure the O2G server
O2G.Application app = new("MyApplication");
app.SetHost(new Host
{
    PrivateAddress = "192.168.1.100",
    PublicAddress  = "192.168.1.100"
});

// 2. Optionally set a custom monitoring policy
app.SetSessionMonitoringPolicy(new MyMonitoringPolicy());

// 3. Login — retries automatically if the server is not yet reachable
await app.LoginAsync("loginName", "password");

// 4. Subscribe to events
Subscription subscription = Subscription.Builder
    .AddTelephonyEvents(["*"])
    .AddRoutingEvents()
    .SetTimeout(10)
    .Build();

app.TelephonyService.CallCreated += (_, e) =>
    Console.WriteLine($"New call: {e.Event.CallRef}");

await app.SubscribeAsync(subscription);

// 5. Use a service
await app.TelephonyService.MakeCallAsync("1234", "5678");

// 6. Shutdown when done
await app.ShutdownAsync();
```

## What's New in 2.1.0

- O2G 2.8 features, such as putting a device in or out of service
- Directory search, supervised sessions and user events
- Call center real-time events and statistics files now work as documented

This version contains breaking changes. Read the [changelog](https://github.com/ALE-OPENNESS/CSharp-SDK/blob/main/CHANGELOG.md)
before upgrading.

## Server Configuration

Use `SetHost` to configure the O2G server topology. Three deployment
configurations are supported.

### Standalone server

```csharp
app.SetHost(new Host { PrivateAddress = "10.0.0.1" });
```

### Local HA (virtual IP)

Two O2G server instances sharing the same virtual IP address or URL.
Configure it exactly like a standalone server — the virtual IP routes
transparently to whichever node is active:

```csharp
app.SetHost(new Host { PrivateAddress = "vip.example.com" });
```

### Geographic HA (two distinct hosts)

Two O2G server instances at different locations with distinct IP addresses.
On primary failure, the SDK switches immediately to the secondary and stays
there permanently:

```csharp
app.SetHost(
    new Host { PrivateAddress = "10.0.0.1" },
    new Host { PrivateAddress = "10.0.0.2" });
```

A `Host` can be configured with both a private and a public address:

```csharp
new Host { PrivateAddress = "10.0.0.1", PublicAddress = "93.12.1.1" }
```

The SDK tries the private address first, then falls back to the public address.

## Session Monitoring and Recovery

The SDK automatically handles session failures and recovery. When the O2G
server crashes or becomes unreachable, the SDK:

1. Detects the failure via the chunk stream or keep-alive
2. Notifies the application via `OnSessionLost`
3. Retries the connection
4. Switches to the secondary server if geographic HA is configured
5. Re-subscribes to events after recovery
6. Notifies the application via `OnSessionRecovered`

### Custom monitoring policy

Extend `SessionMonitoringPolicy` to control SDK behaviour and receive
notifications:

```csharp
using o2g;

class MyMonitoringPolicy : SessionMonitoringPolicy
{
    public override void OnSessionLost(string reason)
    {
        Console.WriteLine($"Session lost ({reason}) — SDK is recovering...");
        // Update your UI to show a reconnecting indicator
    }

    public override void OnSessionRecovered()
    {
        Console.WriteLine("Session recovered — back online.");
        // Resume application activity
    }

    public override Behavior OnConnectFailure(Exception e)
    {
        Console.WriteLine($"Connection failed: {e.Message} — retrying in 10s...");
        return Behavior.RetryAfter(10_000);
    }
}
```

Set the policy before calling `LoginAsync`:

```csharp
app.SetSessionMonitoringPolicy(new MyMonitoringPolicy());
await app.LoginAsync("loginName", "password");
```

### Default behaviours

| Situation | Default behaviour |
|---|---|
| Initial connection fails | Retry after 5 seconds |
| Chunk network error | Abort → trigger recovery |
| Keep-alive network error | Abort → trigger recovery |
| Keep-alive rejected by server | Trigger recovery |
| Server switched to secondary | Permanent — never switches back |

### After a recovery

The SDK opens a new session and creates new service objects. Your event handlers
remain registered, but a service kept in a variable is still bound to the lost
session. Always read the service from the application:

```csharp
// Correct: always uses the current session
await app.TelephonyService.MakeCallAsync("1234", "5678");

// Incorrect: this object can't be used after a recovery
ITelephony telephony = app.TelephonyService;
```

## Event Subscription

### Chunk eventing (default)

The SDK opens an outgoing HTTPS connection to the O2G server and receives
events as a stream. No server-side endpoint is required from the application.

```csharp
Subscription subscription = Subscription.Builder
    .AddTelephonyEvents(["*"])
    .AddRoutingEvents()
    .SetTimeout(10)
    .Build();

await app.SubscribeAsync(subscription);
```

### Webhook eventing

The O2G server sends events via HTTP POST to a URL provided by the application.
The application must expose an HTTPS endpoint and implement the `IWebHook`
interface:

```csharp
using o2g;

class MyWebHook : IWebHook
{
    private IEventProcessor _processor;
    public string Url => "https://myapp.example.com/o2g/events";

    public void ConnectProcessor(IEventProcessor processor)
    {
        _processor = processor;
        // Start your HTTP server here and call _processor.Process(rawBody)
        // from your POST handler
    }
}

Subscription subscription = Subscription.Builder
    .AddMaintenanceEvents()
    .SetWebHook(new MyWebHook())
    .Build();

await app.SubscribeAsync(subscription);
```

The SDK provides no built-in HTTP server — the application is responsible
for exposing the endpoint. See the [samples](https://github.com/ALE-OPENNESS/CSharp-SDK/tree/main/samples) directory for a
complete working example using `HttpListener`. The sample listens on
`http://localhost:8080` to stay simple: this address only works for a test on
the same computer as the O2G server. In production, expose an HTTPS address that
the O2G server can reach.

## Services

| Service property | Description | License Required |
|---|---|---|
| `TelephonyService` | Call control, transfer, conference, recording | `TELEPHONY_ADVANCED` |
| `RoutingService` | Forward, overflow, Do Not Disturb | `TELEPHONY_ADVANCED` |
| `CommunicationLogService` | Communication history records | `TELEPHONY_ADVANCED` |
| `MessagingService` | Voicemail and mailbox management | `MESSAGING` |
| `DirectoryService` | Enterprise directory search | `TELEPHONY_ADVANCED` |
| `EventSummaryService` | Missed calls, voicemail counters | `TELEPHONY_ADVANCED` |
| `UsersService` | User profile and preferences | — |
| `CallCenterAgentService` | CCD agent state and skills | `CONTACTCENTER_AGENT` |
| `CallCenterPilotService` | CCD pilot monitoring | `CONTACTCENTER_SVCS` |
| `CallCenterRealtimeService` | Real-time ACD statistics | `CONTACTCENTER_SVCS` |
| `CallCenterStatisticsService` | Historical ACD statistics | `CONTACTCENTER_SVCS` |
| `CallCenterManagementService` | CCD pilot and calendar management | `CONTACTCENTER_SVCS` |
| `MaintenanceService` | System status and PBX health | — |
| `PbxManagementService` | PBX object model management | `MANAGEMENT` |
| `PhoneSetProgrammingService` | Phone device keys and settings | `PHONESETPROG` |
| `UserManagementService` | Administrator user management | — |
| `AnalyticsService` | Charging and incident data | `ANALYTICS` |

In CAPEX mode, the license server displays these licenses with the `ROXE_API_`
prefix, for example `ROXE_API_MESSAGING`. `TELEPHONY_ADVANCED` is displayed as
`ROXE_API_TEL_ADVANCED`.

`BasicMakeCallAsync`, `BasicAnswerCallAsync` and `BasicDropMeAsync` of
`TelephonyService` do not require any license.

In OPEX mode, the licenses are different:

| Services | OPEX license |
|---|---|
| Telephony, routing, communication log, directory, event summary, messaging, phone set programming, CCD agent | One `api-tel-f` per user |
| CCD pilot, real-time, statistics and management | 40 `api-tel-f` |
| PBX management | `api-management-f` |
| Analytics | None |

### Administrator sessions

These features require a login with administrator rights:

- `CallCenterPilotService` and `CallCenterRealtimeService`
- The subscription to the call center statistics events
- `AnalyticsService`, `PbxManagementService` and `UserManagementService`
- `MaintenanceService.GetSystemStatusAsync`

Read `app.IsAdmin` after the login to know the type of the session. An
administrator can also open a session on behalf of a user, by passing a
`SupervisedAccount` to `LoginAsync`.

## Error Handling

### Failed requests

Most service methods do not throw when the O2G server rejects a request. They
return `false`, or `null` when they return an object. Read the `LastError`
property of the service to get the reason:

```csharp
bool done = await app.TelephonyService.MakeCallAsync("1234", "5678");
if (!done)
{
    RestErrorInfo error = app.TelephonyService.LastError;
    Console.WriteLine($"Call failed: {error?.HttpStatus} {error?.HelpMessage}");
}
```

`LastError` describes the last request sent by this service, so read it
immediately after the call. It is `null` when the server gives no detail.
`CallCenterStatisticsService` does not provide this property.

### Exceptions

| Situation | Behaviour |
|---|---|
| Login or password rejected | `LoginAsync` throws `O2GAuthenticationException` |
| Server unreachable | `LoginAsync` retries every 5 seconds, without limit. It throws `O2GException` only if `OnConnectFailure` returns `Behavior.Abort()` |
| Subscription refused | `SubscribeAsync` throws `O2GException` |
| Service requiring another license or an administrator session | Reading the service property, for example `app.AnalyticsService`, throws `O2GException` |
| Service used before `LoginAsync` has completed | `NullReferenceException` |
| Network failure during a request | The service method throws, for example `HttpRequestException` |

```csharp
try
{
    await app.LoginAsync("loginName", "password");
}
catch (O2GAuthenticationException)
{
    Console.WriteLine("The login or the password is incorrect.");
}
catch (O2GException e)
{
    Console.WriteLine($"Unable to connect: {e.Message}");
}
```

## Examples

### Forward calls to voicemail when busy

```csharp
using o2g.Types.RoutingNS;

await app.RoutingService.ForwardOnVoiceMailAsync(Forward.ForwardCondition.Busy);
```

### Transfer a call

```csharp
// Supervised transfer
await app.TelephonyService.TransferAsync(activeCallRef, heldCallRef);

// Blind transfer
await app.TelephonyService.BlindTransferAsync(callRef, "12002");
```

### Monitor a CCD pilot

```csharp
app.CallCenterPilotService.PilotCallCreated += (_, e) =>
    Console.WriteLine($"New call on pilot: {e.Event.CallRef}");

Subscription subscription = Subscription.Builder
    .AddCallCenterPilotEvents(["60141"])
    .Build();

await app.SubscribeAsync(subscription);
await app.CallCenterPilotService.MonitorStartAsync("60141");
```

### Search the directory

```csharp
using o2g.Types.DirectoryNS;

var criteria = Criteria.Create(AttributeFilter.LastName, OperationFilter.BeginsWith, "doe");

// Return at most 50 contacts (the maximum is 100)
bool searching = await app.DirectoryService.SearchAsync(criteria, 50);
while (searching)
{
    SearchResult result = await app.DirectoryService.GetResultsAsync();
    switch (result?.ResultCode)
    {
        case SearchResult.Code.Ok:
            foreach (var item in result.ResultElements)
                foreach (var contact in item.Contacts)
                    Console.WriteLine($"{contact.FirstName} {contact.LastName}");
            break;

        case SearchResult.Code.Nok:
            // No result available yet
            await Task.Delay(500);
            break;

        default:
            // Finish, Timeout, or null in case of error
            searching = false;
            break;
    }
}
```

### Query communication log records

```csharp
using o2g.Types.CommunicationLogNS;

QueryFilter filter = new()
{
    After = new DateTime(2026, 1, 1),
    Before = new DateTime(2026, 1, 31),
    Options = Option.Unanswered
};

QueryResult result = await app.CommunicationLogService.GetComRecordsAsync(filter);
Console.WriteLine($"Total records: {result?.Count}");
```

### Manage a CCD agent

```csharp
// 12000 is the pro-ACD device, 30000 is the agent processing group
await app.CallCenterAgentService.LogonAsync("12000", "30000");
await app.CallCenterAgentService.SetReadyAsync();
```

### Configure geographic HA

```csharp
app.SetHost(
    new Host { PrivateAddress = "10.0.0.1" },
    new Host { PrivateAddress = "10.0.0.2" });

// The SDK switches permanently to the secondary host if the primary becomes
// unreachable. OnSessionLost / OnSessionRecovered in your policy are called.
```

## Logging

The SDK uses [NLog](https://nlog-project.org/) for internal logging.
Add an `NLog.config` file to your project to control verbosity:

```xml
<?xml version="1.0" encoding="utf-8" ?>
<nlog xmlns="http://www.nlog-project.org/schemas/NLog.xsd"
      xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">

  <targets>
    <target name="console" xsi:type="Console"
            layout="${time} [${level}] ${logger:shortName=true} — ${message} ${exception}" />
  </targets>

  <rules>
    <!-- SDK internal logging -->
    <logger name="o2g.Internal.*" minlevel="Info" writeTo="console" />

    <!-- Uncomment for detailed recovery and failover traces -->
    <!-- <logger name="o2g.Internal.SessionImpl" minlevel="Trace" writeTo="console" /> -->
    <!-- <logger name="o2g.Internal.Events.ChunkEventListener" minlevel="Trace" writeTo="console" /> -->

    <logger name="*" minlevel="Info" writeTo="console" />
  </rules>
</nlog>
```

## API Reference

The documentation of the classes and methods is included in the NuGet package.
Visual Studio and Visual Studio Code display it while you type.

- [O2G REST API Reference](https://api.dspp.al-enterprise.com/o2g/)

## Versioning

This SDK follows the O2G API version it targets:

- **Major**: O2G API major version (currently 2)
- **Minor**: incremented when the SDK targets a new O2G API version (0 for O2G 2.7.5, 1 for O2G 2.8)
- **Patch**: SDK release number 

For example, `2.1.x` targets O2G API version 2.8.

## License

Copyright 2026 ALE International

This project is licensed under the MIT License — see the [LICENSE](https://github.com/ALE-OPENNESS/CSharp-SDK/blob/main/LICENSE) file for details.
