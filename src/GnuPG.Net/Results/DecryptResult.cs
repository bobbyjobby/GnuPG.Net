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
    /// <summary>The outcome of <see cref="GpgClient.DecryptFileAsync"/>.</summary>
    public sealed class DecryptResult
    {
        /// <summary>The file the plaintext was written to.</summary>
        public string OutputFile { get; }

        /// <summary>The file name stored in the encrypted data, or null if gpg did not report one.</summary>
        public string? OriginalFileName { get; }

        /// <summary>The kind of data that was encrypted (binary, text, UTF-8 text).</summary>
        public DataType DataType { get; }

        /// <summary>When the data was encrypted, as recorded in the literal data packet.</summary>
        public DateTime EncryptionDateTime { get; }

        /// <summary>The signature found inside the encrypted data, or null if it was not signed.</summary>
        public SignatureInfo? Signature { get; }

        internal DecryptResult(GpgDecrypt operation)
        {
            if (operation == null)
                throw new ArgumentNullException(nameof(operation));

            OutputFile = operation.DecryptedFileName;
            OriginalFileName = operation.OriginalFileName;
            DataType = operation.DecryptedDataType;
            EncryptionDateTime = operation.EncryptionDateTime;
            Signature = operation.IsSigned
                ? new SignatureInfo(operation.IsGoodSignature, operation.SignatureKeyId, operation.SignatureDateTime, operation.SignatureTrust)
                : null;
        }
    }
}
