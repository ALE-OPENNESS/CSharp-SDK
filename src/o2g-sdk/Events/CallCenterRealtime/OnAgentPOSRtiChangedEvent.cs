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

using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace o2g.Events.CallCenterRealtimeNS
{
    /// <summary>
    /// This event is sent at the end of each statistics observation period. It gives the time spent by a CCD agent
    /// in each phone state over this period.
    /// </summary>
    /// <remarks>
    /// This event requires O2G 2.8 or later.
    /// </remarks>
    /// <seealso cref="ICallCenterRealtime.AgentPOSRtiChanged"/>
    public class OnAgentPOSRtiChangedEvent : O2GEvent
    {
        /// <summary>
        /// <c>PhoneStateDuration</c> gives the time spent by the agent in a phone state over the observation period.
        /// </summary>
        public class PhoneStateDuration
        {
            /// <summary>
            /// The phone state.
            /// </summary>
            public AgentPhoneState State { get; init; }

            /// <summary>
            /// The time spent in this phone state, in seconds.
            /// </summary>
            public int Duration { get; init; }
        }

        /// <summary>
        /// The last name of the agent.
        /// </summary>
        public string Name { get; init; }

        /// <summary>
        /// The first name of the agent, or <see langword="null"/> if the agent has no first name.
        /// </summary>
        public string FirstName { get; init; }

        /// <summary>
        /// The directory number of the agent.
        /// </summary>
        public string Number { get; init; }

        /// <summary>
        /// The OmniPCX Enterprise node number of the agent.
        /// </summary>
        public int Node { get; init; }

        /// <summary>
        /// The time spent in each phone state over the observation period, or <see langword="null"/> if it is not provided.
        /// </summary>
        [JsonPropertyName("phoneStateRatio")]
        public List<PhoneStateDuration> PhoneStateDurations { get; init; }

        /// <summary>
        /// Return the time spent in the specified phone state over the observation period.
        /// </summary>
        /// <param name="state">The phone state.</param>
        /// <returns>
        /// The duration in seconds, or <see langword="null"/> if the event does not contain this phone state.
        /// </returns>
        public int? GetDuration(AgentPhoneState state)
            => PhoneStateDurations?.FirstOrDefault(phoneState => phoneState.State == state)?.Duration;
    }
}
