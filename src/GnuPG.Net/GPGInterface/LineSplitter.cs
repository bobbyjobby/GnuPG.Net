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
using System.Collections.Generic;
using System.IO;

namespace GpgApi
{
    /// <summary>
    /// Splits gpg's stdout bytes into lines the same way the thread-based reader in
    /// <see cref="GpgInterface"/> does: a line ends after LF, or before the byte that follows a CR.
    /// Used by the async read path so both paths see identical lines.
    /// </summary>
    internal sealed class LineSplitter
    {
        private readonly MemoryStream _current = new MemoryStream();
        private readonly Queue<Byte[]> _lines = new Queue<Byte[]>();
        private Byte _last = 0;

        public void Append(Byte[] buffer, Int32 count)
        {
            for (Int32 i = 0; i < count; ++i)
            {
                Byte b = buffer[i];

                if (b == 10)
                    _current.WriteByte(b);

                if (b == 10 || _last == 13)
                    Complete();

                if (b != 10)
                    _current.WriteByte(b);

                _last = b;
            }
        }

        /// <summary>Completes a trailing line that has no terminator (end of stream).</summary>
        public void Flush()
        {
            if (_current.Length > 0)
                Complete();
        }

        public Boolean TryTake(out Byte[] line)
        {
            if (_lines.Count == 0)
            {
                line = null;
                return false;
            }

            line = _lines.Dequeue();
            return true;
        }

        private void Complete()
        {
            _lines.Enqueue(_current.ToArray());
            _current.Position = 0;
            _current.SetLength(0);
        }
    }
}
