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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GpgApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace GnuPG.Net.Tests
{
    /// <summary>
    /// End-to-end tests that run the real gpg binary against a temporary keyring.
    /// One key pair is generated for the class and shared by the tests.
    /// </summary>
    [TestClass]
    [TestCategory("Integration")]
    public class GpgIntegrationTests
    {
        private static TestGpgHome _home;
        private static string _fingerprint;
        private static Key _key;
        private static readonly Name KeyName = new Name("Unit Test");
        private static readonly Email KeyEmail = new Email("unittest@example.com");
        private const string KeyComment = "GnuPG.Net test key";

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            if (GpgLocator.Find() == null)
                return; // Each test reports Inconclusive.

            _home = TestGpgHome.Create();
            _fingerprint = _home.Client
                .GenerateKeyAsync(KeyName, KeyEmail, TestGpgHome.Passphrase, KeyComment, KeyAlgorithm.RsaRsa, 2048, new DateTime(2050, 1, 1))
                .GetAwaiter().GetResult();

            IList<Key> keys = _home.Client.ListPublicKeysAsync().GetAwaiter().GetResult();
            _key = keys.Single(k => k.FingerPrint == _fingerprint);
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

        [TestMethod]
        public async Task Version_IsModernGnuPG()
        {
            Version version = await Client.GetVersionAsync();
            Assert.IsNotNull(version);
            Assert.IsTrue(version >= new Version(2, 1), "Expected GnuPG 2.1+, got " + version);
        }

        [TestMethod]
        public void GeneratedKey_HasExpectedProperties()
        {
            _ = Client;
            Assert.IsNotNull(_fingerprint);
            Assert.AreEqual(KeyAlgorithm.RsaRsa, _key.Algorithm);
            Assert.AreEqual((uint)2048, _key.Size);
            Assert.AreEqual(KeyType.Public, _key.Type);
            Assert.AreEqual(KeyOwnerTrust.Ultimate, _key.OwnerTrust);
            Assert.IsFalse(_key.IsDisabled);

            DateTime expires = _key.ExpirationDate.DateTime;
            Assert.IsTrue(expires > new DateTime(2049, 12, 31) && expires < new DateTime(2050, 1, 2), "Unexpected expiry " + expires);

            Assert.AreNotEqual(0, _key.UserInfos.Count);
            Assert.AreEqual(KeyName, _key.UserInfos[0].Name);
            Assert.AreEqual(KeyEmail, _key.UserInfos[0].Email);
            Assert.AreEqual(KeyComment, _key.UserInfos[0].Comment);
        }

        [TestMethod]
        public async Task ListSecretKeys_ContainsGeneratedKey()
        {
            IList<Key> keys = await Client.ListSecretKeysAsync();
            Assert.IsTrue(keys.Any(k => k.FingerPrint == _fingerprint));
        }

        [TestMethod]
        public async Task EncryptToRecipient_ThenDecrypt_RoundTrips()
        {
            string plain = _home.NewFile("plain-" + Guid.NewGuid().ToString("N") + ".txt", "Hello from GnuPG.Net – ünïcødé ✓");
            string encrypted = plain + ".gpg";
            string decrypted = plain + ".out";

            await Client.EncryptFileAsync(plain, encrypted, new[] { _key.Id });
            Assert.IsTrue(File.Exists(encrypted));
            CollectionAssert.AreNotEqual(File.ReadAllBytes(plain), File.ReadAllBytes(encrypted));

            await Client.DecryptFileAsync(encrypted, decrypted, TestGpgHome.Passphrase);
            CollectionAssert.AreEqual(File.ReadAllBytes(plain), File.ReadAllBytes(decrypted));
        }

        [TestMethod]
        public async Task EncryptArmored_ProducesAsciiArmor()
        {
            string plain = _home.NewFile("armor-" + Guid.NewGuid().ToString("N") + ".txt", "armored");
            string encrypted = plain + ".asc";

            await Client.EncryptFileAsync(plain, encrypted, new[] { _key.Id }, armored: true);
            StringAssert.StartsWith(File.ReadAllText(encrypted), "-----BEGIN PGP MESSAGE-----");
        }

        [TestMethod]
        public async Task SymmetricEncrypt_ThenDecrypt_RoundTrips()
        {
            string plain = _home.NewFile("sym-" + Guid.NewGuid().ToString("N") + ".txt", "symmetric secret");
            string encrypted = plain + ".gpg";
            string decrypted = plain + ".out";
            const string password = "symmetric-pass-123";

            await Client.EncryptFileSymmetricAsync(plain, encrypted, password);
            await Client.DecryptFileAsync(encrypted, decrypted, password);

            Assert.AreEqual(File.ReadAllText(plain), File.ReadAllText(decrypted));
        }

        [TestMethod]
        public async Task Sign_ThenVerify_IsGoodSignature()
        {
            string plain = _home.NewFile("sign-" + Guid.NewGuid().ToString("N") + ".txt", "signed content");
            string signed = plain + ".sig.gpg";

            await Client.SignFileAsync(_key.Id, plain, signed, TestGpgHome.Passphrase);
            GpgVerifySignature verify = await Client.VerifyFileAsync(signed);

            Assert.IsTrue(verify.IsSigned);
            Assert.IsTrue(verify.IsGoodSignature);
        }

        [TestMethod]
        public async Task ExportPublicKey_IsArmoredAndHasNoStatusLines()
        {
            string exported = await Client.ExportPublicKeyAsync(_key.Id);
            StringAssert.StartsWith(exported, "-----BEGIN PGP PUBLIC KEY BLOCK-----");
            Assert.IsFalse(exported.Contains("[GNUPG:]"), "Status lines leaked into the exported key.");
        }

        [TestMethod]
        public async Task ExportPublicKey_ImportIntoAnotherKeyring()
        {
            string exported = await Client.ExportPublicKeyAsync(_key.Id);

            using (TestGpgHome other = TestGpgHome.Create())
            {
                string file = other.NewFile("key.asc", exported);
                await other.Client.ImportKeyFileAsync(file);

                IList<Key> keys = await other.Client.ListPublicKeysAsync();
                Assert.IsTrue(keys.Any(k => k.FingerPrint == _fingerprint));
            }
        }

        [TestMethod]
        public async Task ImportKeyFile_WithSeveralKeys_ReportsEveryKey()
        {
            string first = await Client.ExportPublicKeyAsync(_key.Id);

            using (TestGpgHome second = TestGpgHome.Create())
            using (TestGpgHome target = TestGpgHome.Create())
            {
                string secondFingerprint = await second.Client.GenerateKeyAsync(
                    new Name("Second Key"), new Email("second@example.com"), TestGpgHome.Passphrase, "second",
                    KeyAlgorithm.RsaRsa, 2048, new DateTime(2050, 1, 1));
                IList<Key> secondKeys = await second.Client.ListPublicKeysAsync();
                string secondExport = await second.Client.ExportPublicKeyAsync(secondKeys.Single().Id);

                string file = target.NewFile("keys.asc", first + "\n" + secondExport);

                GpgImportKey result = await target.Client.ImportKeyFileAsync(file);
                CollectionAssert.AreEquivalent(
                    new[] { _fingerprint, secondFingerprint },
                    result.ImportedKeys.Select(k => k.FingerPrint.ToString()).ToArray());
                Assert.IsTrue(result.ImportedKeys.All(k => k.Import == Import.NewKey));
                Assert.IsNotNull(result.Result);
                Assert.AreEqual(2, result.Result.Count);
                Assert.AreEqual(2, result.Result.Imported);

                // Importing again reports both keys as unchanged.
                GpgImportKey again = await target.Client.ImportKeyFileAsync(file);
                Assert.AreEqual(2, again.ImportedKeys.Count);
                Assert.IsTrue(again.ImportedKeys.All(k => k.Import == Import.Unchanged));
                Assert.AreEqual(2, again.Result.Unchanged);
            }
        }

        [TestMethod]
        public async Task Cancellation_BeforeStart_Throws()
        {
            _ = Client;
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => Client.ListPublicKeysAsync(cancellationToken: cts.Token));
            }
        }

        [TestMethod]
        public async Task Decrypt_WithWrongPassphrase_ThrowsGpgOperationException()
        {
            string plain = _home.NewFile("bad-" + Guid.NewGuid().ToString("N") + ".txt", "x");
            string encrypted = plain + ".gpg";
            await Client.EncryptFileSymmetricAsync(plain, encrypted, "right-passphrase");

            // A fresh client with symmetric-key caching disabled, so the agent can't answer for us.
            var options = _home.Options.Clone();
            options.ExtraArguments += " --no-symkey-cache";
            var client = new GpgClient(options);

            await Assert.ThrowsExceptionAsync<GpgOperationException>(() => client.DecryptFileAsync(encrypted, plain + ".out", "wrong-passphrase"));
        }

        [TestMethod]
        public async Task MissingExecutable_GivesHelpfulError()
        {
            var client = new GpgClient(new GpgOptions { ExePath = Path.Combine(Path.GetTempPath(), "definitely-not-gpg") });
            var ex = await Assert.ThrowsExceptionAsync<GpgOperationException>(() => client.GetVersionAsync());
            Assert.IsInstanceOfType(ex.InnerException, typeof(FileNotFoundException));
        }

        [TestMethod]
        public async Task LegacyStaticApi_StillWorks()
        {
            _ = Client;
            string oldExe = GpgInterface.ExePath, oldHome = GpgInterface.HomeDir;
            try
            {
                GpgInterface.ExePath = _home.GpgPath;
                GpgInterface.HomeDir = _home.Path;

                var list = new GpgListPublicKeys();
                GpgInterfaceResult result = list.Execute();

                Assert.AreEqual(GpgInterfaceStatus.Success, result.Status);
                Assert.IsTrue(list.Keys.Any(k => k.FingerPrint == _fingerprint));
            }
            finally
            {
                GpgInterface.ExePath = oldExe;
                GpgInterface.HomeDir = oldHome;
            }

            await Task.CompletedTask;
        }
    }
}
