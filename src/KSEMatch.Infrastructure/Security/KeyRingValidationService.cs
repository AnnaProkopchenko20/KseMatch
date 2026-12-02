using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Hosting;

namespace KSEMatch.Infrastructure.Security;

// Refuse an unreadable persisted ring rather than treating a wrong secret as a fresh deployment.
public sealed class KeyRingValidationService(IKeyManager keys, IDataProtectionProvider provider) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (var key in keys.GetAllKeys().Where(k => !k.IsRevoked))
                if (key.CreateEncryptor() is null) throw new InvalidOperationException();
            var protector = provider.CreateProtector("KSEMatch.StartupKeyCheck");
            _ = protector.Unprotect(protector.Protect("key ring ready"));
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or InvalidOperationException)
        {
            throw new InvalidOperationException("The stored session keys could not be opened. Restore the correct protecting certificate; do not replace or delete the key ring.");
        }
        return Task.CompletedTask;
    }
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
