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
using System.Linq;

namespace o2g.Internal.Events
{
    internal class SubscriptionImpl : Subscription
    {
        private string version;
        private int timeout;
        private EventFilter filter;
        private IWebHook _webHook;

        public void SetVersion(string version)
        {
            this.version = version;
        }

        public void SetTimeout(int timeout)
        {
            this.timeout = timeout;
        }

        public void SetFilter(EventFilter filter)
        {
            this.filter = filter;
        }

        public void SetWebHook(IWebHook webHook)
        {
            this._webHook = webHook;
        }

        public override string Version => version;

        public override int Timeout => timeout;

        public override EventFilter Filter => filter;

        public override string WebHookUrl => _webHook?.Url;

        internal IWebHook WebHook => _webHook;

        internal bool HasPackage(EventPackage eventPackage)
        {
            return filter?.Selectors?.Any(selector => selector.Names?.Contains(eventPackage.Value) == true) == true;
        }
    }
}
