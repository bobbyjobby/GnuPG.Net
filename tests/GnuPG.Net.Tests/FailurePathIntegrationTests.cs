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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// Failure paths and key-editing operations against a real gpg, in a throwaway keyring of their own
    /// (the edits here would otherwise disturb <see cref="GpgIntegrationTests"/>).
    /// </summary>
    [TestClass]
    [TestCategory("Integration")]
    public class FailurePathIntegrationTests
    {
        private static TestGpgHome _home;
        private static Key _key;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            if (GpgLocator.Find() == null)
                return; // Each test reports Inconclusive.

            _home = TestGpgHome.Create();
            string fingerprint = _home.Client
                .GenerateKeyAsync(new Name("Edit Tester"), new Email("edit@example.com"), TestGpgHome.Passphrase, null, KeyAlgorithm.RsaRsa, 2048, new DateTime(2050, 1, 1))
                .GetAwaiter().GetResult();
            _key = _home.Client.ListPublicKeysAsync().GetAwaiter().GetResult().Single(k => k.FingerPrint == fingerprint);
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            _home?.Dispose();
        }

        private static GpgClient Client
        {
            get
            {
                if (_home == null)
                    Assert.Inconclusive("gpg was not found (install GnuPG or set GPG_PATH); skipping integration test.");
                return _home.Client;
            }
        }

        private static async Task<Key> ReloadKey()
        {
            IList<Key> keys = await Client.ListPublicKeysAsync(new[] { _key.Id });
            return keys.Single();
        }

        private static string Unique(string name)
        {
            return Guid.NewGuid().ToString("N").Substring(0, 8) + "-" + name;
        }

        private async Task<string> SignNewFile(string contents)
        {
            string plain = _home.NewFile(Unique("signed.txt"), contents);
            string signed = plain + ".gpg";
            await Client.SignFileAsync(_key.Id, plain, signed, TestGpgHome.Passphrase);
            return signed;
        }

        /// <summary>Verifies, treating a thrown <see cref="GpgOperationException"/> as "not a good signature".</summary>
        private static async Task<bool> VerifiesAsGood(GpgClient client, string file)
        {
            try
            {
                GpgVerifySignature verify = await client.VerifyFileAsync(file);
                return verify.IsGoodSignature;
            }
            catch (GpgOperationException)
            {
                return false;
            }
        }

        // ------------------------------------------------------------------ signatures

        [TestMethod]
        public async Task Verify_TamperedFile_IsNotGoodSignature()
        {
            string signed = await SignNewFile("the original message, long enough to tamper with safely");
            Assert.IsTrue(await VerifiesAsGood(Client, signed), "Sanity check: the untouched file verifies.");

            // Flip a byte of the signed literal data (the signature packet trails it).
            byte[] bytes = File.ReadAllBytes(signed);
            bytes[bytes.Length - 5] ^= 0xFF;
            string tampered = signed + ".tampered";
            File.WriteAllBytes(tampered, bytes);

            Assert.IsFalse(await VerifiesAsGood(Client, tampered));
        }

        [TestMethod]
        public async Task Verify_UnknownSigner_IsNotGoodSignature()
        {
            string signed = await SignNewFile("signed by a key the other keyring has never seen");

            using (TestGpgHome stranger = TestGpgHome.Create())
            {
                string copy = stranger.NewFile("copy.gpg");
                File.Copy(signed, copy);
                Assert.IsFalse(await VerifiesAsGood(stranger.Client, copy));
            }
        }

        [TestMethod]
        public async Task Verify_UnsignedFile_IsNotGoodSignature()
        {
            string plain = _home.NewFile(Unique("unsigned.txt"), "no signature here");
            Assert.IsFalse(await VerifiesAsGood(Client, plain));
        }

        [TestMethod]
        public async Task Verify_MissingFile_Throws()
        {
            _ = Client;
            await Assert.ThrowsExceptionAsync<GpgOperationException>(() => Client.VerifyFileAsync(Path.Combine(_home.Path, "does-not-exist.gpg")));
        }

        // ------------------------------------------------------------------ input that needs escaping

        [TestMethod]
        public async Task EncryptDecrypt_PathWithSpacesQuotesAndNonAscii_RoundTrips()
        {
            // Double quotes are not allowed in Windows file names.
            string name = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "it's a résumé ✓.txt"
                : "it's a \"quoted\" résumé ✓.txt";
            string dir = Path.Combine(_home.Path, Unique("dir with spaces"));
            Directory.CreateDirectory(dir);
            string plain = Path.Combine(dir, name);
            File.WriteAllText(plain, "Grüße, 你好, привет");

            await Client.EncryptFileAsync(plain, plain + ".gpg", new[] { _key.Id });
            await Client.DecryptFileAsync(plain + ".gpg", plain + ".out", TestGpgHome.Passphrase);

            Assert.AreEqual(File.ReadAllText(plain), File.ReadAllText(plain + ".out"));
        }

        [TestMethod]
        public async Task Fingerprint_MatchesListedKey()
        {
            Key key = await ReloadKey();
            Assert.IsNotNull(key.FingerPrint);
            Assert.AreEqual(40, key.FingerPrint.ToString().Length);
            StringAssert.EndsWith(key.FingerPrint.ToString(), key.Id.ToString());
        }

        // ------------------------------------------------------------------ timeouts and aborts

        /// <summary>
        /// A named pipe nobody writes to: gpg blocks reading it, so the operation runs until stopped.
        /// </summary>
        private static string CreateFifo()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Assert.Inconclusive("Needs mkfifo (Unix only).");

            string fifo = _home.NewFile(Unique("fifo"));
            using (Process p = Process.Start(new ProcessStartInfo("mkfifo", "\"" + fifo + "\"") { UseShellExecute = false }))
            {
                p.WaitForExit();
                if (p.ExitCode != 0)
                    Assert.Inconclusive("mkfifo failed.");
            }
            return fifo;
        }

        [TestMethod]
        public async Task Timeout_StopsAHungOperation()
        {
            _ = Client;
            string fifo = CreateFifo();
            var options = _home.Options.Clone();
            options.Timeout = TimeSpan.FromSeconds(2);

            Stopwatch watch = Stopwatch.StartNew();
            var ex = await Assert.ThrowsExceptionAsync<GpgOperationException>(() => new GpgClient(options).VerifyFileAsync(fifo));
            watch.Stop();

            Assert.AreEqual(GpgInterfaceMessage.Timeout, ex.Result.Message);
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(30), "Took " + watch.Elapsed);
        }

        [TestMethod]
        public async Task Cancellation_MidRun_StopsGpg()
        {
            _ = Client;
            string fifo = CreateFifo();

            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1)))
            {
                Stopwatch watch = Stopwatch.StartNew();
                await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => Client.VerifyFileAsync(fifo, cts.Token));
                Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(30), "Took " + watch.Elapsed);
            }
        }

        [TestMethod]
        public async Task Abort_MidRun_ReturnsUserAbort()
        {
            _ = Client;
            string fifo = CreateFifo();

            var op = new GpgVerifySignature(fifo) { Options = _home.Options };
            Task<GpgInterfaceResult> run = op.RunAsync();
            await Task.Delay(1000);
            op.Abort();

            Task finished = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(30)));
            Assert.AreSame(run, finished, "Abort did not stop gpg.");
            Assert.AreEqual(GpgInterfaceResult.UserAbort.Message, run.Result.Message);
        }

        // ------------------------------------------------------------------ editing keys

        [TestMethod]
        public async Task ChangeExpiration_UpdatesKey()
        {
            _ = Client;
            var newExpiry = new DateTime(2045, 6, 1);
            await Client.ChangeExpirationAsync(_key.Id, newExpiry, TestGpgHome.Passphrase);

            Key key = await ReloadKey();
            Assert.AreEqual(2045, key.ExpirationDate.DateTime.Year);
        }

        [TestMethod]
        public async Task ChangeOwnerTrust_UpdatesKey()
        {
            _ = Client;
            try
            {
                await Client.RunAsync(new GpgChangeOwnerTrust(_key.Id, KeyOwnerTrust.Marginal));
                Assert.AreEqual(KeyOwnerTrust.Marginal, (await ReloadKey()).OwnerTrust);
            }
            finally
            {
                await Client.RunAsync(new GpgChangeOwnerTrust(_key.Id, KeyOwnerTrust.Ultimate));
            }
        }

        [TestMethod]
        public async Task DisableThenEnable_UpdatesKey()
        {
            _ = Client;
            try
            {
                await Client.RunAsync(new GpgChangeDisable(_key.Id, true));
                Assert.IsTrue((await ReloadKey()).IsDisabled);
            }
            finally
            {
                await Client.RunAsync(new GpgChangeDisable(_key.Id, false));
            }
            Assert.IsFalse((await ReloadKey()).IsDisabled);
        }

        [TestMethod]
        public async Task AddUserInfo_NonAscii_ThenDelete()
        {
            _ = Client;
            var name = new Name("Zoë Ünïcode");
            var email = new Email("zoe-" + Guid.NewGuid().ToString("N").Substring(0, 6) + "@example.com");

            await Client.RunAsync(new GpgAddUserInfo(_key.Id, name, email, "café"), _ => TestGpgHome.Passphrase);

            KeyUserInfo added = (await ReloadKey()).UserInfos.SingleOrDefault(u => u.Email == email);
            Assert.IsNotNull(added, "The new user ID was not listed.");
            Assert.AreEqual(name, added.Name);
            Assert.AreEqual("café", added.Comment);

            await Client.RunAsync(new GpgDeleteUserId(_key.Id, added.Index), _ => TestGpgHome.Passphrase);
            Assert.IsFalse((await ReloadKey()).UserInfos.Any(u => u.Email == email));
        }

        [TestMethod]
        public async Task ChangePassword_ThenSignWithNewPassphrase()
        {
            _ = Client;
            const string newPassphrase = "a brand new passphrase";
            int asked = 0;
            Func<AskPassphraseInfo, string> provider = info => asked++ == 0 ? TestGpgHome.Passphrase : newPassphrase;

            await Client.RunAsync(new GpgChangePassword(_key.Id), provider);
            try
            {
                string plain = _home.NewFile(Unique("newpass.txt"), "x");
                _home.KillAgent();
                await Client.SignFileAsync(_key.Id, plain, plain + ".gpg", newPassphrase);
            }
            finally
            {
                asked = 0;
                provider = info => asked++ == 0 ? newPassphrase : TestGpgHome.Passphrase;
                await Client.RunAsync(new GpgChangePassword(_key.Id), provider);
            }
        }

        [TestMethod]
        public async Task DeleteKeys_RemovesImportedPublicKey()
        {
            string exported = await Client.ExportPublicKeyAsync(_key.Id);

            using (TestGpgHome other = TestGpgHome.Create())
            {
                await other.Client.ImportKeyFileAsync(other.NewFile("key.asc", exported));
                Assert.AreEqual(1, (await other.Client.ListPublicKeysAsync()).Count);

                await other.Client.DeleteKeysAsync(new[] { _key.Id });
                Assert.AreEqual(0, (await other.Client.ListPublicKeysAsync()).Count);
            }
        }

        [TestMethod]
        public async Task ImportKeyFile_Garbage_DoesNotImport()
        {
            using (TestGpgHome other = TestGpgHome.Create())
            {
                string file = other.NewFile("garbage.asc", "-----BEGIN PGP PUBLIC KEY BLOCK-----\n\nnot a key\n-----END PGP PUBLIC KEY BLOCK-----\n");
                try
                {
                    await other.Client.ImportKeyFileAsync(file);
                }
                catch (GpgOperationException)
                {
                    // Also fine.
                }
                Assert.AreEqual(0, (await other.Client.ListPublicKeysAsync()).Count);
            }
        }
    }
}
