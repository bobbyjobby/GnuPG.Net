#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>
    Modified by GnuPG.Net contributors, 2026: keep the primary key's fingerprint on GnuPG 2.x, which emits an fpr record after each subkey.
 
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
using System.Collections.ObjectModel;

namespace GpgApi
{
    /// <summary>
    /// Retrieves the list of all private keys in the user's keyring.
    /// </summary>
    public sealed class GpgListSecretKeys : GpgInterface
    {
        public ReadOnlyCollection<KeyId> Filters { get; private set; }
        public IList<Key> Keys { get; private set; }

        public GpgListSecretKeys() : this(null)
        {
        }

        public GpgListSecretKeys(IEnumerable<KeyId> filters)
        {
            Keys = new List<Key>();
            _parser = new KeyListingParser(Keys, KeyType.Secret);

            if (filters == null)
            {
                Filters = null;
                return;
            }

            _filters = new List<KeyId>();
            foreach (KeyId filter in filters)
                _filters.Add(filter);

            Filters = _filters.AsReadOnly();
        }

        private List<KeyId> _filters = null;
        private readonly KeyListingParser _parser;

        // internal AND protected
        internal override String Arguments()
        {
            String arguments = "--status-fd=2 --fixed-list-mode --with-colons --with-fingerprint --list-secret-keys";

            if (_filters != null)
                arguments += " " + String.Join(" ", _filters);

            return arguments;
        }

        // internal AND protected
        internal override GpgInterfaceResult ProcessLine(String line)
        {
            _parser.ProcessLine(line);
            return GpgInterfaceResult.Success;
        }
    }
}
