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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GpgApi
{
    /// <summary>
    /// A task-based, exception-throwing facade over the individual <see cref="GpgInterface"/> operations.
    /// Each call runs one gpg process using this client's <see cref="Options"/>; instances are safe to share.
    /// </summary>
    /// <example>
    /// <code>
    /// var gpg = new GpgClient(new GpgOptions { HomeDir = "/path/to/keyring" });
    /// await gpg.EncryptFileAsync("report.pdf", "report.pdf.gpg", new[] { new KeyId("0123456789ABCDEF") });
    /// </code>
    /// </example>
    public sealed class GpgClient
    {
        /// <summary>Settings applied to every operation started by this client.</summary>
        public GpgOptions Options { get; }

        /// <summary>Optional log sink for gpg's output (useful when diagnosing failures).</summary>
        public System.IO.TextWriter? LogWriter { get; set; }

        public GpgClient() : this(new GpgOptions())
        {
        }

        public GpgClient(GpgOptions options)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
        }

        // ---------------------------------------------------------------- Info

        /// <summary>Returns the version of the gpg executable this client uses.</summary>
        public async Task<Version> GetVersionAsync(CancellationToken cancellationToken = default)
        {
            var op = new GpgVersion();
            await RunAsync("GetVersion", op, null, cancellationToken).ConfigureAwait(false);
            return op.Version;
        }

        // ---------------------------------------------------------------- Keys

        /// <summary>Lists public keys, optionally filtered to the given key ids.</summary>
        public async Task<IList<Key>> ListPublicKeysAsync(IEnumerable<KeyId>? filters = null, CancellationToken cancellationToken = default)
        {
            var op = new GpgListPublicKeys(filters);
            await RunAsync("ListPublicKeys", op, null, cancellationToken).ConfigureAwait(false);
            return op.Keys;
        }

        /// <summary>Lists secret keys, optionally filtered to the given key ids.</summary>
        public async Task<IList<Key>> ListSecretKeysAsync(IEnumerable<KeyId>? filters = null, CancellationToken cancellationToken = default)
        {
            var op = new GpgListSecretKeys(filters);
            await RunAsync("ListSecretKeys", op, null, cancellationToken).ConfigureAwait(false);
            return op.Keys;
        }

        /// <summary>Generates a new key pair and returns its fingerprint.</summary>
        public async Task<string> GenerateKeyAsync(
            Name name,
            Email email,
            string passphrase,
            string? comment = null,
            KeyAlgorithm algorithm = KeyAlgorithm.RsaRsa,
            uint size = 3072,
            DateTime? expirationDate = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(passphrase))
                throw new ArgumentException("A passphrase is required.", nameof(passphrase));

            var op = new GpgGenerateKey(name, email, comment ?? string.Empty, algorithm, size, expirationDate ?? DateTime.MinValue);
            await RunAsync("GenerateKey", op, _ => passphrase, cancellationToken).ConfigureAwait(false);
            return op.FingerPrint;
        }

        /// <summary>Imports keys from a file and returns the import details.</summary>
        public async Task<ImportResult> ImportKeyFileAsync(string fileName, CancellationToken cancellationToken = default)
        {
            var op = new GpgImportKey(fileName);
            await RunAsync("ImportKey", op, null, cancellationToken).ConfigureAwait(false);
            return new ImportResult(op);
        }

        /// <summary>Exports a public key as ASCII-armored text.</summary>
        public async Task<string> ExportPublicKeyAsync(KeyId keyId, CancellationToken cancellationToken = default)
        {
            var op = new GpgExportKey(keyId, false);
            await RunAsync("ExportKey", op, null, cancellationToken).ConfigureAwait(false);
            return op.ExportedKey;
        }

        /// <summary>Exports a secret key as ASCII-armored text. GnuPG 2.1+ requires the key's passphrase.</summary>
        public async Task<string> ExportSecretKeyAsync(KeyId keyId, string passphrase, CancellationToken cancellationToken = default)
        {
            var op = new GpgExportKey(keyId, true);
            await RunAsync("ExportSecretKey", op, _ => passphrase, cancellationToken).ConfigureAwait(false);
            return op.ExportedKey;
        }

        /// <summary>Deletes keys (secret and public, or only secret when <paramref name="secretOnly"/> is true).</summary>
        public Task DeleteKeysAsync(IEnumerable<KeyId> keyIds, bool secretOnly = false, CancellationToken cancellationToken = default)
        {
            return RunAsync("DeleteKeys", new GpgDeleteKeys(keyIds.ToList(), secretOnly), null, cancellationToken);
        }

        /// <summary>Changes a key's expiration date.</summary>
        public Task ChangeExpirationAsync(KeyId keyId, DateTime expirationDate, string passphrase, CancellationToken cancellationToken = default)
        {
            return RunAsync("ChangeExpiration", new GpgChangeExpiration(keyId, expirationDate), _ => passphrase, cancellationToken);
        }

        // ---------------------------------------------------------------- Encrypt / decrypt

        /// <summary>Encrypts a file to one or more recipients' public keys.</summary>
        /// <param name="signWith">Optional key to sign with; <paramref name="signingPassphrase"/> is then required.</param>
        public Task EncryptFileAsync(
            string inputFile,
            string outputFile,
            IEnumerable<KeyId> recipients,
            bool armored = false,
            KeyId? signWith = null,
            string? signingPassphrase = null,
            CancellationToken cancellationToken = default)
        {
            if (recipients == null)
                throw new ArgumentNullException(nameof(recipients));

            List<KeyId> list = recipients.ToList();
            if (list.Count == 0)
                throw new ArgumentException("At least one recipient is required.", nameof(recipients));

            var op = new GpgEncrypt(inputFile, outputFile, armored, false, signWith, list, CipherAlgorithm.None);
            return RunAsync("Encrypt", op, signingPassphrase == null ? null : (Func<AskPassphraseInfo, string>)(_ => signingPassphrase), cancellationToken);
        }

        /// <summary>Encrypts a file with a passphrase only (symmetric encryption, no keys needed).</summary>
        public Task EncryptFileSymmetricAsync(
            string inputFile,
            string outputFile,
            string passphrase,
            CipherAlgorithm cipher = CipherAlgorithm.Aes256,
            bool armored = false,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(passphrase))
                throw new ArgumentException("A passphrase is required.", nameof(passphrase));
            if (cipher == CipherAlgorithm.None)
                throw new ArgumentException("A cipher is required for symmetric encryption.", nameof(cipher));

            var op = new GpgEncrypt(inputFile, outputFile, armored, false, null, null, cipher);
            return RunAsync("EncryptSymmetric", op, _ => passphrase, cancellationToken);
        }

        /// <summary>
        /// Decrypts a file. <paramref name="passphrase"/> is the secret key's passphrase, or the symmetric passphrase.
        /// Returns details of the decrypted data, including any signature it carried (<see cref="DecryptResult.Signature"/>).
        /// </summary>
        public async Task<DecryptResult> DecryptFileAsync(string inputFile, string outputFile, string? passphrase = null, CancellationToken cancellationToken = default)
        {
            var op = new GpgDecrypt(inputFile, outputFile);
            await RunAsync("Decrypt", op, passphrase == null ? null : (Func<AskPassphraseInfo, string>)(_ => passphrase), cancellationToken).ConfigureAwait(false);
            return new DecryptResult(op);
        }

        // ---------------------------------------------------------------- Sign / verify

        /// <summary>Signs a file, writing the signed output to <paramref name="outputFile"/>.</summary>
        public Task SignFileAsync(KeyId signingKey, string inputFile, string outputFile, string passphrase, bool armored = false, CancellationToken cancellationToken = default)
        {
            return RunAsync("Sign", new GpgSign(signingKey, inputFile, outputFile, armored), _ => passphrase, cancellationToken);
        }

        /// <summary>Verifies a signed file and returns the signature details. Does not throw for a bad signature; check <see cref="VerifyResult.IsGoodSignature"/>.</summary>
        public async Task<VerifyResult> VerifyFileAsync(string signedFile, CancellationToken cancellationToken = default)
        {
            var op = new GpgVerifySignature(signedFile);
            await RunAsync("Verify", op, null, cancellationToken).ConfigureAwait(false);
            return new VerifyResult(op);
        }

        // ---------------------------------------------------------------- Plumbing

        /// <summary>
        /// Runs any <see cref="GpgInterface"/> operation with this client's options, throwing
        /// <see cref="GpgOperationException"/> if it does not succeed.
        /// </summary>
        public async Task<GpgInterfaceResult> RunAsync(GpgInterface operation, Func<AskPassphraseInfo, string>? passphrase = null, CancellationToken cancellationToken = default)
        {
            if (operation == null)
                throw new ArgumentNullException(nameof(operation));
            return await RunAsync(operation.GetType().Name, operation, passphrase, cancellationToken).ConfigureAwait(false);
        }

        private async Task<GpgInterfaceResult> RunAsync(string name, GpgInterface operation, Func<AskPassphraseInfo, string>? passphrase, CancellationToken cancellationToken)
        {
            operation.Options = Options;
            operation.LogWriter = LogWriter;
            if (passphrase != null)
                operation.PassphraseProvider = passphrase;

            GpgInterfaceResult result = await operation.RunAsync(cancellationToken).ConfigureAwait(false);

            if (result.Status != GpgInterfaceStatus.Success)
                throw new GpgOperationException(name, result);

            return result;
        }
    }
}
