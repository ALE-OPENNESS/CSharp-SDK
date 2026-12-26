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
using Xunit;
using o2g.Tests.Helpers;
using o2g.Types.TelephonyNS.CallNS;
using o2g.Types.CommonNS;
using System.Text;

namespace o2g.Tests.Types.Telephony.Call
{

    public class CallDataTests : JsonTestBase
    {
        #region JSON fixtures

        private const string MinimalCallData = """
        {
            "deviceCall": false,
            "anonymous": false,
            "callUUID": "uuid-001",
            "state": "ACTIVE",
            "recordState": "UNKNOWN"
        }
        """;

        private const string FullCallData = """
        {
            "deviceCall": true,
            "anonymous": false,
            "callUUID": "uuid-002",
            "state": "HELD",
            "recordState": "RECORDING",
            "initialCalled": {
                "id": { "loginName": "jdoe", "phoneNumber": "1001" },
                "firstName": "John",
                "lastName": "Doe",
                "type": { "main": "USER", "subType": "pbx" }
            },
            "lastRedirecting": {
                "id": { "loginName": "asmith", "phoneNumber": "1002" },
                "firstName": "Alice",
                "lastName": "Smith",
                "type": { "main": "USER", "subType": "pbx" }
            },
            "tags": [
                { "name": "transactionId", "value": "abc123", "visibilities": ["jdoe"] }
            ],
            "accountInfo": "ACC-456",
            "acdCallData": {
                "pilotNumber": "3000",
                "rsiNumber": "4000",
                "supervisedTransfer": false
            },
            "trunkIdentification": {
                "networkTimeslot": 5,
                "trunkNeqt": [10, 20]
            }
        }
        """;

        private const string WithStringAssociatedData = """
        {
            "deviceCall": false,
            "anonymous": false,
            "callUUID": "uuid-003",
            "state": "ACTIVE",
            "recordState": "UNKNOWN",
            "associateData": "transactionId=abc123"
        }
        """;

        private const string WithHexaBinaryAssociatedData = """
        {
            "deviceCall": false,
            "anonymous": false,
            "callUUID": "uuid-004",
            "state": "ACTIVE",
            "recordState": "UNKNOWN",
            "hexaBinaryAssociatedData": "7472616e73616374696f6e49643d616263313233"
        }
        """;

        #endregion

        [Fact]
        public void Deserialize_MinimalCallData_MapsScalarProperties()
        {
            var callData = Deserialize<CallData>(MinimalCallData);

            callData.Should().NotBeNull();
            callData.CallUUID.Should().Be("uuid-001");
            callData.DeviceCall.Should().BeFalse();
            callData.Anonymous.Should().BeFalse();
            callData.State.Should().Be(MediaState.Active);
            callData.RecordState.Should().Be(RecordState.Unknown);
        }

        [Fact]
        public void Deserialize_MinimalCallData_NullablePropertiesAreNull()
        {
            var callData = Deserialize<CallData>(MinimalCallData);

            callData.InitialCalled.Should().BeNull();
            callData.LastRedirecting.Should().BeNull();
            callData.Tags.Should().BeNull();
            callData.AccountInfo.Should().BeNull();
            callData.AcdCallData.Should().BeNull();
            callData.TrunkIdentification.Should().BeNull();
        }

        [Fact]
        public void Deserialize_FullCallData_MapsAllProperties()
        {
            var callData = Deserialize<CallData>(FullCallData);

            callData.CallUUID.Should().Be("uuid-002");
            callData.DeviceCall.Should().BeTrue();
            callData.State.Should().Be(MediaState.Held);
            callData.RecordState.Should().Be(RecordState.Recording);
        }

        [Fact]
        public void Deserialize_FullCallData_MapsInitialCalled()
        {
            var callData = Deserialize<CallData>(FullCallData);

            callData.InitialCalled.Should().NotBeNull();
            callData.InitialCalled.FirstName.Should().Be("John");
            callData.InitialCalled.LastName.Should().Be("Doe");
            callData.InitialCalled.Id.LoginName.Should().Be("jdoe");
            callData.InitialCalled.Id.PhoneNumber.Should().Be("1001");
            callData.InitialCalled.Type.Main.Should().Be(PartyInfo.ParticipantType.MainType.User);
            callData.InitialCalled.Type.SubType.Should().Be("pbx");
        }

