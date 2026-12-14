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
    /// The outcome of <see cref="GpgClient.VerifyFileAsync"/>. A bad signature does not throw;
    /// check <see cref="IsGoodSignature"/>.
    /// </summary>
    public sealed class VerifyResult
    {
        /// <summary>The file that was checked.</summary>
        public string FileName { get; }

        /// <summary>The signature that was found, or null if the file was not signed.</summary>
        public SignatureInfo? Signature { get; }

        /// <summary>True when the file carries a signature.</summary>
        public bool IsSigned => Signature != null;

        /// <summary>True when the file is signed and the signature is good.</summary>
        public bool IsGoodSignature => Signature?.IsGood == true;

        internal VerifyResult(GpgVerifySignature operation)
        {
            if (operation == null)
                throw new ArgumentNullException(nameof(operation));

            FileName = operation.FileName;
            Signature = operation.IsSigned
                ? new SignatureInfo(operation.IsGoodSignature, operation.SignatureKeyId, operation.SignatureDateTime, operation.SignatureTrust)
                : null;
        }
    }
}
