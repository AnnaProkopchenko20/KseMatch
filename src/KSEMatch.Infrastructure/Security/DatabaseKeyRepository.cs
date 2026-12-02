using System.Xml.Linq;
using KSEMatch.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KSEMatch.Infrastructure.Security;

// Only storage is implemented here; ASP.NET Core encrypts, rotates and consumes the keys.
public sealed class DatabaseKeyRepository(IDbContextFactory<KseMatchDbContext> factory) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var db = factory.CreateDbContext();
        var elements = db.ProtectionKeys.AsNoTracking().Select(x => x.Xml).ToArray().Select(XElement.Parse).ToArray();
        if (elements.Any(e => e.Name.LocalName == "key" && !e.Descendants().Any(d => d.Name.LocalName == "encryptedSecret")))
            throw new InvalidOperationException("The persisted session key ring contains an unprotected key. Refusing to use it.");
        return elements;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var db = factory.CreateDbContext();
        db.ProtectionKeys.Add(new StoredProtectionKey { FriendlyName = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });
        db.SaveChanges();
    }
}