        [Fact]
        public void Deserialize_FullCallData_MapsLastRedirecting()
        {
            var callData = Deserialize<CallData>(FullCallData);

            callData.LastRedirecting.Should().NotBeNull();
            callData.LastRedirecting.Id.LoginName.Should().Be("asmith");
        }

        [Fact]
        public void Deserialize_FullCallData_MapsTags()
        {
            var callData = Deserialize<CallData>(FullCallData);

            callData.Tags.Should().HaveCount(1);
            callData.Tags[0].Name.Should().Be("transactionId");
            callData.Tags[0].Value.Should().Be("abc123");
            callData.Tags[0].Visibilities.Should().ContainSingle().Which.Should().Be("jdoe");
        }

        [Fact]
        public void Deserialize_FullCallData_MapsAcdCallData()
        {
            var callData = Deserialize<CallData>(FullCallData);

            callData.AcdCallData.Should().NotBeNull();
            callData.AcdCallData.PilotNumber.Should().Be("3000");
            callData.AcdCallData.RsiNumber.Should().Be("4000");
            callData.AcdCallData.SupervisedTransfer.Should().BeFalse();
        }

        [Fact]
        public void Deserialize_FullCallData_MapsTrunkIdentification()
        {
            var callData = Deserialize<CallData>(FullCallData);

            callData.TrunkIdentification.Should().NotBeNull();
            callData.TrunkIdentification.NetworkTimeslot.Should().Be(5);
            callData.TrunkIdentification.TrunkNeqt.Should().BeEquivalentTo(new[] { 10, 20 });
        }

        [Fact]
        public void GetCorrelatorData_FromStringAssociatedData_ReturnsCorrectValue()
        {
            var callData = Deserialize<CallData>(WithStringAssociatedData);

            var correlator = callData.CorrelatorData;

            correlator.Should().NotBeNull();
            correlator.AsString().Should().Be("transactionId=abc123");
        }

        [Fact]
        public void GetCorrelatorData_FromHexaBinaryAssociatedData_ReturnsCorrectBytes()
        {
            var callData = Deserialize<CallData>(WithHexaBinaryAssociatedData);

            var correlator = callData.CorrelatorData;

            correlator.Should().NotBeNull();
            correlator.AsByteArray().Should().BeEquivalentTo(
                Encoding.UTF8.GetBytes("transactionId=abc123"));
        }

        [Theory]
        [InlineData("00ff")]
        [InlineData("zz")]
        [InlineData("")]
        public void GetCorrelatorData_InvalidHexa_ReturnsNull(string value)
        {
            Deserialize<CallData>("{\"hexaBinaryAssociatedData\":\"" + value + "\"}").CorrelatorData.Should().BeNull();
        }

        [Fact]
        public void GetCorrelatorData_ReceivedInAnEvent()
        {
            var ev = (o2g.Events.Telephony.OnCallCreatedEvent)o2g.Internal.Events.EventBuilder.Get(
                "{\"eventName\":\"OnCallCreated\",\"callRef\":\"1\",\"callData\":{\"hexaBinaryAssociatedData\":\"f1f201a0b3\"}}").Event;

            ev.CallData.CorrelatorData.AsByteArray().Should().Equal(0xf1, 0xf2, 0x01, 0xa0, 0xb3);
        }

        [Fact]
        public void GetCorrelatorData_WhenAbsent_ReturnsNull()
        {
            var callData = Deserialize<CallData>(MinimalCallData);
            callData.CorrelatorData.Should().BeNull();
        }

        [Fact]
        public void Deserialize_UnknownMediaState_FallsBackToUnknown()
        {
            var json = """
            {
                "deviceCall": false,
                "anonymous": false,
                "callUUID": "uuid-005",
                "state": "SOME_FUTURE_VALUE",
                "recordState": "UNKNOWN"
            }
            """;

            var callData = Deserialize<CallData>(json);
            callData.State.Should().Be(MediaState.Unknown);
        }
    }
}