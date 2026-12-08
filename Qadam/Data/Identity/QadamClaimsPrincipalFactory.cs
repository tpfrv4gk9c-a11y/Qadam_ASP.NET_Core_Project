using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Qadam.Models.Identity;

namespace Qadam.Data.Identity;

/// <summary>
/// Cookie-ге пайдаланушының аты-жөнін қосады (интерфейсте көрсету үшін ғана; авторизацияға қолданылмайды).
/// Профиль өзгерсе, ProfileController RefreshSignInAsync арқылы claim-ді жаңартады.
/// </summary>
public sealed class QadamClaimsPrincipalFactory(UserManager<ApplicationUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(users, roles, options)
{
    public const string FullNameClaim = "qadam:full_name";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (!string.IsNullOrWhiteSpace(user.FullName)) identity.AddClaim(new Claim(FullNameClaim, user.FullName));
        return identity;
    }
}
