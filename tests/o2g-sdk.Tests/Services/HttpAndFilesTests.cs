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

using FluentAssertions;
using o2g.Internal;
using o2g.Internal.Events;
using o2g.Internal.Rest;
using o2g.Internal.Services;
using o2g.Internal.Utility;
using o2g.Tests.Helpers;
using o2g.Types;
using o2g.Types.CallCenterStatisticsNS;
using o2g.Types.CallCenterStatisticsNS.Scheduled;
using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;

namespace o2g.Tests.Services
{
    public class HttpAndFilesTests : ServiceTestBase
    {
        private sealed class RecordingPolicy : SessionMonitoringPolicy
        {
            public List<Exception> Errors { get; } = new();
            public override void OnEventException(Exception e) => Errors.Add(e);
        }

        private sealed class ContentHandler : HttpMessageHandler
        {
            public List<HttpRequestMessage> Requests { get; } = new();
            public Func<HttpRequestMessage, HttpResponseMessage> Reply { get; init; } = _ => new(HttpStatusCode.OK);

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests.Add(request);
                return Task.FromResult(Reply(request));
            }
        }

        private static string NewDirectory() => Directory.CreateTempSubdirectory("o2g-tests").FullName;

        #region URI

        [Theory]
        [InlineData("jdoe", "/api/jdoe")]
        [InlineData("a b", "/api/a%20b")]
        [InlineData("a/b?c#d", "/api/a%2Fb%3Fc%23d")]
        [InlineData("../users", "/api/..%2Fusers")]
        public void Append_EncodesEachValueAsOneSegment(string value, string expected)
            => BaseUri.Append(value).PathAndQuery.Should().Be(expected);

        [Theory]
        [InlineData(".")]
        [InlineData("..")]
        public void Append_RefusesDotSegments(string value)
            => FluentActions.Invoking(() => BaseUri.Append("users", value)).Should().Throw<ArgumentException>();

        [Fact]
        public void AppendHierarchical_KeepsSlashes()
        {
            BaseUri.AppendHierarchical("Subscriber/35 000").PathAndQuery.Should().Be("/api/Subscriber/35%20000");
            FluentActions.Invoking(() => BaseUri.AppendHierarchical("Subscriber/../x")).Should().Throw<ArgumentException>();
        }

        [Theory]
        [InlineData("http://o2g/api", "https://o2g/api")]
        [InlineData("http://o2g:80/api", "https://o2g/api")]
        [InlineData("http://o2g:8443/api", "https://o2g:8443/api")]
        [InlineData("https://o2g:8443/api", "https://o2g:8443/api")]
        [InlineData("HTTP://o2g/api", "https://o2g/api")]
        public void CreateHttps_AlwaysSecured(string url, string expected)
            => UriExtensions.CreateHttps(url).AbsoluteUri.Should().Be(expected);

        [Fact]
        public async Task HttpsOnlyHandler_RefusesHttp()
        {
            var inner = new ContentHandler();
            var client = new HttpClient(new HttpsOnlyHandler(inner));

            await client.Invoking(c => c.GetAsync("http://o2g/api")).Should().ThrowAsync<O2GException>();
            inner.Requests.Should().BeEmpty();

            await client.GetAsync("https://o2g/api");
            inner.Requests.Should().HaveCount(1);
        }

        #endregion

        #region Session

        [Fact]
        public async Task Authenticate_CredentialIsOnlyOnItsOwnRequest()
        {
            var handler = SetupHttpClient(("{}", HttpStatusCode.OK), ("{}", HttpStatusCode.OK));
            IAuthentication service = DependancyResolver.Resolve(new AuthenticationRest(BaseUri));

            await service.Authenticate(new Credential { Login = "u", Password = "p" });
            await DependancyResolver.Resolve(new UsersRest(BaseUri)).GetByLoginNameAsync("jdoe");

            handler.Requests[0].Headers.Authorization!.Scheme.Should().Be("Basic");
            handler.Requests[1].Headers.Authorization.Should().BeNull();
        }

        [Theory]
        [InlineData(HttpStatusCode.Unauthorized, true)]
        [InlineData(HttpStatusCode.Forbidden, true)]
        [InlineData(HttpStatusCode.ServiceUnavailable, false)]
        public async Task Authenticate_OnError_TellsIfCredentialsAreRejected(HttpStatusCode status, bool rejected)
        {
            SetupHttpClient("", status);
            IAuthentication service = DependancyResolver.Resolve(new AuthenticationRest(BaseUri));

            var e = await service.Invoking(s => s.Authenticate(new Credential { Login = "u", Password = "p" }))
                .Should().ThrowAsync<O2GAuthenticationException>();
            e.Which.IsCredentialsRejected.Should().Be(rejected);
        }

        [Fact]
        public async Task OpenSession_ApplicationNameIsEscaped()
        {
            SetupHttpClient("{}");
            ISessions service = DependancyResolver.Resolve(new SessionsRest(BaseUri));

            await service.Open("my \"app\"");

            await AssertRequest().JsonBody(j => j.AssertValue("$.applicationName", "my \"app\""));
        }

        [Theory]
        [InlineData(HttpStatusCode.NoContent, 1)]
        [InlineData(HttpStatusCode.BadRequest, 0)]
        public async Task ChangePassword_IsNotifiedOnlyOnSuccess(HttpStatusCode status, int expected)
        {
            SetupHttpClient("", status);
            var service = DependancyResolver.Resolve(new UsersRest(BaseUri));
            var calls = new List<string>();
            service.PasswordChanged = (login, password) => calls.Add(login + ":" + password);

            await service.ChangePasswordAsync("jdoe", "old", "new");

            calls.Should().HaveCount(expected).And.OnlyContain(c => c == "jdoe:new");
        }

        #endregion

