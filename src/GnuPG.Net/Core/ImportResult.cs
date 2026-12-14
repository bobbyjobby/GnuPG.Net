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

using System;
using System.Globalization;

namespace GpgApi
{
    /// <summary>
    /// One key reported by gpg as imported (an <c>IMPORT_OK</c> status line).
    /// </summary>
    public sealed class ImportedKey
    {
        internal ImportedKey(FingerPrint fingerPrint, Import import)
        {
            FingerPrint = fingerPrint;
            Import = import;
        }

        /// <summary>The fingerprint of the imported key.</summary>
        public FingerPrint FingerPrint { get; }

        /// <summary>What changed in the keyring for this key.</summary>
        public Import Import { get; internal set; }

        /// <summary>
        /// Converts the flags field of an <c>IMPORT_OK</c> status line to <see cref="GpgApi.Import"/>.
        /// </summary>
        internal static Import ParseFlags(Int32 flag)
        {
            if (flag == 0)
                return Import.Unchanged;

            Import import = Import.None;
            if ((flag & 1) == 1)
                import |= Import.NewKey;
            if ((flag & 2) == 2)
                import |= Import.NewUserIds;
            if ((flag & 4) == 4)
                import |= Import.NewSignatures;
            if ((flag & 8) == 8)
                import |= Import.NewSubKeys;
            if ((flag & 16) == 16)
                import |= Import.ContainsPrivateKey;
            return import;
        }

        /// <summary>
        /// Combines the flags of two <c>IMPORT_OK</c> lines for the same key
        /// (gpg reports a secret key's public and secret parts separately).
        /// </summary>
        internal static Import Merge(Import a, Import b)
        {
            Import merged = a | b;
            if (merged != Import.Unchanged && (merged & Import.Unchanged) == Import.Unchanged)
                merged &= ~Import.Unchanged;
            return merged;
        }
    }

    /// <summary>
    /// The totals gpg reports at the end of an import (the <c>IMPORT_RES</c> status line).
    /// </summary>
    public sealed class ImportResult
    {
        /// <summary>Number of keys processed.</summary>
        public Int32 Count { get; private set; }

        /// <summary>Keys skipped because they have no user ID.</summary>
        public Int32 NoUserId { get; private set; }

        /// <summary>Keys newly imported.</summary>
        public Int32 Imported { get; private set; }

        /// <summary>Keys already in the keyring and not changed.</summary>
        public Int32 Unchanged { get; private set; }

        /// <summary>New user IDs added to existing keys.</summary>
        public Int32 NewUserIds { get; private set; }

        /// <summary>New subkeys added to existing keys.</summary>
        public Int32 NewSubKeys { get; private set; }

        /// <summary>New signatures added to existing keys.</summary>
        public Int32 NewSignatures { get; private set; }

        /// <summary>New revocations.</summary>
        public Int32 NewRevocations { get; private set; }

        /// <summary>Secret keys read.</summary>
        public Int32 SecretKeysRead { get; private set; }

        /// <summary>Secret keys imported.</summary>
        public Int32 SecretKeysImported { get; private set; }

        /// <summary>Secret keys already in the keyring.</summary>
        public Int32 SecretKeysUnchanged { get; private set; }

        /// <summary>Keys not imported (for example because of errors or filters).</summary>
        public Int32 NotImported { get; private set; }

        /// <summary>
        /// Parses the arguments of an <c>IMPORT_RES</c> status line. Fields missing in
        /// older gpg versions are left at zero. Returns null if the line cannot be parsed.
        /// </summary>
        internal static ImportResult Parse(String line)
        {
            if (line == null)
                return null;

            String[] parts = line.Split(new Char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Int32[] values = new Int32[14];
            for (Int32 i = 0; i < parts.Length && i < values.Length; i++)
            {
                if (!Int32.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out values[i]))
                    return null;
            }

            if (parts.Length == 0)
                return null;

            // Field order from gnupg doc/DETAILS:
            // count no_user_id imported always0 unchanged n_uids n_subk n_sigs n_revoc
            // sec_read sec_imported sec_dups skipped_new_keys not_imported [skipped_v3_keys]
            return new ImportResult
            {
                Count = values[0],
                NoUserId = values[1],
                Imported = values[2],
                Unchanged = values[4],
                NewUserIds = values[5],
                NewSubKeys = values[6],
                NewSignatures = values[7],
                NewRevocations = values[8],
                SecretKeysRead = values[9],
                SecretKeysImported = values[10],
                SecretKeysUnchanged = values[11],
                NotImported = values[13],
            };
        }
    }
}
