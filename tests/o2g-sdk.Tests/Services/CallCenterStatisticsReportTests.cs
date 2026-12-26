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
using o2g.Internal.Events;
using o2g.Internal.Rest;
using o2g.Internal.Utility;
using o2g.Tests.Helpers;
using o2g.Types.CallCenterStatisticsNS;
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace o2g.Tests.Services
{
    public class CallCenterStatisticsReportTests : ServiceTestBase
    {
        private CallCenterStatisticsRest Statistics() =>
            DependancyResolver.Resolve(new CallCenterStatisticsRest(new Uri("https://fake-o2g:8443/api/acdstatistics")));

        private static Task<string> GetReport(CallCenterStatisticsRest service, StatsFormat format = StatsFormat.CSV, string? directory = null) =>
            service.GetDayFileDataAsync(new StatsContext { Id = "c", RequesterId = "r" }, false, new DateTime(2024, 1, 15), null, format, directory);

        [Fact]
        public async Task Report_WithoutStatisticsEvents_ThrowsInsteadOfWaiting()
        {
            var handler = SetupHttpClient("");
            var service = Statistics();
            service.ProgressEventsAvailable = false;

            await FluentActions.Awaiting(() => GetReport(service)).Should().ThrowAsync<O2GException>();
            handler.Requests.Should().BeEmpty();
        }

        [Fact]
        public async Task Report_SessionLost_EndsAndAllowsAnotherOne()
        {
            SetupHttpClient("");
            var service = Statistics();

            foreach (var _ in new[] { 1, 2 })
            {
                var task = GetReport(service);
                task.IsCompleted.Should().BeFalse();
                (await GetReport(service)).Should().BeNull("a report is already in progress");
                service.AbortPendingRequest();
                (await task.WaitAsync(TimeSpan.FromSeconds(5))).Should().BeNull();
            }
        }

        private class FailingHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                throw new HttpRequestException("network");
        }

        [Fact]
        public async Task Report_NetworkError_DoesNotBlockTheNextOne()
        {
            SetupHttpClient("");
            DependancyResolver.Reset();
            DependancyResolver.RegisterService(EventHandlers);
            DependancyResolver.RegisterService(new HttpClient(new FailingHandler()));
            var service = Statistics();

            await FluentActions.Awaiting(() => GetReport(service)).Should().ThrowAsync<HttpRequestException>();
            await FluentActions.Awaiting(() => GetReport(service)).Should().ThrowAsync<HttpRequestException>();
        }

        private class ZipHandler : HttpMessageHandler
        {
            public Uri? Last { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Last = request.RequestUri;
                var stream = new MemoryStream();
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    using var entry = archive.CreateEntry("report.csv").Open();
                    entry.Write(Encoding.UTF8.GetBytes("data"));
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(stream.ToArray()) });
            }
        }

        [Theory]
        [InlineData("fullResPath")]
        [InlineData("resPath")]
        public async Task Report_PathOnTheServer_IsDownloaded(string field)
        {
            SetupHttpClient("");
            DependancyResolver.Reset();
            DependancyResolver.RegisterService(EventHandlers);
            var handler = new ZipHandler();
            DependancyResolver.RegisterService(new HttpClient(handler));
            string directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(directory);

            var task = GetReport(Statistics(), directory: directory);
            EventHandlers.Throw(EventBuilder.Get(
                "{\"eventName\":\"OnAcdStatsProgress\",\"supervisor\":\"r\",\"step\":\"FORMATED\",\"" + field + "\":\"/stats/r.zip\"}"));
            string path = await task.WaitAsync(TimeSpan.FromSeconds(5));

            handler.Last!.AbsoluteUri.Should().Be("https://fake-o2g:8443/stats/r.zip");
            File.ReadAllText(path).Should().Be("data");
            Directory.Delete(directory, true);
        }
    }
}
