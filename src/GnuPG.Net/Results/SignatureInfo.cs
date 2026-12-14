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
    /// <summary>Details of one signature, as reported by gpg.</summary>
    public sealed class SignatureInfo
    {
        /// <summary>True when gpg reported a good signature (the data was not altered).</summary>
        public bool IsGood { get; }

        /// <summary>The id of the key that made the signature, if gpg reported it.</summary>
        public KeyId? KeyId { get; }

        /// <summary>When the signature was made.</summary>
        public DateTime DateTime { get; }

        /// <summary>The trust gpg places in the signing key.</summary>
        public KeyOwnerTrust Trust { get; }

        internal SignatureInfo(bool isGood, KeyId? keyId, DateTime dateTime, KeyOwnerTrust trust)
        {
            IsGood = isGood;
            KeyId = keyId;
            DateTime = dateTime;
            Trust = trust;
        }
    }
}
