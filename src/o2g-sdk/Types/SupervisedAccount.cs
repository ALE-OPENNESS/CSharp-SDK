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

using o2g.Internal.Utility;

namespace o2g.Types
{
    /// <summary>
    /// <c>SupervisedAccount</c> represents the user on behalf of whom an administrator opens a session.
    /// </summary>
    /// <remarks>
    /// The administrator is authenticated with their own login and password. Once opened, the session is used
    /// like a session of the supervised user.
    /// </remarks>
    /// <example>
    /// <code>
    ///     await myApplication.LoginAsync(adminLogin, adminPassword, SupervisedAccount.WithLoginName("jdoe"));
    /// </code>
    /// </example>
    /// <seealso cref="o2g.O2G.Application.LoginAsync(string, string, SupervisedAccount)"/>
    public sealed class SupervisedAccount
    {
        internal string Id { get; }

        internal string Type { get; }

        private SupervisedAccount(string id, string type)
        {
            Id = id;
            Type = type;
        }

        /// <summary>
        /// Create a supervised account from the login name of the supervised user.
        /// </summary>
        /// <param name="loginName">The login name of the supervised user.</param>
        /// <returns>
        /// The <see cref="SupervisedAccount"/> that represents this user.
        /// </returns>
        public static SupervisedAccount WithLoginName(string loginName)
            => new(AssertUtil.NotNullOrEmpty(loginName, "loginName"), "LOGIN_NAME");

        /// <summary>
        /// Create a supervised account from the phone number of the supervised user.
        /// </summary>
        /// <param name="phoneNumber">The phone number of the supervised user.</param>
        /// <returns>
        /// The <see cref="SupervisedAccount"/> that represents this user.
        /// </returns>
        public static SupervisedAccount WithPhoneNumber(string phoneNumber)
            => new(AssertUtil.NotNullOrEmpty(phoneNumber, "phoneNumber"), "PHONE_NUMBER");
    }
}
