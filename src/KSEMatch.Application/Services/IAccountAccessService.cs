using KSEMatch.Application.Models;

namespace KSEMatch.Application.Services;

public interface IAccountAccessService
{
    AccountAccessResult Evaluate(ExternalIdentityModel identity);
}
