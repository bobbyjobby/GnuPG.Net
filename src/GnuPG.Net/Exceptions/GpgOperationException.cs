#region License
/*
    Copyright (c) 2026 GnuPG.Net contributors.

    This file is part of GnuPG.Net, a fork of GpgApi.

    GnuPG.Net is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, version 3 of the License.

    GnuPG.Net is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with GnuPG.Net. If not, see <http://www.gnu.org/licenses/>.
*/
#endregion License

#nullable enable

using System;

namespace GpgApi
{
    /// <summary>
    /// Thrown by <see cref="GpgClient"/> when a gpg operation does not succeed.
    /// </summary>
    public class GpgOperationException : GpgApiException
    {
        /// <summary>The result reported by the underlying <see cref="GpgInterface"/>.</summary>
        public GpgInterfaceResult Result { get; }

        /// <summary>Shortcut for <c>Result.Message</c>.</summary>
        public GpgInterfaceMessage GpgMessage => Result.Message;

        public GpgOperationException(string operation, GpgInterfaceResult result)
            : base(BuildMessage(operation, result), result?.Data as Exception)
        {
            Result = result ?? throw new ArgumentNullException(nameof(result));
        }

        private static string BuildMessage(string operation, GpgInterfaceResult? result)
        {
            if (result == null)
                return operation + " failed.";

            string detail = result.Message.ToString();
            if (result.Data is Exception inner)
                detail += ": " + inner.Message;
            else if (result.Data != null)
                detail += " (" + result.Data + ")";

            string message = operation + " failed: " + detail;

            if (result.ErrorOutput != null && result.ErrorOutput.Count > 0)
                message += Environment.NewLine + string.Join(Environment.NewLine, result.ErrorOutput);

            return message;
        }
    }
}
