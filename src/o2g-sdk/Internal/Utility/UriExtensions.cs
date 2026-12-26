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
using System;
using System.Linq;

namespace o2g.Internal.Utility
{
    internal static class UriExtensions
    {
        /// <summary>
        /// Appends segments to the path. Each value is encoded, so that it always is a single segment.
        /// </summary>
        public static Uri Append(this Uri uri, params string[] segments)
        {
            return new Uri(segments.Aggregate(uri.AbsoluteUri, (current, segment) => string.Format("{0}/{1}", current.TrimEnd('/'), EncodeSegment(segment))));
        }

        /// <summary>
        /// Appends a hierarchical identifier such as <c>Subscriber/35000</c>, whose '/' are kept.
        /// </summary>
        public static Uri AppendHierarchical(this Uri uri, string path)
        {
            return uri.Append(path.Trim('/').Split('/'));
        }

        private static string EncodeSegment(string segment)
        {
            if (segment == null)
            {
                throw new ArgumentNullException(nameof(segment));
            }

            string trimmed = segment.Trim();
            if ((trimmed == ".") || (trimmed == ".."))
            {
                throw new ArgumentException("\".\" and \"..\" are not valid identifiers.", nameof(segment));
            }
            return Uri.EscapeDataString(segment);
        }

        /// <summary>
        /// Creates a URI from a URL given by the server. The connection is always secured, whatever
        /// the scheme of this URL.
        /// </summary>
        public static Uri CreateHttps(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                throw new O2GException("The server has not provided a required URL.");
            }

            UriBuilder builder = new(url);
            if (builder.Scheme == Uri.UriSchemeHttp)
            {
                // An explicit port 80 only makes sense for http: use the https default instead
                bool defaultPort = builder.Uri.IsDefaultPort;
                builder.Scheme = Uri.UriSchemeHttps;
                if (defaultPort)
                {
                    builder.Port = -1;
                }
            }
            return builder.Uri;
        }

        public static Uri AppendQuery(this Uri uri, string queryName, string queryValue = null)
        {
            if (uri.AbsoluteUri.Contains('?'))
            {
                if (queryValue == null)
                {
                    return new Uri(String.Format("{0}&{1}", uri.AbsoluteUri, queryName));
                }
                else
                {
                    return new Uri(String.Format("{0}&{1}={2}", uri.AbsoluteUri, queryName, Uri.EscapeDataString(queryValue)));
                }
            }
            else
            {
                if (queryValue == null)
                {
                    return new Uri(String.Format("{0}?{1}", uri.AbsoluteUri, queryName));
                }
                else
                {
                    return new Uri(String.Format("{0}?{1}={2}", uri.AbsoluteUri, queryName, Uri.EscapeDataString(queryValue)));
                }
            }
        }
    }
}
