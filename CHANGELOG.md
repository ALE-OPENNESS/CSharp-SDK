# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
The version numbers follow the O2G API version, as described in the
[Versioning](README.md#versioning) section of the README.

## [2.1.0] - 2026-12-26

First release targeting O2G 2.8. Applications must be recompiled with this version, even if they are not concerned by the breaking changes below.

### Added

- `ITelephony.PutDeviceInServiceAsync()` and `ITelephony.PutDeviceOutOfServiceAsync()`. Requires O2G 2.8.
- `ITelephony.MakePilotOrRSIConsultationCallAsync()` initiates a consultation call to a CCD pilot or an RSI point with an explicit transfer mode, given by the new `PilotTransferMode` enum. Choosing the transfer mode requires O2G 2.8.
- `ITelephony.AttachDataAsync()` accepts a `CallProfile`. The correlator data may be `null` when only a call profile is attached. Requires O2G 2.8.
- `ITelephony.MakeCallAsync()` accepts a `secretIdentity` parameter, which asks the public network to hide the calling identity of an external call. It must be used together with `callingNumber`; the O2G server ignores it otherwise.
- `PartyInfo.ParticipantType.TypeOfExternalNumber` indicates whether an external number is national or international. Requires O2G 2.8.
- `PbxStatus.CtiSecuredLink`, `PbxStatus.AfeConnectionStatus` and `PbxStatus.AfeRtiStatus`. Requires O2G 2.8.
- `ICallCenterRealtime.AgentPOSRtiChanged` event, with the time spent by a CCD agent in each phone state. Requires O2G 2.8.
- `O2G.Application.DirectoryService` gives access to the directory search.
- `O2G.Application.LoginAsync()` accepts a `SupervisedAccount`, for an administrator who opens a session on behalf of a user.
- `O2G.Application.IsAdmin` indicates whether the session has been opened by an administrator.
- `AddCallCenterRealtimeEvents()`, `AddCallCenterStatisticsEvents()`, `AddUserEvents()` and `AddUserManagementEvents()` in the subscription builder.
- `ICallCenterStatistics.UpdateContextAsync()` updates the label, the description and the filter of a statistics context.
- `ICallCenterManagement.GetPilotAsync()` accepts a `PilotTransferQueryParameters`.
- `IUsers.GetLoginsAsync()` accepts an `onlyWithExtLogin` parameter.
- `ComRecord.ConversationDate`, `ComRecord.HoldDuration`, `ComRecord.TransferredBy` and `ComRecord.CorrelatorData`.
- `CallCapabilities.RedirectToDVA`, `IntrusionMode.Stop`, `Cause.NetworkNotObtainable` and `Cause.NotAnswered`.
- `AgentPhoneState.Email`, `AgentPhoneState.Campaign`, `AgentPhoneState.Chat` and `AgentPhoneState.Callback`.
- `Type` in the attributes of the agents, queues and processing groups that can be monitored in real time.
- "Error Handling", "After a recovery" and "Administrator sessions" sections in the README, and the OPEX licenses.

### Changed

- **Breaking:** the second parameter of `ITelephony.UnParkAsync()` is now `unParkFrom`, the phone number of the device where the call is parked, instead of a call reference. It is optional: `UnParkAsync(deviceId)` retrieves the call parked on the device itself. Both are strings, so the compiler does not report an outdated call.
- **Breaking:** `LogonDate`, `StateDate` and `PhoneStateDate` of `OnAgentRtiChangedEvent` are now `DateTime?` instead of `int`.
- **Breaking:** `ICallCenterStatistics.GetDayFileDataAsync()` and `ICallCenterStatistics.GetDaysFileDataAsync()` throw an `O2GException` if the subscription does not contain the statistics events. Use `AddCallCenterStatisticsEvents()`.
- **Breaking:** `IMessaging.GetVoiceMessagesAsync()` returns `null` in case of error, as documented, instead of throwing an exception.
- **Breaking** for the classes that implement `ITelephony`, `IUsers`, `ICallCenterManagement`, `ICallCenterRealtime` or `ICallCenterStatistics` themselves, for example in tests: these interfaces have new members.
- The recovery of a session stops when the O2G server rejects the login or the password. `OnSessionLost()` is then called a last time, and the application must log in again.

### Fixed

- The call center real-time service can now be used: the filters are sent to the O2G server, the events are received, and their fields are filled.
- The statistics requested as a file are now retrieved. A request in progress when the session is closed or lost ends with `null` instead of never completing.
- An unknown or unreadable event no longer stops the reception of the following ones. It is reported to `SessionMonitoringPolicy.OnEventException()`.
- The keep-alive is sent before the session expires, and a timeout is handled like any other network error.
- The SDK waits one second before it reopens an event channel closed by the O2G server.
- Several `O2G.Application` objects can be used in the same program.
- The correlator data received in the telephony events are decoded.
- `HuntingGroupStatus.LoggedOn`, `OperatorState.Withdraw` and `Incident.Equipment` give the value sent by the server.
- `Criteria.Or()` searches the directory with "or". It used to combine the criteria with "and".
- `ICommunicationLog`: the dates of a `QueryFilter` are sent in UTC, in the format expected by the O2G server.
- `IPbxManagement.DeleteObjectAsync()` takes the `forceDelete` parameter into account.
- `IUserManagement.GetLoginAsync()` sends a valid request to find a user by device number.
- `IUsers.GetLoginsAsync()` and `IUserManagement.GetLoginsAsync()` separate the node ids with a comma, as documented by O2G, instead of a semicolon. Only requests with several nodes are affected.
- `IMessaging.DeleteVoiceMessagesAsync()` separates the message ids with a comma, as documented by O2G, instead of a semicolon. Only requests with several messages are affected.
- `O2G.SdkVersion` returns the version of the SDK. It used to return an O2G version.
- Documentation: 11 examples that did not compile, the license names, the events of each subscription, and when to set `HttpClientBuilder.DisableSSValidation`. Comments that contradicted the behaviour (`ComRecord.Acknowledged`, `Participant.Undroppable`, `PbxStatus`, `Behavior.Abort()`), copy-paste errors, typos and missing comments are also fixed.
- The documentation and IntelliSense no longer show the RSI and recording (OXR) types: the SDK does not give access to these services. The types are still public.

### Security

- Security and robustness improvements. Upgrading is recommended for all users.

## [2.0.1] - 2026-05-10

### Added

- `User.EmailAddress`.

## [2.0.0] - 2026-04-18

First release that follows the O2G API version numbers. It targets O2G 2.7.5.

### Added

- `SessionMonitoringPolicy` controls the behaviour of the SDK when a connection fails, and notifies the application when the session is lost or recovered.
- Automatic recovery of the session and of its subscription, with a permanent switch to the secondary server in a geographic high availability configuration.
- `OnServerStart`, `OnLicenseExpiration`, PBX link and remote server link maintenance events.
- Webhook eventing, with `IWebHook` and `IEventProcessor`.
- `ICallCenterManagement` and `ICallCenterStatistics` services.
- README, Getting Started guide and sample application.

## Earlier versions

The changes made before 2.0.0 are not listed here. See the
[commit history](https://github.com/ALE-OPENNESS/CSharp-SDK/commits/main).
