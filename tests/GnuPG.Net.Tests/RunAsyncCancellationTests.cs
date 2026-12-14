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
using System.Threading;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    [TestClass]
    public class RunAsyncCancellationTests
    {
        private static CancellationToken CancelledToken()
        {
            var cts = new CancellationTokenSource();
            cts.Cancel();
            return cts.Token;
        }

        [TestMethod]
        public void CompleteRun_SuccessAfterLateCancel_ReturnsResult()
        {
            GpgInterfaceResult result = GpgInterface.CompleteRun(GpgInterfaceResult.Success, CancelledToken());
            Assert.AreSame(GpgInterfaceResult.Success, result);
        }

        [TestMethod]
        public void CompleteRun_OtherErrorAfterLateCancel_ReturnsResult()
        {
            GpgInterfaceResult result = GpgInterface.CompleteRun(GpgInterfaceResult.BadPassphrase, CancelledToken());
            Assert.AreSame(GpgInterfaceResult.BadPassphrase, result);
        }

        [TestMethod]
        public void CompleteRun_AbortedByCancel_Throws()
        {
            CancellationToken token = CancelledToken();
            var ex = Assert.ThrowsException<OperationCanceledException>(() => GpgInterface.CompleteRun(GpgInterfaceResult.UserAbort, token));
            Assert.AreEqual(token, ex.CancellationToken);
        }

        [TestMethod]
        public void CompleteRun_AbortedWithoutCancel_ReturnsResult()
        {
            // e.g. the passphrase callback returned null: not a cancellation.
            GpgInterfaceResult result = GpgInterface.CompleteRun(GpgInterfaceResult.UserAbort, CancellationToken.None);
            Assert.AreSame(GpgInterfaceResult.UserAbort, result);
        }
    }
}
