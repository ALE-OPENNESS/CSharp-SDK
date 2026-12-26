/*
* Copyright 2021 ALE International
*
* Permission is hereby granted, free of charge, to any person obtaining a copy of this 
* software and associated documentation files (the "Software"), to deal in the Software 
* without restriction, including without limitation the rights to use, copy, modify, merge, 
* publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons 
* to whom the Software is furnished to do so, subject to the following conditions:
* 
* The above copyright notice and this permission notice shall be included in all copies or 
* substantial portions of the Software.
* 
* THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING 
* BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND 
* NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, 
* DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, 
* OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using o2g.Events;
using o2g.Events.Common;
using o2g.Internal;
using o2g.Internal.Events;
using o2g.Internal.Utility;
using o2g.Types;
using o2g.Utility;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace o2g
{
    /// <summary>
    /// <c>O2G</c> is the entry point of the SDK. It gives the version of the API and of the SDK, and contains the <see cref="Application"/> class.
    /// </summary>
    /// <remarks>
    /// An application creates one <see cref="Application"/> object for each session it opens on an O2G server.
    /// </remarks>
    /// <example>
    /// <code>
    ///     // Create an application
    ///     O2G.Application myApp = new("MyApplication");
    ///     
    ///     // Set the O2G host
    ///     myApp.SetHost(new()
    ///     {
    ///         PrivateAddress = "o2g-vl30.aledspprivate.com",
    ///         PublicAddress = "o2g-vl30.aledsppublic.com"
    ///     });
    /// </code>
    /// </example>
    public class O2G
    {
        static O2G()
        {
            ApiVersion = "1.0";
            SdkVersion = "2.1.0";
        }

        /// <summary>
        /// Represents the API version. By default this value is <c>"1.0"</c>. 
        /// </summary>
        /// <value>
        /// A <see langword="string"/> value that represents the O2G API version.
        /// </value>
        /// <remarks>
        /// This value can be changed at startup to specify using another version of the REST API. 
        /// </remarks>
        public static string ApiVersion { get; set; }


        /// <summary>
        /// Return the version of this sdk.
        /// </summary>
        /// <value>
        /// A <see langword="string"/> value that represents the SDK version.
        /// </value>
        public static string SdkVersion { get; private set; }


        /// <summary>
        /// Class Application represents an O2G application.
        /// <para>
        /// A typical O2G application is built by creating an O2G.Application instance and then 
        /// call the <see cref="o2g.O2G.Application.LoginAsync(string, string)"/> method.
        /// Then, if required, the application subscribes a set of events.
        /// </para>
        /// </summary>
        /// <remarks>
        /// <para>
        /// The services are available only after <see cref="LoginAsync(string, string)"/> has completed.
        /// Reading a service property that requires another license or an administrator session throws an <see cref="O2GException"/>.
        /// </para>
        /// <para>
        /// Most service methods return <see langword="false"/> or <see langword="null"/> when the O2G server rejects the request.
        /// The reason is given by the <see cref="o2g.Internal.Services.IService.LastError"/> property of the service, to be read immediately after the call.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        ///     
        ///     O2G.Application myApplication = new("ApplicationName");
        ///     myApplication.SetHost(new() { PrivateAddress = "o2g.example.com" });
        ///     
        ///     try
        ///     {
        ///         await myApplication.LoginAsync(myLoginName, myPassword);
        ///         
        ///         // Create subscription
        ///         Subscription subscription = Subscription.Builder
        ///                                         .AddRoutingEvents()         // Add routing service events
        ///                                         .AddTelephonyEvents()       // Add telephony service events
        ///                                         .AddEventSummaryEvents()    // Add event summary events
        ///                                         .Build();                   // Build the subscription
        ///         
        ///         // Add an event handler on the ChannelInformation event.
        ///         myApplication.ChannelInformation += async (source, ev) =>
        ///         {
        ///             // Called when the event channel is established
        ///             Console.WriteLine("Eventing channel is established.");
        ///             
        ///             // Use the routing service
        ///             IRouting routingService = myApplication.RoutingService;
        ///             await routingService.ForwardOnVoiceMailAsync(Forward.ForwardCondition.Immediate);
        ///             
        ///             ...
        ///         };
        /// 
        ///         // Subscribe to events using the built subscription
        ///         await myApplication.SubscribeAsync(subscription);
        ///         
        ///         ...
        ///     }
        ///     catch (O2GAuthenticationException)
        ///     {
        ///         Console.WriteLine("Unable to authenticate the user.");
        ///     }
        /// 
        /// </code>
        /// </example>
        public class Application
        {
            private static readonly NLog.Logger logger = NLog.LogManager.GetCurrentClassLogger();

            /// <summary>
            /// Occurs when the event channel has been established.
            /// </summary>
            public event EventHandler<O2GEventArgs<OnChannelInformationEvent>> ChannelInformation
            {
                add => _eventHandlers.ChannelInformation += value;
                remove => _eventHandlers.ChannelInformation -= value;
            }

            // Minimum delay between two attempts to recover the session, when the server answers
            private const int MinRecoveryDelayMs = 1_000;

            private sealed class ConnectionAbortedException : O2GException
            {
                public ConnectionAbortedException() : base("Unable to connect: aborted by monitoring policy") { }
            }

            private HostManager _hostManager = null;

            private SessionImpl _session = null;
            private readonly EventHandlers _eventHandlers = new();
            private readonly DependancyResolver _resolver = new();

            private SessionMonitoringPolicy _monitoringPolicy = new DefaultSessionMonitoringPolicy();
            private string _loginName;
            private string _password;
            private SupervisedAccount _supervisedAccount;
            private Subscription _subscription;
            private Host _activeHost;
            private readonly CancellationTokenSource _shutdownCts = new();
            private Task _recoveryLoopTask = Task.CompletedTask;

            /// <summary>
            /// Return the application name.
            /// </summary>
            /// <value>
            /// A <see langword="string"/> value that represents the application name.
            /// </value>
            /// <remarks>
            /// The application name is given when the <see cref="O2G.Application"/> is created. It is used for statistics on the O2G server.
            /// </remarks>
            public string ApplicationName { get; init; }

            /// <summary>
            /// Return the account corresponding to the connected user
            /// </summary>
            public IAccount Account => _session.Account;

            /// <summary>
            /// Return whether the session has been opened by an administrator.
            /// </summary>
            /// <value>
            /// <see langword="true"/> if the session is an administrator session; <see langword="false"/> otherwise.
            /// </value>
            public bool IsAdmin => _session.Admin;

            /// <summary>
            /// Create a new O2G application with the specified name.
            /// </summary>
            /// <param name="applicationName">The applicationName is an identifier for logging and statistic purpose</param>
            public Application(string applicationName)
            {
                ApplicationName = applicationName;
                _resolver.RegisterService(HttpClientBuilder.Build());
                _resolver.RegisterService(_eventHandlers);
            }

            /// <summary>
            /// Set the O2G <see cref="Host"/> on which the application wants to connect to.
            /// </summary>
            /// <param name="host1">The main O2G <see cref="Host">Host</see></param>
            /// <param name="host2">The secondary O2G <see cref="Host">Host</see></param>
            public void SetHost(Host host1, Host host2 = null)
            {
                _hostManager = new HostManager(host1, host2);
            }

            /// <summary>
            /// Overrides the default session monitoring policy.
            /// </summary>
            /// <param name="policy">The policy to use. Must not be <see langword="null"/>.</param>
            /// <remarks>
            /// Call this before <see cref="LoginAsync(string, string)"/> so the policy is active for the initial
            /// connection attempt and all subsequent recovery attempts.
            /// If not called, the built-in default policy is used.
            /// </remarks>
            public void SetSessionMonitoringPolicy(SessionMonitoringPolicy policy)
                => _monitoringPolicy = policy ?? throw new ArgumentNullException(nameof(policy));

            /// <summary>
            /// Connect the application to the O2G service endpoint, using the specified login and password to authenticate the user.
            /// </summary>
            /// <param name="loginName">The user login name</param>
            /// <param name="password">The user password</param>
            /// <remarks>
            /// <para>
            /// <see cref="SetHost(Host, Host)"/> must be called before this method.
            /// </para>
            /// <para>
            /// When the O2G server is unreachable, <see cref="SessionMonitoringPolicy.OnConnectFailure(Exception)"/> is called. The default policy
            /// tries again every 5 seconds without limit, so this method does not return until the server is reachable. To stop, set a policy that returns
            /// <c>Behavior.Abort()</c> with <see cref="SetSessionMonitoringPolicy(SessionMonitoringPolicy)"/>.
            /// </para>
            /// </remarks>
            /// <exception cref="O2GAuthenticationException">The authentication has been rejected, for example because the login or the password is incorrect.</exception>
            /// <exception cref="O2GException">The connection has been aborted by the session monitoring policy.</exception>
            public Task LoginAsync(string loginName, string password) => LoginAsync(loginName, password, null);

            /// <summary>
            /// Connect the application to the O2G service endpoint on behalf of another user, using the login and the password of an administrator.
            /// </summary>
            /// <param name="loginName">The administrator login name</param>
            /// <param name="password">The administrator password</param>
            /// <param name="supervisedAccount">
            /// The user on behalf of whom the session is opened; <see langword="null"/> to open a session for <paramref name="loginName"/>.
            /// </param>
            public async Task LoginAsync(string loginName, string password, SupervisedAccount supervisedAccount)
            {
                _supervisedAccount = supervisedAccount;
                _loginName = loginName;
                _password = password;
                _activeHost = null;

                ServiceEndPoint serviceEndPoint = await Connect(_shutdownCts.Token);
                _session = await OpenSession(serviceEndPoint);

                _recoveryLoopTask = RecoveryLoopAsync(_shutdownCts.Token);
            }

            /// <summary>
            /// Subscribe to events from the O2G server. The requested events are specified using a <see cref="Subscription"/> object.
            /// </summary>
            /// <param name="subscription">The <see cref="Subscription"/> describing the events to receive.</param>
            /// <exception cref="O2GException">The subscription has been refused by the O2G server.</exception>
            public async Task SubscribeAsync(Subscription subscription)
            {
                _subscription = subscription;
                await _session.ListenEvents(subscription);
            }

            /// <summary>
            /// Terminate the application. Dispose all used resources.
            /// </summary>
            public async Task ShutdownAsync()
            {
                _shutdownCts.Cancel();
                try { await _recoveryLoopTask; } catch { }

                if (_session != null)
                {
                    await _session.Close();
                }
            }

            // Recovery loop — runs in background after LoginAsync, restores session after loss.
            private async Task RecoveryLoopAsync(CancellationToken ct)
            {
                while (!ct.IsCancellationRequested)
                {
                    string reason;
                    try
                    {
                        reason = await _session.WaitForLossAsync().WaitAsync(ct);
                    }
                    catch (OperationCanceledException)
                    {
                        return; // shutdown requested
                    }

                    _monitoringPolicy.OnSessionLost(reason);

                    try { await _session.CloseLocalAsync(); }
                    catch (Exception e) { logger.Error(e, "Error closing local session state during recovery"); }

                    if (!await RecoverSessionAsync(ct))
                    {
                        return;
                    }
                }
            }

            // Reopens the session. Returns false when the recovery is over: shutdown requested,
            // credentials rejected or recovery aborted by the policy.
            private async Task<bool> RecoverSessionAsync(CancellationToken ct)
            {
                while (true)
                {
                    SessionImpl newSession = null;
                    try
                    {
                        // Connect() handles its own retries via policy callbacks
                        ServiceEndPoint serviceEndPoint = await Connect(ct);
                        newSession = await OpenSession(serviceEndPoint);
                        _session = newSession;

                        if (_subscription != null)
                            await newSession.ListenEvents(_subscription);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        return false;
                    }
                    catch (ConnectionAbortedException)
                    {
                        _monitoringPolicy.OnSessionLost("recovery aborted by monitoring policy");
                        return false;
                    }
                    catch (O2GAuthenticationException e) when (e.IsCredentialsRejected)
                    {
                        // Trying again with the same credentials is useless and may lock the account
                        logger.Error("Session recovery stopped: credentials rejected by server");
                        _monitoringPolicy.OnSessionLost("credentials rejected by server");
                        return false;
                    }
                    catch (Exception e)
                    {
                        logger.Error(e, "Session recovery failed");
                        if (newSession != null)
                        {
                            await DiscardSession(newSession);
                        }

                        var behavior = _monitoringPolicy.OnConnectFailure(e);
                        if (behavior.IsAbort)
                        {
                            _monitoringPolicy.OnSessionLost("recovery aborted by monitoring policy");
                            return false;
                        }

                        try { await Task.Delay(Math.Max(behavior.DelayMs, MinRecoveryDelayMs), ct); }
                        catch (OperationCanceledException) { return false; }
                        continue;
                    }

                    _monitoringPolicy.OnSessionRecovered();
                    return true;
                }
            }

            private async Task<SessionImpl> OpenSession(ServiceEndPoint serviceEndPoint)
            {
                SessionImpl session = (SessionImpl)await serviceEndPoint.OpenSession(
                    new() { Login = _loginName, Password = _password }, ApplicationName, _monitoringPolicy, _supervisedAccount);

                // Keep the password up to date, it is used to recover the session
                session.PasswordChanged = (loginName, newPassword) =>
                {
                    // In a supervised session, the login of the session may be the one of the supervised user
                    if (string.Equals(loginName, _loginName, StringComparison.OrdinalIgnoreCase) ||
                        (_supervisedAccount == null && string.Equals(loginName, session.LoginName, StringComparison.OrdinalIgnoreCase)))
                    {
                        _password = newPassword;
                    }
                };
                return session;
            }

            // Closes a session that has been opened, but can't be used
            private static async Task DiscardSession(SessionImpl session)
            {
                try
                {
                    await session.Close();
                }
                catch (Exception e)
                {
                    logger.Debug(e, "Unable to close the session on the server");
                    try { await session.CloseLocalAsync(); }
                    catch (Exception e2) { logger.Error(e2, "Error closing local session state during recovery"); }
                }
            }

            // Connect to the server, trying both hosts and calling OnConnectFailure on each full failure.
            // On geographic HA, permanently switches to the secondary host once the primary fails.
            private async Task<ServiceEndPointImpl> Connect(CancellationToken ct)
            {
                for (;;)
                {
                    Host hostToTry = _activeHost ?? _hostManager.Host1;
                    Exception lastException;

                    try
                    {
                        ServiceFactory serviceFactory = new(ApiVersion, _resolver);
                        ServerInfo serverInfo = await serviceFactory.Bootstrap(hostToTry);
                        _activeHost = hostToTry;
                        return new ServiceEndPointImpl(serviceFactory, serverInfo);
                    }
                    catch (Exception e)
                    {
                        logger.Error("Unable to connect on {address}", hostToTry);
                        lastException = e;
                    }

                    // On first failure with Host1 configured, try Host2 (geographic HA)
                    if (_hostManager.Host2 != null && ReferenceEquals(hostToTry, _hostManager.Host1))
                    {
                        try
                        {
                            ServiceFactory serviceFactory = new(ApiVersion, _resolver);
                            ServerInfo serverInfo = await serviceFactory.Bootstrap(_hostManager.Host2);
                            logger.Info("Permanently switched to secondary host {address}", _hostManager.Host2);
                            _activeHost = _hostManager.Host2;
                            return new ServiceEndPointImpl(serviceFactory, serverInfo);
                        }
                        catch (Exception e2)
                        {
                            logger.Error("Unable to connect on secondary host {address}", _hostManager.Host2);
                            lastException = e2;
                        }
                    }

                    var behavior = _monitoringPolicy.OnConnectFailure(lastException);
                    if (behavior.IsAbort)
                    {
                        logger.Error("Connection aborted by monitoring policy");
                        throw new ConnectionAbortedException();
                    }

                    ct.ThrowIfCancellationRequested();

                    if (behavior.DelayMs > 0)
                        await Task.Delay(behavior.DelayMs, ct);
                }
            }

            /// <summary>
            /// Return the maintenance service.
            /// </summary>
            /// <value>
            /// An <see cref="IMaintenance"/> object that provides maintenance services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IMaintenance MaintenanceService => _session.MaintenanceService;

            /// <summary>
            /// Return the routing service.
            /// </summary>
            /// <value>
            /// An <see cref="IRouting"/> object that provides routing services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IRouting RoutingService => _session.RoutingService;

            /// <summary>
            /// Return the telephony service.
            /// </summary>
            /// <value>
            /// An <see cref="ITelephony"/> object that provides telephony services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public ITelephony TelephonyService => _session.TelephonyService;

            /// <summary>
            /// Return the event summary service.
            /// </summary>
            /// <value>
            /// An <see cref="IEventSummary"/> object that provides event summary services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IEventSummary EventSummaryService => _session.EventSummaryService;

            /*
            /// <summary>
            /// Return the cal center rsi service.
            /// </summary>
            /// <value>
            /// An <see cref="ICallCenterRsi"/> object that provides call center rsi services.
            /// </value>
            public ICallCenterRsi CallCenterRsiService => _session.CallCenterRsiService;
            */

            /// <summary>
            /// Return the messaging service.
            /// </summary>
            /// <value>
            /// An <see cref="IMessaging"/> object that provides messaging services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IMessaging MessagingService => _session.MessagingService;

            /// <summary>
            /// Return the users service.
            /// </summary>
            /// <value>
            /// An <see cref="IUsers"/> object that provides users services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IUsers UsersService => _session.UsersService;

            /// <summary>
            /// Return the directory service.
            /// </summary>
            /// <value>
            /// An <see cref="IDirectory"/> object that provides directory services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: missing license or right.</exception>
            public IDirectory DirectoryService => _session.DirectoryService;

            /// <summary>
            /// Return the pbx management service.
            /// </summary>
            /// <value>
            /// An <see cref="IPbxManagement"/> object that provides pbx management services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IPbxManagement PbxManagementService => _session.PbxManagementService;

            /// <summary>
            /// Return the analytics service.
            /// </summary>
            /// <value>
            /// An <see cref="IAnalytics"/> object that provides analytics services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IAnalytics AnalyticsService => _session.AnalyticsService;

            /// <summary>
            /// Return the communication log service.
            /// </summary>
            /// <value>
            /// An <see cref="ICommunicationLog"/> object that provides communication log services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public ICommunicationLog CommunicationLogService => _session.CommunicationLogService;

            /// <summary>
            /// Return the phone set programming service.
            /// </summary>
            /// <value>
            /// An <see cref="IPhoneSetProgramming"/> object that provides phone set programming services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IPhoneSetProgramming PhoneSetProgrammingService => _session.PhoneSetProgrammingService;

            /// <summary>
            /// Return the call center agent service.
            /// </summary>
            /// <value>
            /// An <see cref="ICallCenterAgent"/> object that provides call center agent services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public ICallCenterAgent CallCenterAgentService => _session.CallCenterAgentService;

            /// <summary>
            /// Return the call center pilot service.
            /// </summary>
            /// <value>
            /// An <see cref="ICallCenterPilot"/> object that provides call center pilot services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public ICallCenterPilot CallCenterPilotService => _session.CallCenterPilotService;

            /// <summary>
            /// Return the call center management service.
            /// </summary>
            /// <value>
            /// An <see cref="ICallCenterManagement"/> object that provides call center management services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public ICallCenterManagement CallCenterManagementService => _session.CallCenterManagementService;

            /// <summary>
            /// Return the call center realtime service.
            /// </summary>
            /// <value>
            /// An <see cref="ICallCenterRealtime"/> object that provides call center real time services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public ICallCenterRealtime CallCenterRealtimeService => _session.CallCenterRealtimeService;

            /// <summary>
            /// Return the user management service.
            /// </summary>
            /// <value>
            /// An <see cref="IUserManagement"/> object that provides user management services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public IUserManagement UserManagementService => _session.UserManagementService;

            /// <summary>
            /// Return the call center statistics service.
            /// </summary>
            /// <value>
            /// An <see cref="ICallCenterStatistics"/> object that provides call center statistics services.
            /// </value>
            /// <exception cref="O2GException">The service is not available for this session: it requires another license or an administrator session.</exception>
            public ICallCenterStatistics CallCenterStatisticsService => _session.CallCenterStatisticsService;

            /*
             * RECORDING IS NOT AVAILABLE
            /// <summary>
            /// Return the recording service.
            /// </summary>
            /// <value>
            /// A <see cref="IRecording"/> object that provides recording services.
            /// </value>
            public IRecording RecordingService => _session.RecordingService;
            */
        }
    }
}
