using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace KSEMatch.Infrastructure.Security;

// Framework key storage, not an application-data repository. Cryptography is
// handled by ASP.NET Core. Each process keeps its key ring exclusively in RAM.
public sealed class ProcessKeyRepository : IXmlRepository
{
    private readonly List<XElement> elements = [];
    private readonly object gate = new();

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        lock (gate) return elements.Select(e => new XElement(e)).ToArray();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        lock (gate) elements.Add(new XElement(element));
    }
}