        #region Traces

        [Fact]
        public void Trace_MasksConfidentialValues()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://o2g/api");
            request.Headers.Add("Authorization", "Basic c2VjcmV0");
            request.Headers.Add("Cookie", "id=secret");
            request.Headers.Add("Accept", "text/plain");

            string trace = RestTraceFilter.MaskHeaders(request.ToString());
            trace.Should().NotContain("c2VjcmV0").And.NotContain("secret").And.Contain("text/plain");

            string body = RestTraceFilter.MaskBody(
                "{\"callee\":\"3000\",\"pin\":\"1111\",\"list\":[{\"secretCode\":\"2222\",\"pINNumber\":\"3333\"}],\"newPassword\":\"4444\"}");
            body.Should().Contain("3000").And.NotContainAny("1111", "2222", "3333", "4444");

            RestTraceFilter.MaskBody("password=4444").Should().NotContain("4444");
            RestTraceFilter.MaskBody("").Should().BeEmpty();
        }

        #endregion

        #region Events

        [Theory]
        [InlineData("{\"eventName\":\"OnSomethingNew\"}")]
        [InlineData("{}")]
        [InlineData("null")]
        [InlineData("not json")]
        public void Event_Unreadable_IsReportedAndIgnored(string rawEvent)
        {
            var queue = new BlockingCollection<O2GEventDescriptor>();
            var policy = new RecordingPolicy();
            var processor = new WebHookEventProcessor(queue, policy);

            processor.Process(rawEvent);
            processor.Process("{\"eventName\":\"OnChannelInformation\",\"text\":\"hello\"}");

            policy.Errors.Should().HaveCount(1);
            queue.Should().HaveCount(1);
        }

        #endregion

        #region Files

        [Theory]
        [InlineData("message.wav", "message.wav")]
        [InlineData("../../message.wav", "message.wav")]
        [InlineData(@"..\..\message.wav", "message.wav")]
        [InlineData(@"C:\temp\message.wav", "message.wav")]
        [InlineData("message.wav:stream", "stream")]
        [InlineData("message.wav. ", "message.wav")]
        [InlineData("nul.wav", "_nul.wav")]
        [InlineData("..", null)]
        [InlineData("dir/", null)]
        [InlineData(null, null)]
        public void GetSafeFileName_KeepsTheLastPart(string? name, string? expected)
            => FileUtil.GetSafeFileName(name).Should().Be(expected);

        [Fact]
        public async Task SaveInDirectory_StaysInDirectoryAndDoesNotOverwrite()
        {
            string root = NewDirectory();
            string directory = Directory.CreateDirectory(Path.Combine(root, "downloads")).FullName;

            async Task<string> Save(string content)
            {
                var response = new HttpResponseMessage { Content = new StringContent(content) };
                response.Content.Headers.TryAddWithoutValidation("Content-Disposition", "attachment; filename=\"../message.wav\"");
                return await AbstractRESTService.SaveInDirectory(response, directory, "wav");
            }

            string first = await Save("one");
            string second = await Save("two");

            first.Should().Be(Path.Combine(directory, "message.wav"));
            second.Should().Be(Path.Combine(directory, "message (1).wav"));
            File.ReadAllText(first).Should().Be("one");
            File.ReadAllText(second).Should().Be("two");
            Directory.GetFiles(root).Should().BeEmpty();

            string unnamed = await AbstractRESTService.SaveInDirectory(new HttpResponseMessage { Content = new StringContent("x") }, directory, "wav");
            Path.GetExtension(unnamed).Should().Be(".wav");
            Directory.Delete(root, true);
        }

        private static byte[] Zip(string entryName)
        {
            var stream = new MemoryStream();
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                using var entry = archive.CreateEntry(entryName).Open();
                entry.Write(Encoding.UTF8.GetBytes("data"));
            }
            return stream.ToArray();
        }

        [Theory]
        [InlineData("https://fake-o2g/report", "report.csv", 2, true)]
        [InlineData("http://fake-o2g/report", "report.csv", 2, true)]
        [InlineData("https://public-o2g/report", "report.csv", 2, true)]
        [InlineData("https://other/report", "report.csv", 1, false)]
        [InlineData("https://fake-o2g/report", "report.exe", 2, false)]
        public async Task StatisticsReport_OnlyFromTheServer(string url, string entryName, int requests, bool saved)
        {
            SetupHttpClient("{}");
            DependancyResolver.Reset();
            DependancyResolver.RegisterService(EventHandlers);
            var handler = new ContentHandler { Reply = r => new(HttpStatusCode.OK)
                { Content = r.RequestUri!.AbsolutePath == "/report" ? new ByteArrayContent(Zip(entryName)) : new StringContent("{}") } };
            DependancyResolver.RegisterService(new HttpClient(handler));
            var service = DependancyResolver.Resolve(new CallCenterStatisticsRest(new Uri("https://fake-o2g/api/acdstatistics")));
            service.TrustedHosts = new HashSet<string> { "public-o2g" };
            string directory = NewDirectory();

            var task = service.GetDayFileDataAsync(new StatsContext { Id = "c", RequesterId = "r" }, false,
                new DateTime(2024, 1, 15), null, StatsFormat.CSV, directory);
            EventHandlers.Throw(new O2GEventDescriptor(
                new OnAcdStatsProgressEvent { EventName = "OnAcdStatsProgress", Step = AcdProgressStep.FORMATED, FullResPath = url }, null, null));
            string path = await task;

            handler.Requests.Should().HaveCount(requests).And.OnlyContain(r => r.RequestUri!.Scheme == "https");
            Directory.GetFiles(directory).Should().HaveCount(saved ? 1 : 0);
            (path != null).Should().Be(saved);
            Directory.Delete(directory, true);
        }

        #endregion
    }
}
