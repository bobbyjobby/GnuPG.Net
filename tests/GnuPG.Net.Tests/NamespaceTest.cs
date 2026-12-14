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

using System.Linq;
using GnuPG.Net;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class NamespaceTest
    {
        [TestMethod]
        public void AllTypesAreInTheGnuPGNetNamespace()
        {
            var misplaced = typeof(GpgClient).Assembly.GetTypes()
                .Where(t => t.Namespace != null && !t.Namespace.StartsWith("System.", System.StringComparison.Ordinal) && !t.Namespace.StartsWith("Microsoft.", System.StringComparison.Ordinal))
                .Where(t => t.Namespace != "GnuPG.Net" && !t.Namespace.StartsWith("GnuPG.Net.", System.StringComparison.Ordinal))
                .Select(t => t.FullName)
                .ToList();

            Assert.AreEqual(0, misplaced.Count, "Types outside GnuPG.Net: " + string.Join(", ", misplaced));
        }
    }
}
