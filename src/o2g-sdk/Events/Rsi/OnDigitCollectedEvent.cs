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

using o2g.Types.RsiNS;
using System.ComponentModel;

// This service is not available in the SDK: its types are hidden from the documentation.
// To document them again, restore the "///" comments and remove EditorBrowsable.
#pragma warning disable CS1591
namespace o2g.Events.Rsi
{
    // <summary>
    // This event is raised when a data collection has ended.
    // </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public class OnDigitCollectedEvent : O2GEvent
    {
        // <summary>
        // Return the RSI point.
        // </summary>
        // <value>
        // A <see langword="string"/> that represents the RSI point extension number.
        // </value>
        public string RsiPoint { get; init; }

        // <summary>
        // Return the call reference.
        // </summary>
        // <value>
        // A <see langword="string"/> that is the unique call identifier.
        // </value>
        public string CallRef { get; init; }

        // <summary>
        // Return the collected DTMF tones.
        // </summary>
        // <value>
        // A <see cref="DataCollected"/> that represents the DTMF tones that have been collected.
        // </value>
        public DataCollected DataCollected { get; init; }
    }
}
