#region License
/*
    Copyright (c) 2011 Jimmy Gilles <jimmygilles@gmail.com>
    Modified by GnuPG.Net contributors, 2026.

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
    /// Per-operation settings for running gpg. Pass an instance to <see cref="GpgInterface.Options"/>
    /// (or to <see cref="GpgClient"/>) instead of using the global static
    /// <see cref="GpgInterface.ExePath"/> / <see cref="GpgInterface.HomeDir"/> properties.
    /// </summary>
    public sealed class GpgOptions
    {
        /// <summary>
        /// Absolute path to the gpg executable. When null, <see cref="GpgInterface.ExePath"/> is used,
        /// and if that is also null the executable is located automatically (see <see cref="GpgLocator"/>).
        /// </summary>
        public string? ExePath { get; set; }

        /// <summary>
        /// GnuPG home directory (keyring location), passed as <c>--homedir</c>.
        /// When null, <see cref="GpgInterface.HomeDir"/> is used, then gpg's own default.
        /// </summary>
        public string? HomeDir { get; set; }

        /// <summary>
        /// Maximum time an operation may run before gpg is killed. Null means no limit.
        /// </summary>
        public TimeSpan? Timeout { get; set; }

        /// <summary>
        /// Extra arguments appended to every gpg invocation (for example <c>--trust-model always</c>).
        /// </summary>
        public string? ExtraArguments { get; set; }

        /// <summary>
        /// Returns a shallow copy of these options.
        /// </summary>
        public GpgOptions Clone() => (GpgOptions)MemberwiseClone();
    }
}
