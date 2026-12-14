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
    /// <summary>The outcome of <see cref="GpgClient.ImportKeyFileAsync"/>.</summary>
    public sealed class ImportResult
    {
        /// <summary>The file the keys were imported from.</summary>
        public string FileName { get; }

        /// <summary>The fingerprint of the imported key, or null if gpg reported none.</summary>
        public FingerPrint? FingerPrint { get; }

        /// <summary>What the import changed in the keyring (new key, new user ids, unchanged, ...).</summary>
        public Import Status { get; }

        internal ImportResult(GpgImportKey operation)
        {
            if (operation == null)
                throw new ArgumentNullException(nameof(operation));

            FileName = operation.FileName;
            FingerPrint = operation.FingerPrint;
            Status = operation.Import;
        }
    }
}
