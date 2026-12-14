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
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class GpgImportKeyTest
    {
        private static readonly KeyId Key = new KeyId("0123456789ABCDEF");

        [TestMethod]
        public void KeyserverMode_SkipsFileCheck()
        {
            GpgImportKey import = new GpgImportKey(Key, new[] { new Uri("hkps://keys.openpgp.org") });

            GpgInterfaceResult result = import.BeforeStartProcess();

            Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
        }

        [TestMethod]
        public void KeyserverMode_PassesOnlyTheFirstServer()
        {
            GpgImportKey import = new GpgImportKey(Key, new[]
            {
                new Uri("hkps://keys.openpgp.org"),
                new Uri("hkps://keyserver.ubuntu.com"),
            });

            Assert.AreEqual(
                "--keyserver \"hkps://keys.openpgp.org/\" --recv-keys 0123456789ABCDEF",
                import.Arguments());
        }

        [TestMethod]
        public void KeyserverMode_RejectsEmptyOrInvalidServers()
        {
            Assert.ThrowsException<ArgumentException>(() => new GpgImportKey(Key, new Uri[0]));
            Assert.ThrowsException<ArgumentException>(() => new GpgImportKey(Key, new Uri[] { null }));
            Assert.ThrowsException<ArgumentException>(() => new GpgImportKey(Key, new[] { new Uri("keys", UriKind.Relative) }));
        }

        [TestMethod]
        public void FileMode_StillReportsMissingFile()
        {
            GpgImportKey import = new GpgImportKey("/nonexistent/key.asc");

            GpgInterfaceResult result = import.BeforeStartProcess();

            Assert.AreEqual(GpgInterfaceStatus.Error, result.Status);
            Assert.AreEqual(GpgInterfaceMessage.FileNotFound, result.Message);
        }
    }
}
