// GnuPG.Net quick start. Uses a throwaway keyring, so it is safe to run on any machine with gpg installed.
using GnuPG.Net;

string home = Path.Combine(OperatingSystem.IsWindows() ? Path.GetTempPath() : "/tmp", "gpgnet-sample-" + Guid.NewGuid().ToString("N")[..6]);
Directory.CreateDirectory(home);

var gpg = new GpgClient(new GpgOptions { HomeDir = home, Timeout = TimeSpan.FromMinutes(1) });
const string passphrase = "sample passphrase";

try
{
    Console.WriteLine($"gpg {await gpg.GetVersionAsync()} found at {GpgLocator.Find()}");

    // 1. Create a key pair.
    string fingerprint = await gpg.GenerateKeyAsync(new Name("Sample User"), new Email("sample@example.com"), passphrase, size: 2048);
    Key key = (await gpg.ListPublicKeysAsync()).Single(k => k.FingerPrint == fingerprint);
    Console.WriteLine($"Generated key {key.Id} ({fingerprint})");

    // 2. Encrypt a file to that key, then decrypt it.
    string plain = Path.Combine(home, "hello.txt");
    await File.WriteAllTextAsync(plain, "Hello, GnuPG.Net!");
    await gpg.EncryptFileAsync(plain, plain + ".gpg", new[] { key.Id });
    await gpg.DecryptFileAsync(plain + ".gpg", plain + ".decrypted", passphrase);
    Console.WriteLine($"Public-key round trip: {await File.ReadAllTextAsync(plain + ".decrypted")}");

    // 3. Password-only encryption.
    await gpg.EncryptFileSymmetricAsync(plain, plain + ".sym.gpg", "another passphrase");
    await gpg.DecryptFileAsync(plain + ".sym.gpg", plain + ".sym.decrypted", "another passphrase");
    Console.WriteLine($"Symmetric round trip:  {await File.ReadAllTextAsync(plain + ".sym.decrypted")}");

    // 4. Sign and verify.
    await gpg.SignFileAsync(key.Id, plain, plain + ".signed", passphrase);
    GpgVerifySignature verify = await gpg.VerifyFileAsync(plain + ".signed");
    Console.WriteLine($"Signature good: {verify.IsGoodSignature}");

    // 5. Export the public key.
    string armored = await gpg.ExportPublicKeyAsync(key.Id);
    Console.WriteLine(armored.Split('\n')[0]);
}
catch (GpgOperationException ex)
{
    Console.Error.WriteLine($"gpg failed: {ex.Message}");
    return 1;
}
finally
{
    // Stop the sample keyring's gpg-agent and remove the keyring.
    try { System.Diagnostics.Process.Start("gpgconf", $"--homedir \"{home}\" --kill all")?.WaitForExit(5000); } catch { }
    try { Directory.Delete(home, true); } catch { }
}

return 0;
