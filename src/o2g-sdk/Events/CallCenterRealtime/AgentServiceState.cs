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


using System.Text.Json.Serialization;

namespace o2g.Events.CallCenterRealtimeNS
{
    /// <summary>
    /// <c>AgentServiceState</c> represents the possible service states of an agent in a realtime event.
    /// </summary>
    [JsonStringEnumMemberConverterOptions(deserializationFailureFallbackValue: AgentServiceState.Unknown)]
    public enum AgentServiceState
    {

        /// <summary>
        /// The agent is logged out.
        /// </summary>
        LoggedOut,

        /// <summary>
        /// The agent is logged in a processing group.
        /// </summary>
        LoggedIn,

        /// <summary>
        /// The agent is assigned in a processing group.
        /// </summary>
        Assigned,

        /// <summary>
        /// The agent is in withdraw state.
        /// </summary>
        Withdrawn,

        /// <summary>
        /// Unknown agent state.
        /// </summary>
        [JsonPropertyName("unknown")]
        Unknown
    }
}
