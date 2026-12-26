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
using o2g.Events;
using o2g.Events.CallCenterRealtimeNS;
using o2g.Internal.Events;
using o2g.Internal.Rest;
using o2g.Internal.Utility;
using o2g.Tests.Helpers;
using o2g.Types.CallCenterRealtimeNS;
using System;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace o2g.Tests.Services
{
    public class CallCenterRealtimeRestTests : ServiceTestBase
    {
        private CallCenterRealtimeRest Service() =>
            Resolver.Resolve(new CallCenterRealtimeRest(new Uri("https://fake-o2g/api/acd/rti")));

        private static T Event<T>(string json) where T : O2GEvent => (T)EventBuilder.Get(json).Event;

        #region Context

        [Fact]
        public async Task SetContextAsync_SendsTheFilters()
        {
            SetupHttpClient("");
            var filter = new RtiFilter();
            filter.SetAgentNumbers("60100", "60101");
            filter.SetAgentAttributes(AgentAttributes.Type, AgentAttributes.PhoneState);
            filter.SetPilotAttributes(PilotAttributes.ALL);
            filter.SetQueueNumbers("60200");
            filter.SetAgentProcessingGroupNumbers("60300");
            filter.SetOtherProcessingGroupNumbers("60400");

            bool result = await Service().SetContextAsync(new RtiContext(15, 5, filter));

            result.Should().BeTrue();
            await AssertCalledWith(HttpMethod.Post, "/api/acd/rti/ctx", """
                {"active":false,"obsPeriod":15,"notifFrequency":5,"filter":{
                  "agentFilter":{"numbers":["60100","60101"],"attributes":["Type","PhoneState"]},
                  "pilotFilter":{"attributes":["ALL"]},
                  "queueFilter":{"numbers":["60200"]},
                  "pgAgentFilter":{"numbers":["60300"]},
                  "pgOtherFilter":{"numbers":["60400"]}}}
                """.Replace("\r", "").Replace("\n", "").Replace(" ", ""));
        }

        [Fact]
        public async Task GetContextAsync_ReadsTheFilters()
        {
            SetupHttpClient("""
                {"active":true,"obsPeriod":15,"notifFrequency":5,"filter":{
                  "agentFilter":{"numbers":["60100"],"attributes":["Type","ALL"]},"pgOtherFilter":{"numbers":["60400"]}}}
                """);

            RtiContext context = await Service().GetContextAsync();

            context.IsActive.Should().BeTrue();
            context.ObservationPeriod.Should().Be(15);
            context.NotificationFrequency.Should().Be(5);
            context.Filter.AgentFilter.GetNumbers().Should().Equal("60100");
            context.Filter.AgentFilter.GetAttributes().Should().Equal(AgentAttributes.Type, AgentAttributes.ALL);
            context.Filter.OtherProcessingGroupFilter.GetNumbers().Should().Equal("60400");
            context.Filter.PilotFilter.Should().BeNull();
        }

        [Fact]
        public async Task GetContextAsync_WithoutFilter_DoesNotFail()
        {
            SetupHttpClient("""{"active":false}""");

            RtiContext context = await Service().GetContextAsync();

            context.Filter.Should().NotBeNull();
        }

        #endregion

        #region Subscription

        [Fact]
        public void Subscription_RealtimeAndStatistics()
        {
            Subscription subscription = Subscription.Builder.AddCallCenterRealtimeEvents().AddCallCenterStatisticsEvents().Build();

            subscription.Filter.Selectors.Should().HaveCount(2);
            subscription.Filter.Selectors[0].Ids.Should().Equal("*");
            subscription.Filter.Selectors[0].Names.Should().Equal("rti");
            subscription.Filter.Selectors[1].Ids.Should().Equal("*");
            subscription.Filter.Selectors[1].Names.Should().Equal("acdstats");
            ((SubscriptionImpl)subscription).HasPackage(EventPackage.AcdStatistics).Should().BeTrue();
            ((SubscriptionImpl)Subscription.Builder.AddCallCenterRealtimeEvents().Build())
                .HasPackage(EventPackage.AcdStatistics).Should().BeFalse();
        }

        #endregion

        #region Events

        [Fact]
        public void AgentRtiChanged_IsReadAndRaised()
        {
            SetupHttpClient("");
            OnAgentRtiChangedEvent? received = null;
            Service().AgentRtiChanged += (_, e) => received = e.Event;

            EventHandlers.Throw(EventBuilder.Get("""
                {"eventName":"OnAgentRtiChanged","name":"Doe","firstName":"John","number":"60100","node":1,"type":"Normal",
                 "logonDate":"2026-12-26T08:00:00.000Z","serviceState":"Assigned","phoneState":"Dialing",
                 "serviceStateDate":"2026-12-26T08:30:00.000Z","phoneStateDate":"2026-12-26T09:00:00.000Z","comDate":"NS",
                 "nbOfServedACDCalls":1,"nbOfOutgoingACDCalls":2,"nbOfRefusedACDCalls":3,"nbOfInterceptedACDCalls":4,
                 "nbOfTransferedACDCalls":5,"currentPG":"60300","withdrawReason":2}
                """)).Should().BeTrue();

            received.Should().NotBeNull();
            received!.LogonDate.Should().Be(new DateTime(2026, 12, 26, 8, 0, 0, DateTimeKind.Utc));
            received.StateDate.Should().Be(new DateTime(2026, 12, 26, 8, 30, 0, DateTimeKind.Utc));
            received.PhoneStateDate.Should().Be(new DateTime(2026, 12, 26, 9, 0, 0, DateTimeKind.Utc));
            received.ServiceState.Should().Be(AgentServiceState.Assigned);
            received.PhoneState.Should().Be(AgentPhoneState.Dialling);
            received.NbOfServedAcdCalls.Should().Be(1);
            received.NbOfOutgoingAcdCalls.Should().Be(2);
            received.NbOfRefusedAcdCalls.Should().Be(3);
            received.NbOfInterceptedAcdCalls.Should().Be(4);
            received.NbOfTransferredAcdCalls.Should().Be(5);
            received.CurrentProcessingGroup.Should().Be("60300");
        }

        [Fact]
        public void AgentRtiChanged_NotSignificantDate_IsNull()
        {
            Event<OnAgentRtiChangedEvent>("""{"eventName":"OnAgentRtiChanged","number":"60100","logonDate":"NS"}""")
                .LogonDate.Should().BeNull();
        }

        [Theory]
        [InlineData("Email", AgentPhoneState.Email)]
        [InlineData("Campaign", AgentPhoneState.Campaign)]
        [InlineData("Chat", AgentPhoneState.Chat)]
        [InlineData("Callback", AgentPhoneState.Callback)]
        [InlineData("WrapUp", AgentPhoneState.WrapUp)]
        [InlineData("unknown", AgentPhoneState.Unknown)]
        [InlineData("AddedLater", AgentPhoneState.Unknown)]
        public void AgentRtiChanged_PhoneStates(string value, AgentPhoneState expected)
        {
            Event<OnAgentRtiChangedEvent>("{\"eventName\":\"OnAgentRtiChanged\",\"phoneState\":\"" + value + "\"}")
                .PhoneState.Should().Be(expected);
        }

        [Fact]
        public void OtherRtiEvents_AreRead()
        {
            var pilot = Event<OnPilotRtiChangedEvent>("""{"eventName":"OnPilotRtiChanged","number":"1","state":"Opened","nbOfCallsInRemotePG":7}""");
            pilot.NbOfCallsInRemoteProcessingGroup.Should().Be(7);

            Event<OnQueueRtiChangedEvent>("""{"eventName":"OnQueueRtiChanged","number":"1","type":"MutualAid","state":"unknown"}""")
                .Type.Should().Be(QueueType.MutualAid);
            Event<OnPGOtherRtiChangedEvent>("""{"eventName":"OnPGOtherRtiChanged","number":"1","type":"Remote","nbOfACDCalls":3}""")
                .NbOfACDCalls.Should().Be(3);
        }

        [Theory]
        [InlineData("nbOfWidthdrawnAgents", "queuesLonguestWaitingTime")]
        [InlineData("nbOfWithdrawnAgents", "queuesLongestWaitingTime")]
        public void PGAgentRtiChanged_BothSpellings(string withdrawn, string longest)
        {
            var ev = Event<OnPGAgentRtiChangedEvent>(
                "{\"eventName\":\"OnPGAgentRtiChanged\",\"type\":\"QueuedIVR\",\"" + withdrawn + "\":4,\"" + longest + "\":12}");

            ev.NbOfWithdrawnAgents.Should().Be(4);
            ev.QueuesLongestWaitingTime.Should().Be(12);
        }

        #endregion

        [Fact]
        public void AgentPOSRtiChanged_IsRaised()
        {
            SetupHttpClient("");
            OnAgentPOSRtiChangedEvent? received = null;
            Service().AgentPOSRtiChanged += (_, e) => received = e.Event;

            EventHandlers.Throw(o2g.Internal.Events.EventBuilder.Get(
                "{\"eventName\":\"OnAgentPOSRtiChanged\",\"name\":\"doe\",\"number\":\"60113\",\"node\":1,\"phoneStateRatio\":[{\"state\":\"Idle\",\"duration\":120},{\"state\":\"AcdConversation\",\"duration\":0}]}"));

            received!.Number.Should().Be("60113");
            received.Node.Should().Be(1);
            received.GetDuration(AgentPhoneState.Idle).Should().Be(120);
            received.GetDuration(AgentPhoneState.AcdConversation).Should().Be(0);
            received.GetDuration(AgentPhoneState.Pause).Should().BeNull();
            new OnAgentPOSRtiChangedEvent().GetDuration(AgentPhoneState.Idle).Should().BeNull();
        }
    }
}
