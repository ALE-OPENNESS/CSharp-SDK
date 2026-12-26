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
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace o2g.Internal.Utility
{
    /// <summary>
    /// Removes the confidential values from the REST traces.
    /// </summary>
    internal static class RestTraceFilter
    {
        private const string Mask = "***";

        private static readonly Regex _headers = new(
            @"^(\s*(?:Authorization|Proxy-Authorization|Cookie|Set-Cookie)\s*:).*$",
            RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly HashSet<string> _confidentialFields = new(StringComparer.OrdinalIgnoreCase)
        {
            "password", "oldPassword", "newPassword", "pin", "pinNumber", "secretCode", "credential"
        };

        internal static string MaskHeaders(string trace) => _headers.Replace(trace, "$1 " + Mask);

        internal static string MaskBody(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return body;
            }

            try
            {
                JsonNode root = JsonNode.Parse(body);
                MaskNode(root);
                return root?.ToJsonString() ?? body;
            }
            catch (Exception e) when (e is JsonException or ArgumentException)
            {
                // Unknown content: it can't be filtered, so it is not traced
                return $"<{body.Length} characters, not JSON>";
            }
        }

        private static void MaskNode(JsonNode node)
        {
            if (node is JsonObject jsonObject)
            {
                foreach (string name in jsonObject.Select(p => p.Key).ToList())
                {
                    if (_confidentialFields.Contains(name))
                    {
                        jsonObject[name] = Mask;
                    }
                    else
                    {
                        MaskNode(jsonObject[name]);
                    }
                }
            }
            else if (node is JsonArray jsonArray)
            {
                foreach (JsonNode item in jsonArray)
                {
                    MaskNode(item);
                }
            }
        }
    }
}
