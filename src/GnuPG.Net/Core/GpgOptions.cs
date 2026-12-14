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
        /// Extra arguments added to every gpg invocation, one element per argument, for example
        /// <c>{ "--trust-model", "always" }</c>. Each element is passed to gpg as exactly one argument,
        /// so values containing spaces need no quoting.
        /// </summary>
        public IList<string> ExtraArguments { get; set; } = new List<string>();

        /// <summary>
        /// Returns a copy of these options. <see cref="ExtraArguments"/> is copied into a new list,
        /// so changing the copy's list does not affect the original.
        /// </summary>
        public GpgOptions Clone()
        {
            var copy = (GpgOptions)MemberwiseClone();
            copy.ExtraArguments = ExtraArguments == null ? new List<string>() : new List<string>(ExtraArguments);
            return copy;
        }
    }
}
