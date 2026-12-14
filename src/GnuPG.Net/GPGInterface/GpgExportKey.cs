#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>
    Modified by GnuPG.Net contributors, 2026: keep gpg status lines out of the exported key,
    answer the GnuPG 2.1+ passphrase prompt when exporting a secret key.
 
    This file is part of GpgApi.

    GpgApi is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, version 3 of the License.

    GpgApi is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with GpgApi. If not, see <http://www.gnu.org/licenses/>.
*/
#endregion License

using System;
using System.Collections.Generic;
using System.Text;

namespace GpgApi
{
    /// <summary>
    /// Exports a key to a string.
    /// </summary>
    /// <remarks>
    /// The exported key is "armored", so you can copy/past the export to an email for example.
    /// </remarks>
    public sealed class GpgExportKey : GpgInterface
    {
        public KeyId KeyId { get; private set; }
        public Boolean PrivateKey { get; private set; }

        public String ExportedKey
        {
            get { return exported_key.Length == 0 ? null : exported_key.ToString(); }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="GpgApi.GpgExportKey"/> class.
        /// </summary>
        /// <param name="keyId"></param>
        /// <param name="privateKey"></param>
        /// <exception cref="System.ArgumentNullException"/>
        public GpgExportKey(KeyId keyId, Boolean privateKey)
        {
            if (keyId == null)
                throw new ArgumentNullException("keyId");

            KeyId = keyId;
            PrivateKey = privateKey;
        }

        private StringBuilder exported_key = new StringBuilder();

        // internal AND protected
        internal override List<String> Arguments()
        {
            return new List<String> { "--armor", PrivateKey ? "--export-secret-keys" : "--export", KeyId.ToString() };
        }

        // internal AND protected
        internal override GpgInterfaceResult ProcessLine(String line)
        {
            // Status lines share stdout with the armored key; keep them out of the export.
            if (GNUCheck(ref line))
            {
                // GnuPG 2.1+ asks for the passphrase before exporting a secret key.
                if (GetKeyword(ref line) == GpgKeyword.GET_HIDDEN && String.Equals(line, "passphrase.enter", StringComparison.Ordinal))
                {
                    System.Security.SecureString password = InternalAskPassphrase(KeyId);
                    if (IsNullOrEmpty(password))
                        return GpgInterfaceResult.UserAbort;
                    WritePassword(password);
                }

                return GpgInterfaceResult.Success;
            }

            exported_key.AppendLine(line);
            return GpgInterfaceResult.Success;
        }
    }
}
