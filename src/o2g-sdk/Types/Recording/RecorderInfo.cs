/*
* Copyright 2025 ALE International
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
using o2g.Types.RecordingNS;
using System.Collections.Generic;
using System.ComponentModel;

// This service is not available in the SDK: its types are hidden from the documentation.
// To document them again, restore the "///" comments and remove EditorBrowsable.
#pragma warning disable CS1591
namespace Types.Recording
{
    // <summary>
    // Represents a recorder server.
    // </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public class RecorderInfo
    {
        // <summary>
        // This property is the name of the recorder.
        // </summary>
        // <value>
        // The unique <see langword="string"/> value that identifies the recorder.
        // </value>
        public string Name { get; init; }

        // <summary>
        // The host name of the recorder.
        // </summary>
        public string Host { get; init; }

        // <summary>
        // The IP address of the recorder.
        // </summary>
        public string IpAddress { get; init; }

        // <summary>
        // Whether the connection to the recorder is secured.
        // </summary>
        public bool Secured {  get; init; }

        // <summary>
        // The identifier of the site the recorder belongs to.
        // </summary>
        public string SiteId { get; init; }

        // <summary>
        // The devices managed by the recorder.
        // </summary>
        public List<RecordedDevice> Devices { get; init; }

        // <summary>
        // Whether the recorder is connected.
        // </summary>
        public bool Connected { get; init; }

        // <summary>
        // The status of the recorder.
        // </summary>
        public string status { get; init; }

    }
}
