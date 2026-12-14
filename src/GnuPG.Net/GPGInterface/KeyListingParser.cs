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
using System.Collections.Generic;
using System.Globalization;

namespace GpgApi
{
    /// <summary>
    /// Builds <see cref="Key"/> objects from gpg's colon-delimited listing format
    /// (<c>--with-colons --fixed-list-mode</c>). Shared by <see cref="GpgListPublicKeys"/>
    /// and <see cref="GpgListSecretKeys"/>.
    /// </summary>
    /// <remarks>
    /// Field numbers follow GnuPG's doc/DETAILS. Public listings use <c>pub</c>/<c>sub</c>
    /// records and secret listings use <c>sec</c>/<c>ssb</c>; both are handled the same way.
    /// Records that arrive before any primary key are ignored.
    /// </remarks>
    internal sealed class KeyListingParser
    {
        private readonly IList<Key> _keys;
        private readonly KeyType _keyType;

        private Key? _lastKey;
        private AbstractKeySignable? _lastKeyNode;
        private UInt32 _index = 1;

        public KeyListingParser(IList<Key> keys, KeyType keyType)
        {
            _keys = keys ?? throw new ArgumentNullException(nameof(keys));
            _keyType = keyType;
        }

        public void ProcessLine(String line)
        {
            String[] parts = line.Split(':');

            switch (parts[0])
            {
                case "pub":
                case "sec":
                {
                    Key key = new Key
                    {
                        Trust = GpgConvert.ToTrust(parts[1]),
                        Size = Convert.ToUInt32(parts[2], CultureInfo.InvariantCulture),
                        Algorithm = GpgConvert.ToKeyAlgorithm(parts[3]),
                        Id = new KeyId(parts[4]),
                        CreationDate = GpgConvert.ToDate(parts[5]),
                        ExpirationDate = new GpgDateTime(parts[6]),
                        OwnerTrust = GpgConvert.ToOwnerTrust(Field(parts, 8)),
                        IsDisabled = IsDisabled(parts),
                        Type = _keyType
                    };

                    _keys.Add(key);
                    _lastKey = key;
                    _lastKeyNode = null;
                    _index = 1;
                    break;
                }

                case "fpr":
                {
                    // GnuPG 2.x also emits an "fpr" record after each subkey; only the first belongs to the primary key.
                    if (_lastKey != null && _lastKey.FingerPrint == null)
                        _lastKey.FingerPrint = new FingerPrint(parts[9]);
                    break;
                }

                case "sub":
                case "ssb":
                {
                    if (_lastKey == null)
                        break;

                    KeySub sub = new KeySub
                    {
                        Trust = GpgConvert.ToTrust(parts[1]),
                        Size = Convert.ToUInt32(parts[2], CultureInfo.InvariantCulture),
                        Algorithm = GpgConvert.ToKeyAlgorithm(parts[3]),
                        Id = new KeyId(parts[4]),
                        CreationDate = GpgConvert.ToDate(parts[5]),
                        ExpirationDate = new GpgDateTime(parts[6]),
                        IsDisabled = IsDisabled(parts)
                    };

                    _lastKey.SubKeys.Add(sub);
                    _lastKeyNode = sub;
                    break;
                }

                case "uat":
                {
                    if (_lastKey == null || parts.Length < 6)
                        break;

                    KeyPhoto photo = new KeyPhoto { Index = _index++ };
                    _lastKey.Photos.Add(photo);
                    _lastKeyNode = photo;
                    break;
                }

                case "uid":
                {
                    if (_lastKey == null)
                        break;

                    KeyUserInfo userInfo = new KeyUserInfo(Utils.UnescapeGpgString(parts[9])) { Index = _index++ };
                    _lastKey.UserInfos.Add(userInfo);
                    _lastKeyNode = userInfo;
                    break;
                }

                case "sig":
                case "rev":
                {
                    if (_lastKeyNode != null)
                        _lastKeyNode.Signatures.Add(new KeySignature(parts[4], GpgConvert.ToDate(parts[5]), String.Equals(parts[0], "rev", StringComparison.Ordinal)));
                    break;
                }
            }
        }

        private static String Field(String[] parts, Int32 index)
        {
            return parts.Length > index ? parts[index] : String.Empty;
        }

        // Field 12 holds the key capabilities; an upper-case "D" marks a disabled key.
        private static Boolean IsDisabled(String[] parts)
        {
            return Field(parts, 11).IndexOf('D') >= 0;
        }
    }
}
