/*
* Copyright 2026 ALE International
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

using FluentAssertions;
using o2g.Internal;
using o2g.Types;
using o2g.Utility;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace o2g.Tests.Services
{
    public class ApplicationTests
    {
        // A minimal O2G server, which closes the event channel as soon as it has sent one event
        private sealed class FakeO2G : IDisposable
        {
            private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
            private readonly X509Certificate2 _certificate;

            public ConcurrentQueue<(string Request, string Body)> Requests { get; } = new();
            public string Address { get; }

            public FakeO2G()
            {
                using RSA key = RSA.Create(2048);
                var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                using var certificate = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
                _certificate = new X509Certificate2(certificate.Export(X509ContentType.Pfx));

                _listener.Start();
                Address = "localhost:" + ((IPEndPoint)_listener.LocalEndpoint).Port;
                // Not on the synchronization context of the test, which is blocked while the channel is opened
                _ = Task.Run(AcceptAsync);
            }

            private async Task AcceptAsync()
            {
                try
                {
                    while (true)
                    {
                        _ = ServeAsync(await _listener.AcceptTcpClientAsync());
                    }
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
            }

            private async Task ServeAsync(TcpClient client)
            {
                using (client)
                using (var stream = new SslStream(client.GetStream()))
                {
                    await stream.AuthenticateAsServerAsync(_certificate);
                    var reader = new StreamReader(stream);
                    string[] request = (await reader.ReadLineAsync() ?? "").Split(' ');
                    int length = 0;
                    for (string? line = await reader.ReadLineAsync(); !string.IsNullOrEmpty(line); line = await reader.ReadLineAsync())
                    {
                        if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line[15..]);
                    }
                    char[] body = new char[length];
                    if (length > 0) await reader.ReadBlockAsync(body, 0, length);
                    Requests.Enqueue((request[0] + " " + request[1], new string(body)));

                    byte[] reply = Encoding.UTF8.GetBytes(Reply(request[1]));
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {reply.Length}\r\nConnection: close\r\n\r\n"));
                    await stream.WriteAsync(reply);
                }
            }

            private string Reply(string path)
            {
                string url = "https://" + Address;
                return path switch
                {
                    "/api/rest" => $$"""{"serverInfo":{},"versions":[{"id":"1.0","status":"CURRENT","publicUrl":"{{url}}/auth","internalUrl":"{{url}}/auth"}]}""",
                    "/auth" => $$"""{"publicUrl":"{{url}}/sessions","internalUrl":"{{url}}/sessions"}""",
                    "/sessions" => $$"""{"admin":true,"timeToLive":1800,"publicBaseUrl":"{{url}}","privateBaseUrl":"{{url}}","services":[{"serviceName":"Subscriptions","relativeUrl":"/subscriptions"},{"serviceName":"Directory","relativeUrl":"/directory"}]}""",
                    "/subscriptions" => $$"""{"subscriptionId":"s1","status":"ACCEPTED","publicPollingUrl":"{{url}}/chunk","privatePollingUrl":"{{url}}/chunk"}""",
                    "/chunk" => "{\"eventName\":\"OnChannelInformation\",\"text\":\"" + Address + "\"}\n",
                    _ => "{}"
                };
            }

            public void Dispose() => _listener.Stop();
        }

        private static O2G.Application NewApplication(FakeO2G server)
        {
            var application = new O2G.Application("tests");
            application.SetHost(new Host { PrivateAddress = server.Address });
            return application;
        }

        [Fact(Timeout = 60_000)]
        public async Task TwoApplications_AreIndependent_AndReopenTheirChannelWithADelay()
        {
            HttpClientBuilder.DisableSSValidation = true;
            try
            {
                using var server1 = new FakeO2G();
                using var server2 = new FakeO2G();
                var application1 = NewApplication(server1);
                var application2 = NewApplication(server2);
                var events1 = new ConcurrentQueue<string>();
                var events2 = new ConcurrentQueue<string>();
                application1.ChannelInformation += (_, e) => events1.Enqueue(e.Event.Text);
                application2.ChannelInformation += (_, e) => events2.Enqueue(e.Event.Text);

                await application1.LoginAsync("admin", "pwd", SupervisedAccount.WithPhoneNumber("1000"));
                await application2.LoginAsync("admin", "pwd");
                await application1.SubscribeAsync(Subscription.Builder.AddUserEvents().AddUserManagementEvents().Build());
                await application2.SubscribeAsync(Subscription.Builder.AddUserEvents(new[] { "jdoe" }).Build());
                await Task.Delay(1_500);

                application1.IsAdmin.Should().BeTrue();
                (await application1.DirectoryService.CancelAsync("jdoe")).Should().BeTrue();
                await application1.ShutdownAsync();
                await application2.ShutdownAsync();

                events1.Should().NotBeEmpty().And.OnlyContain(text => text == server1.Address);
                events2.Should().NotBeEmpty().And.OnlyContain(text => text == server2.Address);
                server1.Requests.Count(r => r.Request == "POST /chunk").Should().BeInRange(2, 3);

                string Body(FakeO2G server, string request) => server.Requests.First(r => r.Request == request).Body;
                Body(server1, "POST /sessions").Should().Be("{\"applicationName\":\"tests\",\"supervisedAccount\":{\"id\":\"1000\",\"type\":\"PHONE_NUMBER\"}}");
                Body(server2, "POST /sessions").Should().Be("{\"applicationName\":\"tests\"}");
                Body(server1, "POST /subscriptions").Should().Contain("{\"names\":[\"user\"]}").And.Contain("{\"ids\":[\"*\"],\"names\":[\"userManagement\"]}");
                Body(server2, "POST /subscriptions").Should().Contain("{\"ids\":[\"jdoe\"],\"names\":[\"user\"]}");
            }
            finally
            {
                HttpClientBuilder.DisableSSValidation = false;
            }
        }

        [Fact]
        public async Task KeepAlive_AfterANetworkFailure_IsSentAgainWithoutWaitingForAFullPeriod()
        {
            var sent = new List<DateTime>();
            var second = new TaskCompletionSource();
            var keepAlive = new KeepAlive(TimeSpan.FromSeconds(1), () =>
            {
                sent.Add(DateTime.UtcNow);
                if (sent.Count == 1) throw new HttpRequestException("network");
                second.TrySetResult();
                return Task.FromResult(true);
            }, new RetryPolicy(), _ => { });

            keepAlive.Start();
            await second.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await keepAlive.Cancel();

            (sent[1] - sent[0]).Should().BeLessThan(TimeSpan.FromMilliseconds(900));
        }

        private sealed class RetryPolicy : SessionMonitoringPolicy
        {
            public override Behavior OnKeepAliveFailure(Exception e) => Behavior.RetryAfter(50);
        }

        [Theory]
        [InlineData(1800, 1620)]
        [InlineData(0, 1)]
        public void KeepAlive_IsSentBeforeTheEndOfTheSession(int timeToLive, int seconds)
            => SessionImpl.GetKeepAliveInterval(timeToLive).Should().Be(TimeSpan.FromSeconds(seconds));
    }
}
