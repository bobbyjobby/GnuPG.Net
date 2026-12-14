#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>

    Modified by GnuPG.Net contributors, 2026: cross-platform photo loading without System.Drawing.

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
using System.Globalization;
using System.Collections.Generic;
using System.IO;

namespace GpgApi
{
    /// <summary>
    /// Retrieves a photo associated to the key.
    /// If the photo cannot be found <see cref="GpgLoadPhoto.Photo"/> will be null.
    /// </summary>
    public sealed class GpgLoadPhoto : GpgInterface
    {
        public KeyId KeyId { get; private set; }
        public UInt32 Index { get; private set; }

        /// <summary>
        /// The raw JPEG bytes of the photo, or null if none was found.
        /// (Replaces the System.Drawing <c>Image</c> property from GpgApi 1.x, which only works on Windows.)
        /// </summary>
        public Byte[] Photo { get; private set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="GpgApi.GpgLoadPhoto"/> class.
        /// </summary>
        /// <param name="keyId"></param>
        /// <param name="index"></param>
        /// <exception cref="System.ArgumentNullException"/>
        public GpgLoadPhoto(KeyId keyId, UInt32 index)
        {
            if (keyId == null)
                throw new ArgumentNullException("keyId");

            KeyId = keyId;
            Index = index;
            Photo = null;
        }

        // internal AND protected
        internal override List<String> Arguments()
        {
            // The "viewer" just prints the path of the (kept) temporary file, which we then read.
            String viewer = Utils.IsWindows ? "cmd /C echo %I" : "echo %I";
            return new List<String> { "--photo-viewer", viewer, "--edit-key", KeyId.ToString(), "uid", Index.ToString(CultureInfo.InvariantCulture), "showphoto", "quit" };
        }

        // internal AND protected
        internal override GpgInterfaceResult ProcessLine(String line)
        {
            if (String.IsNullOrEmpty(line) || GNUCheck(ref line))
                return GpgInterfaceResult.Success;

            String path = line.Trim();
            if (!File.Exists(path))
                return GpgInterfaceResult.Success;

            try
            {
                Photo = File.ReadAllBytes(path);
            }
            catch(Exception ex)
            {
                return new GpgInterfaceResult(GpgInterfaceStatus.Error, GpgInterfaceMessage.None, ex);
            }

            try
            {
                File.Delete(path);
            }
            catch
            {
                // Do nothing
            }

            return GpgInterfaceResult.Success;
        }
    }
}
